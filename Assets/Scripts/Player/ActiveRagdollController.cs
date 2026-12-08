using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Rendering;

namespace ChristmasTree
{
    public class ActiveRagdollController : MonoBehaviour
    {
        [SerializeField] private Animator cloneAnimator;
        [SerializeField] private Transform cloneRoot;
        [SerializeField] private Transform cloneHips;
        [SerializeField] private Rigidbody ragdollHips;
        [SerializeField] private Transform ragdollHead;
        [SerializeField] private Rig handIkRig;
        [SerializeField] private Transform leftHandIkTarget;
        [SerializeField] private Transform rightHandIkTarget;
        [SerializeField] private Transform headAimTarget;
        [SerializeField] private Renderer[] ragdollRenderers;
        [SerializeField] private float hipGroundOffset = 0.85f;

        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int GroundedParam = Animator.StringToHash("IsGrounded");
        private static readonly int CarryingParam = Animator.StringToHash("IsCarrying");
        private static readonly int JumpTrigger = Animator.StringToHash("Jump");

        private float _currentIkWeight;
        private Collider[] _ragdollColliders;
        private Rigidbody[] _ragdollBodies;
        private Vector3[] _bindOffsetsFromHips;
        private Quaternion[] _bindRotsFromHips;
        private ActiveRagdollJoint[] _joints;
        private TwoBoneIKConstraint[] _armIkConstraints;
        private MultiAimConstraint _headAimConstraint;
        private bool[,] _adjacentPairs;
        private Quaternion _hipsBindOffset = Quaternion.identity;

        public Animator CloneAnimator => cloneAnimator;
        public Rig HandIkRig => handIkRig;
        public Rigidbody RagdollHips => ragdollHips;
        public Transform RagdollHead => ragdollHead;
        public Collider[] RagdollColliders => _ragdollColliders;
        public Renderer[] RagdollRenderers => ragdollRenderers;
        public float HipGroundOffset => hipGroundOffset;
        public bool IsLimp { get; private set; }

        public void Configure(
            Animator animator,
            Transform cRoot,
            Transform cHips,
            Rigidbody rHips,
            Transform rHead,
            Rig ikRig,
            Transform leftTarget,
            Transform rightTarget,
            Transform headTarget,
            Renderer[] renderers)
        {
            cloneAnimator = animator;
            cloneRoot = cRoot;
            cloneHips = cHips;
            ragdollHips = rHips;
            ragdollHead = rHead;
            handIkRig = ikRig;
            leftHandIkTarget = leftTarget;
            rightHandIkTarget = rightTarget;
            headAimTarget = headTarget;
            ragdollRenderers = renderers;
        }

        private void Awake()
        {
            if (cloneRoot != null && cloneHips != null)
                hipGroundOffset = Mathf.Max(0.65f, (cloneHips.position.y - cloneRoot.position.y) + 0.05f);
            if (handIkRig != null)
            {
                _armIkConstraints = handIkRig.GetComponentsInChildren<TwoBoneIKConstraint>(true);
                _headAimConstraint = handIkRig.GetComponentInChildren<MultiAimConstraint>(true);
                handIkRig.weight = 1f;
            }
            if (ragdollHips != null)
            {
                _ragdollColliders = ragdollHips.GetComponentsInChildren<Collider>(true);
                _joints = ragdollHips.GetComponentsInChildren<ActiveRagdollJoint>(true);
                _hipsBindOffset = Quaternion.Inverse(transform.rotation) * ragdollHips.rotation;

                ragdollHips.solverIterations = 16;
                ragdollHips.solverVelocityIterations = 8;
                ragdollHips.maxAngularVelocity = 50f;
                ragdollHips.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

                _ragdollBodies = ragdollHips.GetComponentsInChildren<Rigidbody>(true);
                _bindOffsetsFromHips = new Vector3[_ragdollBodies.Length];
                _bindRotsFromHips = new Quaternion[_ragdollBodies.Length];
                Quaternion invHipsRot = Quaternion.Inverse(ragdollHips.rotation);
                for (int i = 0; i < _ragdollBodies.Length; i++)
                {
                    Rigidbody rb = _ragdollBodies[i];
                    rb.linearDamping = 0.08f;
                    _bindOffsetsFromHips[i] = ragdollHips.transform.InverseTransformPoint(rb.position);
                    _bindRotsFromHips[i] = invHipsRot * rb.rotation;
                }
            }
        }

