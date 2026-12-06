using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Networking
{
    /// <summary>
    /// Synchronizes the cable lift's authoritative server simulation to all FishNet clients.
    /// Clients send validated control inputs via ServerRpc; the server owns basket physics,
    /// occupancy weight, and travel state, and replicates height, velocity, and load to clients.
    /// </summary>
    [RequireComponent(typeof(CableLiftController))]
    public class NetworkLiftSync : NetworkBehaviour
    {
        [SerializeField] private CableLiftController liftController;

        private static readonly SyncTypeSettings LiftUnreliable = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0.03f,
            Channel.Unreliable);

        private static readonly SyncTypeSettings LiftReliable = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<float> SyncedHeight = new SyncVar<float>(LiftUnreliable);
        public readonly SyncVar<Vector3> SyncedPosition = new SyncVar<Vector3>(LiftUnreliable);
        public readonly SyncVar<Quaternion> SyncedRotation = new SyncVar<Quaternion>(LiftUnreliable);
        public readonly SyncVar<float> SyncedVelocityY = new SyncVar<float>(LiftUnreliable);
        public readonly SyncVar<int> SyncedOccupantCount = new SyncVar<int>(LiftReliable);

        private readonly HashSet<long> _activeServerInputs = new HashSet<long>();

        private void Awake()
        {
            if (liftController == null)
                liftController = GetComponent<CableLiftController>();
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (liftController != null)
            {
                liftController.IsNetworkClientProxy = false;
                SyncedHeight.Value = liftController.CurrentHeight;
                SyncedPosition.Value = liftController.CurrentPosition;
                SyncedRotation.Value = liftController.CurrentRotation;
                SyncedVelocityY.Value = liftController.CurrentVelocityY;
                SyncedOccupantCount.Value = liftController.OccupantCount;
            }

            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState += HandleRemoteConnectionState;
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState -= HandleRemoteConnectionState;
            _activeServerInputs.Clear();
            if (liftController != null)
                liftController.ClearAllControls();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized && liftController != null)
            {
                liftController.IsNetworkClientProxy = true;
                liftController.ApplyNetworkClientState(
                    SyncedPosition.Value,
                    SyncedRotation.Value,
                    SyncedVelocityY.Value,
                    SyncedOccupantCount.Value);
            }
        }

        public void SendControlInput(int buttonId, int direction, bool active)
        {
            if (!IsSpawned)
            {
                if (liftController != null)
                    liftController.SetControlActive(buttonId, direction, active);
                return;
            }

            SubmitControlServerRpc(buttonId, direction, active);
        }

        [ServerRpc(RequireOwnership = false)]
        private void SubmitControlServerRpc(int buttonId, int direction, bool active, NetworkConnection sender = null)
        {
            if (liftController == null)
                return;

            int clampedDir = direction >= 0 ? 1 : -1;
            int clientId = sender != null ? sender.ClientId : -1;
            int sourceKey = CombineSourceKey(clientId, buttonId);
            long packed = ((long)clientId << 32) | (uint)buttonId;

            if (active)
                _activeServerInputs.Add(packed);
            else
                _activeServerInputs.Remove(packed);

            liftController.SetControlActive(sourceKey, clampedDir, active);
        }

        private void HandleRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Stopped || conn == null || liftController == null)
                return;

            int clientId = conn.ClientId;
            var toClear = new List<long>();
            foreach (long packed in _activeServerInputs)
            {
                int packedClient = (int)(packed >> 32);
                if (packedClient == clientId)
                    toClear.Add(packed);
            }

            for (int i = 0; i < toClear.Count; i++)
            {
                long packed = toClear[i];
                _activeServerInputs.Remove(packed);
                int buttonId = (int)(packed & 0xFFFFFFFF);
                int sourceKey = CombineSourceKey(clientId, buttonId);
                liftController.SetControlActive(sourceKey, 1, false);
                liftController.SetControlActive(sourceKey, -1, false);
            }
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || liftController == null)
                return;

            if (IsServerInitialized)
            {
                if (Mathf.Abs(SyncedHeight.Value - liftController.CurrentHeight) > 0.002f)
                    SyncedHeight.Value = liftController.CurrentHeight;
                if ((SyncedPosition.Value - liftController.CurrentPosition).sqrMagnitude > 0.000004f)
                    SyncedPosition.Value = liftController.CurrentPosition;
                if (Quaternion.Angle(SyncedRotation.Value, liftController.CurrentRotation) > 0.25f)
                    SyncedRotation.Value = liftController.CurrentRotation;
                if (Mathf.Abs(SyncedVelocityY.Value - liftController.CurrentVelocityY) > 0.01f)
                    SyncedVelocityY.Value = liftController.CurrentVelocityY;
                if (SyncedOccupantCount.Value != liftController.OccupantCount)
                    SyncedOccupantCount.Value = liftController.OccupantCount;
            }
            else if (IsClientInitialized)
            {
                liftController.ApplyNetworkClientState(
                    SyncedPosition.Value,
                    SyncedRotation.Value,
                    SyncedVelocityY.Value,
                    SyncedOccupantCount.Value);
            }
        }

        private static int CombineSourceKey(int clientId, int buttonId)
        {
            return (clientId * 397) ^ buttonId;
        }
    }
}
