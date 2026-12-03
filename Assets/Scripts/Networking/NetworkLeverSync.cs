using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Networking
{
    [RequireComponent(typeof(PhysicsLogLever))]
    public class NetworkLeverSync : NetworkBehaviour
    {
        [SerializeField] private PhysicsLogLever lever;
        [SerializeField] private TreeTrunkController trunkController;

        private static readonly SyncTypeSettings LeverReliable = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        private static readonly SyncTypeSettings LeverUnreliable = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0.04f,
            Channel.Unreliable);

        public readonly SyncVar<float> SyncedProgress = new SyncVar<float>(LeverUnreliable);
        public readonly SyncVar<bool> SyncedCompleted = new SyncVar<bool>(LeverReliable);
        public readonly SyncVar<Quaternion> SyncedLocalRot = new SyncVar<Quaternion>(LeverUnreliable);

        private void Awake()
        {
            if (lever == null)
                lever = GetComponent<PhysicsLogLever>();
            if (trunkController == null)
                trunkController = FindAnyObjectByType<TreeTrunkController>();

            SyncedCompleted.OnChange += OnCompletedChanged;
        }

        private void OnDestroy()
        {
            SyncedCompleted.OnChange -= OnCompletedChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (lever != null)
                lever.IsNetworkClientProxy = false;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized)
            {
                if (lever != null)
                {
                    lever.IsNetworkClientProxy = true;
                    var rb = lever.GetComponent<Rigidbody>();
                    if (rb != null)
                        rb.isKinematic = true;
                }

                if (SyncedCompleted.Value)
                {
                    transform.localRotation = SyncedLocalRot.Value;
                    if (trunkController != null)
                        trunkController.CompleteStandUpInstant();
                }
                else if (trunkController != null)
                {
                    trunkController.SetLeverProgress(SyncedProgress.Value);
                }
            }
        }

        public void PullTowardNetworked(Vector3 worldTargetPos)
        {
            PullTowardServerRpc(worldTargetPos);
        }

        [ServerRpc(RequireOwnership = false)]
        private void PullTowardServerRpc(Vector3 worldTargetPos)
        {
            if (lever != null)
                lever.PullToward(worldTargetPos);
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || lever == null)
                return;

            if (IsServerInitialized)
            {
                if (Mathf.Abs(SyncedProgress.Value - lever.Progress) > 0.002f)
                    SyncedProgress.Value = lever.Progress;
                if (SyncedCompleted.Value != lever.IsCompleted)
                    SyncedCompleted.Value = lever.IsCompleted;
                if (Quaternion.Angle(SyncedLocalRot.Value, transform.localRotation) > 0.1f)
                    SyncedLocalRot.Value = transform.localRotation;
            }
            else if (IsClientInitialized)
            {
                transform.localRotation = Quaternion.Slerp(transform.localRotation, SyncedLocalRot.Value, Time.fixedDeltaTime * 18f);
                if (!SyncedCompleted.Value && trunkController != null)
                    trunkController.SetLeverProgress(SyncedProgress.Value);
            }
        }

        private void OnCompletedChanged(bool prev, bool next, bool asServer)
        {
            if (asServer || !next)
                return;

            if (lever != null)
                lever.ForceCompletedVisual();
            if (trunkController != null && !trunkController.IsUpright)
                trunkController.CompleteStandUp();
        }
    }
}
