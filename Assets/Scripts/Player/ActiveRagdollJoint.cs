using UnityEngine;

namespace ChristmasTree
{
    [RequireComponent(typeof(ConfigurableJoint))]
    public class ActiveRagdollJoint : MonoBehaviour
    {
        [SerializeField] private ConfigurableJoint joint;
        [SerializeField] private Transform targetBone;
        [SerializeField] private Quaternion initialLocalRotation = Quaternion.identity;

        private Quaternion _worldToJointSpace = Quaternion.identity;
        private Rigidbody _rb;
        private bool _initialized;
        private bool _isLimp;
        private float _normalSpring = 25000f;
        private float _normalDamper = 650f;

        public void Configure(ConfigurableJoint configurableJoint, Transform cloneBone)
        {
            joint = configurableJoint;
            targetBone = cloneBone;
            initialLocalRotation = transform.localRotation;
        }

        private void Awake()
        {
            if (joint == null)
                joint = GetComponent<ConfigurableJoint>();
            _rb = GetComponent<Rigidbody>();
            if (initialLocalRotation == default)
                initialLocalRotation = transform.localRotation;

            if (_rb != null)
            {
                _rb.solverIterations = 16;
                _rb.solverVelocityIterations = 8;
                _rb.maxAngularVelocity = 50f;
                _rb.mass = 0.8f;
                _rb.useGravity = false;
            }

            if (joint != null)
            {
                _normalSpring = Mathf.Max(25000f, joint.slerpDrive.positionSpring);
                _normalDamper = Mathf.Max(650f, joint.slerpDrive.positionDamper);
                ConfigureAnatomicalLimits();
                SetAngularMotionLimited(false);
                ApplyDrive(_normalSpring, _normalDamper);
            }
            InitBasis();
        }

        private void ConfigureAnatomicalLimits()
        {
            string n = gameObject.name.ToLowerInvariant();
            float lowX = -35f, highX = 35f, swingY = 25f, swingZ = 25f;

            if (n.Contains("spine") || n.Contains("chest"))
            {
                lowX = -25f; highX = 30f; swingY = 22f; swingZ = 22f;
            }
            else if (n.Contains("head") || n.Contains("neck"))
            {
                lowX = -30f; highX = 30f; swingY = 30f; swingZ = 20f;
            }
            else if (n.Contains("forearm"))
            {
                lowX = -115f; highX = 10f; swingY = 12f; swingZ = 15f;
            }
            else if (n.Contains("arm"))
            {
                lowX = -70f; highX = 85f; swingY = 65f; swingZ = 55f;
            }
            else if (n.Contains("upleg"))
            {
                lowX = -85f; highX = 45f; swingY = 30f; swingZ = 35f;
            }
            else if (n.Contains("leg"))
            {
                lowX = -10f; highX = 115f; swingY = 10f; swingZ = 10f;
            }
            else if (n.Contains("foot") || n.Contains("hand"))
            {
                lowX = -30f; highX = 30f; swingY = 20f; swingZ = 20f;
            }

            joint.angularXMotion = ConfigurableJointMotion.Limited;
            joint.angularYMotion = ConfigurableJointMotion.Limited;
            joint.angularZMotion = ConfigurableJointMotion.Limited;

            joint.lowAngularXLimit = new SoftJointLimit { limit = lowX, bounciness = 0f, contactDistance = 0f };
            joint.highAngularXLimit = new SoftJointLimit { limit = highX, bounciness = 0f, contactDistance = 0f };
            joint.angularYLimit = new SoftJointLimit { limit = swingY, bounciness = 0f, contactDistance = 0f };
            joint.angularZLimit = new SoftJointLimit { limit = swingZ, bounciness = 0f, contactDistance = 0f };

            joint.angularXLimitSpring = default;
            joint.angularYZLimitSpring = default;

            joint.projectionMode = JointProjectionMode.None;
            joint.projectionDistance = 0.05f;
        }

        private void SetAngularMotionLimited(bool limited)
        {
            if (joint == null)
                return;
            ConfigurableJointMotion m = limited ? ConfigurableJointMotion.Limited : ConfigurableJointMotion.Free;
            joint.angularXMotion = m;
            joint.angularYMotion = m;
            joint.angularZMotion = m;
        }

        public void SetLimp(bool limp)
        {
            _isLimp = limp;
            if (_rb != null)
            {
                _rb.useGravity = limp;
                _rb.angularDamping = limp ? 2.5f : 0.05f;
                _rb.linearDamping = limp ? 0.35f : 0.08f;
                _rb.maxAngularVelocity = limp ? 12f : 50f;
            }
            if (joint == null)
                return;
            SetAngularMotionLimited(limp);
            if (limp)
                ApplyDrive(0f, 4f);
            else
                ApplyDrive(_normalSpring, _normalDamper);
        }

        private void ApplyDrive(float spring, float damper)
        {
            joint.slerpDrive = new JointDrive
            {
                positionSpring = spring,
                positionDamper = damper,
                maximumForce = float.MaxValue
            };
        }

        private void InitBasis()
        {
            if (joint == null)
                return;

            Vector3 right = joint.axis.sqrMagnitude > 0.0001f ? joint.axis.normalized : Vector3.right;
            Vector3 sec = joint.secondaryAxis.sqrMagnitude > 0.0001f ? joint.secondaryAxis.normalized : Vector3.up;
            Vector3 forward = Vector3.Cross(right, sec);
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            forward.Normalize();
            Vector3 up = Vector3.Cross(forward, right).normalized;

            _worldToJointSpace = Quaternion.LookRotation(forward, up);
            _initialized = true;
        }

        private void FixedUpdate()
        {
            if (!_initialized || _isLimp || joint == null || targetBone == null)
                return;

            Quaternion result = Quaternion.Inverse(_worldToJointSpace)
                * (Quaternion.Inverse(targetBone.localRotation) * initialLocalRotation)
                * _worldToJointSpace;
            joint.targetRotation = result;
        }
    }
}
