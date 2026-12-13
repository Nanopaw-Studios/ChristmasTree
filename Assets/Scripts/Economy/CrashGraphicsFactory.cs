using UnityEngine;

namespace ChristmasTree.Economy
{
    public static class CrashGraphicsFactory
    {
        private static Sprite _rocketSprite;
        private static Sprite _explosionSprite;

        public const int ChartWidth = 512;
        public const int ChartHeight = 256;

        public static Sprite GetRocketSprite()
        {
            if (_rocketSprite != null)
                return _rocketSprite;

            const int size = 96;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color[] px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;

            Color bodyRed = new Color(0.92f, 0.16f, 0.18f, 1f);
            Color bodyWhite = new Color(0.96f, 0.97f, 0.99f, 1f);
            Color gold = new Color(0.98f, 0.80f, 0.22f, 1f);
            Color windowCol = new Color(0.32f, 0.85f, 1.00f, 1f);
            Color flameOuter = new Color(1.00f, 0.48f, 0.08f, 1f);
            Color flameInner = new Color(1.00f, 0.90f, 0.35f, 1f);

            // Rocket oriented pointing right (+X) so localRotation matches tangent angle
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dy = Mathf.Abs(y - 48f);

                    // Exhaust flame on the left (x = 6..26)
                    if (x >= 6 && x <= 26)
                    {
                        float t = (x - 6f) / 20f;
                        float fh = Mathf.Lerp(2f, 13f, t);
                        if (dy <= fh)
                        {
                            Color fc = dy <= fh * 0.55f ? flameInner : flameOuter;
                            px[y * size + x] = fc;
                        }
                    }

                    // Fins (x = 24..42)
                    if (x >= 24 && x <= 42 && dy >= 13f && dy <= 28f - (x - 24f) * 0.65f)
                        px[y * size + x] = gold;

                    // Main fuselage (x = 26..66)
                    if (x >= 26 && x <= 66 && dy <= 14f)
                    {
                        bool stripe = ((x - 26) / 10) % 2 == 0;
                        px[y * size + x] = stripe ? bodyRed : bodyWhite;
                    }

                    // Nose cone (x = 66..88)
                    if (x > 66 && x <= 88)
                    {
                        float nt = (x - 66f) / 22f;
                        float nh = 14f * (1f - nt);
                        if (dy <= nh)
                            px[y * size + x] = bodyRed;
                    }

                    // Porthole window centered at (54, 48)
                    float wd = Vector2.Distance(new Vector2(x, y), new Vector2(54f, 48f));
                    if (wd <= 7.5f)
                        px[y * size + x] = wd <= 5.2f ? windowCol : gold;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _rocketSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _rocketSprite;
        }

        public static Sprite GetExplosionSprite()
        {
            if (_explosionSprite != null)
                return _explosionSprite;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color[] px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;

            Vector2 center = new Vector2(64f, 64f);
            Color outer = new Color(0.95f, 0.22f, 0.12f, 1f);
            Color mid = new Color(1.00f, 0.58f, 0.14f, 1f);
            Color core = new Color(1.00f, 0.95f, 0.55f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y) - center;
                    float dist = p.magnitude;
                    float angle = Mathf.Atan2(p.y, p.x);
                    float spike = 0.68f + 0.32f * Mathf.Abs(Mathf.Sin(angle * 4.5f));
                    float maxR = 58f * spike;
                    if (dist <= maxR)
                    {
                        float t = dist / Mathf.Max(1f, maxR);
                        px[y * size + x] = t < 0.35f ? core : (t < 0.7f ? mid : outer);
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _explosionSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _explosionSprite;
        }

        public static Texture2D CreateChartTexture()
        {
            return new Texture2D(ChartWidth, ChartHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        public static void RenderChart(Texture2D tex, Color[] buffer, float progressX, float progressY, bool crashed, Color lineCol)
        {
            Color bg = new Color(0.05f, 0.08f, 0.12f, 1f);
            Color grid = new Color(0.11f, 0.17f, 0.24f, 1f);
            Color fillCol = new Color(lineCol.r, lineCol.g, lineCol.b, 0.22f);

            for (int y = 0; y < ChartHeight; y++)
            {
                bool hGrid = (y % 64) == 0;
                for (int x = 0; x < ChartWidth; x++)
                {
                    bool vGrid = (x % 64) == 0;
                    buffer[y * ChartWidth + x] = (hGrid || vGrid) ? grid : bg;
                }
            }

            int maxX = Mathf.Clamp(Mathf.RoundToInt(progressX * (ChartWidth - 16)) + 8, 8, ChartWidth - 8);
            float endH = Mathf.Clamp01(progressY) * (ChartHeight - 24);
            int prevY = 12;

            for (int x = 8; x <= maxX; x++)
            {
                float t = maxX > 8 ? (float)(x - 8) / (maxX - 8) : 0f;
                float curveY = 12f + endH * (t * t);
                int iy = Mathf.Clamp(Mathf.RoundToInt(curveY), 12, ChartHeight - 8);

                for (int fy = 12; fy < iy; fy++)
                {
                    int idx = fy * ChartWidth + x;
                    buffer[idx] = Color.Lerp(buffer[idx], fillCol, fillCol.a);
                }

                int yMin = Mathf.Min(prevY, iy);
                int yMax = Mathf.Max(prevY, iy);
                for (int ly = yMin - 2; ly <= yMax + 2; ly++)
                {
                    if (ly >= 0 && ly < ChartHeight)
                        buffer[ly * ChartWidth + x] = lineCol;
                }
                prevY = iy;
            }

            tex.SetPixels(buffer);
            tex.Apply(false);
        }
    }
}
