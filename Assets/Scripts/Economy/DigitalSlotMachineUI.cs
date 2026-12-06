using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Economy
{
    public class DigitalSlotMachineUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DigitalSlotMachineController controller;
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;
        [SerializeField] private TMP_FontAsset fontAsset;

        private const int ReelCells = 4;
        private const float CellHeight = 200f;

        private TMP_Text _spinningAsText;
        private TMP_Text _balanceText;
        private TMP_Text _statusText;
        private TMP_Text _spinButtonLabel;
        private ShopButtonInteractable _spinButton;
        private Image _spinButtonImage;

        private readonly Image[] _reelFrames = new Image[3];
        private readonly Image[,] _reelCellIcons = new Image[3, ReelCells];
        private readonly RectTransform[,] _reelCellRts = new RectTransform[3, ReelCells];
        private readonly TMP_Text[] _reelLabels = new TMP_Text[3];

        private readonly int[] _finalSymbols = { 5, 4, 0 };
        private readonly float[] _reelScroll = { 5f, 4f, 0f };
        private readonly float[] _reelStartScroll = new float[3];
        private readonly float[] _reelTargetScroll = new float[3];
        private readonly bool[] _reelLocked = { true, true, true };
        private readonly int[] _lastTickIndex = { -1, -1, -1 };

        private bool _built;
        private bool _animating;
        private float _spinElapsed;
        private float _winFlashUntil;
        private int _pendingPayout;
        private string _pendingResult = string.Empty;

        private static readonly float[] ReelLockTimes = { 1.25f, 1.95f, 2.65f };
        private static readonly Color CabinetBg = new Color(0.07f, 0.09f, 0.13f, 0.96f);
        private static readonly Color HeaderBg = new Color(0.11f, 0.15f, 0.21f, 1f);
        private static readonly Color ReelBg = new Color(0.14f, 0.18f, 0.25f, 1f);
        private static readonly Color GoldAccent = new Color(0.98f, 0.80f, 0.24f, 1f);
        private static readonly Color GreenActive = new Color(0.16f, 0.68f, 0.30f, 1f);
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
            RefreshSpinButton();
            for (int i = 0; i < 3; i++)
                UpdateReelStripVisual(i);
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void ResolveReferences()
        {
            if (controller == null)
                controller = transform.parent != null ? transform.parent.GetComponentInChildren<DigitalSlotMachineController>(true) : FindAnyObjectByType<DigitalSlotMachineController>();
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
                controller.OnSpinStarted -= HandleSpinStarted;
                controller.OnSpinStarted += HandleSpinStarted;
                controller.OnSpinFinished -= HandleSpinFinished;
                controller.OnSpinFinished += HandleSpinFinished;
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
                controller.OnSpinStarted -= HandleSpinStarted;
                controller.OnSpinFinished -= HandleSpinFinished;
                controller.OnStatusMessage -= HandleStatusMessage;
            }
        }

        private void Update()
        {
            if (_animating)
            {
                _spinElapsed += Time.unscaledDeltaTime;

                for (int i = 0; i < 3; i++)
                {
                    if (_reelLocked[i])
                        continue;

                    float lockTime = ReelLockTimes[i];
                    if (_spinElapsed >= lockTime)
                    {
                        _reelLocked[i] = true;
                        _reelScroll[i] = _reelTargetScroll[i];
                        UpdateReelStripVisual(i);
                        SetReelLabel(i, _finalSymbols[i]);
                        if (ChristmasAudio.Instance != null)
                            ChristmasAudio.Instance.PlayPickup();
                    }
                    else
                    {
                        float u = Mathf.Clamp01(_spinElapsed / lockTime);
                        // Smooth ease-out with slight mechanical overshoot near lock-in
                        float eased = 1f - Mathf.Pow(1f - u, 3f);
                        if (u > 0.82f)
                        {
                            float b = (u - 0.82f) / 0.18f;
                            eased += Mathf.Sin(b * Mathf.PI) * 0.012f;
                        }
                        _reelScroll[i] = Mathf.LerpUnclamped(_reelStartScroll[i], _reelTargetScroll[i], eased);
                        UpdateReelStripVisual(i);

                        int tickIdx = Mathf.FloorToInt(_reelScroll[i]);
                        if (tickIdx != _lastTickIndex[i])
                        {
                            _lastTickIndex[i] = tickIdx;
                            int sym = Mod(tickIdx, SlotSymbolSpriteFactory.SymbolCount);
                            SetReelLabel(i, sym);
                        }
                    }
                }

                if (_reelLocked[0] && _reelLocked[1] && _reelLocked[2])
                    _animating = false;
            }

            if (Time.unscaledTime < _winFlashUntil)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f);
                Color flashCol = Color.Lerp(ReelBg, new Color(0.55f, 0.42f, 0.08f, 1f), pulse);
                for (int i = 0; i < 3; i++)
                {
                    if (_reelFrames[i] != null)
                        _reelFrames[i].color = flashCol;
                }
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    if (_reelFrames[i] != null && _reelFrames[i].color != ReelBg)
                        _reelFrames[i].color = ReelBg;
                }
            }
        }

        private void HandleCustomerChanged(int _, string __)
        {
            RefreshHeader();
            RefreshSpinButton();
        }

        private void HandleBalanceChanged(int clientId, int _)
        {
            if (scanner != null && scanner.CustomerClientId == clientId)
            {
                RefreshHeader();
                RefreshSpinButton();
            }
        }

        private void HandleSpinStarted(int r0, int r1, int r2, int payout, string resultText, string spinnerName)
        {
            _finalSymbols[0] = r0;
            _finalSymbols[1] = r1;
            _finalSymbols[2] = r2;
            _pendingPayout = payout;
            _pendingResult = resultText;
            _spinElapsed = 0f;
            _winFlashUntil = 0f;
            _animating = true;

            int[] extraLoops = { 18, 28, 38 };
            for (int i = 0; i < 3; i++)
            {
                _reelLocked[i] = false;
                _reelStartScroll[i] = _reelScroll[i];
                int baseInt = Mathf.FloorToInt(_reelScroll[i]);
                int targetInt = baseInt + extraLoops[i];
                int curMod = Mod(targetInt, SlotSymbolSpriteFactory.SymbolCount);
                int delta = Mod(_finalSymbols[i] - curMod, SlotSymbolSpriteFactory.SymbolCount);
                _reelTargetScroll[i] = targetInt + delta;
                _lastTickIndex[i] = baseInt;
            }

            if (_statusText != null)
            {
                _statusText.color = GoldAccent;
                _statusText.text = $"SPINNING FOR {spinnerName.ToUpperInvariant()}...";
            }
            RefreshHeader();
            RefreshSpinButton();
        }

        private void HandleSpinFinished(int payout, string resultText)
        {
            _animating = false;
            for (int i = 0; i < 3; i++)
            {
                _reelLocked[i] = true;
                _reelScroll[i] = _reelTargetScroll[i];
                UpdateReelStripVisual(i);
                SetReelLabel(i, _finalSymbols[i]);
            }

            if (_statusText != null)
            {
                _statusText.text = string.IsNullOrEmpty(resultText) ? _pendingResult : resultText;
                _statusText.color = payout > 0 ? new Color(0.35f, 1f, 0.48f, 1f) : new Color(0.85f, 0.88f, 0.94f, 1f);
            }

            if (payout > 0)
            {
                _winFlashUntil = Time.unscaledTime + 2.0f;
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayWakeUpChime();
            }

            RefreshHeader();
            RefreshSpinButton();
        }

        private void HandleStatusMessage(string message)
        {
            if (_statusText != null)
            {
                _statusText.color = new Color(1f, 0.45f, 0.40f, 1f);
                _statusText.text = message;
            }
        }

        private void RefreshHeader()
        {
            bool hasCustomer = scanner != null && scanner.HasActiveCustomer;
            string name = hasCustomer
                ? (string.IsNullOrEmpty(scanner.CustomerName) ? $"Elf {scanner.CustomerClientId}" : scanner.CustomerName)
                : "None — Scan Badge";

            if (_spinningAsText != null)
                _spinningAsText.text = $"Spinning as: {name}";

            int bal = (hasCustomer && currency != null) ? currency.GetBalance(scanner.CustomerClientId) : 0;
            if (_balanceText != null)
                _balanceText.text = hasCustomer ? $"Balance: {bal} PMC" : "Balance: -- PMC";
        }

        private void RefreshSpinButton()
        {
            if (_spinButton == null)
                return;

            int cost = controller != null ? controller.SpinCostPmc : 20;
            bool spinning = _animating || (controller != null && controller.IsSpinning.Value);
            bool hasCustomer = scanner != null && scanner.HasActiveCustomer;
            int bal = (hasCustomer && currency != null) ? currency.GetBalance(scanner.CustomerClientId) : 0;
            bool canSpin = !spinning && hasCustomer && bal >= cost;

            _spinButton.SetInteractable(canSpin);
            _spinButton.SetPrompt(canSpin ? $"[LMB / E] Spin ({cost} PMC)" : (spinning ? "Spinning..." : "Scan Badge / Need 20 PMC"));

            if (_spinButtonImage != null)
                _spinButtonImage.color = canSpin ? GreenActive : ButtonDisabled;
            if (_spinButtonLabel != null)
                _spinButtonLabel.text = spinning ? "SPINNING..." : $"SPIN  ({cost} PMC)";
        }

        private void UpdateReelStripVisual(int reelIndex)
        {
            float scroll = _reelScroll[reelIndex];
            int centerIdx = Mathf.FloorToInt(scroll);
            float frac = scroll - centerIdx;

            for (int c = 0; c < ReelCells; c++)
            {
                int offsetFromCenter = c - 1; // -1 (below), 0 (center), +1 (above), +2 (top buffer)
                int symIdx = Mod(centerIdx + offsetFromCenter, SlotSymbolSpriteFactory.SymbolCount);
                float yPos = (offsetFromCenter - frac) * CellHeight;

                if (_reelCellRts[reelIndex, c] != null)
                    _reelCellRts[reelIndex, c].anchoredPosition = new Vector2(0f, yPos);

                if (_reelCellIcons[reelIndex, c] != null)
                {
                    _reelCellIcons[reelIndex, c].sprite = SlotSymbolSpriteFactory.GetSymbolSprite(symIdx);
                    float distFromCenter = Mathf.Abs(offsetFromCenter - frac);
                    float alpha = Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(distFromCenter));
                    _reelCellIcons[reelIndex, c].color = new Color(1f, 1f, 1f, alpha);
                }
            }
        }

        private void SetReelLabel(int reelIndex, int symbolIndex)
        {
            if (_reelLabels[reelIndex] != null && symbolIndex >= 0 && symbolIndex < DigitalSlotMachineController.SymbolNames.Length)
                _reelLabels[reelIndex].text = DigitalSlotMachineController.SymbolNames[symbolIndex];
        }

        private static int Mod(int x, int m)
        {
            int r = x % m;
            return r < 0 ? r + m : r;
        }

        private void BuildUiIfNeeded()
        {
            if (_built)
                return;
            _built = true;

            var placeholder = transform.Find("Text (TMP)");
            if (placeholder != null)
                placeholder.gameObject.SetActive(false);

            var rootPanel = CreatePanel("SlotCabinetRoot", transform, CabinetBg);
            StretchFull(rootPanel.rectTransform, 0f, 0f, 0f, 0f);

            var topBar = CreatePanel("TopBar", rootPanel.transform, HeaderBg);
            SetAnchoredRect(topBar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -110f), new Vector2(0f, 0f));

            _spinningAsText = CreateText("SpinningAsText", topBar.transform, "Spinning as: None — Scan Badge", 42, FontStyles.Bold, TextAlignmentOptions.Left, Color.white);
            SetAnchoredRect(_spinningAsText.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 1f), new Vector2(36f, 8f), new Vector2(-10f, -8f));

            _balanceText = CreateText("BalanceText", topBar.transform, "Balance: -- PMC", 42, FontStyles.Bold, TextAlignmentOptions.Right, GoldAccent);
            SetAnchoredRect(_balanceText.rectTransform, new Vector2(0.62f, 0f), new Vector2(1f, 1f), new Vector2(10f, 8f), new Vector2(-36f, -8f));

            var title = CreateText("TitleText", rootPanel.transform, "NORTH POLE SLOTS", 54, FontStyles.Bold, TextAlignmentOptions.Center, GoldAccent);
            SetAnchoredRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -195f), new Vector2(-40f, -120f));

            var reelsContainer = new GameObject("Reels", typeof(RectTransform));
            reelsContainer.transform.SetParent(rootPanel.transform, false);
            var reelsRt = reelsContainer.GetComponent<RectTransform>();
            SetAnchoredRect(reelsRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-570f, -135f), new Vector2(570f, 225f));

            float[] reelX = { -380f, 0f, 380f };
            for (int i = 0; i < 3; i++)
            {
                var frame = CreatePanel($"Reel_{i}", reelsContainer.transform, ReelBg);
                SetAnchoredRect(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(reelX[i] - 165f, -170f), new Vector2(reelX[i] + 165f, 170f));
                _reelFrames[i] = frame;

                // Masked drum window
                var drumWindow = new GameObject("DrumWindow", typeof(RectTransform), typeof(RectMask2D));
                drumWindow.transform.SetParent(frame.transform, false);
                var dwRt = drumWindow.GetComponent<RectTransform>();
                StretchFull(dwRt, 10f, 52f, 10f, 10f);

                for (int c = 0; c < ReelCells; c++)
                {
                    var cellGo = new GameObject($"Cell_{c}", typeof(RectTransform), typeof(Image));
                    cellGo.transform.SetParent(drumWindow.transform, false);
                    var cellImg = cellGo.GetComponent<Image>();
                    cellImg.preserveAspect = true;
                    cellImg.raycastTarget = false;
                    var cellRt = cellGo.GetComponent<RectTransform>();
                    cellRt.anchorMin = new Vector2(0.5f, 0.5f);
                    cellRt.anchorMax = new Vector2(0.5f, 0.5f);
                    cellRt.sizeDelta = new Vector2(180f, 180f);
                    _reelCellIcons[i, c] = cellImg;
                    _reelCellRts[i, c] = cellRt;
                }

                // Top & bottom drum shadow bars
                var topShadow = CreatePanel("TopShadow", drumWindow.transform, new Color(0.04f, 0.06f, 0.09f, 0.65f));
                SetAnchoredRect(topShadow.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -42f), new Vector2(0f, 0f));

                var botShadow = CreatePanel("BotShadow", drumWindow.transform, new Color(0.04f, 0.06f, 0.09f, 0.65f));
                SetAnchoredRect(botShadow.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 42f));

                var lbl = CreateText("Label", frame.transform, "Symbol", 28, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.85f, 0.90f, 0.96f, 1f));
                SetAnchoredRect(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(10f, 8f), new Vector2(-10f, 48f));
                _reelLabels[i] = lbl;

                UpdateReelStripVisual(i);
                SetReelLabel(i, _finalSymbols[i]);
            }

            // Payline bar across reels
            var payline = CreatePanel("Payline", reelsContainer.transform, new Color(0.95f, 0.20f, 0.22f, 0.78f));
            SetAnchoredRect(payline.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 14f), new Vector2(18f, 22f));

            var legendGo = new GameObject("PayoutStrip", typeof(RectTransform));
            legendGo.transform.SetParent(rootPanel.transform, false);
            var legendRt = legendGo.GetComponent<RectTransform>();
            SetAnchoredRect(legendRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-690f, 260f), new Vector2(690f, 345f));

            float slotW = 225f;
            for (int s = 0; s < SlotSymbolSpriteFactory.SymbolCount; s++)
            {
                float cx = -562.5f + s * slotW;
                var chip = CreatePanel($"Payout_{s}", legendGo.transform, new Color(0.11f, 0.14f, 0.20f, 0.95f));
                SetAnchoredRect(chip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(cx - 105f, -38f), new Vector2(cx + 105f, 38f));

                var miniIcon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                miniIcon.transform.SetParent(chip.transform, false);
                miniIcon.sprite = SlotSymbolSpriteFactory.GetSymbolSprite(s);
                miniIcon.preserveAspect = true;
                SetAnchoredRect(miniIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, -28f), new Vector2(66f, 28f));

                int win = DigitalSlotMachineController.SymbolThreeMatchPayouts[s];
                var txt = CreateText("Pay", chip.transform, $"3x = {win}", 28, FontStyles.Bold, TextAlignmentOptions.Left, s == 5 ? GoldAccent : Color.white);
                SetAnchoredRect(txt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(72f, 4f), new Vector2(-8f, -4f));
            }

            _statusText = CreateText("StatusText", rootPanel.transform, "Scan your badge, then press SPIN!", 38, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.85f, 0.90f, 0.96f, 1f));
            SetAnchoredRect(_statusText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(40f, 185f), new Vector2(-40f, 250f));

            var btnGo = new GameObject("SpinButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopButtonInteractable));
            btnGo.transform.SetParent(rootPanel.transform, false);
            _spinButtonImage = btnGo.GetComponent<Image>();
            _spinButtonImage.color = GreenActive;
            var btnRt = btnGo.GetComponent<RectTransform>();
            SetAnchoredRect(btnRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-260f, 42f), new Vector2(260f, 168f));

            _spinButtonLabel = CreateText("Label", btnGo.transform, "SPIN  (20 PMC)", 46, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            StretchFull(_spinButtonLabel.rectTransform, 12f, 8f, 12f, 8f);

            LayoutRebuilder.ForceRebuildLayoutImmediate(rootPanel.rectTransform);
            _spinButton = btnGo.GetComponent<ShopButtonInteractable>();
            _spinButton.Configure("[LMB / E] Spin (20 PMC)", () => controller?.RequestSpin());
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
