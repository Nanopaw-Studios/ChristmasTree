using System;
using UnityEngine;

namespace ChristmasTree
{
    public class ElfHatPhysics : MonoBehaviour
    {
        [Serializable]
        public struct HatBoneConfig
        {
            public Transform bone;
            public Vector3 restLocalEnd;
            public float frequency;
            public float dampingRatio;
            public float airDrag;
            public float maxBendAngle;
            public float mass;
            public float collisionRadius;
        }

        [SerializeField] private ActiveRagdollController activeRagdoll;
        [SerializeField] private Transform headBone;
        [SerializeField] private Vector3 rootHeadLocalPos = new Vector3(-0.025f, 0.472f, -0.008f);
        [SerializeField] private HatBoneConfig[] bones;
        [SerializeField] private float limpStiffnessMultiplier = 0.25f;
        [SerializeField] private float gravityInfluence = 0.8f;
        [SerializeField] private float teleportThreshold = 1.5f;
        [SerializeField] private bool enableWorldCollision = true;
        [SerializeField] private LayerMask worldCollisionMask = ~0;
        [SerializeField] private Vector3 headSphereCenter = new Vector3(0f, 0.20f, 0f);
        [SerializeField] private float headSphereRadius = 0.29f;
        [SerializeField] private Vector3 brimSphereCenter = new Vector3(0f, 0.34f, 0f);
        [SerializeField] private float brimSphereRadius = 0.25f;

        private const float MaxSubStep = 1f / 120f;
        private const int MaxSubSteps = 6;
        private const int ConstraintIterations = 3;

        private Vector3[] _restLocalDirs;
        private float[] _segmentLengths;
        private float[] _invMasses;
        private Quaternion[] _restBoneLocalRots;
        private Vector3[] _nodePos;
        private Vector3[] _nodePrevPos;
        private Vector3[] _nodeVel;
        private Quaternion[] _segWorldRots;

        private Vector3 _prevHeadPos;
        private Quaternion _prevHeadRot;
        private bool _initialized;
        private Transform _playerRoot;

        private readonly Collider[] _overlapBuffer = new Collider[16];
        private readonly RaycastHit[] _castBuffer = new RaycastHit[8];

        public void Configure(
            ActiveRagdollController ragdoll,
            Transform head,
            Vector3 rootLocalPos,
            HatBoneConfig[] boneConfigs)
        {
            activeRagdoll = ragdoll;
            headBone = head;
            rootHeadLocalPos = rootLocalPos;
            bones = boneConfigs;
        }

        private void Awake()
        {
            if (activeRagdoll == null)
                activeRagdoll = GetComponentInParent<ActiveRagdollController>();
            if (headBone == null && activeRagdoll != null)
                headBone = activeRagdoll.RagdollHead;
            _playerRoot = activeRagdoll != null ? activeRagdoll.transform : transform.root;
            InitializeChain();
        }

        private void OnEnable()
        {
            if (_initialized)
                ResetToRestPose();
        }

        public void InitializeChain()
        {
            if (headBone == null || bones == null || bones.Length == 0)
            {
                _initialized = false;
                return;
            }

            int count = bones.Length;
            int nodeCount = count + 1;

            _restLocalDirs = new Vector3[count];
            _segmentLengths = new float[count];
            _invMasses = new float[nodeCount];
            _restBoneLocalRots = new Quaternion[count];
            _nodePos = new Vector3[nodeCount];
            _nodePrevPos = new Vector3[nodeCount];
            _nodeVel = new Vector3[nodeCount];
            _segWorldRots = new Quaternion[count];

            _invMasses[0] = 0f;
            Vector3 prevHeadLocal = rootHeadLocalPos;
            for (int i = 0; i < count; i++)
            {
                Vector3 endHeadLocal = bones[i].restLocalEnd;
                Vector3 delta = endHeadLocal - prevHeadLocal;
                float len = delta.magnitude;
                _segmentLengths[i] = Mathf.Max(0.01f, len);
                _restLocalDirs[i] = len > 1e-5f ? delta / len : Vector3.up;
                _invMasses[i + 1] = 1f / Mathf.Max(0.05f, bones[i].mass);
                _restBoneLocalRots[i] = Quaternion.identity;
                prevHeadLocal = endHeadLocal;
            }

            _initialized = true;
            ResetToRestPose();
        }

