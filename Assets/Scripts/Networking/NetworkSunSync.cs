using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Networking
{
    public class NetworkSunSync : NetworkBehaviour
    {
        private static readonly SyncTypeSettings SunSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0.05f,
            Channel.Unreliable);

        public readonly SyncVar<Quaternion> SyncedRotation = new SyncVar<Quaternion>(SunSyncSettings);

        public override void OnStartServer()
        {
            base.OnStartServer();
            SyncedRotation.Value = transform.rotation;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized)
                transform.rotation = SyncedRotation.Value;
        }

        private void Update()
        {
            if (!IsSpawned)
                return;

            if (IsServerInitialized)
            {
                if (Quaternion.Angle(transform.rotation, SyncedRotation.Value) > 0.05f)
                    SyncedRotation.Value = transform.rotation;
            }
            else if (IsClientInitialized)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, SyncedRotation.Value, Time.deltaTime * 12f);
            }
        }
    }
}
