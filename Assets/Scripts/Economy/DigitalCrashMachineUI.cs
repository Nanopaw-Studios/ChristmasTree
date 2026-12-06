using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Economy
{
    public class DigitalCrashMachineUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DigitalCrashMachineController controller;
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;
        [SerializeField] private TMP_FontAsset fontAsset;

        private static readonly int[] BetOptions = { 20, 50, 100 };

        private TMP_Text _playingAsText;
        private TMP_Text _balanceText;
        private TMP_Text _multiplierText;
        private TMP_Text _statusText;
        private TMP_Text _feedText;
        private TMP_Text _historyText;
        private TMP_Text _actionLabel;

        private RawImage _chartImage;
        private Texture2D _chartTex;
        private Color[] _chartBuffer;
        private RectTransform _rocketRt;
        private Image _rocketImage;

        private readonly ShopButtonInteractable[] _betButtons = new ShopButtonInteractable[3];
        private readonly Image[] _betImages = new Image[3];
        private ShopButtonInteractable _actionButton;
        private Image _actionImage;

        private readonly List<string> _recentCrashes = new List<string>();
        private readonly List<string> _feedLines = new List<string>();

        private bool _built;
        private float _displayMult;
        private float _flightTime;
        private float _nextChartDraw;
        private bool _crashedVisual;

        private static readonly Color CabinetBg = new Color(0.06f, 0.08f, 0.12f, 0.96f);
        private static readonly Color HeaderBg = new Color(0.10f, 0.14f, 0.20f, 1f);
        private static readonly Color PanelBg = new Color(0.09f, 0.12f, 0.18f, 1f);
        private static readonly Color GoldAccent = new Color(0.98f, 0.80f, 0.24f, 1f);
        private static readonly Color GreenActive = new Color(0.16f, 0.72f, 0.34f, 1f);
        private static readonly Color CrashRed = new Color(0.95f, 0.24f, 0.22f, 1f);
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
            RefreshHeader();
            RefreshControls();
            RedrawChart(false);
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            if (_chartTex != null)
                Destroy(_chartTex);
        }

        private void ResolveReferences()
        {
            if (controller == null)
                controller = transform.parent != null ? transform.parent.GetComponentInChildren<DigitalCrashMachineController>(true) : FindAnyObjectByType<DigitalCrashMachineController>();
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
                controller.OnRoundStarted -= HandleRoundStarted;
                controller.OnRoundStarted += HandleRoundStarted;
                controller.OnPlayerCashedOut -= HandlePlayerCashedOut;
                controller.OnPlayerCashedOut += HandlePlayerCashedOut;
                controller.OnRoundCrashed -= HandleRoundCrashed;
                controller.OnRoundCrashed += HandleRoundCrashed;
                controller.OnStatusMessage -= HandleStatusMessage;
                controller.OnStatusMessage += HandleStatusMessage;
                controller.OnBetChanged -= HandleBetChanged;
                controller.OnBetChanged += HandleBetChanged;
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
                controller.OnRoundStarted -= HandleRoundStarted;
                controller.OnPlayerCashedOut -= HandlePlayerCashedOut;
                controller.OnRoundCrashed -= HandleRoundCrashed;
                controller.OnStatusMessage -= HandleStatusMessage;
                controller.OnBetChanged -= HandleBetChanged;
            }
        }

        private void HandleBetChanged(int _)
        {
            RefreshControls();
        }

        private void Update()
        {
            if (controller == null)
                return;

            var phase = controller.CurrentPhase;
            if (phase == DigitalCrashMachineController.CrashPhase.Flying)
            {
                _flightTime += Time.unscaledDeltaTime;
                _displayMult = Mathf.Lerp(_displayMult, controller.CurrentMultiplier, Time.unscaledDeltaTime * 18f);
                if (_multiplierText != null)
                {
                    _multiplierText.color = _displayMult >= 10f
                        ? GoldAccent
                        : (_displayMult >= 1f ? new Color(0.32f, 1.0f, 0.55f, 1f) : new Color(1.0f, 0.65f, 0.25f, 1f));
                    _multiplierText.text = $"{_displayMult:F2}x";
                }

                if (Time.unscaledTime >= _nextChartDraw)
                {
                    _nextChartDraw = Time.unscaledTime + 0.033f;
                    RedrawChart(false);
                }

                RefreshControls();
            }
            else if (phase == DigitalCrashMachineController.CrashPhase.Countdown)
            {
                if (_statusText != null)
                    _statusText.text = $"NEXT ROUND IN {controller.CurrentCountdown:F1}s";
                RefreshControls();
            }
            else if (_crashedVisual)
            {
                _crashedVisual = false;
                _displayMult = 0f;
                if (_rocketImage != null)
                    _rocketImage.sprite = CrashGraphicsFactory.GetRocketSprite();
                if (_multiplierText != null)
                {
                    _multiplierText.color = Color.white;
                    _multiplierText.text = "0.00x";
                }
                if (_statusText != null)
                {
                    _statusText.color = new Color(0.85f, 0.90f, 0.96f, 1f);
                    _statusText.text = "Pick bet (20 / 50 / 100) and LAUNCH!";
                }
                RedrawChart(false);
                RefreshControls();
            }
        }

        private void HandleCustomerChanged(int _, string __)
        {
            RefreshHeader();
            RefreshControls();
        }

        private void HandleBalanceChanged(int clientId, int _)
        {
            if (scanner != null && scanner.CustomerClientId == clientId)
            {
                RefreshHeader();
                RefreshControls();
            }
        }

        private void HandleRoundStarted(int bet, string playerName)
        {
            _crashedVisual = false;
            _flightTime = 0f;
            _displayMult = 0f;
            if (_rocketImage != null)
                _rocketImage.sprite = CrashGraphicsFactory.GetRocketSprite();
            if (_statusText != null)
            {
                _statusText.color = GoldAccent;
                _statusText.text = $"{playerName} launched with {bet} PMC!";
            }
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayPickup();

            RefreshHeader();
            RefreshControls();
            RedrawChart(false);
        }

        private void HandlePlayerCashedOut(string playerName, float mult, int payout, int bet)
        {
            int net = payout - bet;
            if (net > 0)
            {
                AddFeedLine($"<color=#55FF77>{playerName} cashed @ {mult:F2}x ({payout} PMC, +{net})</color>");
                if (_statusText != null)
                {
                    _statusText.color = new Color(0.35f, 1f, 0.50f, 1f);
                    _statusText.text = $"CASHED OUT @ {mult:F2}x — {payout} PMC (+{net})!";
                }
            }
            else if (net == 0)
            {
                AddFeedLine($"<color=#FFD844>{playerName} broke even @ {mult:F2}x ({payout} PMC)</color>");
                if (_statusText != null)
                {
                    _statusText.color = GoldAccent;
                    _statusText.text = $"BROKE EVEN @ {mult:F2}x ({payout} PMC)";
                }
            }
            else
            {
                AddFeedLine($"<color=#FFAA44>{playerName} bailed @ {mult:F2}x ({payout} PMC, {net})</color>");
                if (_statusText != null)
                {
                    _statusText.color = new Color(1.0f, 0.65f, 0.25f, 1f);
                    _statusText.text = $"BAILED @ {mult:F2}x — {payout} PMC ({net})";
                }
            }

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayWakeUpChime();

            RefreshHeader();
            RefreshControls();
        }

        private void HandleRoundCrashed(float crashMult, bool cashedOut, string playerName, int bet)
        {
            _crashedVisual = true;
            _displayMult = crashMult;
            if (_rocketImage != null)
                _rocketImage.sprite = CrashGraphicsFactory.GetExplosionSprite();
            if (_multiplierText != null)
            {
                _multiplierText.color = CrashRed;
                _multiplierText.text = $"CRASHED @ {crashMult:F2}x";
            }

            if (!cashedOut && !string.IsNullOrEmpty(playerName))
                AddFeedLine($"<color=#FF5555>{playerName} CRASHED @ {crashMult:F2}x (-{bet})</color>");

            AddCrashHistory(crashMult);
            RedrawChart(true);
            RefreshHeader();
            RefreshControls();
        }

        private void HandleStatusMessage(string message)
        {
            if (_statusText != null)
            {
                _statusText.color = CrashRed;
                _statusText.text = message;
            }
        }

        private void AddFeedLine(string line)
        {
            _feedLines.Insert(0, line);
            if (_feedLines.Count > 5)
                _feedLines.RemoveAt(_feedLines.Count - 1);
            if (_feedText != null)
                _feedText.text = string.Join("\n", _feedLines);
        }

        private void AddCrashHistory(float mult)
        {
            string hex = mult < 1.5f ? "#FF5555" : (mult < 3f ? "#FFBB44" : (mult < 10f ? "#55FF77" : "#FFD844"));
            _recentCrashes.Insert(0, $"<color={hex}>{mult:F2}x</color>");
            if (_recentCrashes.Count > 6)
                _recentCrashes.RemoveAt(_recentCrashes.Count - 1);
            if (_historyText != null)
                _historyText.text = "Recent:  " + string.Join("   ", _recentCrashes);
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

        private void RefreshControls()
        {
            if (controller == null)
                return;

            var phase = controller.CurrentPhase;
            int selectedBet = controller.CurrentBet;
            bool hasCustomer = scanner != null && scanner.HasActiveCustomer;
            int bal = (hasCustomer && currency != null) ? currency.GetBalance(scanner.CustomerClientId) : 0;

            bool allowBetChange = phase != DigitalCrashMachineController.CrashPhase.Flying;
            for (int i = 0; i < 3; i++)
            {
                if (_betButtons[i] == null) continue;
                bool isSel = BetOptions[i] == selectedBet;
                _betButtons[i].SetInteractable(allowBetChange);
                if (_betImages[i] != null)
                    _betImages[i].color = isSel ? BetSelectedCol : (allowBetChange ? BetIdleCol : ButtonDisabled);
            }

            if (_actionButton == null)
                return;

            if (phase == DigitalCrashMachineController.CrashPhase.Waiting)
            {
                bool canLaunch = hasCustomer && bal >= selectedBet;
                _actionButton.SetInteractable(canLaunch);
                _actionButton.SetPrompt(canLaunch ? $"[LMB / E] Launch ({selectedBet} PMC)" : "Scan Badge / Need PMC");
                if (_actionImage != null) _actionImage.color = canLaunch ? GreenActive : ButtonDisabled;
                if (_actionLabel != null) _actionLabel.text = $"LAUNCH ({selectedBet} PMC)";
            }
            else if (phase == DigitalCrashMachineController.CrashPhase.Flying)
            {
                bool canCashOut = !controller.ActivePlayerCashedOut;
                int bet = controller.ActiveRoundBet;
                int livePayout = Mathf.RoundToInt(bet * Mathf.Max(0f, controller.CurrentMultiplier));
                int liveNet = livePayout - bet;
                string netStr = liveNet > 0 ? $"+{liveNet}" : (liveNet == 0 ? "EVEN" : $"{liveNet}");

                _actionButton.SetInteractable(canCashOut);
                _actionButton.SetPrompt(canCashOut ? $"[LMB / E] CASH OUT {livePayout} ({netStr})" : "Cashed Out!");
                if (_actionImage != null)
                {
                    _actionImage.color = !canCashOut
                        ? ButtonDisabled
                        : (liveNet >= 0 ? GoldAccent : new Color(0.95f, 0.56f, 0.18f, 1f));
                }
                if (_actionLabel != null)
                {
                    _actionLabel.color = canCashOut ? new Color(0.08f, 0.08f, 0.10f, 1f) : Color.white;
                    _actionLabel.text = canCashOut ? $"CASH OUT  {livePayout} ({netStr})" : "CASHED OUT!";
                }
            }
            else
            {
                _actionButton.SetInteractable(false);
                _actionButton.SetPrompt("Next round starting...");
                if (_actionImage != null) _actionImage.color = ButtonDisabled;
                if (_actionLabel != null)
                {
                    _actionLabel.color = Color.white;
                    _actionLabel.text = "RESETTING...";
                }
            }
        }

        private void RedrawChart(bool crashed)
        {
            if (_chartTex == null || _chartBuffer == null || _chartImage == null)
                return;

            float px = controller != null && controller.CurrentPhase != DigitalCrashMachineController.CrashPhase.Waiting
                ? Mathf.Clamp01(_flightTime / 12f)
                : 0f;
            float py = Mathf.Clamp01(Mathf.Log(1f + Mathf.Max(0f, _displayMult)) / Mathf.Log(1f + 50f));
            Color lineCol = crashed ? CrashRed : (_displayMult >= 10f ? GoldAccent : new Color(0.28f, 0.96f, 0.55f, 1f));

            CrashGraphicsFactory.RenderChart(_chartTex, _chartBuffer, px, py, crashed, lineCol);

            if (_rocketRt != null)
            {
                Vector2 chartSize = _chartImage.rectTransform.rect.size;
                if (chartSize.x < 10f) chartSize = new Vector2(920f, 520f);

                float normX = (8f + px * (CrashGraphicsFactory.ChartWidth - 16f)) / CrashGraphicsFactory.ChartWidth;
                float normY = (12f + py * (CrashGraphicsFactory.ChartHeight - 24f)) / CrashGraphicsFactory.ChartHeight;

                _rocketRt.anchoredPosition = new Vector2((normX - 0.5f) * chartSize.x, (normY - 0.5f) * chartSize.y);
                float tilt = crashed ? 0f : Mathf.Lerp(10f, 52f, py);
                _rocketRt.localRotation = Quaternion.Euler(0f, 0f, tilt);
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

            var rootPanel = CreatePanel("CrashCabinetRoot", transform, CabinetBg);
            StretchFull(rootPanel.rectTransform, 0f, 0f, 0f, 0f);

            // Top bar
            var topBar = CreatePanel("TopBar", rootPanel.transform, HeaderBg);
            SetAnchoredRect(topBar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -104f), new Vector2(0f, 0f));

            _playingAsText = CreateText("SpinningAsText", topBar.transform, "Spinning as: None — Scan Badge", 40, FontStyles.Bold, TextAlignmentOptions.Left, Color.white);
            SetAnchoredRect(_playingAsText.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 1f), new Vector2(32f, 8f), new Vector2(-10f, -8f));

            _balanceText = CreateText("BalanceText", topBar.transform, "Balance: -- PMC", 40, FontStyles.Bold, TextAlignmentOptions.Right, GoldAccent);
            SetAnchoredRect(_balanceText.rectTransform, new Vector2(0.62f, 0f), new Vector2(1f, 1f), new Vector2(10f, 8f), new Vector2(-32f, -8f));

            // Recent crashes strip
            _historyText = CreateText("HistoryText", rootPanel.transform, "Recent:  --", 30, FontStyles.Bold, TextAlignmentOptions.Left, new Color(0.75f, 0.82f, 0.90f, 1f));
            SetAnchoredRect(_historyText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -162f), new Vector2(-36f, -112f));

            // Chart area (left)
            var chartPanel = CreatePanel("ChartPanel", rootPanel.transform, PanelBg);
            SetAnchoredRect(chartPanel.rectTransform, new Vector2(0f, 0f), new Vector2(0.66f, 1f), new Vector2(32f, 250f), new Vector2(-12f, -172f));

            _chartTex = CrashGraphicsFactory.CreateChartTexture();
            _chartBuffer = new Color[CrashGraphicsFactory.ChartWidth * CrashGraphicsFactory.ChartHeight];
            var chartGo = new GameObject("ChartRawImage", typeof(RectTransform), typeof(RawImage));
            chartGo.transform.SetParent(chartPanel.transform, false);
            _chartImage = chartGo.GetComponent<RawImage>();
            _chartImage.texture = _chartTex;
            _chartImage.raycastTarget = false;
            StretchFull(_chartImage.rectTransform, 10f, 10f, 10f, 10f);

            var rocketGo = new GameObject("Rocket", typeof(RectTransform), typeof(Image));
            rocketGo.transform.SetParent(_chartImage.transform, false);
            _rocketImage = rocketGo.GetComponent<Image>();
            _rocketImage.sprite = CrashGraphicsFactory.GetRocketSprite();
            _rocketImage.preserveAspect = true;
            _rocketImage.raycastTarget = false;
            _rocketRt = rocketGo.GetComponent<RectTransform>();
            _rocketRt.anchorMin = new Vector2(0.5f, 0.5f);
            _rocketRt.anchorMax = new Vector2(0.5f, 0.5f);
            _rocketRt.sizeDelta = new Vector2(96f, 96f);

            _multiplierText = CreateText("MultiplierText", chartPanel.transform, "0.00x", 92, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            SetAnchoredRect(_multiplierText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.92f), new Vector2(20f, -40f), new Vector2(-20f, 20f));

            // Live Feed panel (right)
            var feedPanel = CreatePanel("FeedPanel", rootPanel.transform, PanelBg);
            SetAnchoredRect(feedPanel.rectTransform, new Vector2(0.66f, 0f), new Vector2(1f, 1f), new Vector2(12f, 250f), new Vector2(-32f, -172f));

            var feedTitle = CreateText("FeedTitle", feedPanel.transform, "LIVE CASH-OUTS", 32, FontStyles.Bold, TextAlignmentOptions.Center, GoldAccent);
            SetAnchoredRect(feedTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -64f), new Vector2(-14f, -12f));

            _feedText = CreateText("FeedBody", feedPanel.transform, "Waiting for launch...", 26, FontStyles.Normal, TextAlignmentOptions.TopLeft, new Color(0.84f, 0.88f, 0.94f, 1f));
            SetAnchoredRect(_feedText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 18f), new Vector2(-18f, -74f));

            // Status bar
            _statusText = CreateText("StatusText", rootPanel.transform, "Pick bet (20 / 50 / 100) and LAUNCH!", 34, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.85f, 0.90f, 0.96f, 1f));
            SetAnchoredRect(_statusText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(32f, 182f), new Vector2(-32f, 238f));

            // Bottom control bar: 3 bet buttons + 1 main Launch/CashOut button
            float[] betX = { -620f, -400f, -180f };
            for (int i = 0; i < 3; i++)
            {
                int betAmt = BetOptions[i];
                var bGo = new GameObject($"Bet_{betAmt}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopButtonInteractable));
                bGo.transform.SetParent(rootPanel.transform, false);
                _betImages[i] = bGo.GetComponent<Image>();
                _betImages[i].color = i == 0 ? BetSelectedCol : BetIdleCol;
                SetAnchoredRect(bGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(betX[i] - 95f, 38f), new Vector2(betX[i] + 95f, 162f));

                var lbl = CreateText("Label", bGo.transform, $"{betAmt}\nPMC", 34, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
                StretchFull(lbl.rectTransform, 6f, 6f, 6f, 6f);
                _betButtons[i] = bGo.GetComponent<ShopButtonInteractable>();
                _betButtons[i].Configure($"[LMB / E] Bet {betAmt} PMC", () => controller?.RequestSelectBet(betAmt));
            }

            var actGo = new GameObject("ActionButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopButtonInteractable));
            actGo.transform.SetParent(rootPanel.transform, false);
            _actionImage = actGo.GetComponent<Image>();
            _actionImage.color = GreenActive;
            SetAnchoredRect(actGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-20f, 38f), new Vector2(690f, 162f));

            _actionLabel = CreateText("Label", actGo.transform, "LAUNCH (20 PMC)", 44, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            StretchFull(_actionLabel.rectTransform, 12f, 8f, 12f, 8f);

            LayoutRebuilder.ForceRebuildLayoutImmediate(rootPanel.rectTransform);
            for (int i = 0; i < 3; i++)
                _betButtons[i].SyncColliderSize();

            _actionButton = actGo.GetComponent<ShopButtonInteractable>();
            _actionButton.Configure("[LMB / E] Launch", HandleActionClicked);
        }

        private void HandleActionClicked()
        {
            if (controller == null)
                return;

            if (controller.CurrentPhase == DigitalCrashMachineController.CrashPhase.Waiting)
                controller.RequestLaunch();
            else if (controller.CurrentPhase == DigitalCrashMachineController.CrashPhase.Flying)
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