        public void ResetToRestPose()
        {
            if (!_initialized || headBone == null)
                return;

            _prevHeadPos = headBone.position;
            _prevHeadRot = headBone.rotation;

            _nodePos[0] = headBone.TransformPoint(rootHeadLocalPos);
            _nodePrevPos[0] = _nodePos[0];
            _nodeVel[0] = Vector3.zero;

            for (int i = 0; i < bones.Length; i++)
            {
                Vector3 p = headBone.TransformPoint(bones[i].restLocalEnd);
                _nodePos[i + 1] = p;
                _nodePrevPos[i + 1] = p;
                _nodeVel[i + 1] = Vector3.zero;
            }

            ApplyTransformsToBones(headBone.rotation);
        }

        private void LateUpdate()
        {
            if (!_initialized || headBone == null)
                return;

            float dt = Time.deltaTime;
            if (dt <= 1e-6f)
                return;

            StepSimulation(dt);
        }

        public void StepSimulation(float dt)
        {
            if (!_initialized || headBone == null)
                return;

            dt = Mathf.Min(dt, 0.05f);
            Vector3 currentHeadPos = headBone.position;
            Quaternion currentHeadRot = headBone.rotation;

            Vector3 headDelta = currentHeadPos - _prevHeadPos;
            if (headDelta.sqrMagnitude > teleportThreshold * teleportThreshold)
            {
                ResetToRestPose();
                return;
            }

            Vector3 headVel = Vector3.ClampMagnitude(headDelta / dt, 24f);
            int subSteps = Mathf.Clamp(Mathf.CeilToInt(dt / MaxSubStep), 1, MaxSubSteps);
            float h = dt / subSteps;

            bool isLimp = activeRagdoll != null && activeRagdoll.IsLimp;
            float stiffMult = isLimp ? limpStiffnessMultiplier : 1f;
            float gravMult = isLimp ? 1f : gravityInfluence;
            int count = bones.Length;
            int nodeCount = count + 1;

            for (int step = 1; step <= subSteps; step++)
            {
                float alphaPrev = (float)(step - 1) / subSteps;
                float alphaNext = (float)step / subSteps;
                Vector3 subHeadPosPrev = Vector3.Lerp(_prevHeadPos, currentHeadPos, alphaPrev);
                Quaternion subHeadRotPrev = Quaternion.Slerp(_prevHeadRot, currentHeadRot, alphaPrev);
                Vector3 subHeadPosNext = Vector3.Lerp(_prevHeadPos, currentHeadPos, alphaNext);
                Quaternion subHeadRotNext = Quaternion.Slerp(_prevHeadRot, currentHeadRot, alphaNext);

                Vector3 rootPrev = subHeadPosPrev + subHeadRotPrev * rootHeadLocalPos;
                Vector3 rootNext = subHeadPosNext + subHeadRotNext * rootHeadLocalPos;
                _nodePos[0] = rootPrev;
                _nodePrevPos[0] = rootPrev;
                _nodeVel[0] = headVel;

                for (int ni = 1; ni < nodeCount; ni++)
                    _nodePrevPos[ni] = _nodePos[ni];

                Vector3 worldGravity = Physics.gravity;
                Vector3 sculptedGravity = subHeadRotPrev * worldGravity;
                Vector3 netGravity = Vector3.ClampMagnitude(worldGravity - sculptedGravity, worldGravity.magnitude) * gravMult;
                if (isLimp)
                    netGravity = Vector3.Lerp(netGravity, worldGravity, 0.55f);

                ComputeSegmentFrames(subHeadRotPrev);

                for (int i = 0; i < count; i++)
                {
                    int ni = i + 1;

                    HatBoneConfig cfg = bones[i];
                    Quaternion parentFrame = i == 0 ? subHeadRotPrev : _segWorldRots[i - 1];
                    Vector3 restDirWorld = parentFrame * _restLocalDirs[i];
                    Vector3 targetPos = _nodePrevPos[i] + restDirWorld * _segmentLengths[i];

                    float omega = 2f * Mathf.PI * Mathf.Max(0.5f, cfg.frequency) * Mathf.Sqrt(Mathf.Max(0.05f, stiffMult));
                    Vector3 springAcc = (targetPos - _nodePrevPos[ni]) * (omega * omega);
                    Vector3 relVel = _nodeVel[ni] - headVel;
                    Vector3 dampAcc = -relVel * (2f * Mathf.Clamp(cfg.dampingRatio, 0.05f, 1.5f) * omega);
                    Vector3 airAcc = -_nodeVel[ni] * Mathf.Max(0f, cfg.airDrag);

                    Vector3 totalAcc = springAcc + dampAcc + airAcc + netGravity;
                    _nodeVel[ni] += totalAcc * h;
                    _nodePos[ni] = _nodePrevPos[ni] + _nodeVel[ni] * h;
                }

                Vector3 rootWorld = rootNext;
                Quaternion subHeadRot = subHeadRotNext;
                Vector3 headSphereW = subHeadPosNext + subHeadRotNext * headSphereCenter;
                Vector3 brimSphereW = subHeadPosNext + subHeadRotNext * brimSphereCenter;

                for (int iter = 0; iter < ConstraintIterations; iter++)
                {
                    _nodePos[0] = rootWorld;

                    for (int i = 0; i < count; i++)
                    {
                        int a = i;
                        int b = i + 1;
                        Vector3 diff = _nodePos[b] - _nodePos[a];
                        float dist = diff.magnitude;
                        float targetLen = _segmentLengths[i];
                        if (dist > 1e-6f)
                        {
                            float wA = _invMasses[a];
                            float wB = _invMasses[b];
                            float wSum = wA + wB;
                            if (wSum > 0f)
                            {
                                Vector3 corr = diff * ((dist - targetLen) / dist);
                                _nodePos[a] += corr * (wA / wSum);
                                _nodePos[b] -= corr * (wB / wSum);
                            }
                        }
                    }

                    Quaternion runningFrame = subHeadRot;
                    _nodePos[0] = rootWorld;
                    for (int i = 0; i < count; i++)
                    {
                        int ni = i + 1;
                        Vector3 restDir = runningFrame * _restLocalDirs[i];
                        Vector3 segVec = _nodePos[ni] - _nodePos[i];
                        float segLen = segVec.magnitude;
                        Vector3 curDir = segLen > 1e-6f ? segVec / segLen : restDir;

                        float maxDeg = isLimp ? Mathf.Min(80f, bones[i].maxBendAngle * 1.35f) : bones[i].maxBendAngle;
                        float angle = Vector3.Angle(restDir, curDir);
                        if (angle > maxDeg && angle > 1e-4f)
                        {
                            Vector3 axis = Vector3.Cross(restDir, curDir);
                            if (axis.sqrMagnitude > 1e-8f)
                                curDir = Quaternion.AngleAxis(maxDeg, axis.normalized) * restDir;
                        }

                        _nodePos[ni] = _nodePos[i] + curDir * _segmentLengths[i];

                        if (ni >= 2)
                        {
                            float r = bones[i].collisionRadius;
                            PushOutOfSphere(ref _nodePos[ni], headSphereW, headSphereRadius + r);
                            PushOutOfSphere(ref _nodePos[ni], brimSphereW, brimSphereRadius + r);
                        }

                        Vector3 afterDir = _nodePos[ni] - _nodePos[i];
                        if (afterDir.sqrMagnitude > 1e-8f)
                        {
                            afterDir.Normalize();
                            _nodePos[ni] = _nodePos[i] + afterDir * _segmentLengths[i];
                            runningFrame = Quaternion.FromToRotation(restDir, afterDir) * runningFrame;
                        }
                    }
                }

                if (enableWorldCollision && step == subSteps)
                {
                    ResolveWorldCollisions(rootWorld, subHeadRot, isLimp);
                }

                float invH = 1f / h;
                for (int ni = 1; ni < nodeCount; ni++)
                {
                    Vector3 newVel = (_nodePos[ni] - _nodePrevPos[ni]) * invH;
                    _nodeVel[ni] = Vector3.ClampMagnitude(newVel, 28f);
                }
            }

            _prevHeadPos = currentHeadPos;
            _prevHeadRot = currentHeadRot;
            ApplyTransformsToBones(currentHeadRot);
        }

