using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Networking
{
    public class NetworkFinaleSync : NetworkBehaviour
    {
        [SerializeField] private FinaleController finaleController;
        [SerializeField] private TreeStateTracker treeState;

        private static readonly SyncTypeSettings FinaleSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<bool> SyncedFinaleCompleted = new SyncVar<bool>(FinaleSyncSettings);

        private void Awake()
        {
            if (finaleController == null)
                finaleController = GetComponent<FinaleController>();
            if (treeState == null)
                treeState = FindAnyObjectByType<TreeStateTracker>();
        }

        public void RequestTriggerFinale()
        {
            RequestTriggerFinaleServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestTriggerFinaleServerRpc()
        {
            if (finaleController == null || finaleController.IsRunning)
                return;
            if (treeState == null || !treeState.IsStarPlaced)
                return;

            SyncedFinaleCompleted.Value = true;
            TriggerFinaleObserversRpc();
        }

        [ObserversRpc]
        private void TriggerFinaleObserversRpc()
        {
            if (finaleController != null)
                finaleController.TriggerFinale();
        }
    }
}
