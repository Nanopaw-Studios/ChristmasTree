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
        private ActiveRagdollJoint[] _joints;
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
            if (ragdollHips != null)
            {
                _ragdollColliders = ragdollHips.GetComponentsInChildren<Collider>(true);
                _joints = ragdollHips.GetComponentsInChildren<ActiveRagdollJoint>(true);
                _hipsBindOffset = Quaternion.Inverse(transform.rotation) * ragdollHips.rotation;

                ragdollHips.solverIterations = 16;
                ragdollHips.solverVelocityIterations = 8;
                ragdollHips.maxAngularVelocity = 50f;
                ragdollHips.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

                foreach (var rb in ragdollHips.GetComponentsInChildren<Rigidbody>(true))
                    rb.linearDamping = 0.08f;
            }
        }

        private void Start()
        {
            if (_ragdollColliders == null || _ragdollColliders.Length == 0)
                return;

            for (int i = 0; i < _ragdollColliders.Length; i++)
            {
                if (_ragdollColliders[i] == null)
                    continue;
                for (int j = i + 1; j < _ragdollColliders.Length; j++)
                {
                    if (_ragdollColliders[j] != null)
                        Physics.IgnoreCollision(_ragdollColliders[i], _ragdollColliders[j], true);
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
                handIkRig.weight = _currentIkWeight;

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
            if (ragdollHips != null)
            {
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