        private void ComputeSegmentFrames(Quaternion headRot)
        {
            Quaternion frame = headRot;
            for (int i = 0; i < bones.Length; i++)
            {
                Vector3 restDir = frame * _restLocalDirs[i];
                Vector3 delta = _nodePos[i + 1] - _nodePos[i];
                if (delta.sqrMagnitude > 1e-8f)
                {
                    Vector3 curDir = delta.normalized;
                    frame = Quaternion.FromToRotation(restDir, curDir) * frame;
                }
                _segWorldRots[i] = frame;
            }
        }

        private void ResolveWorldCollisions(Vector3 rootWorld, Quaternion headRot, bool isLimp)
        {
            int count = bones.Length;
            Quaternion runningFrame = headRot;
            _nodePos[0] = rootWorld;

            for (int i = 0; i < count; i++)
            {
                int ni = i + 1;
                float r = bones[i].collisionRadius;
                Vector3 p = _nodePos[ni];
                Vector3 parentP = _nodePos[i];

                int hits = Physics.OverlapSphereNonAlloc(p, r, _overlapBuffer, worldCollisionMask, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < hits; h++)
                {
                    Collider col = _overlapBuffer[h];
                    if (IsIgnoredCollider(col))
                        continue;

                    if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex))
                    {
                        Vector3 closest = col.ClosestPoint(p);
                        Vector3 push = p - closest;
                        float distSq = push.sqrMagnitude;
                        if (distSq < r * r)
                        {
                            if (distSq > 1e-8f)
                            {
                                float dist = Mathf.Sqrt(distSq);
                                p = closest + (push / dist) * r;
                            }
                            else
                            {
                                Vector3 fallback = (p - parentP);
                                if (fallback.sqrMagnitude > 1e-8f)
                                    p += fallback.normalized * r;
                            }
                        }
                    }
                    else
                    {
                        Vector3 ray = p - parentP;
                        float rayLen = ray.magnitude;
                        if (rayLen > 1e-4f)
                        {
                            int castHits = Physics.SphereCastNonAlloc(parentP, r * 0.85f, ray / rayLen, _castBuffer, rayLen, worldCollisionMask, QueryTriggerInteraction.Ignore);
                            float nearest = float.MaxValue;
                            Vector3 bestNormal = Vector3.zero;
                            for (int c = 0; c < castHits; c++)
                            {
                                if (_castBuffer[c].collider != col)
                                    continue;
                                if (_castBuffer[c].distance < nearest)
                                {
                                    nearest = _castBuffer[c].distance;
                                    bestNormal = _castBuffer[c].normal;
                                }
                            }
                            if (bestNormal.sqrMagnitude > 0.01f)
                            {
                                float pen = rayLen - nearest;
                                p += bestNormal * pen;
                            }
                        }
                    }
                }

