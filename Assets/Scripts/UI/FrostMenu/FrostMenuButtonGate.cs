using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.UI.FrostMenu
{
    public class FrostMenuButtonGate : MonoBehaviour
    {
        private class TrackedButton
        {
            public Button Button;
            public RectTransform Rect;
            public Graphic TargetGraphic;
            public Color OriginalNormalColor;
            public float CustomThreshold;
            public bool RequiresFrostClear;
            public bool IsRevealed;
            public bool HookedClick;
        }

        [Header("Threshold")]
        [SerializeField] private bool gateConfirmationButtonsOnly = true;
        [Range(0.05f, 0.90f)] [SerializeField] private float clearThreshold = 0.38f;
        [SerializeField] private Color revealedHighlightTint = new Color(0.84f, 0.96f, 1.0f, 1.0f);

        private readonly List<TrackedButton> _tracked = new List<TrackedButton>();
        private readonly HashSet<Button> _seenButtons = new HashSet<Button>();
        private Canvas _targetCanvas;
        private Camera _uiCamera;
        private float _nextRescanTime;
        private int _lastEvaluatedMaskVersion = -1;

        public event Action<Vector2> OnButtonRevealed;
        public event Action<Vector2> OnRevealedButtonClicked;
        public event Action<RectTransform> OnButtonDiscovered;

        public float ClearThreshold => clearThreshold;
        public int TrackedCount => _tracked.Count;
        public Camera UiCamera => _uiCamera;

        public void GetActiveButtonRects(List<RectTransform> results)
        {
            results.Clear();
            for (int i = 0; i < _tracked.Count; i++)
            {
                TrackedButton tb = _tracked[i];
                if (tb.Button != null && tb.Rect != null && tb.Button.gameObject.activeInHierarchy)
                {
                    if (!gateConfirmationButtonsOnly || tb.RequiresFrostClear)
                        results.Add(tb.Rect);
                }
            }
        }

        public bool HasActiveGatedButtons()
        {
            for (int i = 0; i < _tracked.Count; i++)
            {
                TrackedButton tb = _tracked[i];
                if (tb.Button != null && tb.Button.gameObject.activeInHierarchy && tb.RequiresFrostClear && !tb.IsRevealed)
                    return true;
            }
            return false;
        }

        public void Initialize(Canvas targetMenuCanvas)
        {
            _targetCanvas = targetMenuCanvas;
            _uiCamera = _targetCanvas != null && _targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _targetCanvas.worldCamera
                : null;
            DiscoverButtons();
        }

        private void OnDestroy()
        {
            RestoreAllButtons();
        }

        public void RestoreAllButtons()
        {
            for (int i = 0; i < _tracked.Count; i++)
            {
                TrackedButton tb = _tracked[i];
                if (tb.Button == null)
                    continue;
                tb.Button.interactable = true;
                var colors = tb.Button.colors;
                colors.normalColor = tb.OriginalNormalColor;
                tb.Button.colors = colors;
            }
        }

        public void DiscoverButtons()
        {
            if (_targetCanvas == null)
                return;

            var buttons = _targetCanvas.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null || _seenButtons.Contains(btn))
                    continue;

                _seenButtons.Add(btn);
                bool requiresGate = !gateConfirmationButtonsOnly;
                var tb = new TrackedButton
                {
                    Button = btn,
                    Rect = btn.transform as RectTransform,
                    TargetGraphic = btn.targetGraphic,
                    OriginalNormalColor = btn.colors.normalColor,
                    CustomThreshold = -1f,
                    RequiresFrostClear = requiresGate,
                    IsRevealed = !requiresGate,
                    HookedClick = false
                };

                btn.interactable = !requiresGate;
                HookButtonClick(tb);
                _tracked.Add(tb);
                OnButtonDiscovered?.Invoke(tb.Rect);
            }
        }

        private void HookButtonClick(TrackedButton tb)
        {
            if (tb.HookedClick || tb.Button == null)
                return;

            tb.HookedClick = true;
            tb.Button.onClick.AddListener(() =>
            {
                if (!tb.IsRevealed || tb.Rect == null)
                    return;
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(_uiCamera, tb.Rect.position);
                OnRevealedButtonClicked?.Invoke(sp);
            });
        }

        public void RegisterHeavyFrostButton(Button btn, float customThreshold = 0.60f)
        {
            if (btn == null)
                return;

            DiscoverButtons();
            for (int i = 0; i < _tracked.Count; i++)
            {
                if (_tracked[i].Button == btn)
                {
                    _tracked[i].RequiresFrostClear = true;
                    _tracked[i].CustomThreshold = Mathf.Clamp(customThreshold, 0.05f, 0.95f);
                    _tracked[i].IsRevealed = false;
                    btn.interactable = false;
                    break;
                }
            }
        }

        public void ResetRevealStates()
        {
            for (int i = 0; i < _tracked.Count; i++)
            {
                if (_tracked[i].Button == null)
                    continue;
                bool requiresGate = !gateConfirmationButtonsOnly || _tracked[i].RequiresFrostClear;
                _tracked[i].IsRevealed = !requiresGate;
                _tracked[i].Button.interactable = !requiresGate;
            }
        }

        public void EvaluateButtons(FrostMaskController mask, bool force = false)
        {
            if (mask == null)
                return;

            if (Time.unscaledTime >= _nextRescanTime)
            {
                _nextRescanTime = Time.unscaledTime + 0.5f;
                DiscoverButtons();
            }

            if (!force && _lastEvaluatedMaskVersion == mask.Version)
                return;

            _lastEvaluatedMaskVersion = mask.Version;

            for (int i = 0; i < _tracked.Count; i++)
            {
                TrackedButton tb = _tracked[i];
                if (tb.Button == null || tb.Rect == null || !tb.Button.gameObject.activeInHierarchy)
                    continue;

                if (gateConfirmationButtonsOnly && !tb.RequiresFrostClear)
                {
                    if (!tb.IsRevealed) tb.IsRevealed = true;
                    if (!tb.Button.interactable) tb.Button.interactable = true;
                    continue;
                }

                float cleared = mask.GetRectClearRatio(tb.Rect, _uiCamera);
                float threshold = tb.CustomThreshold > 0f ? tb.CustomThreshold : clearThreshold;
                bool shouldReveal = cleared >= threshold;

                if (shouldReveal != tb.IsRevealed)
                {
                    tb.IsRevealed = shouldReveal;
                    tb.Button.interactable = shouldReveal;

                    if (tb.Button.GetComponent<MenuButtonFX>() == null)
                    {
                        var colors = tb.Button.colors;
                        colors.normalColor = shouldReveal ? revealedHighlightTint : tb.OriginalNormalColor;
                        tb.Button.colors = colors;
                    }

                    if (shouldReveal)
                    {
                        Vector2 sp = RectTransformUtility.WorldToScreenPoint(_uiCamera, tb.Rect.position);
                        OnButtonRevealed?.Invoke(sp);
                    }
                }
                else if (!tb.IsRevealed && tb.Button.interactable)
                {
                    tb.Button.interactable = false;
                }
            }
        }

        public bool IsPointOverRevealedButton(Vector2 screenPos)
        {
            for (int i = 0; i < _tracked.Count; i++)
            {
                TrackedButton tb = _tracked[i];
                if (!tb.IsRevealed || tb.Button == null || tb.Rect == null || !tb.Button.gameObject.activeInHierarchy)
                    continue;

                if (RectTransformUtility.RectangleContainsScreenPoint(tb.Rect, screenPos, _uiCamera))
                    return true;
            }
            return false;
        }

        public bool TryGetButtonCenterScreenPos(string buttonNameContains, out Vector2 screenPos)
        {
            screenPos = Vector2.zero;
            for (int i = 0; i < _tracked.Count; i++)
            {
                TrackedButton tb = _tracked[i];
                if (tb.Button == null || tb.Rect == null)
                    continue;
                if (tb.Button.name.IndexOf(buttonNameContains, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    screenPos = RectTransformUtility.WorldToScreenPoint(_uiCamera, tb.Rect.position);
                    return true;
                }
            }
            return false;
        }
    }
}