        private void Start()
        {
            if (_ragdollColliders == null || _ragdollColliders.Length == 0)
                return;

            int n = _ragdollColliders.Length;
            _adjacentPairs = new bool[n, n];
            var allJoints = ragdollHips != null ? ragdollHips.GetComponentsInChildren<ConfigurableJoint>(true) : System.Array.Empty<ConfigurableJoint>();

            for (int i = 0; i < n; i++)
            {
                Collider ci = _ragdollColliders[i];
                if (ci == null) continue;
                Rigidbody ri = ci.attachedRigidbody;
                for (int j = i + 1; j < n; j++)
                {
                    Collider cj = _ragdollColliders[j];
                    if (cj == null) continue;
                    Rigidbody rj = cj.attachedRigidbody;
                    bool adj = (ri != null && rj != null && ri == rj);
                    if (!adj)
                    {
                        Bounds expandedJ = cj.bounds;
                        expandedJ.Expand(0.12f);
                        if (ci.bounds.Intersects(expandedJ))
                            adj = true;
                    }
                    if (!adj && ri != null && rj != null)
                    {
                        for (int k = 0; k < allJoints.Length; k++)
                        {
                            var jt = allJoints[k];
                            if (jt == null) continue;
                            Rigidbody ja = jt.GetComponent<Rigidbody>();
                            Rigidbody jb = jt.connectedBody;
                            if ((ja == ri && jb == rj) || (ja == rj && jb == ri))
                            {
                                adj = true;
                                break;
                            }
                        }
                    }
                    _adjacentPairs[i, j] = adj;
                    _adjacentPairs[j, i] = adj;
                    Physics.IgnoreCollision(ci, cj, true);
                }
            }
        }

        private void SetNonAdjacentSelfCollisions(bool enable)
        {
            if (_ragdollColliders == null || _adjacentPairs == null)
                return;
            int n = _ragdollColliders.Length;
            for (int i = 0; i < n; i++)
            {
                if (_ragdollColliders[i] == null) continue;
                for (int j = i + 1; j < n; j++)
                {
                    if (_ragdollColliders[j] == null || _adjacentPairs[i, j])
                        continue;
                    Physics.IgnoreCollision(_ragdollColliders[i], _ragdollColliders[j], !enable);
                }
            }
        }

        public void SetRenderersVisible(bool visible)
        {
            if (ragdollRenderers == null)
                return;
            for (int i = 0; i < ragdollRenderers.Length; i++)
            {
                if (ragdollRenderers[i] != null)
                    ragdollRenderers[i].enabled = visible;
            }
        }

        public void SetFirstPersonShadowsOnly(bool shadowsOnly)
        {
            if (ragdollRenderers == null)
                return;
            ShadowCastingMode mode = shadowsOnly ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            for (int i = 0; i < ragdollRenderers.Length; i++)
            {
                if (ragdollRenderers[i] != null)
                {
                    ragdollRenderers[i].enabled = true;
                    ragdollRenderers[i].shadowCastingMode = mode;
                }
            }
        }

        public void UpdateLocomotion(
            float normalizedSpeed,
            bool isGrounded,
            bool isCarrying,
            bool jumped,
            Vector3 aimWorldPoint,
            float targetIkWeight,
            Vector3 ikTargetWorldPos)
        {
            if (cloneAnimator != null)
            {
                cloneAnimator.SetFloat(SpeedParam, normalizedSpeed, 0.08f, Time.deltaTime);
                cloneAnimator.SetBool(GroundedParam, isGrounded);
                cloneAnimator.SetBool(CarryingParam, isCarrying);
                if (jumped)
                    cloneAnimator.SetTrigger(JumpTrigger);
            }

            if (headAimTarget != null)
                headAimTarget.position = aimWorldPoint;

            _currentIkWeight = Mathf.MoveTowards(_currentIkWeight, Mathf.Clamp01(targetIkWeight), Time.deltaTime * 10f);
            if (handIkRig != null)
                handIkRig.weight = IsLimp ? 0f : 1f;
            if (_headAimConstraint != null)
                _headAimConstraint.weight = IsLimp ? 0f : 0.85f;
            if (_armIkConstraints != null)
            {
                for (int i = 0; i < _armIkConstraints.Length; i++)
                {
                    if (_armIkConstraints[i] != null)
                        _armIkConstraints[i].weight = _currentIkWeight;
                }
            }

            if (targetIkWeight > 0.01f)
            {
                Vector3 right = cloneRoot != null ? cloneRoot.right * 0.22f : Vector3.right * 0.22f;
                if (leftHandIkTarget != null)
                    leftHandIkTarget.position = ikTargetWorldPos - right;
                if (rightHandIkTarget != null)
                    rightHandIkTarget.position = ikTargetWorldPos + right;
            }
        }