                Vector3 restDir = runningFrame * _restLocalDirs[i];
                Vector3 segVec = p - parentP;
                Vector3 curDir = segVec.sqrMagnitude > 1e-8f ? segVec.normalized : restDir;

                float maxDeg = isLimp ? Mathf.Min(85f, bones[i].maxBendAngle * 1.45f) : bones[i].maxBendAngle;
                float angle = Vector3.Angle(restDir, curDir);
                if (angle > maxDeg && angle > 1e-4f)
                {
                    Vector3 axis = Vector3.Cross(restDir, curDir);
                    if (axis.sqrMagnitude > 1e-8f)
                        curDir = Quaternion.AngleAxis(maxDeg, axis.normalized) * restDir;
                }

                _nodePos[ni] = parentP + curDir * _segmentLengths[i];
                runningFrame = Quaternion.FromToRotation(restDir, curDir) * runningFrame;
            }
        }

        private bool IsIgnoredCollider(Collider col)
        {
            if (col == null || col.isTrigger)
                return true;
            if (_playerRoot != null && col.transform.IsChildOf(_playerRoot))
                return true;
            if (SnowCoverageManager.IsExclusionCollider(col))
                return true;
            return false;
        }

        private static void PushOutOfSphere(ref Vector3 point, Vector3 center, float minDist)
        {
            Vector3 diff = point - center;
            float distSq = diff.sqrMagnitude;
            if (distSq < minDist * minDist)
            {
                if (distSq > 1e-8f)
                    point = center + diff * (minDist / Mathf.Sqrt(distSq));
                else
                    point = center + Vector3.up * minDist;
            }
        }

        private void ApplyTransformsToBones(Quaternion headRot)
        {
            Quaternion frame = headRot;
            for (int i = 0; i < bones.Length; i++)
            {
                Transform b = bones[i].bone;
                Vector3 restDir = frame * _restLocalDirs[i];
                Vector3 delta = _nodePos[i + 1] - _nodePos[i];
                Vector3 curDir = delta.sqrMagnitude > 1e-8f ? delta.normalized : restDir;
                frame = Quaternion.FromToRotation(restDir, curDir) * frame;
                _segWorldRots[i] = frame;

                if (b != null)
                {
                    b.position = _nodePos[i];
                    b.rotation = frame * _restBoneLocalRots[i];
                }
            }
        }
    }
}
