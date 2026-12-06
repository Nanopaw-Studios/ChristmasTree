using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.UI
{
    public class RollingDigitDisplay : MonoBehaviour
    {
        [SerializeField] private TMP_Text targetText;
        [SerializeField, Min(0.02f)] private float rollDuration = 0.28f;
        [SerializeField] private AnimationCurve rollEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField, Range(0.4f, 0.9f)] private float digitWidthFactor = 0.58f;
        [SerializeField, Range(0.15f, 0.6f)] private float colonWidthFactor = 0.30f;
        [SerializeField, Range(0.8f, 1.4f)] private float slotHeightFactor = 1.05f;

        private static readonly string[] DigitStrings = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        private static readonly int[] DigitSlotMap = { 0, 1, 3, 4, 6, 7 };

        private sealed class DigitReel
        {
            public RectTransform maskRect;
            public TextMeshProUGUI currentLabel;
            public TextMeshProUGUI nextLabel;
            public char displayedChar;
            public char targetChar;
            public char queuedChar;
            public bool isAnimating;
            public float elapsed;
            public float slotHeight;
        }

        private readonly DigitReel[] _reels = new DigitReel[6];
        private readonly char[] _buffer = new char[8];
        private RectTransform _reelRoot;
        private Color _baseColor = Color.white;
        private int _activeAnimationCount;
        private bool _initialized;

        public int ActiveAnimationCount => _activeAnimationCount;

        private void Awake()
        {
            Initialize();
        }

        public void Configure(TMP_Text textTarget)
        {
            targetText = textTarget;
            if (_initialized)
                return;
            Initialize();
        }

        public void Initialize()
        {
            if (_initialized || targetText == null)
                return;

            _initialized = true;
            _baseColor = targetText.color;
            targetText.alpha = 0f;

            Transform existing = targetText.rectTransform.Find("DigitReelRoot");
            if (existing != null)
                Destroy(existing.gameObject);

            var rootGo = new GameObject("DigitReelRoot", typeof(RectTransform));
            _reelRoot = rootGo.GetComponent<RectTransform>();
            _reelRoot.SetParent(targetText.rectTransform, false);
            _reelRoot.anchorMin = Vector2.zero;
            _reelRoot.anchorMax = Vector2.one;
            _reelRoot.offsetMin = Vector2.zero;
            _reelRoot.offsetMax = Vector2.zero;
            _reelRoot.localScale = Vector3.one;

            float fontSize = targetText.fontSize;
            float digitW = fontSize * digitWidthFactor;
            float colonW = fontSize * colonWidthFactor;
            float slotH = fontSize * slotHeightFactor;
            float totalW = digitW * 6f + colonW * 2f;
            float cursorX = -totalW * 0.5f;

            int reelIdx = 0;
            for (int i = 0; i < 8; i++)
            {
                bool isColon = i == 2 || i == 5;
                float w = isColon ? colonW : digitW;
                float centerX = cursorX + w * 0.5f;
                cursorX += w;

                if (isColon)
                {
                    CreateStaticColon(i, centerX, colonW, slotH);
                    continue;
                }

                _reels[reelIdx] = CreateDigitReel(reelIdx, centerX, digitW, slotH);
                reelIdx++;
            }
        }

        public void SetTimeImmediate(int days, int hours, int minutes)
        {
            Initialize();
            if (!_initialized)
                return;

            FormatIntoBuffer(days, hours, minutes);
            targetText.SetText(_buffer, 0, 8);

            _activeAnimationCount = 0;
            for (int i = 0; i < 6; i++)
            {
                char ch = _buffer[DigitSlotMap[i]];
                DigitReel reel = _reels[i];
                reel.displayedChar = ch;
                reel.targetChar = ch;
                reel.queuedChar = ch;
                reel.isAnimating = false;
                reel.elapsed = 0f;

                reel.currentLabel.text = DigitToString(ch);
                reel.currentLabel.rectTransform.anchoredPosition = Vector2.zero;
                reel.nextLabel.rectTransform.anchoredPosition = new Vector2(0f, reel.slotHeight);
                reel.nextLabel.gameObject.SetActive(false);
            }
        }

        public void SetTime(int days, int hours, int minutes)
        {
            Initialize();
            if (!_initialized)
                return;

            FormatIntoBuffer(days, hours, minutes);
            targetText.SetText(_buffer, 0, 8);

            for (int i = 0; i < 6; i++)
            {
                char newChar = _buffer[DigitSlotMap[i]];
                DigitReel reel = _reels[i];

                if (!reel.isAnimating)
                {
                    if (newChar != reel.displayedChar)
                        StartRoll(reel, newChar);
                }
                else if (newChar != reel.targetChar)
                {
                    reel.queuedChar = newChar;
                }
            }
        }

        private void Update()
        {
            if (_activeAnimationCount <= 0)
                return;

            float dur = Mathf.Max(0.02f, rollDuration);
            float dt = Time.deltaTime;

            for (int i = 0; i < _reels.Length; i++)
            {
                DigitReel reel = _reels[i];
                if (reel == null || !reel.isAnimating)
                    continue;

                reel.elapsed += dt;
                float rawT = Mathf.Clamp01(reel.elapsed / dur);
                float easedT = rollEase != null ? rollEase.Evaluate(rawT) : rawT;

                float yCurr = Mathf.LerpUnclamped(0f, -reel.slotHeight, easedT);
                float yNext = Mathf.LerpUnclamped(reel.slotHeight, 0f, easedT);
                reel.currentLabel.rectTransform.anchoredPosition = new Vector2(0f, yCurr);
                reel.nextLabel.rectTransform.anchoredPosition = new Vector2(0f, yNext);

                if (rawT >= 1f)
                    CompleteRoll(reel);
            }
        }

        private void StartRoll(DigitReel reel, char newChar)
        {
            reel.targetChar = newChar;
            reel.queuedChar = newChar;
            reel.elapsed = 0f;
            reel.isAnimating = true;
            _activeAnimationCount++;

            reel.nextLabel.text = DigitToString(newChar);
            reel.nextLabel.rectTransform.anchoredPosition = new Vector2(0f, reel.slotHeight);
            reel.nextLabel.gameObject.SetActive(true);
            reel.currentLabel.rectTransform.anchoredPosition = Vector2.zero;
        }

        private void CompleteRoll(DigitReel reel)
        {
            // Swap references so nextLabel becomes currentLabel without reallocating text objects
            TextMeshProUGUI finished = reel.currentLabel;
            reel.currentLabel = reel.nextLabel;
            reel.nextLabel = finished;

            reel.displayedChar = reel.targetChar;
            reel.currentLabel.rectTransform.anchoredPosition = Vector2.zero;
            reel.nextLabel.rectTransform.anchoredPosition = new Vector2(0f, reel.slotHeight);
            reel.nextLabel.gameObject.SetActive(false);
            reel.isAnimating = false;
            _activeAnimationCount = Mathf.Max(0, _activeAnimationCount - 1);

            if (reel.queuedChar != reel.displayedChar)
                StartRoll(reel, reel.queuedChar);
        }

        private void FormatIntoBuffer(int days, int hours, int minutes)
        {
            days = Mathf.Clamp(days, 0, 99);
            hours = Mathf.Clamp(hours, 0, 99);
            minutes = Mathf.Clamp(minutes, 0, 99);

            _buffer[0] = (char)('0' + (days / 10));
            _buffer[1] = (char)('0' + (days % 10));
            _buffer[2] = ':';
            _buffer[3] = (char)('0' + (hours / 10));
            _buffer[4] = (char)('0' + (hours % 10));
            _buffer[5] = ':';
            _buffer[6] = (char)('0' + (minutes / 10));
            _buffer[7] = (char)('0' + (minutes % 10));
        }

        private static string DigitToString(char c)
        {
            int idx = c - '0';
            return (uint)idx < 10u ? DigitStrings[idx] : "0";
        }

        private void CreateStaticColon(int slotIndex, float centerX, float width, float height)
        {
            var go = new GameObject($"Colon_{slotIndex}", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(_reelRoot, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(centerX, 0f);

            var tmp = go.GetComponent<TextMeshProUGUI>();
            CopyTextStyle(tmp);
            tmp.text = ":";
        }

        private DigitReel CreateDigitReel(int reelIndex, float centerX, float width, float height)
        {
            var slotGo = new GameObject($"Digit_{reelIndex}", typeof(RectTransform), typeof(RectMask2D));
            var maskRt = slotGo.GetComponent<RectTransform>();
            maskRt.SetParent(_reelRoot, false);
            maskRt.anchorMin = new Vector2(0.5f, 0.5f);
            maskRt.anchorMax = new Vector2(0.5f, 0.5f);
            maskRt.pivot = new Vector2(0.5f, 0.5f);
            maskRt.sizeDelta = new Vector2(width, height);
            maskRt.anchoredPosition = new Vector2(centerX, 0f);

            TextMeshProUGUI current = CreateDigitLabel("Current", maskRt, width, height);
            TextMeshProUGUI next = CreateDigitLabel("Next", maskRt, width, height);
            next.rectTransform.anchoredPosition = new Vector2(0f, height);
            next.gameObject.SetActive(false);

            return new DigitReel
            {
                maskRect = maskRt,
                currentLabel = current,
                nextLabel = next,
                displayedChar = '0',
                targetChar = '0',
                queuedChar = '0',
                slotHeight = height
            };
        }

        private TextMeshProUGUI CreateDigitLabel(string labelName, RectTransform parent, float width, float height)
        {
            var go = new GameObject(labelName, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = Vector2.zero;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            CopyTextStyle(tmp);
            tmp.text = "0";
            return tmp;
        }

        private void CopyTextStyle(TextMeshProUGUI dst)
        {
            dst.font = targetText.font;
            dst.fontSharedMaterial = targetText.fontSharedMaterial;
            dst.fontSize = targetText.fontSize;
            dst.fontStyle = targetText.fontStyle;
            dst.color = _baseColor;
            dst.alignment = TextAlignmentOptions.Center;
            dst.textWrappingMode = TextWrappingModes.NoWrap;
            dst.overflowMode = TextOverflowModes.Overflow;
            dst.raycastTarget = false;
        }
    }
}
