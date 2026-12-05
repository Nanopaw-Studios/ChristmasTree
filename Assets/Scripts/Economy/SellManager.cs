using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class SellManager : NetworkBehaviour
    {
        public static SellManager Instance { get; private set; }

        [SerializeField] private SellDepotZone depotZone;
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;
        [SerializeField] private EconomyConfig economyConfig;
        [SerializeField] private ShopCatalogue catalogue;

        public event Action<bool, string> OnSellResult;

        public SellDepotZone DepotZone => depotZone;
        public ShopScanner Scanner => scanner;
        public PlayerCurrency Currency => currency;
        public EconomyConfig Config => economyConfig;
        public ShopCatalogue Catalogue => catalogue;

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
            if (scanner == null)
                scanner = FindAnyObjectByType<ShopScanner>();
            if (depotZone == null)
                depotZone = FindAnyObjectByType<SellDepotZone>();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public int GetSellPrice(GrabbableItem item)
        {
            if (item == null)
                return 0;
            return economyConfig != null ? economyConfig.GetSellPrice(item, catalogue) : 10;
        }

        public void RequestSellItem(GrabbableItem item)
        {
            if (item == null)
                return;

            if (!IsSpawned)
            {
                AuthoritySellItem(item);
                return;
            }

            if (item.TryGetComponent<NetworkObject>(out var nob) && nob.IsSpawned)
                RequestSellItemServerRpc(nob);
        }

        public void RequestSellAll()
        {
            if (!IsSpawned)
                AuthoritySellAll();
            else
                RequestSellAllServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestSellItemServerRpc(NetworkObject itemNob, NetworkConnection sender = null)
        {
            if (itemNob == null)
                return;

            var item = itemNob.GetComponent<GrabbableItem>();
            AuthoritySellItem(item);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestSellAllServerRpc(NetworkConnection sender = null)
        {
            AuthoritySellAll();
        }

        private void AuthoritySellItem(GrabbableItem item)
        {
            if (!IsAuthority)
                return;

            if (scanner == null || !scanner.HasActiveCustomer)
            {
                NotifySellResult(false, "Scan your employee badge first.");
                return;
            }

            if (item == null || depotZone == null || !depotZone.ContainsItem(item))
            {
                NotifySellResult(false, "Item is no longer on the Sell Depot.");
                return;
            }

            int price = GetSellPrice(item);
            if (price <= 0)
            {
                NotifySellResult(false, "Cannot sell this item.");
                return;
            }

            string itemName = item.DisplayName;
            RemoveSoldItem(item);
            currency?.AddCurrency(scanner.CustomerClientId, price);
            depotZone.RescanZone(notifyIfChanged: true);
            NotifySellResult(true, $"Sold {itemName} for +{price} PMC!");
        }

        private void AuthoritySellAll()
        {
            if (!IsAuthority)
                return;

            if (scanner == null || !scanner.HasActiveCustomer)
            {
                NotifySellResult(false, "Scan your employee badge first.");
                return;
            }

            if (depotZone == null)
                return;

            depotZone.RescanZone(notifyIfChanged: false);
            var snapshot = new List<GrabbableItem>(depotZone.ItemsInZone);
            if (snapshot.Count == 0)
            {
                NotifySellResult(false, "No sellable items on the Sell Depot.");
                return;
            }

            int totalEarned = 0;
            int soldCount = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                GrabbableItem item = snapshot[i];
                if (item == null || !EconomyConfig.CanSell(item))
                    continue;

                int price = GetSellPrice(item);
                if (price <= 0)
                    continue;

                RemoveSoldItem(item);
                totalEarned += price;
                soldCount++;
            }

            if (soldCount > 0 && totalEarned > 0)
            {
                currency?.AddCurrency(scanner.CustomerClientId, totalEarned);
                depotZone.RescanZone(notifyIfChanged: true);
                NotifySellResult(true, $"Sold {soldCount} item(s) for +{totalEarned} PMC!");
            }
        }

        private void RemoveSoldItem(GrabbableItem item)
        {
            if (item == null)
                return;

            if (IsSpawned && item.TryGetComponent<NetworkObject>(out var nob) && nob.IsSpawned)
                ServerManager.Despawn(nob);
            else
                Destroy(item.gameObject);
        }

        private void NotifySellResult(bool success, string message)
        {
            if (IsSpawned)
                SellResultObserversRpc(success, message);
            else
                HandleSellFeedback(success, message);
        }

        [ObserversRpc]
        private void SellResultObserversRpc(bool success, string message)
        {
            HandleSellFeedback(success, message);
        }

        private void HandleSellFeedback(bool success, string message)
        {
            if (ChristmasAudio.Instance != null)
            {
                if (success)
                    ChristmasAudio.Instance.PlayWakeUpChime();
                else
                    ChristmasAudio.Instance.PlayDetach();
            }

            OnSellResult?.Invoke(success, message);
        }
    }
}
