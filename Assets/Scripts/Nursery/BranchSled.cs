using ChristmasTree.Networking;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Nursery
{
    [RequireComponent(typeof(Rigidbody))]
    public class BranchSled : NetworkBehaviour, IClickInteractable
    {
        [SerializeField] private Rigidbody rb;
        [SerializeField] private Transform hitchPoint;
        [SerializeField] private LineRenderer towRope;
        [SerializeField] private float followDistance = 2.15f;
        [SerializeField] private float maxTowSpeed = 10.5f;
        [SerializeField] private float maxBreakDistance = 9.5f;

        private static readonly SyncTypeSettings ReliableServerOnly = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<int> TowedByNetId = new SyncVar<int>(ReliableServerOnly);

        private Transform _towerTarget;
        private Transform _ropeEndTarget;
        private PlayerGrabber _localPendingGrabber;
        private Collider[] _sledColliders;
        private Collider[] _ignoredPlayerColliders;
        private bool _isLocalTower;

        public bool IsTowed => TowedByNetId.Value >= 0;
        public bool IsTowedByLocal => _isLocalTower && IsTowed;
        public bool CanInteract => !IsTowed;

        public string PromptText => IsTowed
            ? "Branch Sled (In Use)"
            : "Pull Branch Sled [LMB / E]";

        public void Configure(Rigidbody body, Transform hitch, LineRenderer rope)
        {
            rb = body;
            hitchPoint = hitch;
            towRope = rope;
        }

        private void Awake()
        {
            if (rb == null)
                rb = GetComponent<Rigidbody>();
            _sledColliders = GetComponentsInChildren<Collider>(true);
            TowedByNetId.Value = -1;
            TowedByNetId.OnChange += HandleTowChanged;

            if (rb != null)
            {
                rb.centerOfMass = new Vector3(0f, 0.08f, 0f);
                rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                rb.linearDamping = 8.0f;
                rb.angularDamping = 6.0f;
            }
            if (towRope != null)
                towRope.enabled = false;
        }

        private void OnDestroy()
        {
            TowedByNetId.OnChange -= HandleTowChanged;
        }

        private void Start()
        {
            if (!IsSpawned)
                ApplyPhysicsAuthority();
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            ApplyPhysicsAuthority();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ResolveTowerTransforms(TowedByNetId.Value);
            ApplyPhysicsAuthority();
        }

        public override void OnOwnershipClient(NetworkConnection prevOwner)
        {
            base.OnOwnershipClient(prevOwner);
            ApplyPhysicsAuthority();
        }

        public void RequestStartTow(PlayerGrabber grabber)
        {
            if (grabber == null || IsTowed)
                return;

            if (!IsSpawned)
            {
                TowedByNetId.Value = 0;
                ResolveOfflineTower(grabber);
                _isLocalTower = true;
                grabber.AssignTowedSled(this);
                ApplyPhysicsAuthority();
                return;
            }

            NetworkObject playerNob = grabber.GetComponentInParent<NetworkObject>();
            if (playerNob == null)
                return;

            _localPendingGrabber = grabber;
            StartTowServerRpc(playerNob.ObjectId);
        }

        public void RequestReleaseTow(PlayerGrabber grabber = null)
        {
            if (!_isLocalTower && !IsTowed)
                return;

            SetIgnorePlayerCollisions(false, null);
            _isLocalTower = false;

            if (!IsSpawned)
            {
                TowedByNetId.Value = -1;
                _towerTarget = null;
                _ropeEndTarget = null;
                ApplyPhysicsAuthority();
                return;
            }

            ReleaseTowServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void StartTowServerRpc(int playerNetObjId, NetworkConnection sender = null)
        {
            if (sender == null || !sender.IsActive || TowedByNetId.Value >= 0)
                return;

            GiveOwnership(sender);
            TowedByNetId.Value = playerNetObjId;
            TargetConfirmTowRpc(sender);
        }

        [TargetRpc]
        private void TargetConfirmTowRpc(NetworkConnection target)
        {
            PlayerGrabber g = _localPendingGrabber;
            _localPendingGrabber = null;
            if (g != null)
            {
                _isLocalTower = true;
                g.AssignTowedSled(this);
                Collider[] playerCols = g.GetComponentInParent<ActiveRagdollController>()?.RagdollColliders;
                SetIgnorePlayerCollisions(true, playerCols);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void ReleaseTowServerRpc(NetworkConnection sender = null)
        {
            if (Owner != null && Owner.IsValid && sender != null && Owner.ClientId != sender.ClientId)
                return;

            RemoveOwnership();
            TowedByNetId.Value = -1;
        }

        private void HandleTowChanged(int prev, int next, bool asServer)
        {
            if (asServer && IsSpawned && IsClientInitialized)
                return;

            if (next < 0)
            {
                _isLocalTower = false;
                _towerTarget = null;
                _ropeEndTarget = null;
                SetIgnorePlayerCollisions(false, null);
            }
            else if (IsSpawned)
            {
                ResolveTowerTransforms(next);
            }

            ApplyPhysicsAuthority();
        }

        private void ResolveTowerTransforms(int playerNetObjId)
        {
            _towerTarget = null;
            _ropeEndTarget = null;
            if (playerNetObjId < 0)
                return;

            var players = FindObjectsByType<NetworkElfPlayer>();
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] == null)
                    continue;
                if (players[i].ObjectId == playerNetObjId)
                {
                    AssignTowerTargets(players[i].transform);
                    return;
                }
            }
        }

        private void ResolveOfflineTower(PlayerGrabber grabber)
        {
            var ctrl = grabber != null ? grabber.GetComponentInParent<ElfPlayerController>() : null;
            if (ctrl != null)
                AssignTowerTargets(ctrl.transform);
        }

        private void AssignTowerTargets(Transform playerRoot)
        {
            var ctrl = playerRoot.GetComponentInChildren<ElfPlayerController>();
            var ragdoll = playerRoot.GetComponentInChildren<ActiveRagdollController>();
            if (ragdoll != null && ragdoll.RagdollHips != null)
                _towerTarget = ragdoll.RagdollHips.transform;
            else
                _towerTarget = playerRoot;

            var grabber = playerRoot.GetComponentInChildren<PlayerGrabber>();
            _ropeEndTarget = grabber != null ? grabber.transform : _towerTarget;
        }

        private void ApplyPhysicsAuthority()
        {
            if (rb == null)
                return;

            bool towed = IsTowed;
            if (!IsSpawned)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
            }
            else if (towed)
            {
                rb.isKinematic = !IsOwner;
                rb.useGravity = IsOwner;
            }
            else
            {
                rb.isKinematic = !IsServerInitialized;
                rb.useGravity = IsServerInitialized;
            }

            rb.linearDamping = towed ? 0.55f : 8.0f;
            rb.angularDamping = towed ? 1.4f : 6.0f;

            if (!rb.isKinematic)
                rb.WakeUp();
        }

        private void FixedUpdate()
        {
            if (IsSpawned && IsServerInitialized && IsTowed && (Owner == null || !Owner.IsActive))
            {
                RemoveOwnership();
                TowedByNetId.Value = -1;
                return;
            }

            if (!IsTowed || _towerTarget == null || rb == null || rb.isKinematic)
                return;

            Vector3 towerPos = _towerTarget.position;
            Vector3 toSled = rb.position - towerPos;
            float totalDist = toSled.magnitude;
            if (totalDist > maxBreakDistance)
            {
                if (_isLocalTower)
                    RequestReleaseTow();
                return;
            }

            Vector3 dirXZ = new Vector3(toSled.x, 0f, toSled.z);
            if (dirXZ.sqrMagnitude < 0.001f)
                dirXZ = new Vector3(-_towerTarget.forward.x, 0f, -_towerTarget.forward.z);
            if (dirXZ.sqrMagnitude < 0.001f)
                dirXZ = Vector3.back;
            dirXZ.Normalize();

            Vector3 desiredPos = towerPos + dirXZ * followDistance;
            Vector3 flatDelta = new Vector3(desiredPos.x - rb.position.x, 0f, desiredPos.z - rb.position.z);

            Vector3 targetFlatVel = Vector3.ClampMagnitude(flatDelta * 6.5f, maxTowSpeed);
            Vector3 curVel = rb.linearVelocity;
            Vector3 curFlatVel = new Vector3(curVel.x, 0f, curVel.z);
            Vector3 nextFlat = Vector3.Lerp(curFlatVel, targetFlatVel, Time.fixedDeltaTime * 9f);
            rb.linearVelocity = new Vector3(nextFlat.x, curVel.y, nextFlat.z);

            Vector3 forwardFacing = -dirXZ;
            Quaternion desiredYaw = Quaternion.LookRotation(forwardFacing, Vector3.up);
            float yawDelta = Mathf.DeltaAngle(rb.rotation.eulerAngles.y, desiredYaw.eulerAngles.y);
            rb.angularVelocity = new Vector3(0f, Mathf.Clamp(yawDelta * Mathf.Deg2Rad * 6.5f, -5.5f, 5.5f), 0f);
        }

        private void LateUpdate()
        {
            if (towRope == null)
                return;

            bool showRope = IsTowed && _towerTarget != null && hitchPoint != null;
            if (towRope.enabled != showRope)
                towRope.enabled = showRope;

            if (showRope)
            {
                Vector3 endPos = (_ropeEndTarget != null ? _ropeEndTarget.position : _towerTarget.position) + Vector3.down * 0.25f;
                towRope.SetPosition(0, hitchPoint.position);
                towRope.SetPosition(1, endPos);
            }
        }

        private void SetIgnorePlayerCollisions(bool ignore, Collider[] playerCols)
        {
            if (ignore)
                _ignoredPlayerColliders = playerCols;

            Collider[] targets = ignore ? playerCols : _ignoredPlayerColliders;
            if (targets == null || _sledColliders == null)
                return;

            for (int i = 0; i < _sledColliders.Length; i++)
            {
                if (_sledColliders[i] == null)
                    continue;
                for (int j = 0; j < targets.Length; j++)
                {
                    if (targets[j] != null)
                        Physics.IgnoreCollision(_sledColliders[i], targets[j], ignore);
                }
            }

            if (!ignore)
                _ignoredPlayerColliders = null;
        }

        public void OnInteract()
        {
            if (IsTowed)
            {
                var hud = FindAnyObjectByType<PrototypeHUD>();
                if (hud != null)
                    hud.ShowToast("Someone is already pulling this Branch Sled!", 2.0f);
                return;
            }

            PlayerGrabber localGrabber = null;
            var grabbers = FindObjectsByType<PlayerGrabber>();
            for (int i = 0; i < grabbers.Length; i++)
            {
                if (grabbers[i] != null && !grabbers[i].IsRemoteProxy)
                {
                    localGrabber = grabbers[i];
                    break;
                }
            }

            if (localGrabber != null)
                RequestStartTow(localGrabber);
        }
    }
}
