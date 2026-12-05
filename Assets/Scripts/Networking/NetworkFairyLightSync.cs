using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Networking
{
    /// <summary>
    /// Synchronizes placed 4m procedural fairy light points and seed across FishNet clients.
    /// </summary>
    [RequireComponent(typeof(FairyLightSpool))]
    public class NetworkFairyLightSync : NetworkBehaviour
    {
        [SerializeField] private FairyLightSpool spool;

        private static readonly SyncTypeSettings ReliableSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<int> SyncedSeed = new SyncVar<int>(ReliableSettings);
        public readonly SyncVar<bool> SyncedIsPlaced = new SyncVar<bool>(ReliableSettings);

        private Vector3[] _cachedServerPoints;

        private void Awake()
        {
            if (spool == null)
                spool = GetComponent<FairyLightSpool>();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized && !SyncedIsPlaced.Value && spool != null)
                spool.ResetToSpoolVisual();
        }

        public override void OnSpawnServer(NetworkConnection connection)
        {
            base.OnSpawnServer(connection);
            if (SyncedIsPlaced.Value && _cachedServerPoints != null && _cachedServerPoints.Length >= 2)
                ApplyPlacedPointsTargetRpc(connection, _cachedServerPoints, SyncedSeed.Value);
        }

        public void SendPlacedPoints(Vector3[] localPoints, int seed)
        {
            if (!IsSpawned || localPoints == null || localPoints.Length < 2)
                return;
            SubmitPlacedPointsServerRpc(localPoints, seed);
        }

        public void RequestResetToSpool()
        {
            if (!IsSpawned)
                return;
            ResetToSpoolServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void SubmitPlacedPointsServerRpc(Vector3[] localPoints, int seed)
        {
            if (localPoints == null || localPoints.Length < 2)
                return;

            _cachedServerPoints = localPoints;
            SyncedSeed.Value = seed;
            SyncedIsPlaced.Value = true;
            ApplyPlacedPointsObserversRpc(localPoints, seed);
        }

        [ObserversRpc(ExcludeOwner = false)]
        private void ApplyPlacedPointsObserversRpc(Vector3[] localPoints, int seed)
        {
            if (spool != null)
                spool.ApplySyncedPlacement(localPoints, seed);
        }

        [TargetRpc]
        private void ApplyPlacedPointsTargetRpc(NetworkConnection conn, Vector3[] localPoints, int seed)
        {
            if (spool != null)
                spool.ApplySyncedPlacement(localPoints, seed);
        }

        [ServerRpc(RequireOwnership = false)]
        private void ResetToSpoolServerRpc()
        {
            _cachedServerPoints = null;
            SyncedIsPlaced.Value = false;
            ResetToSpoolObserversRpc();
        }

        [ObserversRpc]
        private void ResetToSpoolObserversRpc()
        {
            if (spool != null)
                spool.ResetToSpoolVisual();
        }
    }
}
