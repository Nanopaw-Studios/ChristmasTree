using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.UI
{
    public static class EvergreenUITheme
    {
        public static readonly Color WoodPanelTint = new Color(0.88f, 0.82f, 0.78f, 0.96f);
        public static readonly Color WoodButtonTint = new Color(1.00f, 0.96f, 0.92f, 1.00f);
        public static readonly Color WoodGreenTint = new Color(0.62f, 0.96f, 0.68f, 1.00f);
        public static readonly Color WoodCrimsonTint = new Color(1.00f, 0.56f, 0.52f, 1.00f);
        public static readonly Color WoodDarkFallback = new Color32(0x1C, 0x12, 0x0A, 240);
        public static readonly Color FrameBorder = new Color32(0x2E, 0x22, 0x18, 255);
        public static readonly Color Cream = new Color32(0xF3, 0xE6, 0xD3, 255);
        public static readonly Color LabelActive = new Color32(0xF6, 0xD3, 0xCF, 255);
        public static readonly Color LabelMuted = new Color32(0x9B, 0x8C, 0x80, 255);
        public static readonly Color Gold = new Color32(0xFF, 0xD2, 0x7A, 255);
        public static readonly Color Rail = new Color32(0xE8, 0xB8, 0xB8, 255);
        public static readonly Color InputBg = new Color32(0x16, 0x0F, 0x09, 245);

        private static Sprite _plankSprite;
        private static Font _regularFont;

        public static Sprite PlankSprite
        {
            get
            {
                if (_plankSprite == null)
                    _plankSprite = Resources.Load<Sprite>("UI/UI_Plank_Secondary");
                return _plankSprite;
            }
        }

        public static Font RegularFont
        {
            get
            {
                if (_regularFont == null)
                    _regularFont = Resources.Load<Font>("Fonts/Almendra-Regular");
                return _regularFont;
            }
        }

        public static void StyleWoodPanel(Image img, Color? tint = null, bool addShadow = true)
        {
            if (img == null)
                return;

            Sprite spr = PlankSprite;
            if (spr != null)
            {
                img.sprite = spr;
                img.type = Image.Type.Sliced;
                img.color = tint ?? WoodPanelTint;
            }
            else
            {
                img.color = WoodDarkFallback;
            }

            if (addShadow)
                EnsureShadow(img.gameObject, new Vector2(4f, -5f), 0.72f);
        }

        public static void StyleWoodButton(Button btn, Color? tint = null)
        {
            if (btn == null)
                return;

            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                Sprite spr = PlankSprite;
                if (spr != null)
                {
                    img.sprite = spr;
                    img.type = Image.Type.Sliced;
                }
                img.color = tint ?? WoodButtonTint;
            }

            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.15f, 1.12f, 1f);
            cb.pressedColor = new Color(0.88f, 0.85f, 0.82f, 1f);
            cb.disabledColor = new Color(0.55f, 0.52f, 0.50f, 0.70f);
            cb.fadeDuration = 0.12f;
            btn.colors = cb;

            EnsureShadow(btn.gameObject, new Vector2(3f, -4f), 0.72f);

            var legacyTxt = btn.GetComponentInChildren<Text>(true);
            if (legacyTxt != null)
                StyleText(legacyTxt, LabelActive, true);
        }

        public static void StyleText(Text t, Color col, bool withShadow = true)
        {
            if (t == null)
                return;
            if (RegularFont != null)
                t.font = RegularFont;
            t.color = col;
            if (withShadow)
                EnsureShadow(t.gameObject, new Vector2(1.5f, -2f), 0.68f);
        }

        public static void StyleSlider(Slider slider)
        {
            if (slider == null)
                return;

            var bg = slider.transform.Find("Background")?.GetComponent<Image>();
            if (bg != null)
                bg.color = InputBg;

            var fill = slider.fillRect != null ? slider.fillRect.GetComponent<Image>() : null;
            if (fill != null)
                fill.color = Gold;

            var handle = slider.handleRect != null ? slider.handleRect.GetComponent<Image>() : null;
            if (handle != null)
                handle.color = Cream;
        }

        public static void AddTopAccentRail(Transform parent)
        {
        }

        private static void EnsureShadow(GameObject go, Vector2 dist, float alpha)
        {
            var sh = go.GetComponent<Shadow>();
            if (sh == null)
                sh = go.AddComponent<Shadow>();
            sh.effectDistance = dist;
            sh.effectColor = new Color(0f, 0f, 0f, alpha);
        }
    }
}
