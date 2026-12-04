using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree
{
    public class ScanDoor : NetworkBehaviour
    {
        [SerializeField] private Vector3 openLocalOffset = new Vector3(0f, 3.6f, 0f);
        [SerializeField] private Vector3 openLocalEuler = Vector3.zero;
        [SerializeField] private float openSpeed = 3.5f;

        private static readonly SyncTypeSettings DoorSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<bool> IsOpen = new SyncVar<bool>(DoorSyncSettings);

        private Vector3 _closedLocalPos;
        private Quaternion _closedLocalRot;

        private void Awake()
        {
            _closedLocalPos = transform.localPosition;
            _closedLocalRot = transform.localRotation;
        }

        public void ServerSetOpen(bool open)
        {
            if (IsSpawned && !IsServerInitialized)
                return;
            IsOpen.Value = open;
        }

        private void Update()
        {
            Vector3 targetPos = IsOpen.Value ? _closedLocalPos + openLocalOffset : _closedLocalPos;
            Quaternion targetRot = IsOpen.Value ? _closedLocalRot * Quaternion.Euler(openLocalEuler) : _closedLocalRot;

            transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, Time.deltaTime * openSpeed);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, Time.deltaTime * openSpeed);
        }
    }
}
