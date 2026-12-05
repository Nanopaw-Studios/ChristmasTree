using System;
using System.Collections.Generic;
using ChristmasTree.Shifts;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class ShopManager : NetworkBehaviour
    {
        public static ShopManager Instance { get; private set; }

        [SerializeField] private ShopCatalogue catalogue;
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;
        [SerializeField] private ShopDelivery delivery;
        [SerializeField] private UpgradeManager upgradeManager;
        [SerializeField] private float purchaseDebounceSeconds = 0.25f;

        private readonly Dictionary<string, float> _lastPurchaseTimes = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _shiftStockUsed = new Dictionary<string, int>();
        private ShiftManager _boundShiftManager;

        public event Action<bool, string> OnPurchaseResult;

        public ShopCatalogue Catalogue => catalogue;
        public ShopScanner Scanner => scanner;
        public PlayerCurrency Currency => currency;
        public UpgradeManager Upgrades => upgradeManager;

        private bool IsAuthority => !IsSpawned || IsServerInitialized;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (currency == null)
                currency = GetComponent<PlayerCurrency>();
            if (delivery == null)
                delivery = GetComponent<ShopDelivery>();
            if (upgradeManager == null)
                upgradeManager = GetComponent<UpgradeManager>();
            if (scanner == null)
                scanner = FindAnyObjectByType<ShopScanner>();
        }

        private void OnEnable()
        {
            TryBindShiftManager();
        }

        private void Start()
        {
            TryBindShiftManager();
        }

        private void OnDisable()
        {
            if (_boundShiftManager != null)
            {
                _boundShiftManager.OnShiftStarted -= HandleShiftStarted;
                _boundShiftManager = null;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void TryBindShiftManager()
        {
            if (_boundShiftManager != null || ShiftManager.Instance == null)
                return;

            _boundShiftManager = ShiftManager.Instance;
            _boundShiftManager.OnShiftStarted += HandleShiftStarted;
        }

        private void HandleShiftStarted(int _)
        {
            if (IsAuthority)
                _shiftStockUsed.Clear();
        }

        public void RequestPurchaseItem(string entryId)
        {
            if (string.IsNullOrEmpty(entryId))
                return;

            if (!IsSpawned)
                AuthorityPurchaseItem(entryId);
            else
                RequestPurchaseItemServerRpc(entryId);
        }

        public void RequestPurchaseUpgrade(string entryId)
        {
            if (string.IsNullOrEmpty(entryId))
                return;

            if (!IsSpawned)
                AuthorityPurchaseUpgrade(entryId);
            else
                RequestPurchaseUpgradeServerRpc(entryId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestPurchaseItemServerRpc(string entryId, NetworkConnection sender = null)
        {
            AuthorityPurchaseItem(entryId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestPurchaseUpgradeServerRpc(string entryId, NetworkConnection sender = null)
        {
            AuthorityPurchaseUpgrade(entryId);
        }

        private void AuthorityPurchaseItem(string entryId)
        {
            if (!IsAuthority)
                return;

            if (IsDebounced(entryId))
                return;

            if (scanner == null || !scanner.HasActiveCustomer)
            {
                NotifyPurchaseResult(false, "Scan your employee badge first.");
                return;
            }

            ShopItemDefinition item = catalogue != null ? catalogue.FindItemById(entryId) : null;
            if (item == null || !item.Available)
            {
                NotifyPurchaseResult(false, "Item unavailable.");
                return;
            }

            if (item.MaxStockPerShift > 0)
            {
                _shiftStockUsed.TryGetValue(entryId, out int used);
                if (used >= item.MaxStockPerShift)
                {
                    NotifyPurchaseResult(false, "Out of stock for this shift.");
                    return;
                }
            }

            int customerId = scanner.CustomerClientId;
            if (currency == null || !currency.TrySpendCurrency(customerId, item.PricePmc))
            {
                NotifyPurchaseResult(false, "Insufficient Peppermint Coins.");
                return;
            }

            bool delivered = delivery != null && delivery.TryDeliverItem(item, NetworkManager, IsSpawned);
            if (!delivered)
            {
                currency.AddCurrency(customerId, item.PricePmc);
                NotifyPurchaseResult(false, "Delivery failed — refunded.");
                return;
            }

            if (item.MaxStockPerShift > 0)
            {
                _shiftStockUsed.TryGetValue(entryId, out int used);
                _shiftStockUsed[entryId] = used + 1;
            }

            NotifyPurchaseResult(true, $"Purchased {item.DisplayName}!");
        }

        private void AuthorityPurchaseUpgrade(string entryId)
        {
            if (!IsAuthority)
                return;

            if (IsDebounced(entryId))
                return;

            if (scanner == null || !scanner.HasActiveCustomer)
            {
                NotifyPurchaseResult(false, "Scan your employee badge first.");
                return;
            }

            ShopUpgradeDefinition upgrade = catalogue != null ? catalogue.FindUpgradeById(entryId) : null;
            if (upgrade == null || !upgrade.Available)
            {
                NotifyPurchaseResult(false, "Upgrade unavailable.");
                return;
            }

            int customerId = scanner.CustomerClientId;
            string reason = string.Empty;
            if (upgradeManager == null || !upgradeManager.CanPurchaseUpgrade(customerId, upgrade, out reason))
            {
                NotifyPurchaseResult(false, string.IsNullOrEmpty(reason) ? "Cannot purchase upgrade." : reason);
                return;
            }

            if (currency == null || !currency.TrySpendCurrency(customerId, upgrade.PricePmc))
            {
                NotifyPurchaseResult(false, "Insufficient Peppermint Coins.");
                return;
            }

            if (!upgradeManager.ServerGrantUpgrade(customerId, upgrade))
            {
                currency.AddCurrency(customerId, upgrade.PricePmc);
                NotifyPurchaseResult(false, "Upgrade failed — refunded.");
                return;
            }

            NotifyPurchaseResult(true, $"Unlocked {upgrade.DisplayName}!");
        }

        private bool IsDebounced(string entryId)
        {
            float now = Time.unscaledTime;
            if (_lastPurchaseTimes.TryGetValue(entryId, out float last) && now - last < purchaseDebounceSeconds)
                return true;

            _lastPurchaseTimes[entryId] = now;
            return false;
        }

        private void NotifyPurchaseResult(bool success, string message)
        {
            if (IsSpawned)
                PurchaseResultObserversRpc(success, message);
            else
                HandlePurchaseFeedback(success, message);
        }

        [ObserversRpc]
        private void PurchaseResultObserversRpc(bool success, string message)
        {
            HandlePurchaseFeedback(success, message);
        }

        private void HandlePurchaseFeedback(bool success, string message)
        {
            if (ChristmasAudio.Instance != null)
            {
                if (success)
                    ChristmasAudio.Instance.PlayWakeUpChime();
                else
                    ChristmasAudio.Instance.PlayDetach();
            }

            OnPurchaseResult?.Invoke(success, message);
        }
    }
}
