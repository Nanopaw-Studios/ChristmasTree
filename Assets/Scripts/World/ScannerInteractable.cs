using System.Collections;
using ChristmasTree.Networking;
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
        [SerializeField] private UnityEvent onScanSuccess;

        [Header("Indicator Colors (materials[0])")]
        [ColorUsage(true, true)] [SerializeField] private Color idleColor = new Color(0.20f, 0.65f, 1.4f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color idleForegroundColor = new Color(0.45f, 1.1f, 2.0f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color acceptedColor = new Color(0.18f, 2.2f, 0.35f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color acceptedForegroundColor = new Color(0.55f, 3.2f, 0.65f, 1f);

        private static readonly SyncTypeSettings ScanSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<bool> IsActivated = new SyncVar<bool>(ScanSyncSettings);
        public readonly SyncVar<bool> IsScanning = new SyncVar<bool>(ScanSyncSettings);

        private int _scanningClientId = -1;
        private MaterialPropertyBlock _mpb;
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
                    return "Click [LMB / E] Stop Scanning";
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
            UpdateIndicatorVisual(IsActivated.Value);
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
                    IsScanning.Value = true;
                    if (localBadge != null)
                        localBadge.StartScanning(this);

                    bool nextState = singleUse ? true : !IsActivated.Value;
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

                IsScanning.Value = true;
                _scanningClientId = clientId;
                StartScanObserversRpc(clientId);

                bool nextState = singleUse ? true : !IsActivated.Value;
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

            UpdateIndicatorVisual(next);
            if (next)
            {
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayWakeUpChime();
                onScanSuccess?.Invoke();
            }
        }

        private void UpdateIndicatorVisual(bool active)
        {
            if (indicatorRenderer == null)
                return;

            Color mainCol = active ? acceptedColor : idleColor;
            Color fgCol = active ? acceptedForegroundColor : idleForegroundColor;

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
