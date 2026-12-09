using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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

        [Header("Scene UI Elements")]
        [SerializeField] private TMP_Text buyingAsText;
        [SerializeField] private TMP_Text balanceText;
        [SerializeField] private TMP_Text emptyMessageText;
        [SerializeField] private Transform itemsContainer;
        [SerializeField] private GameObject itemRowTemplate;
        [SerializeField] private ShopButtonInteractable itemsTabButton;
        [SerializeField] private ShopButtonInteractable upgradesTabButton;
        [SerializeField] private Image itemsTabImage;
        [SerializeField] private Image upgradesTabImage;

        [Header("Scrolling")]
        [SerializeField] private float scrollStep = 170f;
        [SerializeField] private float scrollSmoothSpeed = 14f;
        [SerializeField] private float scrollAimMaxDistance = 7.0f;

        private struct RowButtonEntry
        {
            public RectTransform RowRt;
            public ShopButtonInteractable Button;
            public bool BaseInteractable;
        }

        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly List<RowButtonEntry> _rowButtons = new List<RowButtonEntry>();
        private ShopCategory _activeTab = ShopCategory.Items;

        private RectTransform _viewportRt;
        private RectTransform _itemsContainerRt;
        private GameObject _scrollbarTrack;
        private Image _scrollbarThumb;
        private float _targetScrollOffset;
        private float _currentScrollOffset;
        private float _maxScrollOffset;
        private float _viewportHeight;
        private float _contentHeight;
        private float _itemsBaseY = -256f;

        public float CurrentScrollOffset => _currentScrollOffset;
        public float MaxScrollOffset => _maxScrollOffset;
        public int SpawnedRowCount => _spawnedRows.Count;

        private static readonly Color ActiveTabColor = new Color(1f, 1f, 1f, 1f);
        private static readonly Color InactiveTabColor = new Color(0.32f, 0.36f, 0.42f, 0.90f);
        private static readonly Color ActiveTabTextColor = new Color(0.08f, 0.08f, 0.10f, 1f);
        private static readonly Color InactiveTabTextColor = new Color(0.92f, 0.94f, 0.98f, 1f);

        private void Awake()
        {
            ResolveReferences();
            EnsureScrollViewport();
            ConfigureTabButtons();
            if (itemRowTemplate != null)
                itemRowTemplate.SetActive(false);
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && _maxScrollOffset > 0.5f && IsLocalPlayerAimingAtShopScreen())
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                    ScrollBy(-Mathf.Sign(scrollY) * scrollStep);
            }

            if (_itemsContainerRt != null && !Mathf.Approximately(_currentScrollOffset, _targetScrollOffset))
            {
                float t = 1f - Mathf.Exp(-scrollSmoothSpeed * Time.deltaTime);
                _currentScrollOffset = Mathf.Lerp(_currentScrollOffset, _targetScrollOffset, t);
                if (Mathf.Abs(_currentScrollOffset - _targetScrollOffset) < 0.25f)
                    _currentScrollOffset = _targetScrollOffset;

                _itemsContainerRt.anchoredPosition = new Vector2(0f, _currentScrollOffset);
                UpdateScrollbarVisual();
                UpdateRowColliderClipping();
            }
        }

        public void ScrollBy(float delta)
        {
            _targetScrollOffset = Mathf.Clamp(_targetScrollOffset + delta, 0f, _maxScrollOffset);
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
            if (balanceText == null)
                balanceText = transform.Find("BalanceText")?.GetComponent<TMP_Text>();
            if (emptyMessageText == null)
                emptyMessageText = transform.Find("EmptyMessage")?.GetComponent<TMP_Text>();
            if (itemsContainer == null)
                itemsContainer = transform.Find("Items");
            if (itemRowTemplate == null && itemsContainer != null)
                itemRowTemplate = itemsContainer.Find("Item")?.gameObject;

            Transform tabsTf = transform.Find("Tabs");
            if (tabsTf != null)
            {
                if (itemsTabButton == null)
                    itemsTabButton = tabsTf.Find("ItemsTab")?.GetComponent<ShopButtonInteractable>();
                if (upgradesTabButton == null)
                    upgradesTabButton = tabsTf.Find("UpgradesTab")?.GetComponent<ShopButtonInteractable>();
                if (itemsTabImage == null)
                    itemsTabImage = tabsTf.Find("ItemsTab")?.GetComponent<Image>();
                if (upgradesTabImage == null)
                    upgradesTabImage = tabsTf.Find("UpgradesTab")?.GetComponent<Image>();
            }
        }

        private void ConfigureTabButtons()
        {
            if (itemsTabButton != null)
                itemsTabButton.Configure("[LMB / E] Items Tab", () => SelectTab(ShopCategory.Items));
            if (upgradesTabButton != null)
                upgradesTabButton.Configure("[LMB / E] Upgrades Tab", () => SelectTab(ShopCategory.Upgrades));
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

        public void SelectTab(ShopCategory tab)
        {
            if (_activeTab == tab)
                return;

            _activeTab = tab;
            _targetScrollOffset = 0f;
            _currentScrollOffset = 0f;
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
            _rowButtons.Clear();

            if (itemsContainer == null || itemRowTemplate == null || catalogue == null)
            {
                _maxScrollOffset = 0f;
                UpdateScrollbarVisual();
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

            RefreshScrollLayout();
        }

        private void EnsureScrollViewport()
        {
            if (itemsContainer == null || _viewportRt != null)
                return;

            _itemsContainerRt = itemsContainer as RectTransform;
            if (_itemsContainerRt == null)
                return;

            RectTransform canvasRt = transform as RectTransform;
            float canvasHeight = canvasRt != null ? canvasRt.rect.height : 1000f;
            _itemsBaseY = _itemsContainerRt.anchoredPosition.y;
            float topInset = Mathf.Max(0f, -_itemsBaseY);
            _viewportHeight = Mathf.Max(200f, canvasHeight - topInset - 18f);

            var vpGo = new GameObject("ItemsViewport", typeof(RectTransform), typeof(RectMask2D));
            vpGo.transform.SetParent(transform, false);
            _viewportRt = vpGo.GetComponent<RectTransform>();
            _viewportRt.anchorMin = new Vector2(0f, 1f);
            _viewportRt.anchorMax = new Vector2(1f, 1f);
            _viewportRt.pivot = new Vector2(0.5f, 1f);
            _viewportRt.anchoredPosition = new Vector2(0f, _itemsBaseY);
            _viewportRt.sizeDelta = new Vector2(0f, _viewportHeight);

            _itemsContainerRt.SetParent(_viewportRt, false);
            _itemsContainerRt.anchorMin = new Vector2(0f, 1f);
            _itemsContainerRt.anchorMax = new Vector2(1f, 1f);
            _itemsContainerRt.pivot = new Vector2(0.5f, 1f);
            _itemsContainerRt.anchoredPosition = Vector2.zero;

            var trackGo = new GameObject("ScrollbarTrack", typeof(RectTransform), typeof(Image));
            trackGo.transform.SetParent(_viewportRt, false);
            var trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(1f, 0f);
            trackRt.anchorMax = new Vector2(1f, 1f);
            trackRt.pivot = new Vector2(1f, 0.5f);
            trackRt.anchoredPosition = new Vector2(-10f, 0f);
            trackRt.sizeDelta = new Vector2(10f, -12f);
            trackGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.14f);
            _scrollbarTrack = trackGo;

            var thumbGo = new GameObject("ScrollbarThumb", typeof(RectTransform), typeof(Image));
            thumbGo.transform.SetParent(trackGo.transform, false);
            var thumbRt = thumbGo.GetComponent<RectTransform>();
            thumbRt.anchorMin = new Vector2(0f, 1f);
            thumbRt.anchorMax = new Vector2(1f, 1f);
            thumbRt.pivot = new Vector2(0.5f, 1f);
            thumbRt.anchoredPosition = Vector2.zero;
            thumbRt.sizeDelta = new Vector2(0f, 80f);
            _scrollbarThumb = thumbGo.GetComponent<Image>();
            _scrollbarThumb.color = new Color(1f, 1f, 1f, 0.72f);
        }

        private void RefreshScrollLayout()
        {
            if (_itemsContainerRt == null || _viewportRt == null)
                return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_itemsContainerRt);

            _viewportHeight = _viewportRt.rect.height;
            _contentHeight = _itemsContainerRt.rect.height;
            _maxScrollOffset = Mathf.Max(0f, _contentHeight - _viewportHeight);
            _targetScrollOffset = Mathf.Clamp(_targetScrollOffset, 0f, _maxScrollOffset);
            _currentScrollOffset = Mathf.Clamp(_currentScrollOffset, 0f, _maxScrollOffset);
            _itemsContainerRt.anchoredPosition = new Vector2(0f, _currentScrollOffset);

            UpdateScrollbarVisual();
            UpdateRowColliderClipping();
        }

        private void UpdateScrollbarVisual()
        {
            if (_scrollbarTrack == null || _scrollbarThumb == null)
                return;

            bool needsScroll = _maxScrollOffset > 0.5f && _contentHeight > 1f;
            _scrollbarTrack.SetActive(needsScroll);
            if (!needsScroll)
                return;

            float trackHeight = ((RectTransform)_scrollbarTrack.transform).rect.height;
            if (trackHeight <= 1f)
                return;

            float ratio = Mathf.Clamp01(_viewportHeight / _contentHeight);
            float thumbHeight = Mathf.Max(36f, trackHeight * ratio);
            float scrollFraction = _maxScrollOffset > 0.01f ? Mathf.Clamp01(_currentScrollOffset / _maxScrollOffset) : 0f;
            float travel = Mathf.Max(0f, trackHeight - thumbHeight);

            RectTransform thumbRt = _scrollbarThumb.rectTransform;
            thumbRt.sizeDelta = new Vector2(0f, thumbHeight);
            thumbRt.anchoredPosition = new Vector2(0f, -scrollFraction * travel);
        }

        private void UpdateRowColliderClipping()
        {
            if (_viewportRt == null)
                return;

            float viewTop = 10f;
            float viewBottom = -_viewportHeight - 10f;

            for (int i = 0; i < _rowButtons.Count; i++)
            {
                RowButtonEntry entry = _rowButtons[i];
                if (entry.RowRt == null || entry.Button == null)
                    continue;

                float rowCenterInViewport = entry.RowRt.anchoredPosition.y + _currentScrollOffset - entry.RowRt.rect.height * (1f - entry.RowRt.pivot.y);
                bool visible = rowCenterInViewport <= viewTop && rowCenterInViewport >= viewBottom;
                entry.Button.SetInteractable(visible && entry.BaseInteractable);
            }
        }

        private bool IsLocalPlayerAimingAtShopScreen()
        {
            Camera cam = Camera.main;
            if (cam == null)
                return false;

            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, scrollAimMaxDistance, ~(1 << 2), QueryTriggerInteraction.Collide))
                return false;

            Transform hitTf = hit.collider.transform;
            if (hitTf == transform || hitTf.IsChildOf(transform))
                return true;

            return transform.parent != null && (hitTf == transform.parent || hitTf.IsChildOf(transform.parent));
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

        private void ConfigureRowButton(GameObject row, string buttonLabel, string prompt, bool interactable, System.Action onClick)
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

            _rowButtons.Add(new RowButtonEntry
            {
                RowRt = row.transform as RectTransform,
                Button = btnInteract,
                BaseInteractable = interactable
            });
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
