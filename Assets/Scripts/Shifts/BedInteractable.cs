using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Shifts
{
    public class BedInteractable : NetworkBehaviour, IClickInteractable
    {
        [Header("Placement")]
        [SerializeField] private Transform sleepAnchor;
        [SerializeField] private Transform wakeStandAnchor;
        [SerializeField] private Vector3 sleepPositionOffset = new Vector3(0f, 0.72f, 0f);
        [SerializeField] private Vector3 sleepEulerOffset = new Vector3(90f, 0f, 0f);
        [SerializeField] private Vector3 sleepCameraLocalOffset = new Vector3(1.6f, 1.85f, -2.1f);
        [SerializeField] private int assignedOwnerClientId = -1;

        private Collider[] _bedColliders;

        private static readonly SyncTypeSettings OccupantSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<int> OccupantClientId = new SyncVar<int>(OccupantSyncSettings);

        public Collider[] BedColliders => _bedColliders;
        public bool IsOccupied => OccupantClientId.Value >= 0;
        public int AssignedOwnerClientId => assignedOwnerClientId;
        public bool CanInteract => true;

        public void SetAssignedOwner(int clientId)
        {
            assignedOwnerClientId = clientId;
        }

        public Vector3 SleepWorldPosition => sleepAnchor != null
            ? sleepAnchor.position
            : transform.TransformPoint(sleepPositionOffset);

        public Quaternion SleepWorldRotation => sleepAnchor != null
            ? sleepAnchor.rotation
            : transform.rotation * Quaternion.Euler(sleepEulerOffset);

        public Vector3 WakeStandWorldPosition => wakeStandAnchor != null
            ? wakeStandAnchor.position
            : transform.position + transform.right * 1.65f + Vector3.up * 0.9f;

        public Quaternion WakeStandWorldRotation => wakeStandAnchor != null
            ? wakeStandAnchor.rotation
            : transform.rotation;

        public Vector3 SleepCameraWorldPosition => sleepAnchor != null
            ? sleepAnchor.TransformPoint(sleepCameraLocalOffset)
            : transform.TransformPoint(sleepPositionOffset + sleepCameraLocalOffset);

        public Vector3 GetSafeWakeStandPosition(float hipsClearanceAboveFloor = 1.15f, Collider[] ignoreColliders = null)
        {
            Vector3 bedCenter = transform.position;
            Vector3 rayOrigin = bedCenter + Vector3.up * 0.9f;
            float safeClearance = Mathf.Max(1.05f, hipsClearanceAboveFloor);
            float expectedFloorY = bedCenter.y - 0.69f;
            Vector3[] candidates =
            {
                WakeStandWorldPosition,
                bedCenter + transform.forward * 1.45f + Vector3.up * 0.9f,
                bedCenter - transform.forward * 1.45f + Vector3.up * 0.9f,
                bedCenter + transform.right * 1.45f + Vector3.up * 0.9f,
                bedCenter - transform.right * 1.45f + Vector3.up * 0.9f
            };

            const int mask = ~(1 << 2);
            for (int i = 0; i < candidates.Length; i++)
            {
                Vector3 c = candidates[i];
                Vector3 delta = new Vector3(c.x - rayOrigin.x, 0f, c.z - rayOrigin.z);
                float dist = delta.magnitude;
                if (dist > 0.05f && HasWallBetween(rayOrigin, delta / dist, dist, mask, ignoreColliders))
                    continue;

                if (!Physics.Raycast(new Vector3(c.x, rayOrigin.y + 0.25f, c.z), Vector3.down, out RaycastHit floorHit, 3.0f, mask, QueryTriggerInteraction.Ignore))
                    continue;

                if (floorHit.normal.y < 0.7f || Mathf.Abs(floorHit.point.y - expectedFloorY) > 0.8f)
                    continue;

                c.y = floorHit.point.y + safeClearance;

                Vector3 capBot = new Vector3(c.x, c.y - 0.30f, c.z);
                Vector3 capTop = new Vector3(c.x, c.y + 0.55f, c.z);
                Collider[] overlaps = Physics.OverlapCapsule(capBot, capTop, 0.38f, mask, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int j = 0; j < overlaps.Length; j++)
                {
                    Collider col = overlaps[j];
                    if (col == null || col.transform.IsChildOf(transform) || IsIgnoredCollider(col, ignoreColliders))
                        continue;
                    blocked = true;
                    break;
                }
                if (!blocked)
                    return c;
            }

            return WakeStandWorldPosition + Vector3.up * 0.35f;
        }

        private bool HasWallBetween(Vector3 origin, Vector3 dir, float dist, int mask, Collider[] ignoreColliders)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, dist, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col != null && !col.transform.IsChildOf(transform) && !IsIgnoredCollider(col, ignoreColliders))
                    return true;
            }
            return false;
        }

        private static bool IsIgnoredCollider(Collider col, Collider[] ignoreColliders)
        {
            if (ignoreColliders == null)
                return false;
            for (int i = 0; i < ignoreColliders.Length; i++)
            {
                if (ignoreColliders[i] == col)
                    return true;
            }
            return false;
        }

        public string PromptText
        {
            get
            {
                if (IsOccupied)
                    return "Bed Occupied";
                if (assignedOwnerClientId >= 0)
                {
                    PlayerSleepController localSleeper = FindLocalSleeper();
                    int localClientId = localSleeper != null && localSleeper.IsSpawned ? localSleeper.OwnerId : 0;
                    if (localClientId != assignedOwnerClientId)
                        return "Assigned to another Elf";
                }
                if (ShiftManager.Instance != null && ShiftManager.Instance.CanPlayerSleep)
                    return "Click [LMB / E] Sleep in Bed";
                if (ShiftManager.Instance != null && ShiftManager.Instance.QuartersLocked)
                    return "Quarters Locked";
                return "Bed — Sleep available at 8:00 PM";
            }
        }

        public void Configure(Transform sleepPoint, Transform wakePoint)
        {
            sleepAnchor = sleepPoint;
            wakeStandAnchor = wakePoint;
        }

        private void Awake()
        {
            _bedColliders = GetComponentsInChildren<Collider>(true);
            OccupantClientId.Value = -1;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            OccupantClientId.Value = -1;
            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState += HandleRemoteConnectionState;
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState -= HandleRemoteConnectionState;
        }

        private void HandleRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped && OccupantClientId.Value == conn.ClientId)
                OccupantClientId.Value = -1;
        }

        public bool CanBeClaimedBy(int clientId)
        {
            if (IsOccupied && OccupantClientId.Value != clientId)
                return false;
            if (assignedOwnerClientId >= 0 && assignedOwnerClientId != clientId)
                return false;
            return true;
        }

        public void ServerSetOccupant(int clientId)
        {
            if (IsSpawned && !IsServerInitialized)
                return;
            OccupantClientId.Value = clientId;
        }

        public void ServerClearOccupant()
        {
            if (IsSpawned && !IsServerInitialized)
                return;
            OccupantClientId.Value = -1;
        }

        public void OnInteract()
        {
            if (ShiftManager.Instance == null || !ShiftManager.Instance.CanPlayerSleep)
            {
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlaySwitchLocked();
                var hud = FindAnyObjectByType<PrototypeHUD>();
                if (hud != null)
                {
                    string msg = ShiftManager.Instance != null && ShiftManager.Instance.QuartersLocked
                        ? "Quarters are locked until morning!"
                        : "You can only sleep during Bedtime (8:00 PM)!";
                    hud.ShowToast(msg, 2.2f);
                }
                return;
            }

            if (IsOccupied)
            {
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlaySwitchLocked();
                var hud = FindAnyObjectByType<PrototypeHUD>();
                if (hud != null)
                    hud.ShowToast("This bed is already occupied!", 2.0f);
                return;
            }

            PlayerSleepController localSleeper = FindLocalSleeper();
            if (localSleeper != null)
                localSleeper.RequestSleepInBed(this);
        }

        private static PlayerSleepController FindLocalSleeper()
        {
            var sleepers = FindObjectsByType<PlayerSleepController>();
            for (int i = 0; i < sleepers.Length; i++)
            {
                PlayerSleepController s = sleepers[i];
                if (s != null && (!s.IsSpawned || s.IsOwner))
                    return s;
            }
            return null;
        }
    }
}
