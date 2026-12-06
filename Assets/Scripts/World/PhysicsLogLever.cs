using UnityEngine;

namespace ChristmasTree
{
    [RequireComponent(typeof(Rigidbody), typeof(HingeJoint))]
    public class PhysicsLogLever : MonoBehaviour
    {
        [SerializeField] private HingeJoint hingeJoint;
        [SerializeField] private Rigidbody leverRb;
        [SerializeField] private Collider leverCollider;
        [SerializeField] private Collider baseCollider;
        [SerializeField] private TreeTrunkController trunkController;
        [SerializeField] private float startAngle;
        [SerializeField] private float targetAngle = 90f;
        [SerializeField] private float pullForce = 28f;
        [SerializeField] private float maxPullForce = 55f;
        [SerializeField] private float maxAngularSpeed = 1.6f;
        [SerializeField] private float completionThreshold = 0.96f;
        [SerializeField] private Vector3 handleLocalOffset = new Vector3(0f, 1.0f, 0f);

        public float Progress { get; private set; }
        public bool IsCompleted { get; private set; }
        public bool IsNetworkClientProxy { get; set; }
        public Vector3 HandleWorldPosition => transform.TransformPoint(handleLocalOffset);

        public void ForceCompletedVisual()
        {
            IsCompleted = true;
            Progress = 1f;
        }

        public string PromptText => IsCompleted
            ? "Log is Standing Upright"
            : $"Hold [LMB / E] & Pull Lever ({Mathf.RoundToInt(Progress * 100f)}%)";

        public void Configure(
            HingeJoint joint,
            Rigidbody rb,
            Collider selfCol,
            Collider baseCol,
            TreeTrunkController trunk,
            Vector3 handleOffset,
            float minAngle = 0f,
            float maxAngle = 90f)
        {
            hingeJoint = joint;
            leverRb = rb;
            leverCollider = selfCol;
            baseCollider = baseCol;
            trunkController = trunk;
            handleLocalOffset = handleOffset;
            startAngle = minAngle;
            targetAngle = maxAngle;
        }

        private void Awake()
        {
            if (hingeJoint == null)
                hingeJoint = GetComponent<HingeJoint>();
            if (leverRb == null)
                leverRb = GetComponent<Rigidbody>();
            if (leverCollider == null)
                leverCollider = GetComponent<Collider>();
        }

        private void Start()
        {
            if (leverCollider != null && baseCollider != null)
                Physics.IgnoreCollision(leverCollider, baseCollider, true);

            if (trunkController == null)
                trunkController = FindAnyObjectByType<TreeTrunkController>();

            if (leverRb != null)
                leverRb.maxAngularVelocity = maxAngularSpeed;
        }

        public void PullToward(Vector3 worldTargetPos)
        {
            if (IsCompleted || leverRb == null)
                return;
            if (!float.IsFinite(worldTargetPos.x) || !float.IsFinite(worldTargetPos.y) || !float.IsFinite(worldTargetPos.z))
                return;

            Vector3 handlePos = transform.TransformPoint(handleLocalOffset);
            Vector3 force = Vector3.ClampMagnitude((worldTargetPos - handlePos) * pullForce, maxPullForce);
            leverRb.WakeUp();
            leverRb.AddForceAtPosition(force, handlePos, ForceMode.Force);
        }

        private void FixedUpdate()
        {
            if (IsNetworkClientProxy || hingeJoint == null)
                return;

            float rawAngle = hingeJoint.angle;
            if (!float.IsFinite(rawAngle))
            {
                rawAngle = startAngle;
                if (leverRb != null)
                    leverRb.angularVelocity = Vector3.zero;
            }

            float span = targetAngle - startAngle;
            float t = Mathf.Abs(span) > 1e-4f ? (rawAngle - startAngle) / span : 0f;
            if (!float.IsFinite(t) || t < 0.005f)
                t = 0f;
            Progress = Mathf.Clamp01(t);

            if (!IsCompleted && trunkController != null)
            {
                trunkController.SetLeverProgress(Progress);
                if (Progress >= completionThreshold)
                {
                    IsCompleted = true;
                    trunkController.CompleteStandUp();
                    if (leverRb != null)
                        leverRb.angularVelocity = Vector3.zero;
                    hingeJoint.useSpring = true;
                    hingeJoint.spring = new JointSpring
                    {
                        spring = 250f,
                        damper = 35f,
                        targetPosition = targetAngle
                    };
                }
            }
        }
    }
}
