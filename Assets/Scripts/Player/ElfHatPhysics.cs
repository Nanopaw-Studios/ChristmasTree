using System;
using UnityEngine;

namespace ChristmasTree
{
    public class ElfHatPhysics : MonoBehaviour
    {
        [Serializable]
        public struct HatSegment
        {
            public Rigidbody body;
            public ConfigurableJoint joint;
            public Collider collider;
            public float mass;
            public float angularLimit;
            public float spring;
            public float damper;
            public float limpSpringMultiplier;
        }

        [SerializeField] private ActiveRagdollController activeRagdoll;
        [SerializeField] private Rigidbody headBody;
        [SerializeField] private HatSegment[] segments;
        [SerializeField] private float linearDamping = 0.15f;
        [SerializeField] private float angularDamping = 0.15f;
        [SerializeField] private float headConnectedMassScale = 0.02f;
        [SerializeField] private float maxSafeSpeed = 30f;

        private bool _lastLimp;
        private bool _initialized;

        public void Configure(ActiveRagdollController ragdoll, Rigidbody head, HatSegment[] hatSegments)
        {
            activeRagdoll = ragdoll;
            headBody = head;
            segments = hatSegments;
        }

        private void Awake()
        {
            if (activeRagdoll == null)
                activeRagdoll = GetComponentInParent<ActiveRagdollController>();

            ConfigureBodiesAndJoints(false);
            _initialized = true;
        }

        private void Start()
        {
            if (segments == null || segments.Length == 0)
                return;

            for (int i = 0; i < segments.Length; i++)
            {
                Rigidbody rb = segments[i].body;
                if (rb == null)
                    continue;
                rb.linearDamping = linearDamping;
                rb.angularDamping = angularDamping;
            }

            IgnorePlayerSelfCollisions();
        }

        private void FixedUpdate()
        {
            if (!_initialized || segments == null || segments.Length == 0)
                return;

            bool isLimp = activeRagdoll != null && activeRagdoll.IsLimp;
            if (isLimp != _lastLimp)
            {
                _lastLimp = isLimp;
                UpdateDriveForLimpState(isLimp);
            }

            float maxSpeedSq = maxSafeSpeed * maxSafeSpeed;
            for (int i = 0; i < segments.Length; i++)
            {
                Rigidbody rb = segments[i].body;
                if (rb == null || rb.isKinematic)
                    continue;

                if (rb.linearVelocity.sqrMagnitude > maxSpeedSq)
                    rb.linearVelocity = Vector3.ClampMagnitude(rb.linearVelocity, maxSafeSpeed);
            }
        }

        private void ConfigureBodiesAndJoints(bool limp)
        {
            if (segments == null || segments.Length == 0)
                return;

            Rigidbody parentBody = headBody;
            for (int i = 0; i < segments.Length; i++)
            {
                HatSegment seg = segments[i];
                if (seg.body != null)
                {
                    seg.body.mass = Mathf.Max(0.01f, seg.mass);
                    seg.body.useGravity = true;
                    seg.body.isKinematic = false;
                    seg.body.linearDamping = linearDamping;
                    seg.body.angularDamping = angularDamping;
                    seg.body.interpolation = RigidbodyInterpolation.Interpolate;
                    seg.body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    seg.body.solverIterations = 12;
                    seg.body.solverVelocityIterations = 6;
                    seg.body.maxAngularVelocity = 25f;
                    seg.body.maxLinearVelocity = maxSafeSpeed;
                }

                if (seg.joint != null)
                {
                    if (parentBody != null && seg.joint.connectedBody == null)
                        seg.joint.connectedBody = parentBody;

                    seg.joint.xMotion = ConfigurableJointMotion.Locked;
                    seg.joint.yMotion = ConfigurableJointMotion.Locked;
                    seg.joint.zMotion = ConfigurableJointMotion.Locked;

                    seg.joint.angularXMotion = ConfigurableJointMotion.Limited;
                    seg.joint.angularYMotion = ConfigurableJointMotion.Limited;
                    seg.joint.angularZMotion = ConfigurableJointMotion.Limited;

                    float limit = Mathf.Clamp(seg.angularLimit, 5f, 120f);
                    seg.joint.lowAngularXLimit = new SoftJointLimit { limit = -limit, bounciness = 0.12f, contactDistance = 1f };
                    seg.joint.highAngularXLimit = new SoftJointLimit { limit = limit, bounciness = 0.12f, contactDistance = 1f };
                    seg.joint.angularYLimit = new SoftJointLimit { limit = limit, bounciness = 0.12f, contactDistance = 1f };
                    seg.joint.angularZLimit = new SoftJointLimit { limit = limit, bounciness = 0.12f, contactDistance = 1f };

                    seg.joint.angularXLimitSpring = new SoftJointLimitSpring { spring = 1.5f, damper = 0.2f };
                    seg.joint.angularYZLimitSpring = new SoftJointLimitSpring { spring = 1.5f, damper = 0.2f };

                    seg.joint.rotationDriveMode = RotationDriveMode.Slerp;
                    seg.joint.targetRotation = Quaternion.identity;
                    seg.joint.connectedMassScale = i == 0 ? headConnectedMassScale : 1f;
                    seg.joint.massScale = 1f;
                    seg.joint.projectionMode = JointProjectionMode.PositionAndRotation;
                    seg.joint.projectionDistance = 0.02f;
                    seg.joint.projectionAngle = 180f;
                    seg.joint.enableCollision = false;

                    ApplySegmentDrive(seg, limp);
                }

                if (seg.body != null)
                    parentBody = seg.body;
            }
        }

        private void UpdateDriveForLimpState(bool limp)
        {
            for (int i = 0; i < segments.Length; i++)
                ApplySegmentDrive(segments[i], limp);
        }

        private static void ApplySegmentDrive(HatSegment seg, bool limp)
        {
            if (seg.joint == null)
                return;

            float mult = limp ? Mathf.Clamp01(seg.limpSpringMultiplier) : 1f;
            seg.joint.slerpDrive = new JointDrive
            {
                positionSpring = seg.spring * mult,
                positionDamper = seg.damper,
                maximumForce = 12f
            };
        }

        private void IgnorePlayerSelfCollisions()
        {
            Transform playerRoot = activeRagdoll != null ? activeRagdoll.transform : transform.root;
            Collider[] allPlayerColliders = playerRoot.GetComponentsInChildren<Collider>(true);

            for (int i = 0; i < segments.Length; i++)
            {
                Collider hatCol = segments[i].collider;
                if (hatCol == null)
                    continue;

                for (int j = 0; j < allPlayerColliders.Length; j++)
                {
                    Collider other = allPlayerColliders[j];
                    if (other == null || other == hatCol)
                        continue;
                    Physics.IgnoreCollision(hatCol, other, true);
                }
            }
        }
    }
}