        public void SetRagdollLimp(bool limp, float recoverYaw = 0f)
        {
            IsLimp = limp;
            SetNonAdjacentSelfCollisions(limp);
            if (ragdollHips != null)
            {
                ragdollHips.maxAngularVelocity = limp ? 12f : 50f;
                ragdollHips.angularDamping = limp ? 2.5f : 0.05f;
                if (limp)
                {
                    ragdollHips.constraints = RigidbodyConstraints.None;
                }
                else
                {
                    ragdollHips.rotation = Quaternion.Euler(0f, recoverYaw, 0f) * _hipsBindOffset;
                    ragdollHips.angularVelocity = Vector3.zero;
                    ragdollHips.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                }
            }
            if (_joints == null)
                return;
            for (int i = 0; i < _joints.Length; i++)
            {
                if (_joints[i] != null)
                    _joints[i].SetLimp(limp);
            }
        }

        public void ApplyUprightDrive(float yaw)
        {
            if (ragdollHips == null)
                return;

            Quaternion targetRot = Quaternion.Euler(0f, yaw, 0f) * _hipsBindOffset;
            Quaternion rotDelta = targetRot * Quaternion.Inverse(ragdollHips.rotation);
            rotDelta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;

            if (Mathf.Abs(angle) > 0.25f && axis.sqrMagnitude > 0.0001f)
            {
                Vector3 angVel = axis.normalized * (angle * Mathf.Deg2Rad / Time.fixedDeltaTime * 0.95f);
                ragdollHips.angularVelocity = Vector3.ClampMagnitude(angVel, 45f);
            }
            else
            {
                ragdollHips.angularVelocity *= 0.15f;
            }
        }

        public void ZeroAllVelocities()
        {
            if (_ragdollBodies == null)
                return;

            for (int i = 0; i < _ragdollBodies.Length; i++)
            {
                Rigidbody rb = _ragdollBodies[i];
                if (rb == null || rb.isKinematic)
                    continue;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        public void TeleportStanding(Vector3 hipsWorldPos, float yaw)
        {
            if (ragdollHips == null)
                return;

            Quaternion hipsRot = Quaternion.Euler(0f, yaw, 0f) * _hipsBindOffset;
            ragdollHips.isKinematic = false;
            ragdollHips.useGravity = true;
            ragdollHips.transform.SetPositionAndRotation(hipsWorldPos, hipsRot);
            ragdollHips.position = hipsWorldPos;
            ragdollHips.rotation = hipsRot;
            ragdollHips.linearVelocity = Vector3.zero;
            ragdollHips.angularVelocity = Vector3.zero;

            if (_ragdollBodies != null && _bindOffsetsFromHips != null && _bindRotsFromHips != null)
            {
                for (int i = 0; i < _ragdollBodies.Length; i++)
                {
                    Rigidbody rb = _ragdollBodies[i];
                    if (rb == null || rb == ragdollHips)
                        continue;

                    Vector3 targetPos = ragdollHips.transform.TransformPoint(_bindOffsetsFromHips[i]);
                    Quaternion targetRot = hipsRot * _bindRotsFromHips[i];
                    rb.transform.SetPositionAndRotation(targetPos, targetRot);
                    rb.position = targetPos;
                    rb.rotation = targetRot;
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                }
            }

            SetRagdollLimp(false, yaw);
            SyncCloneToRagdoll(yaw);
            Physics.SyncTransforms();
        }

        public void SyncCloneToRagdoll(float yaw)
        {
            if (cloneRoot == null || ragdollHips == null)
                return;

            cloneRoot.position = new Vector3(
                ragdollHips.position.x,
                ragdollHips.position.y - hipGroundOffset,
                ragdollHips.position.z);
            cloneRoot.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
