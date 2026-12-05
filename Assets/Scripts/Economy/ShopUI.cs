using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Economy
{
    public class ShopUI : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;
        [SerializeField] private UpgradeManager upgradeManager;
        [SerializeField] private ShopCatalogue catalogue;

        [Header("Existing UI Elements")]
        [SerializeField] private TMP_Text buyingAsText;
        [SerializeField] private Transform itemsContainer;
        [SerializeField] private GameObject itemRowTemplate;

        [Header("Dynamic UI Elements")]
        [SerializeField] private TMP_Text balanceText;
        [SerializeField] private TMP_Text emptyMessageText;
        [SerializeField] private ShopButtonInteractable itemsTabButton;
        [SerializeField] private ShopButtonInteractable upgradesTabButton;
        [SerializeField] private Image itemsTabImage;
        [SerializeField] private Image upgradesTabImage;

        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private ShopCategory _activeTab = ShopCategory.Items;
        private bool _uiBuilt;

        private static readonly Color ActiveTabColor = new Color(1f, 1f, 1f, 1f);
        private static readonly Color InactiveTabColor = new Color(0.32f, 0.36f, 0.42f, 0.90f);
        private static readonly Color ActiveTabTextColor = new Color(0.08f, 0.08f, 0.10f, 1f);
        private static readonly Color InactiveTabTextColor = new Color(0.92f, 0.94f, 0.98f, 1f);

        private void Awake()
        {
            ResolveReferences();
            EnsureDynamicUI();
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
            if (shopManager == null)
                shopManager = FindAnyObjectByType<ShopManager>();
            if (scanner == null)
                scanner = shopManager != null && shopManager.Scanner != null ? shopManager.Scanner : FindAnyObjectByType<ShopScanner>();
            if (currency == null)
                currency = shopManager != null && shopManager.Currency != null ? shopManager.Currency : FindAnyObjectByType<PlayerCurrency>();
            if (upgradeManager == null)
                upgradeManager = shopManager != null && shopManager.Upgrades != null ? shopManager.Upgrades : FindAnyObjectByType<UpgradeManager>();
            if (catalogue == null && shopManager != null)
                catalogue = shopManager.Catalogue;

            if (buyingAsText == null)
                buyingAsText = transform.Find("buyingAs")?.GetComponent<TMP_Text>();
            if (itemsContainer == null)
                itemsContainer = transform.Find("Items");
            if (itemRowTemplate == null && itemsContainer != null)
                itemRowTemplate = itemsContainer.Find("Item")?.gameObject;
        }

        private void SubscribeEvents()
        {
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
            if (upgradeManager != null)
            {
                upgradeManager.OnUpgradeChanged -= HandleUpgradeChanged;
                upgradeManager.OnUpgradeChanged += HandleUpgradeChanged;
            }
            if (shopManager != null)
            {
                shopManager.OnPurchaseResult -= HandlePurchaseResult;
                shopManager.OnPurchaseResult += HandlePurchaseResult;
            }
        }

        private void UnsubscribeEvents()
        {
            if (scanner != null)
                scanner.OnCustomerChanged -= HandleCustomerChanged;
            if (currency != null)
                currency.OnBalanceChanged -= HandleBalanceChanged;
            if (upgradeManager != null)
                upgradeManager.OnUpgradeChanged -= HandleUpgradeChanged;
            if (shopManager != null)
                shopManager.OnPurchaseResult -= HandlePurchaseResult;
        }

        private void EnsureDynamicUI()
        {
            if (_uiBuilt)
                return;
            _uiBuilt = true;

            TMP_FontAsset fontAsset = buyingAsText != null ? buyingAsText.font : null;

            if (balanceText == null)
            {
                Transform existingBal = transform.Find("BalanceText");
                if (existingBal != null)
                {
                    balanceText = existingBal.GetComponent<TMP_Text>();
                }
                else
                {
                    var balGo = new GameObject("BalanceText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    balGo.transform.SetParent(transform, false);
                    var rt = balGo.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.anchoredPosition = new Vector2(0f, -132f);
                    rt.sizeDelta = new Vector2(0f, 44f);

                    var tmp = balGo.GetComponent<TextMeshProUGUI>();
                    tmp.font = fontAsset;
                    tmp.fontSize = 34f;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = new Color(0.55f, 0.98f, 0.68f, 1f);
                    tmp.richText = true;
                    tmp.raycastTarget = false;
                    balanceText = tmp;
                }
            }

            Transform tabsTf = transform.Find("Tabs");
            if (tabsTf == null)
            {
                var tabsGo = new GameObject("Tabs", typeof(RectTransform));
                tabsGo.transform.SetParent(transform, false);
                var tabsRt = tabsGo.GetComponent<RectTransform>();
                tabsRt.anchorMin = new Vector2(0.5f, 1f);
                tabsRt.anchorMax = new Vector2(0.5f, 1f);
                tabsRt.pivot = new Vector2(0.5f, 1f);
                tabsRt.anchoredPosition = new Vector2(0f, -182f);
                tabsRt.sizeDelta = new Vector2(930f, 60f);
                tabsTf = tabsGo.transform;

                itemsTabButton = CreateTabButton(tabsTf, "ItemsTab", "ITEMS", new Vector2(-235f, 0f), fontAsset, out itemsTabImage);
                upgradesTabButton = CreateTabButton(tabsTf, "UpgradesTab", "UPGRADES", new Vector2(235f, 0f), fontAsset, out upgradesTabImage);
            }
            else
            {
                itemsTabButton = tabsTf.Find("ItemsTab")?.GetComponent<ShopButtonInteractable>();
                upgradesTabButton = tabsTf.Find("UpgradesTab")?.GetComponent<ShopButtonInteractable>();
                itemsTabImage = tabsTf.Find("ItemsTab")?.GetComponent<Image>();
                upgradesTabImage = tabsTf.Find("UpgradesTab")?.GetComponent<Image>();
            }

            if (itemsTabButton != null)
                itemsTabButton.Configure("[LMB / E] Items Tab", () => SelectTab(ShopCategory.Items));
            if (upgradesTabButton != null)
                upgradesTabButton.Configure("[LMB / E] Upgrades Tab", () => SelectTab(ShopCategory.Upgrades));

            if (itemsContainer is RectTransform itemsRt)
            {
                itemsRt.anchoredPosition = new Vector2(0f, -256f);
                var vlg = itemsContainer.GetComponent<VerticalLayoutGroup>();
                if (vlg != null)
                {
                    vlg.spacing = 14f;
                    vlg.padding = new RectOffset(0, 0, 8, 8);
                }
            }

            if (emptyMessageText == null)
            {
                Transform existingEmpty = transform.Find("EmptyMessage");
                if (existingEmpty != null)
                {
                    emptyMessageText = existingEmpty.GetComponent<TMP_Text>();
                }
                else
                {
                    var emptyGo = new GameObject("EmptyMessage", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    emptyGo.transform.SetParent(transform, false);
                    var rt = emptyGo.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 1f);
                    rt.anchorMax = new Vector2(0.5f, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.anchoredPosition = new Vector2(0f, -340f);
                    rt.sizeDelta = new Vector2(880f, 120f);

                    var tmp = emptyGo.GetComponent<TextMeshProUGUI>();
                    tmp.font = fontAsset;
                    tmp.fontSize = 36f;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = new Color(0.75f, 0.80f, 0.88f, 1f);
                    tmp.raycastTarget = false;
                    emptyMessageText = tmp;
                }
            }

            UpdateTabVisuals();
        }

        private static ShopButtonInteractable CreateTabButton(
            Transform parent,
            string goName,
            string label,
            Vector2 anchoredPos,
            TMP_FontAsset fontAsset,
            out Image bgImage)
        {
            var go = new GameObject(goName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(ShopButtonInteractable));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(445f, 54f);

            bgImage = go.GetComponent<Image>();
            bgImage.color = InactiveTabColor;

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.font = fontAsset;
            tmp.text = label;
            tmp.fontSize = 34f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = InactiveTabTextColor;
            tmp.raycastTarget = false;

            var interactable = go.GetComponent<ShopButtonInteractable>();
            interactable.SyncColliderSize();
            return interactable;
        }

        public void SelectTab(ShopCategory tab)
        {
            if (_activeTab == tab)
                return;

            _activeTab = tab;
            UpdateTabVisuals();
            RebuildCatalogueRows();
        }

        private void UpdateTabVisuals()
        {
            bool itemsSelected = _activeTab == ShopCategory.Items;
            if (itemsTabImage != null)
                itemsTabImage.color = itemsSelected ? ActiveTabColor : InactiveTabColor;
            if (upgradesTabImage != null)
                upgradesTabImage.color = !itemsSelected ? ActiveTabColor : InactiveTabColor;

            if (itemsTabButton != null)
            {
                var tmp = itemsTabButton.GetComponentInChildren<TMP_Text>();
                if (tmp != null) tmp.color = itemsSelected ? ActiveTabTextColor : InactiveTabTextColor;
            }
            if (upgradesTabButton != null)
            {
                var tmp = upgradesTabButton.GetComponentInChildren<TMP_Text>();
                if (tmp != null) tmp.color = !itemsSelected ? ActiveTabTextColor : InactiveTabTextColor;
            }
        }

        public void RefreshAll()
        {
            RefreshHeader();
            UpdateTabVisuals();
            RebuildCatalogueRows();
        }

        private void RefreshHeader()
        {
            bool hasCustomer = scanner != null && scanner.HasActiveCustomer;
            if (buyingAsText != null)
            {
                buyingAsText.text = hasCustomer
                    ? $"Buying as: <b>{scanner.CustomerName}</b>"
                    : "Scan your employee badge to shop";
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

        private void RebuildCatalogueRows()
        {
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                if (_spawnedRows[i] != null)
                    Destroy(_spawnedRows[i]);
            }
            _spawnedRows.Clear();

            if (itemsContainer == null || itemRowTemplate == null || catalogue == null)
            {
                ShowEmptyMessage("Shop catalogue not configured.");
                return;
            }

            bool hasCustomer = scanner != null && scanner.HasActiveCustomer;
            int customerId = hasCustomer ? scanner.CustomerClientId : -1;
            int customerBal = (hasCustomer && currency != null) ? currency.GetBalance(customerId) : 0;

            int shownCount = 0;
            if (_activeTab == ShopCategory.Items)
            {
                var items = catalogue.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    ShopItemDefinition item = items[i];
                    if (item == null || !item.Available)
                        continue;

                    CreateItemRow(item, hasCustomer, customerBal);
                    shownCount++;
                }
            }
            else
            {
                var upgrades = catalogue.Upgrades;
                for (int i = 0; i < upgrades.Count; i++)
                {
                    ShopUpgradeDefinition upg = upgrades[i];
                    if (upg == null || !upg.Available)
                        continue;

                    CreateUpgradeRow(upg, hasCustomer, customerId, customerBal);
                    shownCount++;
                }
            }

            if (shownCount == 0)
            {
                string catName = _activeTab == ShopCategory.Items ? "items" : "upgrades";
                ShowEmptyMessage($"No {catName} available.");
            }
            else if (emptyMessageText != null)
            {
                emptyMessageText.gameObject.SetActive(false);
            }
        }

        private void CreateItemRow(ShopItemDefinition item, bool hasCustomer, int customerBal)
        {
            GameObject row = Instantiate(itemRowTemplate, itemsContainer, false);
            row.name = $"Row_{item.EntryId}";
            row.SetActive(true);
            _spawnedRows.Add(row);

            SetRowTexts(row, item.DisplayName, item.Description, $"{item.PricePmc} PMC");
            bool canAfford = hasCustomer && customerBal >= item.PricePmc;
            string btnLabel = !hasCustomer ? "Scan" : (canAfford ? "Buy" : "No PMC");
            string prompt = $"[LMB / E] Buy {item.DisplayName} ({item.PricePmc} PMC)";

            ConfigureRowButton(row, btnLabel, prompt, canAfford, () =>
            {
                if (shopManager != null)
                    shopManager.RequestPurchaseItem(item.EntryId);
            });
        }

        private void CreateUpgradeRow(ShopUpgradeDefinition upg, bool hasCustomer, int customerId, int customerBal)
        {
            GameObject row = Instantiate(itemRowTemplate, itemsContainer, false);
            row.name = $"Row_{upg.EntryId}";
            row.SetActive(true);
            _spawnedRows.Add(row);

            int lvl = (hasCustomer && upgradeManager != null) ? upgradeManager.GetUpgradeLevel(customerId, upg.EntryId) : 0;
            string title = upg.Repeatable && upg.MaxLevel > 1
                ? $"{upg.DisplayName} (Lv {lvl}/{upg.MaxLevel})"
                : upg.DisplayName;

            SetRowTexts(row, title, upg.Description, $"{upg.PricePmc} PMC");

            string reason = string.Empty;
            bool canBuy = hasCustomer && upgradeManager != null && upgradeManager.CanPurchaseUpgrade(customerId, upg, out reason);
            bool canAfford = canBuy && customerBal >= upg.PricePmc;

            string btnLabel;
            if (!hasCustomer)
                btnLabel = "Scan";
            else if (!canBuy)
                btnLabel = string.IsNullOrEmpty(reason) ? "Owned" : reason;
            else if (!canAfford)
                btnLabel = "No PMC";
            else
                btnLabel = "Buy";

            string prompt = $"[LMB / E] Buy {upg.DisplayName} ({upg.PricePmc} PMC)";
            ConfigureRowButton(row, btnLabel, prompt, canAfford, () =>
            {
                if (shopManager != null)
                    shopManager.RequestPurchaseUpgrade(upg.EntryId);
            });
        }

        private static void SetRowTexts(GameObject row, string title, string description, string priceText)
        {
            TMP_Text nameTmp = row.transform.Find("Item Name")?.GetComponent<TMP_Text>();
            if (nameTmp != null)
            {
                nameTmp.text = string.IsNullOrWhiteSpace(description)
                    ? title
                    : $"{title}\n<size=22><color=#B8C4D4>{description}</color></size>";
            }

            TMP_Text priceTmp = row.transform.Find("Item Price")?.GetComponent<TMP_Text>();
            if (priceTmp != null)
                priceTmp.text = priceText;
        }

        private static void ConfigureRowButton(GameObject row, string buttonLabel, string prompt, bool interactable, System.Action onClick)
        {
            Transform buyTf = row.transform.Find("Buy");
            if (buyTf == null)
                return;

            TMP_Text btnTmp = buyTf.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            if (btnTmp != null)
            {
                btnTmp.text = buttonLabel;
                btnTmp.fontSize = buttonLabel.Length > 4 ? 46f : 64f;
            }

            var btnInteract = buyTf.GetComponent<ShopButtonInteractable>();
            if (btnInteract == null)
                btnInteract = buyTf.gameObject.AddComponent<ShopButtonInteractable>();

            btnInteract.Configure(prompt, onClick);
            btnInteract.SetInteractable(interactable);
        }

        private void ShowEmptyMessage(string msg)
        {
            if (emptyMessageText != null)
            {
                emptyMessageText.text = msg;
                emptyMessageText.gameObject.SetActive(true);
            }
        }

        private void HandleCustomerChanged(int clientId, string customerName) => RefreshAll();

        private void HandleBalanceChanged(int clientId, int balance)
        {
            if (scanner != null && scanner.HasActiveCustomer && scanner.CustomerClientId == clientId)
                RefreshAll();
        }

        private void HandleUpgradeChanged(int clientId, string upgradeId, int level)
        {
            if (scanner != null && scanner.HasActiveCustomer && scanner.CustomerClientId == clientId)
                RefreshAll();
        }

        private void HandlePurchaseResult(bool success, string message)
        {
            RefreshAll();
            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud != null && !string.IsNullOrEmpty(message))
                hud.ShowToast(message, 2.2f);
        }
    }
}
