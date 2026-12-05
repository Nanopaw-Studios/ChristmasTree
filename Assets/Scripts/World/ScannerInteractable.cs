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

        private bool _isScanning;
        private MaterialPropertyBlock _mpb;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ForegroundColorId = Shader.PropertyToID("_Foreground_Color");

        public Vector3 ScanTargetWorldPosition => scanPoint != null ? scanPoint.position : transform.position + transform.forward * 0.15f;
        public Quaternion ScanTargetWorldRotation => scanPoint != null ? scanPoint.rotation : transform.rotation;

        public bool CanInteract => !_isScanning && (!singleUse || !IsActivated.Value);

        public string PromptText
        {
            get
            {
                if (_isScanning)
                    return "Scanning Badge...";
                if (IsActivated.Value && singleUse)
                    return "Access Granted";
                return "Click [LMB / E] Scan Badge";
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
                StartCoroutine(ServerScanRoutine(localBadge, "Elf"));
                return;
            }

            RequestScanServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestScanServerRpc(NetworkConnection sender = null)
        {
            if (!CanInteract)
                return;

            int clientId = sender != null ? sender.ClientId : -1;
            PlayerBadgeController badge = FindBadgeForClient(clientId);
            string scannerName = badge != null ? badge.CurrentBadgeName : $"Elf {clientId}";

            PlayScanObserversRpc(clientId);
            StartCoroutine(ServerScanRoutine(badge, scannerName));
        }

        [ObserversRpc]
        private void PlayScanObserversRpc(int clientId)
        {
            PlayerBadgeController badge = FindBadgeForClient(clientId);
            if (badge != null)
                badge.PlayScanSequence(this, scanDuration);
        }

        private IEnumerator ServerScanRoutine(PlayerBadgeController localFallbackBadge, string scannerName)
        {
            _isScanning = true;
            if (!IsSpawned && localFallbackBadge != null)
                localFallbackBadge.PlayScanSequence(this, scanDuration);

            yield return new WaitForSeconds(scanDuration);

            _isScanning = false;
            bool nextState = singleUse ? true : !IsActivated.Value;
            IsActivated.Value = nextState;

            if (targetDoor != null)
                targetDoor.ServerSetOpen(nextState);

            if (!IsSpawned)
                HandleActivatedChanged(false, nextState, true);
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
