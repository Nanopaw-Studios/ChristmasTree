using UnityEngine;

namespace ChristmasTree.Economy
{
    public static class MinesGraphicsFactory
    {
        private static Sprite _gemSprite;
        private static Sprite _mineSprite;

        public static Sprite GetGemSprite()
        {
            if (_gemSprite != null)
                return _gemSprite;

            const int size = 96;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color[] px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;

            Color outer = new Color(0.14f, 0.78f, 0.92f, 1f);
            Color mid = new Color(0.45f, 0.95f, 1.00f, 1f);
            Color core = new Color(0.90f, 1.00f, 1.00f, 1f);
            Color dark = new Color(0.06f, 0.42f, 0.58f, 1f);

            // Cut diamond / gem silhouette
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - 48f);
                    float dy = y - 48f;
                    bool inGem = false;
                    if (dy >= 4f && dy <= 28f)
                    {
                        float t = (dy - 4f) / 24f;
                        float halfW = Mathf.Lerp(36f, 20f, t);
                        inGem = dx <= halfW;
                    }
                    else if (dy < 4f && dy >= -34f)
                    {
                        float t = (4f - dy) / 38f;
                        float halfW = Mathf.Lerp(36f, 0f, t);
                        inGem = dx <= halfW;
                    }

                    if (inGem)
                    {
                        Color c = outer;
                        if (dy > 4f && dx < 14f) c = core;
                        else if (x < 48f && dy > -10f) c = mid;
                        else if (dy < -10f && x > 48f) c = dark;
                        px[y * size + x] = c;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _gemSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _gemSprite;
        }

        public static Sprite GetMineSprite()
        {
            if (_mineSprite != null)
                return _mineSprite;

            const int size = 96;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color[] px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;

            Vector2 center = new Vector2(48f, 44f);
            Color body = new Color(0.16f, 0.17f, 0.21f, 1f);
            Color danger = new Color(0.95f, 0.22f, 0.20f, 1f);
            Color spark = new Color(1.00f, 0.85f, 0.25f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y) - center;
                    float dist = p.magnitude;
                    float angle = Mathf.Atan2(p.y, p.x);
                    float spike = 24f + 11f * Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 4f)), 3f);

                    if (dist <= spike)
                        px[y * size + x] = dist <= 11f ? danger : body;

                    // Top fuse + spark
                    if (Mathf.Abs(x - 48f) <= 3f && y >= 66 && y <= 78)
                        px[y * size + x] = new Color(0.65f, 0.45f, 0.25f, 1f);

                    float sparkDist = Vector2.Distance(new Vector2(x, y), new Vector2(48f, 82f));
                    if (sparkDist <= 8f)
                        px[y * size + x] = spark;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _mineSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _mineSprite;
        }
    }
}
