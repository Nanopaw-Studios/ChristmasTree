using System.Collections;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Shifts
{
    public class PlayerSleepController : NetworkBehaviour
    {
        [SerializeField] private ElfPlayerController playerController;
        [SerializeField] private PlayerGrabber playerGrabber;
        [SerializeField] private ActiveRagdollController activeRagdoll;
        [SerializeField] private float flopDuration = 0.28f;
        [SerializeField] private float settleDuration = 0.45f;

        private static readonly SyncTypeSettings SleepSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<bool> IsSleeping = new SyncVar<bool>(SleepSyncSettings);
        public readonly SyncVar<bool> IsPassedOut = new SyncVar<bool>(SleepSyncSettings);
        public readonly SyncVar<int> ActiveBedNetId = new SyncVar<int>(SleepSyncSettings);

        private BedInteractable _activeBed;
        private Coroutine _sleepRoutine;

        public bool IsPlayerSleeping => IsSleeping.Value;
        public bool HasPassedOut => IsPassedOut.Value;

        private void Awake()
        {
            if (playerController == null)
                playerController = GetComponent<ElfPlayerController>();
            if (playerGrabber == null)
                playerGrabber = GetComponent<PlayerGrabber>();
            if (activeRagdoll == null)
                activeRagdoll = GetComponent<ActiveRagdollController>();

            ActiveBedNetId.Value = -1;
            IsSleeping.OnChange += HandleSleepingChanged;
        }

        private void OnDestroy()
        {
            IsSleeping.OnChange -= HandleSleepingChanged;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsSleeping.Value)
                BeginLocalSleepSequence(instantSnap: true);
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            if (_activeBed != null)
            {
                _activeBed.ServerClearOccupant();
                _activeBed = null;
            }
        }

        public void RequestSleepInBed(BedInteractable bed)
        {
            if (bed == null || IsSleeping.Value)
                return;

            if (!IsSpawned)
            {
                TryServerStartSleep(bed);
                return;
            }

            int bedNetId = bed.NetworkObject != null ? bed.ObjectId : -1;
            RequestSleepServerRpc(bedNetId);
        }

        [ServerRpc]
        private void RequestSleepServerRpc(int bedNetId)
        {
            BedInteractable bed = ResolveBed(bedNetId);
            TryServerStartSleep(bed);
        }

        private void TryServerStartSleep(BedInteractable bed)
        {
            if (IsSleeping.Value || bed == null)
                return;
            if (ShiftManager.Instance == null || !ShiftManager.Instance.CanPlayerSleep)
                return;

            int clientId = IsSpawned ? OwnerId : 0;
            if (!bed.CanBeClaimedBy(clientId))
                return;

            _activeBed = bed;
            bed.ServerSetOccupant(clientId);
            ActiveBedNetId.Value = bed.NetworkObject != null ? bed.ObjectId : -1;
            IsPassedOut.Value = false;
            IsSleeping.Value = true;

            if (!IsSpawned)
                BeginLocalSleepSequence(instantSnap: false);
        }

        public void ServerPassOutFromFatigue()
        {
            if (IsSpawned && !IsServerInitialized)
                return;
            if (IsSleeping.Value)
                return;

            _activeBed = null;
            ActiveBedNetId.Value = -1;
            IsPassedOut.Value = true;
            IsSleeping.Value = true;

            if (!IsSpawned)
                BeginLocalPassOutSequence();
        }

        public void ServerWakeUp()
        {
            if (IsSpawned && !IsServerInitialized)
                return;

            if (_activeBed != null)
            {
                _activeBed.ServerClearOccupant();
                _activeBed = null;
            }

            if (!IsSleeping.Value)
                return;

            IsSleeping.Value = false;
            if (!IsSpawned)
                ExecuteLocalWakeUp();

            IsPassedOut.Value = false;
            ActiveBedNetId.Value = -1;
        }

        public void ServerEnsureAwakeControlRestored()
        {
            if (IsSpawned && !IsServerInitialized)
                return;

            if (!IsSpawned)
                RestoreAwakeControls();
            else if (Owner != null && Owner.IsActive)
                TargetRestoreAwakeControlsRpc(Owner);
        }

        [TargetRpc]
        private void TargetRestoreAwakeControlsRpc(NetworkConnection target)
        {
            RestoreAwakeControls();
        }

        private void RestoreAwakeControls()
        {
            if (IsSleeping.Value)
                return;
            if (playerGrabber != null)
                playerGrabber.SetSleepLocked(false);
            if (playerController != null)
                playerController.SetSleepLocked(false);
        }

        private void HandleSleepingChanged(bool prev, bool next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            if (next)
            {
                if (IsPassedOut.Value)
                    BeginLocalPassOutSequence();
                else
                    BeginLocalSleepSequence(instantSnap: false);
            }
            else
            {
                ExecuteLocalWakeUp();
            }
        }

        private void BeginLocalPassOutSequence()
        {
            if (_sleepRoutine != null)
            {
                StopCoroutine(_sleepRoutine);
                _sleepRoutine = null;
            }

            if (playerGrabber != null)
            {
                playerGrabber.DropHeldIfAny();
                playerGrabber.SetSleepLocked(true);
            }

            if (playerController != null)
            {
                Vector3 camPos = transform.position + new Vector3(0f, 1.8f, -2.2f);
                playerController.SetSleepLocked(true, transform, camPos);
            }

            if (activeRagdoll != null)
                activeRagdoll.SetRagdollLimp(true);

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayTiredBreath();

            if (!IsSpawned || IsOwner)
                ShiftUI.Instance?.BeginPassOutFadeToBlack(2.2f);
        }

        private void BeginLocalSleepSequence(bool instantSnap)
        {
            BedInteractable bed = ResolveBed(ActiveBedNetId.Value);
            if (bed != null)
                _activeBed = bed;

            if (playerGrabber != null)
            {
                playerGrabber.DropHeldIfAny();
                playerGrabber.SetSleepLocked(true);
            }

            if (playerController != null)
            {
                Vector3 camPos = _activeBed != null ? _activeBed.SleepCameraWorldPosition : transform.position + new Vector3(1.5f, 2.0f, -2.0f);
                Transform camTarget = _activeBed != null ? _activeBed.transform : transform;
                playerController.SetSleepLocked(true, camTarget, camPos);
            }

            if (_activeBed != null)
                SetIgnoreBedCollisions(_activeBed.BedColliders, true);

            if (_sleepRoutine != null)
                StopCoroutine(_sleepRoutine);

            _sleepRoutine = StartCoroutine(SleepRagdollRoutine(instantSnap));
        }

        private IEnumerator SleepRagdollRoutine(bool instantSnap)
        {
            Vector3 targetPos = _activeBed != null ? _activeBed.SleepWorldPosition : transform.position + Vector3.up * 0.5f;
            Quaternion targetRot = _activeBed != null ? _activeBed.SleepWorldRotation : Quaternion.Euler(90f, 0f, 0f);

            Rigidbody hips = activeRagdoll != null ? activeRagdoll.RagdollHips : null;
            if (hips == null)
                yield break;

            if (!instantSnap)
            {
                hips.isKinematic = false;
                hips.useGravity = true;
                hips.position = targetPos + Vector3.up * 0.45f;
                hips.linearVelocity = Vector3.down * 1.2f;
                hips.angularVelocity = Random.insideUnitSphere * 1.5f;

                if (activeRagdoll != null)
                    activeRagdoll.SetRagdollLimp(true);

                yield return new WaitForSeconds(flopDuration);

                if (!IsSleeping.Value)
                    yield break;
            }

            hips.linearVelocity = Vector3.zero;
            hips.angularVelocity = Vector3.zero;
            hips.isKinematic = true;
            hips.useGravity = false;

            if (activeRagdoll != null)
            {
                activeRagdoll.ZeroAllVelocities();
                activeRagdoll.SetRagdollLimp(true);
            }

            Vector3 startPos = hips.position;
            Quaternion startRot = hips.rotation;
            float elapsed = 0f;
            float dur = instantSnap ? 0f : Mathf.Max(0.05f, settleDuration);

            while (elapsed < dur && IsSleeping.Value)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                hips.position = Vector3.Lerp(startPos, targetPos, u);
                hips.rotation = Quaternion.Slerp(startRot, targetRot, u);
                yield return null;
            }

            if (IsSleeping.Value)
            {
                hips.position = targetPos;
                hips.rotation = targetRot;
            }

            _sleepRoutine = null;
        }

        private void ExecuteLocalWakeUp()
        {
            if (_sleepRoutine != null)
            {
                StopCoroutine(_sleepRoutine);
                _sleepRoutine = null;
            }

            BedInteractable bed = _activeBed != null ? _activeBed : ResolveBed(ActiveBedNetId.Value);
            if (bed == null && IsPassedOut.Value && RoomAssignmentManager.Instance != null)
                bed = RoomAssignmentManager.Instance.GetBedForClient(IsSpawned ? OwnerId : 0);

            bool wasPassedOut = IsPassedOut.Value;
            float safeHipsHeight = activeRagdoll != null ? activeRagdoll.HipGroundOffset + 0.25f : 1.15f;
            Collider[] playerCols = activeRagdoll != null ? activeRagdoll.RagdollColliders : null;
            Vector3 standPos;
            if (bed != null)
            {
                standPos = bed.GetSafeWakeStandPosition(safeHipsHeight, playerCols);
            }
            else
            {
                Vector3 basePos = activeRagdoll != null && activeRagdoll.RagdollHips != null ? activeRagdoll.RagdollHips.position : transform.position;
                standPos = basePos + Vector3.up * safeHipsHeight;
                if (Physics.Raycast(basePos + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    standPos = new Vector3(basePos.x, hit.point.y + safeHipsHeight, basePos.z);
            }
            float wakeYaw = bed != null ? bed.WakeStandWorldRotation.eulerAngles.y : transform.eulerAngles.y;

            if (wasPassedOut && (!IsSpawned || IsOwner))
                ShiftUI.Instance?.BeginIntroBlackout(0.45f, 1.8f);

            if (activeRagdoll != null && activeRagdoll.RagdollHips != null)
                activeRagdoll.TeleportStanding(standPos, wakeYaw);

            if (bed != null)
                SetIgnoreBedCollisions(bed.BedColliders, false);

            if (playerGrabber != null)
                playerGrabber.SetSleepLocked(false);

            if (playerController != null)
            {
                playerController.SetSleepLocked(false);
                playerController.ForceWakeStandingPose(standPos, wakeYaw);
            }

            _activeBed = null;
        }

        public void BeginInitialBedWakeUp(int roomIndex, float holdBlackSeconds = 0.65f, float wakeDelaySeconds = 1.65f)
        {
            if (IsSleeping.Value)
                return;

            BedInteractable bed = RoomAssignmentManager.Instance != null
                ? RoomAssignmentManager.Instance.GetBedByRoomIndex(roomIndex)
                : null;
            if (bed == null)
                bed = FindAnyObjectByType<BedInteractable>();

            ShiftUI.Instance?.BeginIntroBlackout(holdBlackSeconds, 1.8f);

            if (bed == null)
                return;

            if (_sleepRoutine != null)
            {
                StopCoroutine(_sleepRoutine);
                _sleepRoutine = null;
            }

            StartCoroutine(InitialBedWakeRoutine(bed, roomIndex, wakeDelaySeconds));
        }

        private IEnumerator InitialBedWakeRoutine(BedInteractable bed, int roomIndex, float wakeDelaySeconds)
        {
            _activeBed = bed;
            SetIgnoreBedCollisions(bed.BedColliders, true);

            if (playerGrabber != null)
            {
                playerGrabber.DropHeldIfAny();
                playerGrabber.SetSleepLocked(true);
            }

            if (playerController != null)
                playerController.SetSleepLocked(true, bed.transform, bed.SleepCameraWorldPosition);

            Rigidbody hips = activeRagdoll != null ? activeRagdoll.RagdollHips : null;
            if (hips != null)
            {
                hips.linearVelocity = Vector3.zero;
                hips.angularVelocity = Vector3.zero;
                hips.isKinematic = true;
                hips.useGravity = false;
                hips.position = bed.SleepWorldPosition;
                hips.rotation = bed.SleepWorldRotation;
                if (activeRagdoll != null)
                {
                    activeRagdoll.ZeroAllVelocities();
                    activeRagdoll.SetRagdollLimp(true);
                }
            }

            yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, wakeDelaySeconds));

            ExecuteLocalWakeUp();

            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud != null)
            {
                string roomName = RoomAssignmentManager.Instance != null
                    ? RoomAssignmentManager.Instance.GetRoomName(roomIndex)
                    : $"Room {roomIndex + 1}";
                hud.ShowToast($"Woke up in {roomName}", 3.0f);
            }
        }

        private void SetIgnoreBedCollisions(Collider[] bedCols, bool ignore)
        {
            if (bedCols == null || activeRagdoll == null || activeRagdoll.RagdollColliders == null)
                return;

            Collider[] ragCols = activeRagdoll.RagdollColliders;
            for (int i = 0; i < ragCols.Length; i++)
            {
                if (ragCols[i] == null)
                    continue;
                for (int j = 0; j < bedCols.Length; j++)
                {
                    if (bedCols[j] != null)
                        Physics.IgnoreCollision(ragCols[i], bedCols[j], ignore);
                }
            }
        }

        private BedInteractable ResolveBed(int bedNetId)
        {
            if (bedNetId >= 0)
            {
                if (IsServerInitialized && ServerManager != null && ServerManager.Objects.Spawned.TryGetValue(bedNetId, out NetworkObject sNob))
                    return sNob.GetComponent<BedInteractable>();
                if (ClientManager != null && ClientManager.Objects.Spawned.TryGetValue(bedNetId, out NetworkObject cNob))
                    return cNob.GetComponent<BedInteractable>();
            }
            return FindAnyObjectByType<BedInteractable>();
        }
    }
}
