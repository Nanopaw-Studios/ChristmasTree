using System.Collections.Generic;
using ChristmasTree.Networking;
using ChristmasTree.Nursery;
using ChristmasTree.Shifts;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class CurrencyRewardManager : NetworkBehaviour
    {
        public static CurrencyRewardManager Instance { get; private set; }

        [SerializeField] private EconomyConfig economyConfig;
        [SerializeField] private PlayerCurrency playerCurrency;

        private readonly Dictionary<int, int> _pendingShiftEarnings = new Dictionary<int, int>();
        private readonly HashSet<GrabbableItem> _rewardedItems = new HashSet<GrabbableItem>();
        private readonly Dictionary<int, float> _lastMinigameRewardTime = new Dictionary<int, float>();
        private int _lastPaidShiftNumber;
        private ShiftManager _boundShiftManager;

        private bool IsAuthority => !IsSpawned || IsServerInitialized;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (playerCurrency == null)
                playerCurrency = GetComponent<PlayerCurrency>();
        }

        private void OnEnable()
        {
            NetworkGrabbable.OnServerItemAttached += HandleServerItemAttached;
            BranchCuttingMinigame.OnLocalMinigameCompleted += HandleLocalMinigameCompleted;
            TryBindShiftManager();
        }

        private void Start()
        {
            TryBindShiftManager();
        }

        private void OnDisable()
        {
            NetworkGrabbable.OnServerItemAttached -= HandleServerItemAttached;
            BranchCuttingMinigame.OnLocalMinigameCompleted -= HandleLocalMinigameCompleted;
            if (_boundShiftManager != null)
            {
                _boundShiftManager.CurrentPhase.OnChange -= HandleShiftPhaseChanged;
                _boundShiftManager = null;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (_boundShiftManager == null)
                TryBindShiftManager();
        }

        private void TryBindShiftManager()
        {
            if (_boundShiftManager != null || ShiftManager.Instance == null)
                return;

            _boundShiftManager = ShiftManager.Instance;
            _boundShiftManager.CurrentPhase.OnChange += HandleShiftPhaseChanged;
        }

        private void HandleShiftPhaseChanged(ShiftPhase prev, ShiftPhase next, bool asServer)
        {
            if (IsSpawned && !asServer)
                return;

            if (next == ShiftPhase.WakingUp)
            {
                int completedShift = Mathf.Max(1, _boundShiftManager != null ? _boundShiftManager.ShiftNumber - 1 : 1);
                ServerProcessShiftPayout(completedShift);
            }
        }

        private void HandleServerItemAttached(int clientId, GrabbableItem item)
        {
            if (!IsAuthority || clientId < 0 || item == null)
                return;

            if (!_rewardedItems.Add(item))
                return;

            int reward = economyConfig != null ? economyConfig.GetAttachReward(item.Category) : 10;
            if (reward > 0)
                ServerRecordShiftReward(clientId, reward);
        }

        private void HandleLocalMinigameCompleted(float quality01)
        {
            float clamped = Mathf.Clamp01(quality01);
            if (!IsSpawned)
            {
                ServerGrantMinigameReward(0, clamped);
                return;
            }

            ReportMinigameCompletedServerRpc(clamped);
        }

        [ServerRpc(RequireOwnership = false)]
        private void ReportMinigameCompletedServerRpc(float quality01, NetworkConnection sender = null)
        {
            if (sender == null || !sender.IsActive)
                return;

            ServerGrantMinigameReward(sender.ClientId, Mathf.Clamp01(quality01));
        }

        public void ServerGrantMinigameReward(int clientId, float quality01)
        {
            if (!IsAuthority || clientId < 0)
                return;

            float cooldown = economyConfig != null ? economyConfig.minigameServerCooldownSeconds : 1.0f;
            float now = Time.unscaledTime;
            if (_lastMinigameRewardTime.TryGetValue(clientId, out float lastTime) && now - lastTime < cooldown)
                return;

            _lastMinigameRewardTime[clientId] = now;
            int reward = economyConfig != null
                ? economyConfig.ComputeMinigameReward(quality01)
                : 15 + Mathf.RoundToInt(25f * Mathf.Clamp01(quality01));

            if (reward > 0)
                ServerRecordShiftReward(clientId, reward);
        }

        public void ServerRecordShiftReward(int clientId, int amount)
        {
            if (!IsAuthority || clientId < 0 || amount <= 0)
                return;

            _pendingShiftEarnings.TryGetValue(clientId, out int current);
            _pendingShiftEarnings[clientId] = current + amount;
        }

        public int GetPendingShiftEarnings(int clientId)
        {
            return _pendingShiftEarnings.TryGetValue(clientId, out int pending) ? Mathf.Max(0, pending) : 0;
        }

        public void ServerProcessShiftPayout(int completedShiftNumber)
        {
            if (!IsAuthority || completedShiftNumber <= _lastPaidShiftNumber)
                return;

            _lastPaidShiftNumber = completedShiftNumber;

            if (playerCurrency == null)
                playerCurrency = PlayerCurrency.Instance;
            if (playerCurrency == null)
                return;

            int baseBonus = economyConfig != null ? economyConfig.shiftCompletionBaseBonus : 25;

            if (IsSpawned && ServerManager != null)
            {
                foreach (var kvp in ServerManager.Clients)
                {
                    NetworkConnection conn = kvp.Value;
                    if (conn == null || !conn.IsActive)
                        continue;

                    int clientId = conn.ClientId;
                    int earned = GetPendingShiftEarnings(clientId) + baseBonus;
                    _pendingShiftEarnings[clientId] = 0;

                    if (earned > 0)
                        playerCurrency.AddCurrency(clientId, earned);

                    TargetNotifyShiftPayoutRpc(conn, completedShiftNumber, earned);
                }
            }
            else
            {
                int earned = GetPendingShiftEarnings(0) + baseBonus;
                _pendingShiftEarnings[0] = 0;
                if (earned > 0)
                    playerCurrency.AddCurrency(0, earned);
                ShowPayoutToast(completedShiftNumber, earned);
            }
        }

        [TargetRpc]
        private void TargetNotifyShiftPayoutRpc(NetworkConnection target, int shiftNumber, int earned)
        {
            ShowPayoutToast(shiftNumber, earned);
        }

        private static void ShowPayoutToast(int shiftNumber, int earned)
        {
            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud != null)
                hud.ShowToast($"Shift {shiftNumber} Payout: +{earned} PMC!", 4f);
        }
    }
}
