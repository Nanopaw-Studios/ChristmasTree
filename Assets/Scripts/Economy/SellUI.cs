using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class SellUI : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private SellManager sellManager;
        [SerializeField] private SellDepotZone depotZone;
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;

        [Header("Scene UI Elements")]
        [SerializeField] private TMP_Text buyingAsText;
        [SerializeField] private TMP_Text balanceText;
        [SerializeField] private TMP_Text emptyMessageText;
        [SerializeField] private Transform itemsContainer;
        [SerializeField] private GameObject itemRowTemplate;
        [SerializeField] private ShopButtonInteractable sellAllButton;

        private readonly List<GameObject> _spawnedRows = new List<GameObject>();

        private void Awake()
        {
            ResolveReferences();
            if (itemRowTemplate != null)
                itemRowTemplate.SetActive(false);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void Start()
        {
            SubscribeEvents();
            RefreshAll();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void ResolveReferences()
        {
            if (sellManager == null)
                sellManager = FindAnyObjectByType<SellManager>();
            if (depotZone == null)
                depotZone = sellManager != null && sellManager.DepotZone != null ? sellManager.DepotZone : FindAnyObjectByType<SellDepotZone>();
            if (scanner == null)
                scanner = sellManager != null && sellManager.Scanner != null ? sellManager.Scanner : FindAnyObjectByType<ShopScanner>();
            if (currency == null)
                currency = sellManager != null && sellManager.Currency != null ? sellManager.Currency : FindAnyObjectByType<PlayerCurrency>();

            if (buyingAsText == null)
                buyingAsText = transform.Find("buyingAs")?.GetComponent<TMP_Text>();
            if (balanceText == null)
                balanceText = transform.Find("BalanceText")?.GetComponent<TMP_Text>();
            if (emptyMessageText == null)
                emptyMessageText = transform.Find("EmptyMessage")?.GetComponent<TMP_Text>();
            if (itemsContainer == null)
                itemsContainer = transform.Find("Items");
            if (itemRowTemplate == null && itemsContainer != null)
                itemRowTemplate = itemsContainer.Find("Item")?.gameObject;
            if (sellAllButton == null)
                sellAllButton = transform.Find("SellAllButton")?.GetComponent<ShopButtonInteractable>();
        }

        private void SubscribeEvents()
        {
            if (depotZone != null)
            {
                depotZone.OnDepotChanged -= HandleDepotChanged;
                depotZone.OnDepotChanged += HandleDepotChanged;
            }
            if (scanner != null)
            {
                scanner.OnCustomerChanged -= HandleCustomerChanged;
                scanner.OnCustomerChanged += HandleCustomerChanged;
            }
            if (currency != null)
            {
                currency.OnBalanceChanged -= HandleBalanceChanged;
                currency.OnBalanceChanged += HandleBalanceChanged;
            }
            if (sellManager != null)
            {
                sellManager.OnSellResult -= HandleSellResult;
                sellManager.OnSellResult += HandleSellResult;
            }
        }

        private void UnsubscribeEvents()
        {
            if (depotZone != null)
                depotZone.OnDepotChanged -= HandleDepotChanged;
            if (scanner != null)
                scanner.OnCustomerChanged -= HandleCustomerChanged;
            if (currency != null)
                currency.OnBalanceChanged -= HandleBalanceChanged;
            if (sellManager != null)
                sellManager.OnSellResult -= HandleSellResult;
        }

        public void RefreshAll()
        {
            RefreshHeader();
            RebuildDepotRows();
        }

        private void RefreshHeader()
        {
            bool hasCustomer = scanner != null && scanner.HasActiveCustomer;
            if (buyingAsText != null)
            {
                buyingAsText.text = hasCustomer
                    ? $"Selling as: <b>{scanner.CustomerName}</b>"
                    : "Scan your employee badge to sell";
            }

            if (balanceText != null)
            {
                if (hasCustomer && currency != null)
                {
                    int bal = currency.GetBalance(scanner.CustomerClientId);
                    balanceText.text = $"Balance: <b>{bal} PMC</b>";
                }
                else
                {
                    balanceText.text = "Balance: <b>— PMC</b>";
                }
            }
        }

        private void RebuildDepotRows()
        {
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                if (_spawnedRows[i] != null)
                    Destroy(_spawnedRows[i]);
            }
            _spawnedRows.Clear();

            bool hasCustomer = scanner != null && scanner.HasActiveCustomer;
            if (itemsContainer == null || itemRowTemplate == null || depotZone == null || sellManager == null)
            {
                ShowEmptyMessage("Sell depot not configured.");
                UpdateSellAllButton(hasCustomer, 0, 0);
                return;
            }

            var items = depotZone.ItemsInZone;
            int totalValue = 0;
            int validCount = 0;

            for (int i = 0; i < items.Count; i++)
            {
                GrabbableItem item = items[i];
                if (item == null || !EconomyConfig.CanSell(item))
                    continue;

                int price = sellManager.GetSellPrice(item);
                if (price <= 0)
                    continue;

                totalValue += price;
                validCount++;
                CreateSellRow(item, price, hasCustomer);
            }

            UpdateSellAllButton(hasCustomer, validCount, totalValue);

            if (validCount == 0)
                ShowEmptyMessage("Place items on the Sell Depot");
            else if (emptyMessageText != null)
                emptyMessageText.gameObject.SetActive(false);
        }

        private void CreateSellRow(GrabbableItem item, int price, bool hasCustomer)
        {
            GameObject row = Instantiate(itemRowTemplate, itemsContainer, false);
            row.name = $"SellRow_{item.DisplayName}";
            row.SetActive(true);
            _spawnedRows.Add(row);

            TMP_Text nameTmp = row.transform.Find("Item Name")?.GetComponent<TMP_Text>();
            if (nameTmp != null)
                nameTmp.text = item.DisplayName;

            TMP_Text priceTmp = row.transform.Find("Item Price")?.GetComponent<TMP_Text>();
            if (priceTmp != null)
                priceTmp.text = $"+{price} PMC";

            Transform buyTf = row.transform.Find("Buy");
            if (buyTf != null)
            {
                TMP_Text btnTmp = buyTf.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                if (btnTmp != null)
                {
                    btnTmp.text = hasCustomer ? "Sell" : "Scan";
                    btnTmp.fontSize = 58f;
                }

                var btnInteract = buyTf.GetComponent<ShopButtonInteractable>();
                if (btnInteract == null)
                    btnInteract = buyTf.gameObject.AddComponent<ShopButtonInteractable>();

                btnInteract.Configure($"[LMB / E] Sell {item.DisplayName} (+{price} PMC)", () =>
                {
                    if (sellManager != null && item != null)
                        sellManager.RequestSellItem(item);
                });
                btnInteract.SetInteractable(hasCustomer);
            }
        }

        private void UpdateSellAllButton(bool hasCustomer, int count, int totalValue)
        {
            if (sellAllButton == null)
                return;

            TMP_Text label = sellAllButton.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.text = count > 0
                    ? $"SELL ALL ({count})  +{totalValue} PMC"
                    : "SELL ALL";
            }

            sellAllButton.Configure($"[LMB / E] Sell All (+{totalValue} PMC)", () =>
            {
                if (sellManager != null)
                    sellManager.RequestSellAll();
            });
            sellAllButton.SetInteractable(hasCustomer && count > 0);
        }

        private void ShowEmptyMessage(string msg)
        {
            if (emptyMessageText != null)
            {
                emptyMessageText.text = msg;
                emptyMessageText.gameObject.SetActive(true);
            }
        }

        private void HandleDepotChanged() => RefreshAll();
        private void HandleCustomerChanged(int clientId, string customerName) => RefreshAll();

        private void HandleBalanceChanged(int clientId, int balance)
        {
            if (scanner != null && scanner.HasActiveCustomer && scanner.CustomerClientId == clientId)
                RefreshHeader();
        }

        private void HandleSellResult(bool success, string message)
        {
            RefreshAll();
            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud != null && !string.IsNullOrEmpty(message))
                hud.ShowToast(message, 2.2f);
        }
    }
}
