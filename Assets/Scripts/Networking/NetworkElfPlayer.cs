using ChristmasTree.Shifts;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Networking
{
    public class NetworkElfPlayer : NetworkBehaviour
    {
        [SerializeField] private ElfPlayerController playerController;
        [SerializeField] private PlayerGrabber playerGrabber;
        [SerializeField] private ActiveRagdollController activeRagdoll;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioListener playerAudioListener;

        private static readonly SyncTypeSettings ReliablePlayerSync = new SyncTypeSettings(
            WritePermission.ClientUnsynchronized,
            ReadPermission.Observers,
            0.1f,
            Channel.Reliable);

        private static readonly SyncTypeSettings UnreliablePoseSync = new SyncTypeSettings(
            WritePermission.ClientUnsynchronized,
            ReadPermission.Observers,
            0.04f,
            Channel.Unreliable);

        private static readonly SyncTypeSettings ReliableServerRoomSync = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<int> AssignedRoomIndex = new SyncVar<int>(ReliableServerRoomSync);
        public readonly SyncVar<string> PlayerName = new SyncVar<string>(ReliablePlayerSync);
        public readonly SyncVar<Vector3> SyncedHipsPos = new SyncVar<Vector3>(UnreliablePoseSync);
        public readonly SyncVar<Quaternion> SyncedHipsRot = new SyncVar<Quaternion>(UnreliablePoseSync);
        public readonly SyncVar<float> SyncedYaw = new SyncVar<float>(UnreliablePoseSync);
        public readonly SyncVar<float> SyncedPitch = new SyncVar<float>(UnreliablePoseSync);
        public readonly SyncVar<float> SyncedSpeed = new SyncVar<float>(UnreliablePoseSync);
        public readonly SyncVar<bool> SyncedGrounded = new SyncVar<bool>(UnreliablePoseSync);
        public readonly SyncVar<bool> SyncedCarrying = new SyncVar<bool>(UnreliablePoseSync);
        public readonly SyncVar<bool> SyncedRagdolled = new SyncVar<bool>(ReliablePlayerSync);
        public readonly SyncVar<float> SyncedIkWeight = new SyncVar<float>(UnreliablePoseSync);
        public readonly SyncVar<Vector3> SyncedIkTarget = new SyncVar<Vector3>(UnreliablePoseSync);

        private bool _lastAppliedRagdoll;
        private bool _remoteJumpTriggered;
        private float _nextPoseSendTime;
        private bool _initialWakeTriggered;

        private void Awake()
        {
            if (playerController == null)
                playerController = GetComponent<ElfPlayerController>();
            if (playerGrabber == null)
                playerGrabber = GetComponent<PlayerGrabber>();
            if (activeRagdoll == null)
                activeRagdoll = GetComponent<ActiveRagdollController>();
            if (playerCamera == null && playerController != null)
                playerCamera = playerController.PlayerCamera;
            if (playerAudioListener == null && playerController != null)
                playerAudioListener = playerController.PlayerAudioListener;

            if (playerCamera != null)
                playerCamera.enabled = false;
            if (playerAudioListener != null)
                playerAudioListener.enabled = false;

            AssignedRoomIndex.Value = -1;
            AssignedRoomIndex.OnChange += HandleAssignedRoomChanged;
            SyncedRagdolled.OnChange += OnRagdollStateChanged;
        }

        private void OnDestroy()
        {
            AssignedRoomIndex.OnChange -= HandleAssignedRoomChanged;
            SyncedRagdolled.OnChange -= OnRagdollStateChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (RoomAssignmentManager.Instance != null)
            {
                int roomIdx = RoomAssignmentManager.Instance.AssignRoomForClient(OwnerId);
                AssignedRoomIndex.Value = roomIdx;
            }
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            if (IsOwner)
            {
                if (playerController != null)
                    playerController.IsRemoteProxy = false;
                if (playerGrabber != null)
                {
                    playerGrabber.IsRemoteProxy = false;
                    playerGrabber.SetTreeState(FindAnyObjectByType<TreeStateTracker>());
                }

                SetMenuCameraEnabled(false);

                if (playerCamera != null)
                    playerCamera.enabled = true;
                if (playerAudioListener != null)
                    playerAudioListener.enabled = true;

                string localName = SteamLobbyManager.Instance != null
                    ? SteamLobbyManager.Instance.LocalSteamName
                    : $"Elf {OwnerId}";
                PlayerName.Value = localName;

                var hud = FindAnyObjectByType<PrototypeHUD>();
                if (hud != null)
                    hud.BindLocalPlayer(playerController, playerGrabber);

                var finale = FindAnyObjectByType<FinaleController>();
                if (finale != null)
                    finale.BindLocalPlayer(playerCamera, playerController, playerGrabber);

                ShiftUI.Instance?.BeginIntroBlackout(0.65f, 1.8f);
                if (AssignedRoomIndex.Value >= 0)
                    TriggerInitialBedWakeUp(AssignedRoomIndex.Value);
            }
            else
            {
                if (playerController != null)
                    playerController.IsRemoteProxy = true;
                if (playerGrabber != null)
                    playerGrabber.IsRemoteProxy = true;

                if (playerCamera != null)
                    playerCamera.enabled = false;
                if (playerAudioListener != null)
                    playerAudioListener.enabled = false;

                if (activeRagdoll != null)
                {
                    activeRagdoll.SetFirstPersonShadowsOnly(false);
                    if (activeRagdoll.RagdollHips != null)
                    {
                        activeRagdoll.RagdollHips.isKinematic = true;
                        activeRagdoll.RagdollHips.useGravity = false;
                    }
                }
            }
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (IsOwner)
            {
                SetMenuCameraEnabled(true);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (MusicManager.Instance != null)
                    MusicManager.Instance.PlayMenuTheme();
            }
        }

        private void HandleAssignedRoomChanged(int prev, int next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            if (IsOwner && next >= 0)
                TriggerInitialBedWakeUp(next);
        }

        private void TriggerInitialBedWakeUp(int roomIndex)
        {
            if (_initialWakeTriggered || roomIndex < 0)
                return;
            _initialWakeTriggered = true;

            var sleepCtrl = GetComponent<PlayerSleepController>();
            if (sleepCtrl != null)
                sleepCtrl.BeginInitialBedWakeUp(roomIndex, 0.65f, 1.65f);
        }

        private void OnRagdollStateChanged(bool prev, bool next, bool asServer)
        {
            if (IsOwner || activeRagdoll == null)
                return;

            if (_lastAppliedRagdoll != next)
            {
                _lastAppliedRagdoll = next;
                activeRagdoll.SetRagdollLimp(next, SyncedYaw.Value);
            }
        }

        private void Update()
        {
            if (!IsSpawned || activeRagdoll == null)
                return;

            if (IsOwner)
            {
                if (playerController != null && playerController.ConsumeJumpedForNetwork())
                    SendJumpServerRpc();

                if (Time.unscaledTime >= _nextPoseSendTime)
                {
                    _nextPoseSendTime = Time.unscaledTime + 0.04f;
                    PushOwnerState();
                }
            }
            else
            {
                ApplyRemoteState();
            }
        }

        private void PushOwnerState()
        {
            if (activeRagdoll.RagdollHips != null)
            {
                SyncedHipsPos.Value = activeRagdoll.RagdollHips.position;
                SyncedHipsRot.Value = activeRagdoll.RagdollHips.rotation;
            }

            if (playerController != null)
            {
                SyncedYaw.Value = playerController.Yaw;
                SyncedPitch.Value = playerController.Pitch;
                SyncedSpeed.Value = playerController.NormalizedSpeed;
                SyncedGrounded.Value = playerController.IsGrounded;
                SyncedCarrying.Value = playerController.IsCarrying;
                SyncedRagdolled.Value = playerController.IsRagdolled;
            }

            if (playerGrabber != null)
            {
                SyncedIkWeight.Value = playerGrabber.DesiredIkWeight;
                SyncedIkTarget.Value = playerGrabber.IkTargetWorldPosition;
            }
        }

        private void ApplyRemoteState()
        {
            Rigidbody hips = activeRagdoll.RagdollHips;
            if (hips != null)
            {
                Vector3 targetPos = SyncedHipsPos.Value;
                Quaternion targetRot = SyncedHipsRot.Value;
                if (targetPos.sqrMagnitude > 0.0001f || hips.position.sqrMagnitude > 0.0001f)
                {
                    float t = Mathf.Clamp01(Time.deltaTime * 18f);
                    hips.position = Vector3.Lerp(hips.position, targetPos, t);
                    if (targetRot.x != 0f || targetRot.y != 0f || targetRot.z != 0f || targetRot.w != 0f)
                        hips.rotation = Quaternion.Slerp(hips.rotation, targetRot, t);
                }
            }

            float yaw = SyncedYaw.Value;
            activeRagdoll.SyncCloneToRagdoll(yaw);

            Vector3 lookDir = Quaternion.Euler(SyncedPitch.Value, yaw, 0f) * Vector3.forward;
            Vector3 headOrigin = activeRagdoll.RagdollHead != null
                ? activeRagdoll.RagdollHead.position
                : (hips != null ? hips.position + Vector3.up * 0.55f : transform.position + Vector3.up * 1.35f);
            Vector3 aimPoint = headOrigin + lookDir * 10f;

            activeRagdoll.UpdateLocomotion(
                SyncedSpeed.Value,
                SyncedGrounded.Value,
                SyncedCarrying.Value,
                _remoteJumpTriggered,
                aimPoint,
                SyncedIkWeight.Value,
                SyncedIkTarget.Value);

            _remoteJumpTriggered = false;
        }

        [ServerRpc]
        private void SendJumpServerRpc()
        {
            PlayJumpObserversRpc();
        }

        [ObserversRpc(ExcludeOwner = true)]
        private void PlayJumpObserversRpc()
        {
            _remoteJumpTriggered = true;
        }

        private static void SetMenuCameraEnabled(bool enabled)
        {
            var menuCamObj = GameObject.Find("MenuCamera");
            if (menuCamObj != null)
            {
                var cam = menuCamObj.GetComponent<Camera>();
                if (cam != null)
                    cam.enabled = enabled;
                var listener = menuCamObj.GetComponent<AudioListener>();
                if (listener != null)
                    listener.enabled = enabled;
            }
        }
    }
}
