using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.UI.FrostMenu
{
    public class FrostCursorVisual : MonoBehaviour
    {
        [SerializeField] private RectTransform cursorRect;
        [SerializeField] private Image glowImage;
        [SerializeField] private Color idleColor = new Color(1.0f, 0.88f, 0.70f, 0.55f);
        [SerializeField] private Color wipingColor = new Color(1.0f, 0.90f, 0.65f, 0.90f);
        [SerializeField] private Color hoverButtonColor = new Color(0.65f, 0.95f, 1.0f, 0.85f);
        [SerializeField] private float idleSize = 44f;
        [SerializeField] private float wipingSize = 68f;

        private Sprite _generatedGlowSprite;
        private Texture2D _generatedGlowTex;
        private bool _osCursorHidden;

        private void Awake()
        {
            if (cursorRect == null)
                cursorRect = transform as RectTransform;
            if (glowImage == null)
                glowImage = GetComponent<Image>();

            EnsureGlowSprite();
        }

        private void OnDisable()
        {
            SetOsCursorHidden(false);
        }

        private void OnDestroy()
        {
            SetOsCursorHidden(false);
            if (_generatedGlowSprite != null)
                Destroy(_generatedGlowSprite);
            if (_generatedGlowTex != null)
                Destroy(_generatedGlowTex);
        }

        public void SetOsCursorHidden(bool hidden)
        {
            if (_osCursorHidden == hidden)
                return;
            _osCursorHidden = hidden;
            Cursor.visible = !hidden;
        }

        public void UpdateCursor(Vector2 screenPos, bool active, bool isWiping, bool overRevealedButton, float dt)
        {
            if (cursorRect == null || glowImage == null)
                return;

            glowImage.enabled = active;
            SetOsCursorHidden(active);

            if (!active)
                return;

            cursorRect.position = screenPos;

            float targetSize = isWiping ? wipingSize : idleSize;
            float curSize = Mathf.Lerp(cursorRect.sizeDelta.x, targetSize, Mathf.Clamp01(dt * 16f));
            cursorRect.sizeDelta = new Vector2(curSize, curSize);

            Color targetColor = isWiping ? wipingColor : (overRevealedButton ? hoverButtonColor : idleColor);
            glowImage.color = Color.Lerp(glowImage.color, targetColor, Mathf.Clamp01(dt * 14f));
        }

        private void EnsureGlowSprite()
        {
            if (glowImage == null || glowImage.sprite != null)
                return;

            const int res = 64;
            _generatedGlowTex = new Texture2D(res, res, TextureFormat.RGBA32, false)
            {
                name = "WarmCursorGlowTex",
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
                    float core = Mathf.Clamp01(1f - r);
                    float a = Mathf.Pow(core, 2.2f);
                    colors[y * res + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _generatedGlowTex.SetPixels32(colors);
            _generatedGlowTex.Apply(false, false);

            _generatedGlowSprite = Sprite.Create(
                _generatedGlowTex,
                new Rect(0, 0, res, res),
                new Vector2(0.5f, 0.5f));
            glowImage.sprite = _generatedGlowSprite;
            glowImage.raycastTarget = false;
        }
    }
}
