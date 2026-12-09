using System.Collections;
using ChristmasTree.Networking;
using ChristmasTree.Shifts;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.Events;

namespace ChristmasTree
{
    public class ScannerInteractable : NetworkBehaviour, IClickInteractable
    {
        [SerializeField] private Transform scanPoint;
        [SerializeField] private ScanDoor targetDoor;
        [SerializeField] private Renderer indicatorRenderer;
        [SerializeField] private float scanDuration = 1.1f;
        [SerializeField] private bool singleUse;
        [SerializeField] private bool requireRoomOwnership;
        [SerializeField] private BedInteractable ownerBed;
        [SerializeField] private UnityEvent onScanSuccess;

        [Header("Indicator Colors (materials[0])")]
        [ColorUsage(true, true)] [SerializeField] private Color idleColor = new Color(0.20f, 0.65f, 1.4f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color idleForegroundColor = new Color(0.45f, 1.1f, 2.0f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color acceptedColor = new Color(0.18f, 2.2f, 0.35f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color acceptedForegroundColor = new Color(0.55f, 3.2f, 0.65f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color deniedColor = new Color(2.0f, 0.18f, 0.15f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color deniedForegroundColor = new Color(2.8f, 0.35f, 0.30f, 1f);

        private static readonly SyncTypeSettings ScanSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<bool> IsActivated = new SyncVar<bool>(ScanSyncSettings);
        public readonly SyncVar<bool> IsScanning = new SyncVar<bool>(ScanSyncSettings);

        private int _scanningClientId = -1;
        private MaterialPropertyBlock _mpb;
        private Coroutine _deniedFlashRoutine;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ForegroundColorId = Shader.PropertyToID("_Foreground_Color");

        public Vector3 ScanTargetWorldPosition => scanPoint != null ? scanPoint.position : transform.position + transform.forward * 0.15f;
        public Quaternion ScanTargetWorldRotation => scanPoint != null ? scanPoint.rotation : transform.rotation;

        public bool CanInteract => IsScanning.Value || !singleUse || !IsActivated.Value;

        public string PromptText
        {
            get
            {
                if (IsScanning.Value)
                    return "Click [LMB / E] Remove Tag";
                if (requireRoomOwnership && ownerBed != null)
                {
                    if (!IsClientAuthorized(GetLocalClientId()))
                        return ownerBed.AssignedOwnerClientId < 0 ? "Locked — Unassigned Room" : "Locked — Assigned to Another Elf";

                    return targetDoor != null && targetDoor.IsOpen.Value
                        ? "Click [LMB / E] Scan Tag to Close Door"
                        : "Click [LMB / E] Scan Tag to Open Door";
                }
                if (IsActivated.Value && singleUse)
                    return "Access Granted";
                return "Click [LMB / E] Start Scanning";
            }
        }

        public void Configure(Transform point, ScanDoor door, Renderer indicator = null)
        {
            scanPoint = point;
            targetDoor = door;
            indicatorRenderer = indicator;
        }

        public void ConfigureRoomOwnership(BedInteractable bed, bool requireOwnership = true)
        {
            ownerBed = bed;
            requireRoomOwnership = requireOwnership;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            IsActivated.OnChange += HandleActivatedChanged;
        }

        private void OnDestroy()
        {
            IsActivated.OnChange -= HandleActivatedChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState += HandleRemoteConnectionState;
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState -= HandleRemoteConnectionState;
            IsScanning.Value = false;
            _scanningClientId = -1;
        }

        private void HandleRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped && IsScanning.Value && conn != null && conn.ClientId == _scanningClientId)
            {
                IsScanning.Value = false;
                _scanningClientId = -1;
                StopScanObserversRpc(conn.ClientId);
            }
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            bool visualActive = targetDoor != null ? targetDoor.IsOpen.Value : IsActivated.Value;
            UpdateIndicatorVisual(visualActive);
        }

        private bool IsClientAuthorized(int clientId)
        {
            if (!requireRoomOwnership || ownerBed == null)
                return true;
            return ownerBed.AssignedOwnerClientId >= 0 && ownerBed.AssignedOwnerClientId == clientId;
        }

        private static int GetLocalClientId()
        {
            var players = FindObjectsByType<NetworkElfPlayer>();
            for (int i = 0; i < players.Length; i++)
            {
                NetworkElfPlayer p = players[i];
                if (p != null && (!p.IsSpawned || p.IsOwner))
                    return p.IsSpawned ? p.OwnerId : 0;
            }
            return 0;
        }

        public void OnInteract()
        {
            if (!CanInteract)
                return;

            if (!IsSpawned)
            {
                var localBadge = FindAnyObjectByType<PlayerBadgeController>();
                if (!IsScanning.Value)
                {
                    if (!IsClientAuthorized(GetLocalClientId()))
                    {
                        ShowAccessDeniedFeedback();
                        return;
                    }

                    IsScanning.Value = true;
                    if (localBadge != null)
                        localBadge.StartScanning(this);

                    bool nextState = singleUse ? true : (targetDoor != null ? !targetDoor.IsOpen.Value : !IsActivated.Value);
                    IsActivated.Value = nextState;
                    if (targetDoor != null)
                        targetDoor.ServerSetOpen(nextState);
                    HandleActivatedChanged(false, nextState, true);
                }
                else
                {
                    IsScanning.Value = false;
                    if (localBadge != null)
                        localBadge.StopScanning();
                }
                return;
            }

            RequestToggleScanServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestToggleScanServerRpc(NetworkConnection sender = null)
        {
            int clientId = sender != null ? sender.ClientId : -1;
            if (!IsScanning.Value)
            {
                if (!CanInteract)
                    return;

                if (!IsClientAuthorized(clientId))
                {
                    if (sender != null)
                        AccessDeniedTargetRpc(sender);
                    return;
                }

                IsScanning.Value = true;
                _scanningClientId = clientId;
                StartScanObserversRpc(clientId);

                bool nextState = singleUse ? true : (targetDoor != null ? !targetDoor.IsOpen.Value : !IsActivated.Value);
                IsActivated.Value = nextState;
                if (targetDoor != null)
                    targetDoor.ServerSetOpen(nextState);
            }
            else if (clientId == _scanningClientId || _scanningClientId == -1)
            {
                int prevClient = _scanningClientId;
                IsScanning.Value = false;
                _scanningClientId = -1;
                StopScanObserversRpc(prevClient);
            }
        }

        [TargetRpc]
        private void AccessDeniedTargetRpc(NetworkConnection target)
        {
            ShowAccessDeniedFeedback();
        }

        private void ShowAccessDeniedFeedback()
        {
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlaySwitchLocked();

            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud != null)
                hud.ShowToast("Access Denied — Not your room!", 2.2f);

            if (gameObject.activeInHierarchy)
            {
                if (_deniedFlashRoutine != null)
                    StopCoroutine(_deniedFlashRoutine);
                _deniedFlashRoutine = StartCoroutine(FlashDeniedIndicator());
            }
        }

        private IEnumerator FlashDeniedIndicator()
        {
            ApplyIndicatorColors(deniedColor, deniedForegroundColor);
            yield return new WaitForSeconds(0.65f);
            bool visualActive = targetDoor != null ? targetDoor.IsOpen.Value : IsActivated.Value;
            UpdateIndicatorVisual(visualActive);
            _deniedFlashRoutine = null;
        }

        [ObserversRpc]
        private void StartScanObserversRpc(int clientId)
        {
            PlayerBadgeController badge = FindBadgeForClient(clientId);
            if (badge != null)
                badge.StartScanning(this);
        }

        [ObserversRpc]
        private void StopScanObserversRpc(int clientId)
        {
            PlayerBadgeController badge = FindBadgeForClient(clientId);
            if (badge != null)
                badge.StopScanning();
        }

        private void HandleActivatedChanged(bool prev, bool next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            bool visualActive = targetDoor != null ? targetDoor.IsOpen.Value : next;
            UpdateIndicatorVisual(visualActive);
            if (next)
            {
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayWakeUpChime();
                onScanSuccess?.Invoke();
            }
        }

        private void UpdateIndicatorVisual(bool active)
        {
            Color mainCol = active ? acceptedColor : idleColor;
            Color fgCol = active ? acceptedForegroundColor : idleForegroundColor;
            ApplyIndicatorColors(mainCol, fgCol);
        }

        private void ApplyIndicatorColors(Color mainCol, Color fgCol)
        {
            if (indicatorRenderer == null)
                return;

            Material[] mats = indicatorRenderer.materials;
            if (mats != null && mats.Length > 0 && mats[0] != null)
            {
                if (mats[0].HasProperty(ColorId))
                    mats[0].SetColor(ColorId, mainCol);
                if (mats[0].HasProperty(ForegroundColorId))
                    mats[0].SetColor(ForegroundColorId, fgCol);
            }
        }

        private static PlayerBadgeController FindBadgeForClient(int clientId)
        {
            var players = FindObjectsByType<NetworkElfPlayer>();
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null && (!players[i].IsSpawned || players[i].OwnerId == clientId))
                    return players[i].GetComponent<PlayerBadgeController>();
            }
            return null;
        }
    }
}
