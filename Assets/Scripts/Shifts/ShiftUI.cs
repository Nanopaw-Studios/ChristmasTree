using ChristmasTree.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Shifts
{
    public class ShiftUI : MonoBehaviour
    {
        public static ShiftUI Instance { get; private set; }

        private Text _clockText;
        private Text _phaseText;
        private GameObject _bannerPanel;
        private Text _bannerTitleText;
        private Text _bannerSubText;
        private Image _fatigueFill;
        private Text _fatigueText;
        private Text _exhaustedWarningText;
        private Image _fadeOverlay;
        private Image _introBlackOverlay;
        private Image _fatigueVignette;

        private PlayerSleepController _localSleeper;
        private PlayerFatigue _localFatigue;
        private float _wakeBannerTimer;
        private float _lockNoticeTimer;
        private float _fadeAlpha;
        private float _targetFadeAlpha;
        private float _introBlackHoldTimer;
        private float _introBlackFadeDuration = 1.8f;
        private float _introBlackAlpha;
        private float _passOutFadeRate = 0.5f;
        private Texture2D _vignetteTex;
        private Sprite _vignetteSprite;
        private CanvasGroup _bannerGroup;
        private float _bannerAlpha;
        private int _lastClockShift = -1;
        private string _lastClockTime;
        private ShiftPhase _lastClockPhase = (ShiftPhase)255;
        private int _lastBedtimeSec = -1;

        private void Awake()
        {
            Instance = this;
            BuildUI();
        }

        private void Start()
        {
            if (ShiftManager.Instance != null)
            {
                ShiftManager.Instance.OnWakeUpTriggered += HandleWakeUp;
                ShiftManager.Instance.OnQuartersLockChanged += HandleLockChanged;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (_vignetteSprite != null)
                Destroy(_vignetteSprite);
            if (_vignetteTex != null)
                Destroy(_vignetteTex);
            if (ShiftManager.Instance != null)
            {
                ShiftManager.Instance.OnWakeUpTriggered -= HandleWakeUp;
                ShiftManager.Instance.OnQuartersLockChanged -= HandleLockChanged;
            }
        }

        public void BeginPassOutFadeToBlack(float duration = 2.2f)
        {
            _passOutFadeRate = 1f / Mathf.Max(0.2f, duration);
            _targetFadeAlpha = 1f;
        }

        public void BeginIntroBlackout(float holdDuration = 0.65f, float fadeDuration = 1.8f)
        {
            _introBlackHoldTimer = Mathf.Max(0f, holdDuration);
            _introBlackFadeDuration = Mathf.Max(0.1f, fadeDuration);
            _introBlackAlpha = 1f;
            if (_introBlackOverlay != null)
            {
                _introBlackOverlay.transform.SetAsLastSibling();
                _introBlackOverlay.color = new Color(0f, 0f, 0f, 1f);
            }
        }

        private void HandleWakeUp(int newShift)
        {
            _wakeBannerTimer = 4.0f;
            _fadeAlpha = 0.85f;
            _targetFadeAlpha = 0f;
        }

        private void HandleLockChanged(bool locked)
        {
            if (locked)
                _lockNoticeTimer = 3.5f;
        }

        private void Update()
        {
            RefreshLocalPlayerRefs();
            UpdateClockAndPhase();
            UpdateBanner();
            UpdateFatigueHud();
            UpdateFadeAndVignette();
        }

        private void RefreshLocalPlayerRefs()
        {
            if (_localSleeper != null && _localSleeper.gameObject.activeInHierarchy)
                return;

            var sleepers = FindObjectsByType<PlayerSleepController>();
            for (int i = 0; i < sleepers.Length; i++)
            {
                PlayerSleepController s = sleepers[i];
                if (s != null && (!s.IsSpawned || s.IsOwner))
                {
                    _localSleeper = s;
                    _localFatigue = s.GetComponent<PlayerFatigue>();
                    break;
                }
            }
        }

        private void UpdateClockAndPhase()
        {
            ShiftManager sm = ShiftManager.Instance;
            if (sm == null || _clockText == null || _phaseText == null)
                return;

            int shift = sm.ShiftNumber;
            string formattedTime = sm.FormattedTime;
            if (shift != _lastClockShift || formattedTime != _lastClockTime)
            {
                _lastClockShift = shift;
                _lastClockTime = formattedTime;
                _clockText.text = $"SHIFT {shift}   |   {formattedTime}";
            }

            ShiftPhase phase = sm.Phase;
            int bedtimeSec = phase == ShiftPhase.BedtimeWarning ? Mathf.CeilToInt(Mathf.Max(0f, sm.CountdownRemaining)) : -1;
            if (phase == _lastClockPhase && bedtimeSec == _lastBedtimeSec)
                return;

            _lastClockPhase = phase;
            _lastBedtimeSec = bedtimeSec;
            switch (phase)
            {
                case ShiftPhase.Working:
                    _phaseText.text = "WORKING SHIFT";
                    _phaseText.color = EvergreenUITheme.Rail;
                    break;
                case ShiftPhase.BedtimeWarning:
                    _phaseText.text = $"BEDTIME IN {sm.FormattedCountdown}";
                    _phaseText.color = new Color(1f, 0.82f, 0.25f, 1f);
                    break;
                case ShiftPhase.Sleeping:
                    _phaseText.text = sm.QuartersLocked ? "QUARTERS LOCKED — SLEEPING PERIOD" : "SLEEPING PERIOD";
                    _phaseText.color = new Color(1f, 0.45f, 0.38f, 1f);
                    break;
                case ShiftPhase.WakingUp:
                    _phaseText.text = "SHIFT RESET";
                    _phaseText.color = new Color(0.45f, 1f, 0.55f, 1f);
                    break;
            }
        }

        private void UpdateBanner()
        {
            if (_bannerPanel == null)
                return;

            if (_bannerGroup == null)
            {
                _bannerGroup = _bannerPanel.GetComponent<CanvasGroup>();
                if (_bannerGroup == null)
                    _bannerGroup = _bannerPanel.AddComponent<CanvasGroup>();
            }

            if (_wakeBannerTimer > 0f)
                _wakeBannerTimer -= Time.deltaTime;
            if (_lockNoticeTimer > 0f)
                _lockNoticeTimer -= Time.deltaTime;

            ShiftManager sm = ShiftManager.Instance;
            bool isSleeping = _localSleeper != null && _localSleeper.IsPlayerSleeping;
            bool show = false;

            if (isSleeping)
            {
                show = true;
                if (_localSleeper.HasPassedOut)
                {
                    _bannerTitleText.text = "PASSED OUT FROM EXHAUSTION";
                    _bannerTitleText.color = new Color(1f, 0.45f, 0.38f, 1f);
                    _bannerSubText.text = "Waking up the next morning...";
                }
                else
                {
                    _bannerTitleText.text = "SLEEPING...";
                    _bannerTitleText.color = new Color(0.75f, 0.90f, 1f, 1f);
                    _bannerSubText.text = sm != null ? $"Waking up at 12:00 AM ({sm.FormattedTime})" : "Resting until midnight...";
                }
            }
            else if (_wakeBannerTimer > 0f)
            {
                show = true;
                _bannerTitleText.text = "GOOD MORNING! TIME TO GET BACK TO WORK.";
                _bannerTitleText.color = new Color(0.45f, 1f, 0.55f, 1f);
                _bannerSubText.text = sm != null ? $"Shift {sm.ShiftNumber} Started" : string.Empty;
            }
            else if (sm != null && sm.Phase == ShiftPhase.BedtimeWarning)
            {
                show = true;
                _bannerTitleText.text = "SHIFT OVER! GET SOME SLEEP!";
                _bannerTitleText.color = new Color(1f, 0.82f, 0.25f, 1f);
                _bannerSubText.text = $"BEDTIME IN {sm.FormattedCountdown} — Return to quarters & interact with your bed";
            }
            else if (_lockNoticeTimer > 0f || (sm != null && sm.QuartersLocked))
            {
                show = true;
                _bannerTitleText.text = "QUARTERS LOCKED";
                _bannerTitleText.color = new Color(1f, 0.35f, 0.30f, 1f);
                _bannerSubText.text = "Wait until 12:00 AM wake-up";
            }

            _bannerAlpha = Mathf.MoveTowards(_bannerAlpha, show ? 1f : 0f, Time.deltaTime * 6f);
            bool active = _bannerAlpha > 0.01f;
            if (_bannerPanel.activeSelf != active)
                _bannerPanel.SetActive(active);
            _bannerGroup.alpha = _bannerAlpha;
        }

        private void UpdateFatigueHud()
        {
            if (_fatigueFill == null || _fatigueText == null)
                return;

            float norm = _localFatigue != null ? _localFatigue.NormalizedFatigue : 0f;
            float val = _localFatigue != null ? _localFatigue.CurrentFatigue : 0f;
            FatigueTier tier = _localFatigue != null ? _localFatigue.CurrentTier : FatigueTier.WellRested;

            _fatigueFill.fillAmount = Mathf.Lerp(_fatigueFill.fillAmount, norm, Time.deltaTime * 10f);
            _fatigueFill.color = Color.Lerp(new Color(0.28f, 0.85f, 0.45f, 1f), new Color(0.95f, 0.25f, 0.22f, 1f), norm);

            string tierLabel = tier switch
            {
                FatigueTier.WellRested => "Well Rested",
                FatigueTier.SlightlyTired => "Slightly Tired",
                FatigueTier.Tired => "Tired",
                FatigueTier.Exhausted => "Exhausted",
                FatigueTier.MaxFatigue => "MAX FATIGUE",
                _ => "Well Rested"
            };
            _fatigueText.text = $"FATIGUE: {Mathf.RoundToInt(val)}% ({tierLabel})";

            if (_exhaustedWarningText != null)
            {
                bool showExhausted = tier >= FatigueTier.Exhausted;
                _exhaustedWarningText.gameObject.SetActive(showExhausted);
                if (showExhausted)
                    _exhaustedWarningText.text = "You're exhausted. You should get some sleep.";
            }
        }

        private void UpdateFadeAndVignette()
        {
            if (_introBlackOverlay != null && _introBlackAlpha > 0f)
            {
                if (_introBlackHoldTimer > 0f)
                {
                    _introBlackHoldTimer -= Time.unscaledDeltaTime;
                }
                else
                {
                    float fadeRate = 1f / Mathf.Max(0.1f, _introBlackFadeDuration);
                    _introBlackAlpha = Mathf.MoveTowards(_introBlackAlpha, 0f, Time.unscaledDeltaTime * fadeRate);
                }
                _introBlackOverlay.color = new Color(0f, 0f, 0f, _introBlackAlpha);
            }

            if (_fadeOverlay != null)
            {
                bool passedOut = _localSleeper != null && _localSleeper.HasPassedOut;
                bool sleeping = _localSleeper != null && _localSleeper.IsPlayerSleeping;
                float goal = sleeping ? 1.0f : _targetFadeAlpha;
                float rate = passedOut ? _passOutFadeRate : 1.4f;
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, goal, Time.deltaTime * rate);
                _fadeOverlay.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_fatigueVignette != null)
            {
                float norm = _localFatigue != null ? _localFatigue.NormalizedFatigue : 0f;
                float tightenT = Mathf.Pow(Mathf.InverseLerp(0.15f, 1.0f, norm), 1.15f);
                float pulse = norm >= 0.65f ? (0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f)) : 0f;

                float scale = Mathf.Lerp(1.80f, 0.86f, tightenT) - pulse * 0.05f;
                _fatigueVignette.rectTransform.localScale = new Vector3(scale, scale, 1f);

                float vigAlpha = tightenT * 0.92f + pulse * 0.08f;
                _fatigueVignette.color = new Color(0.03f, 0.02f, 0.05f, Mathf.Clamp01(vigAlpha));
            }
        }

        private void BuildUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var vigGo = new GameObject("FatigueVignette", typeof(RectTransform), typeof(Image));
            vigGo.transform.SetParent(transform, false);
            vigGo.transform.SetAsFirstSibling();
            var vigRt = vigGo.GetComponent<RectTransform>();
            vigRt.anchorMin = Vector2.zero;
            vigRt.anchorMax = Vector2.one;
            vigRt.offsetMin = Vector2.zero;
            vigRt.offsetMax = Vector2.zero;
            _fatigueVignette = vigGo.GetComponent<Image>();
            _fatigueVignette.raycastTarget = false;
            _fatigueVignette.sprite = CreateRadialVignetteSprite();
            _fatigueVignette.color = Color.clear;
            vigRt.localScale = new Vector3(1.80f, 1.80f, 1f);

            var fadeGo = new GameObject("SleepFadeOverlay", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(transform, false);
            fadeGo.transform.SetAsFirstSibling();
            var fadeRt = fadeGo.GetComponent<RectTransform>();
            fadeRt.anchorMin = Vector2.zero;
            fadeRt.anchorMax = Vector2.one;
            fadeRt.offsetMin = Vector2.zero;
            fadeRt.offsetMax = Vector2.zero;
            _fadeOverlay = fadeGo.GetComponent<Image>();
            _fadeOverlay.raycastTarget = false;
            _fadeOverlay.color = Color.clear;

            var clockPanel = new GameObject("ShiftClockPanel", typeof(RectTransform), typeof(Image));
            clockPanel.transform.SetParent(transform, false);
            var clockRt = clockPanel.GetComponent<RectTransform>();
            clockRt.anchorMin = new Vector2(0.5f, 1f);
            clockRt.anchorMax = new Vector2(0.5f, 1f);
            clockRt.pivot = new Vector2(0.5f, 1f);
            clockRt.anchoredPosition = new Vector2(0f, -14f);
            clockRt.sizeDelta = new Vector2(300f, 54f);
            EvergreenUITheme.StyleWoodPanel(clockPanel.GetComponent<Image>());
            EvergreenUITheme.AddTopAccentRail(clockPanel.transform);

            _clockText = CreateText(clockPanel.transform, font, "SHIFT 1   |   12:00 AM", 15, FontStyle.Bold, EvergreenUITheme.LabelActive, TextAnchor.MiddleCenter, new Vector2(0f, 10f), new Vector2(280f, 24f));
            _phaseText = CreateText(clockPanel.transform, font, "WORKING SHIFT", 11, FontStyle.Bold, EvergreenUITheme.Rail, TextAnchor.MiddleCenter, new Vector2(0f, -12f), new Vector2(280f, 18f));
            EvergreenUITheme.StyleText(_clockText, EvergreenUITheme.LabelActive);
            EvergreenUITheme.StyleText(_phaseText, EvergreenUITheme.Rail);

            _bannerPanel = new GameObject("ShiftBannerPanel", typeof(RectTransform), typeof(Image));
            _bannerPanel.transform.SetParent(transform, false);
            var banRt = _bannerPanel.GetComponent<RectTransform>();
            banRt.anchorMin = new Vector2(0.5f, 1f);
            banRt.anchorMax = new Vector2(0.5f, 1f);
            banRt.pivot = new Vector2(0.5f, 1f);
            banRt.anchoredPosition = new Vector2(0f, -74f);
            banRt.sizeDelta = new Vector2(560f, 68f);
            EvergreenUITheme.StyleWoodPanel(_bannerPanel.GetComponent<Image>());
            EvergreenUITheme.AddTopAccentRail(_bannerPanel.transform);
            _bannerTitleText = CreateText(_bannerPanel.transform, font, "SHIFT OVER! GET SOME SLEEP!", 18, FontStyle.Bold, EvergreenUITheme.Gold, TextAnchor.MiddleCenter, new Vector2(0f, 12f), new Vector2(540f, 28f));
            _bannerSubText = CreateText(_bannerPanel.transform, font, "BEDTIME IN 00:30", 13, FontStyle.Normal, EvergreenUITheme.Cream, TextAnchor.MiddleCenter, new Vector2(0f, -14f), new Vector2(540f, 22f));
            EvergreenUITheme.StyleText(_bannerTitleText, EvergreenUITheme.Gold);
            EvergreenUITheme.StyleText(_bannerSubText, EvergreenUITheme.Cream);
            _bannerPanel.SetActive(false);

            var fatPanel = new GameObject("FatiguePanel", typeof(RectTransform), typeof(Image));
            fatPanel.transform.SetParent(transform, false);
            var fatRt = fatPanel.GetComponent<RectTransform>();
            fatRt.anchorMin = new Vector2(0f, 0f);
            fatRt.anchorMax = new Vector2(0f, 0f);
            fatRt.pivot = new Vector2(0f, 0f);
            fatRt.anchoredPosition = new Vector2(18f, 18f);
            fatRt.sizeDelta = new Vector2(268f, 52f);
            EvergreenUITheme.StyleWoodPanel(fatPanel.GetComponent<Image>());
            EvergreenUITheme.AddTopAccentRail(fatPanel.transform);

            _fatigueText = CreateText(fatPanel.transform, font, "FATIGUE: 0% (Well Rested)", 12, FontStyle.Bold, EvergreenUITheme.LabelActive, TextAnchor.MiddleLeft, new Vector2(0f, 11f), new Vector2(240f, 20f));
            EvergreenUITheme.StyleText(_fatigueText, EvergreenUITheme.LabelActive);

            var barBg = new GameObject("FatigueBarBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(fatPanel.transform, false);
            var bgRt = barBg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0.5f, 0.5f);
            bgRt.anchorMax = new Vector2(0.5f, 0.5f);
            bgRt.anchoredPosition = new Vector2(0f, -10f);
            bgRt.sizeDelta = new Vector2(240f, 12f);
            barBg.GetComponent<Image>().color = EvergreenUITheme.InputBg;

            var barFillGo = new GameObject("FatigueBarFill", typeof(RectTransform), typeof(Image));
            barFillGo.transform.SetParent(barBg.transform, false);
            var fillRt = barFillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _fatigueFill = barFillGo.GetComponent<Image>();
            _fatigueFill.type = Image.Type.Filled;
            _fatigueFill.fillMethod = Image.FillMethod.Horizontal;
            _fatigueFill.fillAmount = 0f;

            _exhaustedWarningText = CreateText(transform, font, "You're exhausted. You should get some sleep.", 13, FontStyle.Bold, new Color(1f, 0.45f, 0.38f, 1f), TextAnchor.MiddleLeft, Vector2.zero, new Vector2(360f, 22f));
            var exRt = _exhaustedWarningText.rectTransform;
            exRt.anchorMin = new Vector2(0f, 0f);
            exRt.anchorMax = new Vector2(0f, 0f);
            exRt.pivot = new Vector2(0f, 0f);
            exRt.anchoredPosition = new Vector2(18f, 74f);
            _exhaustedWarningText.gameObject.SetActive(false);

            var introBlackGo = new GameObject("IntroBlackOverlay", typeof(RectTransform), typeof(Image));
            introBlackGo.transform.SetParent(transform, false);
            introBlackGo.transform.SetAsLastSibling();
            var ibRt = introBlackGo.GetComponent<RectTransform>();
            ibRt.anchorMin = Vector2.zero;
            ibRt.anchorMax = Vector2.one;
            ibRt.offsetMin = Vector2.zero;
            ibRt.offsetMax = Vector2.zero;
            _introBlackOverlay = introBlackGo.GetComponent<Image>();
            _introBlackOverlay.raycastTarget = false;
            _introBlackOverlay.color = Color.clear;
        }

        private Sprite CreateRadialVignetteSprite()
        {
            const int res = 256;
            _vignetteTex = new Texture2D(res, res, TextureFormat.RGBA32, false)
            {
                name = "FatigueVignetteTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var colors = new Color32[res * res];
            float half = (res - 1) * 0.5f;
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.SmoothStep(0.25f, 0.98f, r);
                    float a = Mathf.Pow(edge, 1.8f);
                    colors[y * res + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _vignetteTex.SetPixels32(colors);
            _vignetteTex.Apply(false, false);

            _vignetteSprite = Sprite.Create(_vignetteTex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f));
            return _vignetteSprite;
        }

        private static Text CreateText(Transform parent, Font font, string content, int size, FontStyle style, Color color, TextAnchor align, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            var t = go.GetComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }
    }
}
