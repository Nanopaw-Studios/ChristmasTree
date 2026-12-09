using System;
using ChristmasTree.Networking;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class ShopScanner : NetworkBehaviour, IClickInteractable
    {
        [SerializeField] private Transform scanPoint;
        [SerializeField] private Renderer indicatorRenderer;

        [Header("Indicator Colors")]
        [ColorUsage(true, true)] [SerializeField] private Color idleColor = new Color(0.20f, 0.65f, 1.4f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color idleForegroundColor = new Color(0.45f, 1.1f, 2.0f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color activeColor = new Color(0.18f, 2.2f, 0.35f, 1f);
        [ColorUsage(true, true)] [SerializeField] private Color activeForegroundColor = new Color(0.55f, 3.2f, 0.65f, 1f);

        private static readonly SyncTypeSettings ScannerSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<bool> IsScanning = new SyncVar<bool>(false, ScannerSyncSettings);
        public readonly SyncVar<int> ActiveCustomerClientId = new SyncVar<int>(-1, ScannerSyncSettings);
        public readonly SyncVar<string> ActiveCustomerName = new SyncVar<string>(string.Empty, ScannerSyncSettings);

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ForegroundColorId = Shader.PropertyToID("_Foreground_Color");

        private float _nextCustomerValidationTime;

        public event Action<int, string> OnCustomerChanged;

        public bool HasActiveCustomer => ActiveCustomerClientId.Value >= 0;
        public int CustomerClientId => ActiveCustomerClientId.Value;
        public string CustomerName => ActiveCustomerName.Value;
        public Vector3 ScanTargetWorldPosition => scanPoint != null ? scanPoint.position : transform.position + transform.forward * 0.15f;
        public Quaternion ScanTargetWorldRotation => scanPoint != null ? scanPoint.rotation : transform.rotation;

        public bool CanInteract => true;

        public string PromptText
        {
            get
            {
                if (IsScanning.Value)
                    return "Click [LMB / E] Remove Tag";
                if (ScannerInteractable.IsLocalBadgeBusy(this, IsScanning.Value))
                    return "Remove tag from other scanner first";
                return "Click [LMB / E] Start Scanning";
            }
        }

        private void Awake()
        {
            ActiveCustomerClientId.OnChange += HandleCustomerIdChanged;
            ActiveCustomerName.OnChange += HandleCustomerNameChanged;
        }

        private void OnDestroy()
        {
            ActiveCustomerClientId.OnChange -= HandleCustomerIdChanged;
            ActiveCustomerName.OnChange -= HandleCustomerNameChanged;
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
            ClearCustomerAuthority();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            UpdateIndicatorVisual(HasActiveCustomer);
            OnCustomerChanged?.Invoke(ActiveCustomerClientId.Value, ActiveCustomerName.Value);
        }

        private void Update()
        {
            if ((!IsSpawned || IsServerInitialized) && HasActiveCustomer && Time.unscaledTime >= _nextCustomerValidationTime)
            {
                _nextCustomerValidationTime = Time.unscaledTime + 1.0f;
                if (!IsCustomerStillValid(ActiveCustomerClientId.Value))
                    ClearCustomerAuthority();
            }
        }

        private void HandleRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped && conn != null && conn.ClientId == ActiveCustomerClientId.Value)
                ClearCustomerAuthority();
        }

        public void OnInteract()
        {
            if (!IsSpawned)
            {
                var localBadge = FindAnyObjectByType<PlayerBadgeController>();
                if (!IsScanning.Value)
                {
                    if (localBadge != null && localBadge.IsScanning)
                    {
                        ShowTagInUseFeedback();
                        return;
                    }
                    var player = FindAnyObjectByType<NetworkElfPlayer>();
                    string name = ResolvePlayerName(player, 0);
                    IsScanning.Value = true;
                    SetCustomerAuthority(0, name);
                    if (localBadge != null)
                        localBadge.StartScanning(ScanTargetWorldPosition, ScanTargetWorldRotation);
                    if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayWakeUpChime();
                }
                else
                {
                    IsScanning.Value = false;
                    ClearCustomerAuthority();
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
            if (clientId < 0 || sender == null || !sender.IsActive)
                return;

            if (!IsScanning.Value)
            {
                if (ScannerInteractable.IsClientScanningElsewhere(clientId, this))
                {
                    TagInUseTargetRpc(sender);
                    return;
                }

                NetworkElfPlayer player = FindPlayerForClient(clientId);
                if (player == null)
                    return;

                string displayName = ResolvePlayerName(player, clientId);
                IsScanning.Value = true;
                SetCustomerAuthority(clientId, displayName);
                StartScanObserversRpc(clientId);
            }
            else if (clientId == ActiveCustomerClientId.Value || ActiveCustomerClientId.Value == -1)
            {
                ClearCustomerAuthority();
            }
        }

        public void ReleaseScanner()
        {
            if (!IsSpawned || IsServerInitialized)
                ClearCustomerAuthority();
            else
                RequestReleaseServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestReleaseServerRpc()
        {
            ClearCustomerAuthority();
        }

        [TargetRpc]
        private void TagInUseTargetRpc(NetworkConnection target)
        {
            ShowTagInUseFeedback();
        }

        private static void ShowTagInUseFeedback()
        {
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlaySwitchLocked();

            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud != null)
                hud.ShowToast("Remove your tag from the other scanner first!", 2.2f);
        }

        private void SetCustomerAuthority(int clientId, string customerName)
        {
            ActiveCustomerName.Value = customerName;
            ActiveCustomerClientId.Value = clientId;
            if (!IsSpawned || !IsClientInitialized)
            {
                UpdateIndicatorVisual(true);
                OnCustomerChanged?.Invoke(clientId, customerName);
            }
        }

        private void ClearCustomerAuthority()
        {
            int prevClient = ActiveCustomerClientId.Value;
            bool wasScanning = IsScanning.Value || HasActiveCustomer;

            IsScanning.Value = false;
            ActiveCustomerName.Value = string.Empty;
            ActiveCustomerClientId.Value = -1;

            if (wasScanning)
            {
                if (IsSpawned)
                    StopScanObserversRpc(prevClient);
                else
                {
                    var localBadge = FindAnyObjectByType<PlayerBadgeController>();
                    if (localBadge != null)
                        localBadge.StopScanning();
                }
            }

            if (!IsSpawned || !IsClientInitialized)
            {
                UpdateIndicatorVisual(false);
                OnCustomerChanged?.Invoke(-1, string.Empty);
            }
        }

        [ObserversRpc]
        private void StartScanObserversRpc(int clientId)
        {
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayWakeUpChime();

            PlayerBadgeController badge = FindBadgeForClient(clientId);
            if (badge != null)
                badge.StartScanning(ScanTargetWorldPosition, ScanTargetWorldRotation);
        }

        [ObserversRpc]
        private void StopScanObserversRpc(int clientId)
        {
            PlayerBadgeController badge = FindBadgeForClient(clientId);
            if (badge != null)
                badge.StopScanning();
        }

        private void HandleCustomerIdChanged(int prev, int next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            UpdateIndicatorVisual(next >= 0);
            OnCustomerChanged?.Invoke(next, ActiveCustomerName.Value);
        }

        private void HandleCustomerNameChanged(string prev, string next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            OnCustomerChanged?.Invoke(ActiveCustomerClientId.Value, next);
        }

        private void UpdateIndicatorVisual(bool active)
        {
            if (indicatorRenderer == null)
                return;

            Color mainCol = active ? activeColor : idleColor;
            Color fgCol = active ? activeForegroundColor : idleForegroundColor;

            Material[] mats = indicatorRenderer.materials;
            if (mats != null && mats.Length > 0 && mats[0] != null)
            {
                if (mats[0].HasProperty(ColorId))
                    mats[0].SetColor(ColorId, mainCol);
                if (mats[0].HasProperty(ForegroundColorId))
                    mats[0].SetColor(ForegroundColorId, fgCol);
            }
        }

        private bool IsCustomerStillValid(int clientId)
        {
            if (clientId < 0)
                return false;

            if (IsSpawned)
            {
                if (ServerManager == null || !ServerManager.Clients.TryGetValue(clientId, out var conn) || conn == null || !conn.IsActive)
                    return false;
            }

            return FindPlayerForClient(clientId) != null;
        }

        private static NetworkElfPlayer FindPlayerForClient(int clientId)
        {
            var players = FindObjectsByType<NetworkElfPlayer>();
            for (int i = 0; i < players.Length; i++)
            {
                NetworkElfPlayer p = players[i];
                if (p != null && p.gameObject.activeInHierarchy && (!p.IsSpawned || p.OwnerId == clientId))
                    return p;
            }
            return null;
        }

        private static PlayerBadgeController FindBadgeForClient(int clientId)
        {
            NetworkElfPlayer player = FindPlayerForClient(clientId);
            return player != null ? player.GetComponent<PlayerBadgeController>() : null;
        }

        private static string ResolvePlayerName(NetworkElfPlayer player, int clientId)
        {
            if (player != null && !string.IsNullOrWhiteSpace(player.PlayerName.Value))
                return player.PlayerName.Value;
            if (player != null && player.TryGetComponent<PlayerBadgeController>(out var badge) && !string.IsNullOrWhiteSpace(badge.CurrentBadgeName))
                return badge.CurrentBadgeName;
            return $"Elf {clientId}";
        }
    }
}
