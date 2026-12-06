using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Economy
{
    public class DigitalMinesMachineUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DigitalMinesMachineController controller;
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;
        [SerializeField] private TMP_FontAsset fontAsset;

        private static readonly int[] BetOptions = { 20, 50, 100 };

        private TMP_Text _playingAsText;
        private TMP_Text _balanceText;
        private TMP_Text _multiplierText;
        private TMP_Text _minesCountText;
        private TMP_Text _statusText;
        private TMP_Text _actionLabel;

        private readonly ShopButtonInteractable[] _tileButtons = new ShopButtonInteractable[DigitalMinesMachineController.GridSize];
        private readonly Image[] _tileImages = new Image[DigitalMinesMachineController.GridSize];
        private readonly Image[] _tileIcons = new Image[DigitalMinesMachineController.GridSize];

        private readonly ShopButtonInteractable[] _betButtons = new ShopButtonInteractable[3];
        private readonly Image[] _betImages = new Image[3];
        private ShopButtonInteractable _minesMinusBtn;
        private ShopButtonInteractable _minesPlusBtn;
        private ShopButtonInteractable _actionButton;
        private Image _actionImage;

        private bool _built;

        private static readonly Color CabinetBg = new Color(0.06f, 0.08f, 0.12f, 0.96f);
        private static readonly Color HeaderBg = new Color(0.10f, 0.14f, 0.20f, 1f);
        private static readonly Color PanelBg = new Color(0.09f, 0.12f, 0.18f, 1f);
        private static readonly Color TileHiddenCol = new Color(0.16f, 0.21f, 0.30f, 1f);
        private static readonly Color TileSafeCol = new Color(0.10f, 0.34f, 0.28f, 1f);
        private static readonly Color TileMineHitCol = new Color(0.68f, 0.14f, 0.14f, 1f);
        private static readonly Color TileMineDimCol = new Color(0.28f, 0.16f, 0.18f, 1f);
        private static readonly Color GoldAccent = new Color(0.98f, 0.80f, 0.24f, 1f);
        private static readonly Color GreenActive = new Color(0.16f, 0.72f, 0.34f, 1f);
        private static readonly Color BetSelectedCol = new Color(0.18f, 0.56f, 0.88f, 1f);
        private static readonly Color BetIdleCol = new Color(0.18f, 0.22f, 0.29f, 1f);
        private static readonly Color ButtonDisabled = new Color(0.28f, 0.31f, 0.36f, 1f);

        private void Awake()
        {
            ResolveReferences();
            BuildUiIfNeeded();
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
            if (controller == null)
                controller = transform.parent != null ? transform.parent.GetComponentInChildren<DigitalMinesMachineController>(true) : FindAnyObjectByType<DigitalMinesMachineController>();
            if (scanner == null)
                scanner = controller != null && controller.Scanner != null ? controller.Scanner : (transform.parent != null ? transform.parent.GetComponentInChildren<ShopScanner>(true) : null);
            if (currency == null)
                currency = controller != null && controller.Currency != null ? controller.Currency : FindAnyObjectByType<PlayerCurrency>();

            if (fontAsset == null)
            {
                var existingTmp = GetComponentInChildren<TMP_Text>(true);
                if (existingTmp != null)
                    fontAsset = existingTmp.font;
            }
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
            if (controller != null)
            {
                controller.OnBoardChanged -= RefreshAll;
                controller.OnBoardChanged += RefreshAll;
                controller.OnConfigChanged -= RefreshAll;
                controller.OnConfigChanged += RefreshAll;
                controller.OnRoundEnded -= HandleRoundEnded;
                controller.OnRoundEnded += HandleRoundEnded;
                controller.OnStatusMessage -= HandleStatusMessage;
                controller.OnStatusMessage += HandleStatusMessage;
            }
        }

        private void UnsubscribeEvents()
        {
            if (scanner != null)
                scanner.OnCustomerChanged -= HandleCustomerChanged;
            if (currency != null)
                currency.OnBalanceChanged -= HandleBalanceChanged;
            if (controller != null)
            {
                controller.OnBoardChanged -= RefreshAll;
                controller.OnConfigChanged -= RefreshAll;
                controller.OnRoundEnded -= HandleRoundEnded;
                controller.OnStatusMessage -= HandleStatusMessage;
            }
        }

        private void HandleCustomerChanged(int _, string __) => RefreshAll();

        private void HandleBalanceChanged(int clientId, int _)
        {
            if (scanner != null && scanner.CustomerClientId == clientId)
                RefreshAll();
        }

        private void HandleRoundEnded(bool won, int payout, float mult, string playerName, int bet)
        {
            if (_statusText != null)
            {
                if (won)
                {
                    int net = payout - bet;
                    _statusText.color = new Color(0.35f, 1f, 0.50f, 1f);
                    _statusText.text = $"{playerName} CASHED OUT {payout} PMC (+{net}) @ {mult:F2}x!";
                }
                else
                {
                    _statusText.color = new Color(1f, 0.36f, 0.34f, 1f);
                    _statusText.text = $"BOOM! {playerName} hit a mine (-{bet} PMC)!";
                }
            }

            if (ChristmasAudio.Instance != null)
            {
                if (won) ChristmasAudio.Instance.PlayWakeUpChime();
                else ChristmasAudio.Instance.PlayPickup();
            }

            RefreshAll();
        }

        private void HandleStatusMessage(string message)
        {
            if (_statusText != null)
            {
                _statusText.color = new Color(1f, 0.42f, 0.38f, 1f);
                _statusText.text = message;
            }
        }

        private void RefreshAll()
        {
            RefreshHeader();
            RefreshGrid();
            RefreshControls();
        }

        private void RefreshHeader()
        {
            bool hasCustomer = scanner != null && scanner.HasActiveCustomer;
            string name = hasCustomer
                ? (string.IsNullOrEmpty(scanner.CustomerName) ? $"Elf {scanner.CustomerClientId}" : scanner.CustomerName)
                : "None — Scan Badge";

            if (_playingAsText != null)
                _playingAsText.text = $"Spinning as: {name}";

            int bal = (hasCustomer && currency != null) ? currency.GetBalance(scanner.CustomerClientId) : 0;
            if (_balanceText != null)
                _balanceText.text = hasCustomer ? $"Balance: {bal} PMC" : "Balance: -- PMC";
        }

        private void RefreshGrid()
        {
            if (controller == null)
                return;

            string board = controller.CurrentBoard;
            bool playing = controller.CurrentPhase == DigitalMinesMachineController.MinesPhase.Playing;

            for (int i = 0; i < DigitalMinesMachineController.GridSize; i++)
            {
                char state = board[i];
                bool isHidden = state == '0';
                _tileButtons[i].SetInteractable(playing && isHidden);

                if (isHidden)
                {
                    _tileImages[i].color = TileHiddenCol;
                    _tileIcons[i].enabled = false;
                }
                else if (state == '1')
                {
                    _tileImages[i].color = TileSafeCol;
                    _tileIcons[i].sprite = MinesGraphicsFactory.GetGemSprite();
                    _tileIcons[i].color = Color.white;
                    _tileIcons[i].enabled = true;
                }
                else
                {
                    bool hit = state == '2';
                    _tileImages[i].color = hit ? TileMineHitCol : TileMineDimCol;
                    _tileIcons[i].sprite = MinesGraphicsFactory.GetMineSprite();
                    _tileIcons[i].color = hit ? Color.white : new Color(1f, 1f, 1f, 0.65f);
                    _tileIcons[i].enabled = true;
                }
            }
        }

        private void RefreshControls()
        {
            if (controller == null)
                return;

            bool waiting = controller.CurrentPhase == DigitalMinesMachineController.MinesPhase.Waiting;
            int mines = controller.MineCount;
            int bet = controller.CurrentBet;
            int safeCount = controller.SafeRevealCount;
            float liveMult = controller.LiveMultiplier;
            float nextMult = controller.ComputeMultiplier(mines, safeCount + 1);

            if (_minesCountText != null)
                _minesCountText.text = $"Mines: {mines}";

            if (_multiplierText != null)
            {
                _multiplierText.text = waiting
                    ? $"Next Gem: {controller.ComputeMultiplier(mines, 1):F2}x"
                    : $"Current: {liveMult:F2}x  |  Next: {nextMult:F2}x";
                _multiplierText.color = waiting ? Color.white : GoldAccent;
            }

            for (int i = 0; i < 3; i++)
            {
                bool isSel = BetOptions[i] == bet;
                _betButtons[i].SetInteractable(waiting);
                _betImages[i].color = isSel ? BetSelectedCol : (waiting ? BetIdleCol : ButtonDisabled);
            }

            _minesMinusBtn.SetInteractable(waiting && mines > 1);
            _minesPlusBtn.SetInteractable(waiting && mines < DigitalMinesMachineController.GridSize - 1);

            bool hasCustomer = scanner != null && scanner.HasActiveCustomer;
            int bal = (hasCustomer && currency != null) ? currency.GetBalance(scanner.CustomerClientId) : 0;

            if (waiting)
            {
                bool canStart = hasCustomer && bal >= bet;
                _actionButton.SetInteractable(canStart);
                _actionButton.SetPrompt(canStart ? $"[LMB / E] Start Mines ({bet} PMC)" : "Scan Badge / Need PMC");
                _actionImage.color = canStart ? GreenActive : ButtonDisabled;
                _actionLabel.color = Color.white;
                _actionLabel.text = $"START  ({bet} PMC)";
            }
            else
            {
                bool canCashOut = safeCount > 0;
                int livePayout = Mathf.RoundToInt(controller.ActiveRoundBet * liveMult);
                _actionButton.SetInteractable(canCashOut);
                _actionButton.SetPrompt(canCashOut ? $"[LMB / E] Cash Out {livePayout} PMC" : "Pick a safe tile!");
                _actionImage.color = canCashOut ? GoldAccent : ButtonDisabled;
                _actionLabel.color = canCashOut ? new Color(0.08f, 0.08f, 0.10f, 1f) : Color.white;
                _actionLabel.text = canCashOut ? $"CASH OUT  {livePayout}" : "PICK A TILE...";
            }
        }

        private void BuildUiIfNeeded()
        {
            if (_built)
                return;
            _built = true;

            var placeholder = transform.Find("Text (TMP)");
            if (placeholder != null)
                placeholder.gameObject.SetActive(false);

            var rootPanel = CreatePanel("MinesCabinetRoot", transform, CabinetBg);
            StretchFull(rootPanel.rectTransform, 0f, 0f, 0f, 0f);

            var topBar = CreatePanel("TopBar", rootPanel.transform, HeaderBg);
            SetAnchoredRect(topBar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -104f), new Vector2(0f, 0f));

            _playingAsText = CreateText("SpinningAsText", topBar.transform, "Spinning as: None — Scan Badge", 40, FontStyles.Bold, TextAlignmentOptions.Left, Color.white);
            SetAnchoredRect(_playingAsText.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 1f), new Vector2(32f, 8f), new Vector2(-10f, -8f));

            _balanceText = CreateText("BalanceText", topBar.transform, "Balance: -- PMC", 40, FontStyles.Bold, TextAlignmentOptions.Right, GoldAccent);
            SetAnchoredRect(_balanceText.rectTransform, new Vector2(0.62f, 0f), new Vector2(1f, 1f), new Vector2(10f, 8f), new Vector2(-32f, -8f));

            // Left 5x5 grid container
            var gridPanel = CreatePanel("GridPanel", rootPanel.transform, PanelBg);
            SetAnchoredRect(gridPanel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(36f, 44f), new Vector2(886f, -130f));

            float tileSize = 148f;
            float spacing = 14f;
            float gridSpan = tileSize * 5f + spacing * 4f;
            float startX = -gridSpan * 0.5f + tileSize * 0.5f;
            float startY = gridSpan * 0.5f - tileSize * 0.5f;

            for (int r = 0; r < 5; r++)
            {
                for (int c = 0; c < 5; c++)
                {
                    int idx = r * 5 + c;
                    float cx = startX + c * (tileSize + spacing);
                    float cy = startY - r * (tileSize + spacing);

                    var tGo = new GameObject($"Tile_{idx}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopButtonInteractable));
                    tGo.transform.SetParent(gridPanel.transform, false);
                    _tileImages[idx] = tGo.GetComponent<Image>();
                    _tileImages[idx].color = TileHiddenCol;
                    SetAnchoredRect(tGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(cx - tileSize * 0.5f, cy - tileSize * 0.5f),
                        new Vector2(cx + tileSize * 0.5f, cy + tileSize * 0.5f));

                    var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                    iconGo.transform.SetParent(tGo.transform, false);
                    _tileIcons[idx] = iconGo.GetComponent<Image>();
                    _tileIcons[idx].preserveAspect = true;
                    _tileIcons[idx].raycastTarget = false;
                    _tileIcons[idx].enabled = false;
                    StretchFull(_tileIcons[idx].rectTransform, 18f, 18f, 18f, 18f);

                    int tileIndex = idx;
                    _tileButtons[idx] = tGo.GetComponent<ShopButtonInteractable>();
                    _tileButtons[idx].Configure("[LMB / E] Reveal Tile", () => controller?.RequestRevealTile(tileIndex));
                }
            }

            // Right control sidebar
            var sidePanel = CreatePanel("ControlPanel", rootPanel.transform, PanelBg);
            SetAnchoredRect(sidePanel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(910f, 44f), new Vector2(-36f, -130f));

            var title = CreateText("TitleText", sidePanel.transform, "NORTH POLE MINES", 46, FontStyles.Bold, TextAlignmentOptions.Center, GoldAccent);
            SetAnchoredRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -90f), new Vector2(-20f, -20f));

            _multiplierText = CreateText("MultText", sidePanel.transform, "Next Gem: 1.09x", 34, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            SetAnchoredRect(_multiplierText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -170f), new Vector2(-20f, -100f));

            // Wager row
            var wagerLabel = CreateText("WagerLabel", sidePanel.transform, "WAGER (PMC)", 28, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.75f, 0.82f, 0.90f, 1f));
            SetAnchoredRect(wagerLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -230f), new Vector2(-20f, -190f));

            float[] betX = { -190f, 0f, 190f };
            for (int i = 0; i < 3; i++)
            {
                int amt = BetOptions[i];
                var bGo = new GameObject($"Bet_{amt}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopButtonInteractable));
                bGo.transform.SetParent(sidePanel.transform, false);
                _betImages[i] = bGo.GetComponent<Image>();
                SetAnchoredRect(bGo.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(betX[i] - 85f, -335f), new Vector2(betX[i] + 85f, -240f));

                var lbl = CreateText("Label", bGo.transform, $"{amt}", 36, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
                StretchFull(lbl.rectTransform, 6f, 6f, 6f, 6f);
                _betButtons[i] = bGo.GetComponent<ShopButtonInteractable>();
                _betButtons[i].Configure($"[LMB / E] Bet {amt} PMC", () => controller?.RequestSelectBet(amt));
            }

            // Mines count row (- / Mines: N / +)
            var mMinusGo = new GameObject("MinesMinus", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopButtonInteractable));
            mMinusGo.transform.SetParent(sidePanel.transform, false);
            mMinusGo.GetComponent<Image>().color = BetIdleCol;
            SetAnchoredRect(mMinusGo.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-275f, -470f), new Vector2(-145f, -375f));
            var minusLbl = CreateText("Label", mMinusGo.transform, "-", 50, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            StretchFull(minusLbl.rectTransform, 0f, 0f, 0f, 0f);
            _minesMinusBtn = mMinusGo.GetComponent<ShopButtonInteractable>();
            _minesMinusBtn.Configure("[LMB / E] Fewer Mines", () => controller?.RequestAdjustMines(-1));

            _minesCountText = CreateText("MinesCount", sidePanel.transform, "Mines: 3", 38, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            SetAnchoredRect(_minesCountText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-135f, -470f), new Vector2(135f, -375f));

            var mPlusGo = new GameObject("MinesPlus", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopButtonInteractable));
            mPlusGo.transform.SetParent(sidePanel.transform, false);
            mPlusGo.GetComponent<Image>().color = BetIdleCol;
            SetAnchoredRect(mPlusGo.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(145f, -470f), new Vector2(275f, -375f));
            var plusLbl = CreateText("Label", mPlusGo.transform, "+", 50, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            StretchFull(plusLbl.rectTransform, 0f, 0f, 0f, 0f);
            _minesPlusBtn = mPlusGo.GetComponent<ShopButtonInteractable>();
            _minesPlusBtn.Configure("[LMB / E] More Mines", () => controller?.RequestAdjustMines(1));

            // Status
            _statusText = CreateText("StatusText", sidePanel.transform, "Pick wager & mines, then START!", 30, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.85f, 0.90f, 0.96f, 1f));
            SetAnchoredRect(_statusText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 195f), new Vector2(-20f, 340f));

            // Main action button
            var actGo = new GameObject("ActionButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopButtonInteractable));
            actGo.transform.SetParent(sidePanel.transform, false);
            _actionImage = actGo.GetComponent<Image>();
            SetAnchoredRect(actGo.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(32f, 36f), new Vector2(-32f, 168f));

            _actionLabel = CreateText("Label", actGo.transform, "START  (20 PMC)", 42, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            StretchFull(_actionLabel.rectTransform, 10f, 8f, 10f, 8f);
            _actionButton = actGo.GetComponent<ShopButtonInteractable>();
            _actionButton.Configure("[LMB / E] Start Mines", HandleActionClicked);

            LayoutRebuilder.ForceRebuildLayoutImmediate(rootPanel.rectTransform);
            for (int i = 0; i < DigitalMinesMachineController.GridSize; i++)
                _tileButtons[i].SyncColliderSize();
            for (int i = 0; i < 3; i++)
                _betButtons[i].SyncColliderSize();
            _minesMinusBtn.SyncColliderSize();
            _minesPlusBtn.SyncColliderSize();
            _actionButton.SyncColliderSize();
        }

        private void HandleActionClicked()
        {
            if (controller == null)
                return;

            if (controller.CurrentPhase == DigitalMinesMachineController.MinesPhase.Waiting)
                controller.RequestStartRound();
            else
                controller.RequestCashOut();
        }

        private static Image CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private TMP_Text CreateText(string name, Transform parent, string text, float size, FontStyles style, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (fontAsset != null)
                tmp.font = fontAsset;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SetAnchoredRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
