using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChristmasTree.UI
{
    [RequireComponent(typeof(RectMask2D))]
    public class HoverRevealButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [Header("References")]
        [SerializeField] private RectTransform titleRect;
        [SerializeField] private RectTransform descriptionRect;
        [SerializeField] private CanvasGroup descriptionGroup;

        [Header("Animation")]
        [SerializeField] private float titleRestY = 0f;
        [SerializeField] private float titleHoveredY = 18f;
        [SerializeField] private float descriptionHiddenY = -56f;
        [SerializeField] private float descriptionVisibleY = -14f;
        [SerializeField] private float transitionSpeed = 12f;

        private bool _isHovered;
        private float _hoverT;

        private void Reset()
        {
            ResolveReferences();
        }

        private void Awake()
        {
            ResolveReferences();
            ApplyVisuals(0f);
        }

        private void OnDisable()
        {
            _isHovered = false;
            _hoverT = 0f;
            ApplyVisuals(0f);
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && Cursor.lockState != CursorLockMode.Locked && transform is RectTransform rt)
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                _isHovered = RectTransformUtility.RectangleContainsScreenPoint(rt, mouse.position.ReadValue(), cam);
            }

            float target = _isHovered ? 1f : 0f;
            if (Mathf.Approximately(_hoverT, target))
                return;

            _hoverT = Mathf.MoveTowards(_hoverT, target, Time.unscaledDeltaTime * transitionSpeed);
            float eased = Mathf.SmoothStep(0f, 1f, _hoverT);
            ApplyVisuals(eased);
        }

        public void OnPointerEnter(PointerEventData eventData) => _isHovered = true;
        public void OnPointerExit(PointerEventData eventData) => _isHovered = false;
        public void OnSelect(BaseEventData eventData) => _isHovered = true;
        public void OnDeselect(BaseEventData eventData) => _isHovered = false;

        public void SetHoveredForTest(bool hovered)
        {
            _isHovered = hovered;
        }

        private void ApplyVisuals(float t)
        {
            if (titleRect != null)
            {
                Vector2 p = titleRect.anchoredPosition;
                p.y = Mathf.Lerp(titleRestY, titleHoveredY, t);
                titleRect.anchoredPosition = p;
            }

            if (descriptionRect != null)
            {
                Vector2 p = descriptionRect.anchoredPosition;
                p.y = Mathf.Lerp(descriptionHiddenY, descriptionVisibleY, t);
                descriptionRect.anchoredPosition = p;
            }

            if (descriptionGroup != null)
                descriptionGroup.alpha = t;
        }

        private void ResolveReferences()
        {
            if (titleRect == null)
                titleRect = transform.Find("Text (TMP)") as RectTransform;
            if (descriptionRect == null)
                descriptionRect = transform.Find("Description") as RectTransform;
            if (descriptionGroup == null && descriptionRect != null)
                descriptionGroup = descriptionRect.GetComponent<CanvasGroup>();
        }
    }
}
