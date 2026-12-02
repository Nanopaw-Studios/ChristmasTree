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
                ApplyDrive(_normalSpring, _normalDamper);
            }
            InitBasis();
        }

        public void SetLimp(bool limp)
        {
            _isLimp = limp;
            if (_rb != null)
                _rb.useGravity = limp;
            if (joint == null)
                return;
            if (limp)
                ApplyDrive(0f, 2f);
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
