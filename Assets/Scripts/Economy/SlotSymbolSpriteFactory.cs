using UnityEngine;

namespace ChristmasTree.Economy
{
    public static class SlotSymbolSpriteFactory
    {
        public const int SymbolCount = 6;
        private const int TexSize = 128;

        private static readonly Sprite[] CachedSprites = new Sprite[SymbolCount];

        public static Sprite GetSymbolSprite(int index)
        {
            if (index < 0 || index >= SymbolCount)
                return null;

            if (CachedSprites[index] != null)
                return CachedSprites[index];

            Texture2D tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[TexSize * TexSize];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Color.clear;

            switch (index)
            {
                case 0: DrawBauble(pixels); break;
                case 1: DrawPresent(pixels); break;
                case 2: DrawBell(pixels); break;
                case 3: DrawTree(pixels); break;
                case 4: DrawStar(pixels); break;
                case 5: DrawCandyCane(pixels); break;
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, TexSize, TexSize), new Vector2(0.5f, 0.5f), 100f);
            CachedSprites[index] = sprite;
            return sprite;
        }

        private static void DrawBauble(Color[] px)
        {
            Color redDark = new Color(0.70f, 0.08f, 0.12f, 1f);
            Color redMid = new Color(0.92f, 0.14f, 0.18f, 1f);
            Color redHi = new Color(1.00f, 0.65f, 0.65f, 1f);
            Color gold = new Color(0.95f, 0.78f, 0.22f, 1f);

            // Hanging loop
            DrawRing(px, 64f, 108f, 9f, 5f, gold);
            // Gold cap
            FillRect(px, 52, 90, 76, 102, gold);
            // Main sphere
            for (int y = 0; y < TexSize; y++)
            {
                for (int x = 0; x < TexSize; x++)
                {
                    float dx = x - 64f;
                    float dy = y - 54f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r <= 38f)
                    {
                        float shade = Mathf.Clamp01(0.55f + (-dx * 0.4f + dy * 0.6f) / 48f);
                        Color c = Color.Lerp(redDark, redMid, shade);
                        float stripe = Mathf.Abs(dy + Mathf.Sin(dx * 0.14f) * 4f);
                        if (stripe < 3.2f)
                            c = Color.Lerp(c, gold, 0.9f);
                        float hiDist = Vector2.Distance(new Vector2(x, y), new Vector2(50f, 70f));
                        if (hiDist < 10f)
                            c = Color.Lerp(c, redHi, (1f - hiDist / 10f) * 0.85f);
                        SetPx(px, x, y, c);
                    }
                }
            }
        }

        private static void DrawPresent(Color[] px)
        {
            Color green = new Color(0.14f, 0.62f, 0.26f, 1f);
            Color greenDark = new Color(0.09f, 0.44f, 0.18f, 1f);
            Color ribbon = new Color(0.92f, 0.16f, 0.20f, 1f);
            Color ribbonHi = new Color(1.00f, 0.42f, 0.42f, 1f);

            // Box body
            FillRect(px, 24, 20, 104, 78, green);
            // Lid overhang
            FillRect(px, 20, 76, 108, 92, greenDark);
            // Vertical & horizontal ribbon
            FillRect(px, 57, 20, 71, 92, ribbon);
            FillRect(px, 24, 44, 104, 56, ribbon);
            // Bow loops
            DrawCircle(px, 50f, 100f, 11f, ribbon);
            DrawCircle(px, 78f, 100f, 11f, ribbon);
            DrawCircle(px, 50f, 100f, 5f, ribbonHi);
            DrawCircle(px, 78f, 100f, 5f, ribbonHi);
            DrawCircle(px, 64f, 96f, 7f, ribbonHi);
        }

        private static void DrawBell(Color[] px)
        {
            Color goldDark = new Color(0.76f, 0.52f, 0.08f, 1f);
            Color gold = new Color(0.98f, 0.78f, 0.20f, 1f);
            Color goldHi = new Color(1.00f, 0.94f, 0.62f, 1f);

            // Clapper
            DrawCircle(px, 64f, 24f, 9f, goldDark);
            // Bell body
            for (int y = 28; y <= 98; y++)
            {
                float t = (y - 28f) / 70f;
                float halfW = Mathf.Lerp(40f, 16f, Mathf.Pow(t, 0.65f));
                if (t < 0.15f)
                    halfW += (0.15f - t) * 45f;
                for (int x = 0; x < TexSize; x++)
                {
                    float dx = Mathf.Abs(x - 64f);
                    if (dx <= halfW)
                    {
                        float nx = (x - 64f) / Mathf.Max(1f, halfW);
                        Color c = nx < -0.15f && nx > -0.55f ? goldHi : Color.Lerp(goldDark, gold, 0.6f - nx * 0.35f);
                        SetPx(px, x, y, c);
                    }
                }
            }
            // Top loop
            DrawRing(px, 64f, 104f, 9f, 5f, gold);
        }

        private static void DrawTree(Color[] px)
        {
            Color trunk = new Color(0.45f, 0.27f, 0.14f, 1f);
            Color pine = new Color(0.12f, 0.55f, 0.22f, 1f);
            Color pineLight = new Color(0.20f, 0.72f, 0.30f, 1f);
            Color star = new Color(1.00f, 0.85f, 0.22f, 1f);

            // Trunk
            FillRect(px, 55, 14, 73, 32, trunk);
            // Three foliage tiers
            DrawTriangle(px, 64f, 70f, 20f, 30f, pine);
            DrawTriangle(px, 64f, 90f, 28f, 50f, pineLight);
            DrawTriangle(px, 64f, 108f, 36f, 68f, pine);
            // Star on top
            DrawCircle(px, 64f, 111f, 7f, star);
            // Ornaments
            DrawCircle(px, 54f, 44f, 4.5f, new Color(1f, 0.22f, 0.22f, 1f));
            DrawCircle(px, 74f, 48f, 4.5f, new Color(0.25f, 0.70f, 1f, 1f));
            DrawCircle(px, 62f, 66f, 4.5f, star);
            DrawCircle(px, 70f, 82f, 4.5f, new Color(1f, 0.25f, 0.55f, 1f));
        }

        private static void DrawStar(Color[] px)
        {
            Color gold = new Color(1.00f, 0.82f, 0.18f, 1f);
            Color goldEdge = new Color(0.85f, 0.56f, 0.08f, 1f);
            Vector2 center = new Vector2(64f, 64f);

            for (int y = 0; y < TexSize; y++)
            {
                for (int x = 0; x < TexSize; x++)
                {
                    Vector2 p = new Vector2(x, y) - center;
                    float dist = p.magnitude;
                    if (dist > 48f) continue;

                    float angle = Mathf.Atan2(p.y, p.x) - Mathf.PI * 0.5f;
                    float sector = Mathf.Repeat(angle, Mathf.PI * 2f / 5f) / (Mathf.PI * 2f / 5f);
                    float tri = Mathf.Abs(sector - 0.5f) * 2f;
                    float maxR = Mathf.Lerp(19f, 47f, tri);
                    if (dist <= maxR)
                    {
                        float edge = dist / Mathf.Max(1f, maxR);
                        SetPx(px, x, y, Color.Lerp(gold, goldEdge, edge * 0.55f));
                    }
                }
            }
        }

        private static void DrawCandyCane(Color[] px)
        {
            Color white = new Color(0.98f, 0.98f, 0.99f, 1f);
            Color red = new Color(0.92f, 0.12f, 0.16f, 1f);
            float radius = 11.5f;

            for (int y = 0; y < TexSize; y++)
            {
                for (int x = 0; x < TexSize; x++)
                {
                    // Vertical shaft from y=18..82 at x=50, plus top hook centered at (66, 82), r=16
                    float dShaft = DistanceToSegment(new Vector2(x, y), new Vector2(48f, 18f), new Vector2(48f, 82f));
                    float dHook = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(66f, 82f)) - 18f);
                    bool inHook = y >= 82 && dHook <= radius;
                    bool inRightTip = DistanceToSegment(new Vector2(x, y), new Vector2(84f, 70f), new Vector2(84f, 82f)) <= radius;
                    if (dShaft <= radius || inHook || inRightTip)
                    {
                        bool stripe = ((x + y) / 14) % 2 == 0;
                        SetPx(px, x, y, stripe ? red : white);
                    }
                }
            }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        private static void DrawTriangle(Color[] px, float cx, float topY, float leftX, float baseY, Color col)
        {
            float halfBase = cx - leftX;
            for (int y = (int)baseY; y <= (int)topY; y++)
            {
                float t = 1f - (y - baseY) / Mathf.Max(1f, topY - baseY);
                float hw = halfBase * t;
                for (int x = (int)(cx - hw); x <= (int)(cx + hw); x++)
                    SetPx(px, x, y, col);
            }
        }

        private static void FillRect(Color[] px, int x0, int y0, int x1, int y1, Color col)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    SetPx(px, x, y, col);
        }

        private static void DrawCircle(Color[] px, float cx, float cy, float r, Color col)
        {
            int minX = Mathf.FloorToInt(cx - r);
            int maxX = Mathf.CeilToInt(cx + r);
            int minY = Mathf.FloorToInt(cy - r);
            int maxY = Mathf.CeilToInt(cy + r);
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r)
                        SetPx(px, x, y, col);
        }

        private static void DrawRing(Color[] px, float cx, float cy, float outerR, float innerR, Color col)
        {
            int minX = Mathf.FloorToInt(cx - outerR);
            int maxX = Mathf.CeilToInt(cx + outerR);
            int minY = Mathf.FloorToInt(cy - outerR);
            int maxY = Mathf.CeilToInt(cy + outerR);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d <= outerR && d >= innerR)
                        SetPx(px, x, y, col);
                }
            }
        }

        private static void SetPx(Color[] px, int x, int y, Color col)
        {
            if (x >= 0 && x < TexSize && y >= 0 && y < TexSize)
                px[y * TexSize + x] = col;
        }
    }
}
