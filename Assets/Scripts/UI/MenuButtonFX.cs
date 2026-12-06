using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChristmasTree.UI
{
    [RequireComponent(typeof(Button))]
    public class MenuButtonFX : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        [Header("Slide (px)")]
        public float hoverSlide = 6f;
        public float pressSlide = 3f;

        [Header("Brightness")]
        public float hoverBrightness = 1.2f;

        [Header("Optional tint targets")]
        public TMP_Text label;
        public Image icon;
        public Image focusOutline;
        public Color labelActive = new Color32(0xF6, 0xD3, 0xCF, 255);
        public Color iconActive = new Color32(0xE9, 0xC3, 0xB4, 255);
        public bool tintOnHover = true;

        [Header("Timing")]
        public float duration = 0.18f;

        private RectTransform _rt;
        private Image[] _images;
        private Color[] _baseColors;
        private Color _labelBase;
        private Color _iconBase;
        private Vector2 _basePos;
        private float _t;
        private float _target;
        private float _pressT;
        private bool _pressed;
        private bool _hovered;
        private bool _selected;
        private bool _initialized;

        private bool _hasLayoutGroupParent;

        private void Awake()
        {
            _rt = (RectTransform)transform;
            _hasLayoutGroupParent = transform.parent != null && transform.parent.GetComponent<LayoutGroup>() != null;
        }

        private void Start()
        {
            CaptureBaseline();
        }

        private void OnEnable()
        {
            _hovered = false;
            _selected = false;
            _pressed = false;
            _target = 0f;
            _t = 0f;
            _pressT = 0f;
            if (focusOutline != null)
                focusOutline.enabled = false;
        }

        public void CaptureBaseline()
        {
            _rt = (RectTransform)transform;
            _hasLayoutGroupParent = transform.parent != null && transform.parent.GetComponent<LayoutGroup>() != null;
            _basePos = _rt.anchoredPosition;
            _images = GetComponentsInChildren<Image>(true);
            _baseColors = new Color[_images.Length];
            for (int i = 0; i < _images.Length; i++)
            {
                Color c = _images[i] != null ? _images[i].color : Color.white;
                if (_images[i] != focusOutline && c.a < 0.05f)
                    c.a = 1f;
                _baseColors[i] = c;
            }
            if (label != null) _labelBase = label.color;
            if (icon != null) _iconBase = icon.color;
            if (focusOutline != null) focusOutline.enabled = false;
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized)
                CaptureBaseline();

            float step = duration > 0.001f ? Time.unscaledDeltaTime / duration : 1f;
            _t = Mathf.MoveTowards(_t, _target, step);
            _pressT = Mathf.MoveTowards(_pressT, _pressed ? 1f : 0f, Time.unscaledDeltaTime * 14f);
            float e = 1f - Mathf.Pow(1f - _t, 3f);
            float slide = Mathf.Lerp(hoverSlide, pressSlide, _pressT);
            if (!_hasLayoutGroupParent)
                _rt.anchoredPosition = _basePos + Vector2.right * (slide * e);

            float hoverB = Mathf.Lerp(1f, hoverBrightness, e);
            float b = Mathf.Lerp(hoverB, Mathf.Max(0.96f, hoverB * 0.94f), _pressT);
            for (int i = 0; i < _images.Length; i++)
            {
                Image img = _images[i];
                if (img == null || img == icon || img == focusOutline)
                    continue;
                Color c = _baseColors[i];
                img.color = new Color(c.r * b, c.g * b, c.b * b, c.a);
            }

            if (tintOnHover)
            {
                if (label != null) label.color = Color.Lerp(_labelBase, labelActive, e);
                if (icon != null) icon.color = Color.Lerp(_iconBase, iconActive, e);
            }
        }

        private void Refresh()
        {
            _target = (_hovered || _selected) ? 1f : 0f;
            if (focusOutline != null)
                focusOutline.enabled = _selected;
        }

        public void OnPointerEnter(PointerEventData e) { _hovered = true; Refresh(); }
        public void OnPointerExit(PointerEventData e) { _hovered = false; Refresh(); }
        public void OnSelect(BaseEventData e) { _selected = true; Refresh(); }
        public void OnDeselect(BaseEventData e) { _selected = false; Refresh(); }
        public void OnPointerDown(PointerEventData e) { _pressed = true; }
        public void OnPointerUp(PointerEventData e) { _pressed = false; }
    }
}
