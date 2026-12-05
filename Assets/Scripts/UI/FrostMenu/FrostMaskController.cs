using UnityEngine;

namespace ChristmasTree.UI.FrostMenu
{
    public class FrostMaskController : MonoBehaviour
    {
        [Header("Mask Resolution")]
        [SerializeField] private int maskWidth = 256;
        [SerializeField] private int maskHeight = 144;

        [Header("Frost Coverage")]
        [SerializeField] private bool frostButtonsOnly = true;
        [SerializeField] private float buttonFrostPaddingPx = 10f;

        [Header("Wiping Settings")]
        [Range(0.02f, 0.25f)] [SerializeField] private float clearingRadius = 0.075f;
        [Range(0.10f, 0.95f)] [SerializeField] private float clearingSoftness = 0.65f;
        [Range(0.25f, 3.00f)] [SerializeField] private float wipingSensitivity = 1.25f;
        [Range(0.05f, 1.00f)] [SerializeField] private float condensationFadeSpeed = 0.18f;

        [Header("Optional Refreezing")]
        [SerializeField] private bool enableRefreezing = true;
        [Min(1f)] [SerializeField] private float refreezeDelaySeconds = 10f;
        [Range(0.01f, 0.25f)] [SerializeField] private float refreezeSpeed = 0.035f;

        private Texture2D _maskTexture;
        private Color32[] _pixels;
        private float[] _lastClearedTime;
        private bool[] _frostableMask;
        private bool _textureDirty;
        private int _version;

        public Texture2D MaskTexture => _maskTexture;
        public int Version => _version;
        public float ClearingRadius => clearingRadius;
        public bool FrostButtonsOnly => frostButtonsOnly;
        public bool EnableRefreezing
        {
            get => enableRefreezing;
            set => enableRefreezing = value;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (_maskTexture != null)
            {
                Destroy(_maskTexture);
                _maskTexture = null;
            }
        }

        public void EnsureInitialized()
        {
            if (_maskTexture != null)
                return;

            maskWidth = Mathf.Clamp(maskWidth, 64, 512);
            maskHeight = Mathf.Clamp(maskHeight, 36, 288);

            _maskTexture = new Texture2D(maskWidth, maskHeight, TextureFormat.RGBA32, false)
            {
                name = "FrostMaskRT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            int count = maskWidth * maskHeight;
            _pixels = new Color32[count];
            _lastClearedTime = new float[count];
            _frostableMask = new bool[count];
            ResetFrost();
        }

        public void ResetFrost()
        {
            EnsureInitialized();
            for (int i = 0; i < _pixels.Length; i++)
            {
                _pixels[i] = new Color32(255, 0, 0, 255);
                _lastClearedTime[i] = -999f;
                _frostableMask[i] = true;
            }
            _textureDirty = true;
            _version++;
            ApplyIfDirty();
        }

        public void ResetFrostForRects(System.Collections.Generic.IReadOnlyList<RectTransform> rects, Camera uiCamera)
        {
            EnsureInitialized();
            for (int i = 0; i < _pixels.Length; i++)
            {
                _pixels[i] = new Color32(0, 0, 0, 255);
                _lastClearedTime[i] = -999f;
                _frostableMask[i] = false;
            }

            if (rects != null)
            {
                for (int i = 0; i < rects.Count; i++)
                    StampFrostRectInternal(rects[i], uiCamera);
            }

            _textureDirty = true;
            _version++;
            ApplyIfDirty();
        }

        public void StampFrostRect(RectTransform rt, Camera uiCamera)
        {
            StampFrostRect(rt, uiCamera, buttonFrostPaddingPx);
        }

        public void StampFrostRect(RectTransform rt, Camera uiCamera, float paddingPx)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy)
                return;
            EnsureInitialized();
            StampFrostRectInternal(rt, uiCamera, paddingPx);
            _textureDirty = true;
            _version++;
            ApplyIfDirty();
        }

        public void ClearFrost()
        {
            EnsureInitialized();
            for (int i = 0; i < _pixels.Length; i++)
            {
                _pixels[i] = new Color32(0, 0, 0, 255);
                _lastClearedTime[i] = -999f;
                _frostableMask[i] = false;
            }
            _textureDirty = true;
            _version++;
            ApplyIfDirty();
        }

        private void StampFrostRectInternal(RectTransform rt, Camera uiCamera)
        {
            StampFrostRectInternal(rt, uiCamera, buttonFrostPaddingPx);
        }

        private void StampFrostRectInternal(RectTransform rt, Camera uiCamera, float paddingPx)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy)
                return;

            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);

            Vector2 minScreen = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 maxScreen = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[i]);
                minScreen = Vector2.Min(minScreen, sp);
                maxScreen = Vector2.Max(maxScreen, sp);
            }

            minScreen -= new Vector2(paddingPx, paddingPx);
            maxScreen += new Vector2(paddingPx, paddingPx);

            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);

            int minX = Mathf.Clamp(Mathf.FloorToInt((minScreen.x / sw) * maskWidth), 0, maskWidth - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt((maxScreen.x / sw) * maskWidth), 0, maskWidth - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt((minScreen.y / sh) * maskHeight), 0, maskHeight - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt((maxScreen.y / sh) * maskHeight), 0, maskHeight - 1);

            for (int y = minY; y <= maxY; y++)
            {
                int row = y * maskWidth;
                float edgeY = Mathf.Min(y - minY, maxY - y);
                for (int x = minX; x <= maxX; x++)
                {
                    float edgeX = Mathf.Min(x - minX, maxX - x);
                    float edgeFactor = Mathf.Clamp01(Mathf.Min(edgeX, edgeY) * 0.65f + 0.35f);
                    int idx = row + x;
                    _frostableMask[idx] = true;
                    byte val = (byte)Mathf.Max(_pixels[idx].r, Mathf.RoundToInt(255f * edgeFactor));
                    _pixels[idx] = new Color32(val, 0, 0, 255);
                }
            }
        }

        public void ClearAllFrost()
        {
            EnsureInitialized();
            float now = Time.unscaledTime;
            for (int i = 0; i < _pixels.Length; i++)
            {
                _pixels[i] = new Color32(0, 64, 0, 255);
                _lastClearedTime[i] = now;
            }
            _textureDirty = true;
            _version++;
            ApplyIfDirty();
        }

        public float WipeSegment(Vector2 prevUV, Vector2 currUV, float dt)
        {
            EnsureInitialized();
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            Vector2 delta = new Vector2((currUV.x - prevUV.x) * aspect, currUV.y - prevUV.y);
            float dist = delta.magnitude;
            float stepSize = Mathf.Max(0.008f, clearingRadius * 0.25f);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / stepSize), 1, 48);

            float totalCleared = 0f;
            float wipePower = Mathf.Clamp01(wipingSensitivity * (0.45f + dt * 18f));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 1f : (float)i / steps;
                Vector2 p = Vector2.Lerp(prevUV, currUV, t);
                totalCleared += StampCircle(p, aspect, wipePower);
            }

            if (totalCleared > 0.001f)
            {
                _textureDirty = true;
                _version++;
            }

            return totalCleared;
        }

        private float StampCircle(Vector2 uv, float aspect, float power)
        {
            if (uv.x < -0.1f || uv.x > 1.1f || uv.y < -0.1f || uv.y > 1.1f)
                return 0f;

            float rx = clearingRadius / Mathf.Max(0.5f, aspect);
            float ry = clearingRadius;

            int minX = Mathf.Clamp(Mathf.FloorToInt((uv.x - rx) * maskWidth), 0, maskWidth - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt((uv.x + rx) * maskWidth), 0, maskWidth - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt((uv.y - ry) * maskHeight), 0, maskHeight - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt((uv.y + ry) * maskHeight), 0, maskHeight - 1);

            float invRadius = 1f / Mathf.Max(0.001f, clearingRadius);
            float inner = Mathf.Clamp01(1f - clearingSoftness);
            float now = Time.unscaledTime;
            float clearedAccum = 0f;

            for (int y = minY; y <= maxY; y++)
            {
                float py = (y + 0.5f) / maskHeight;
                float dy = py - uv.y;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = (x + 0.5f) / maskWidth;
                    float dx = (px - uv.x) * aspect;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * invRadius;
                    if (d >= 1f)
                        continue;

                    // Deterministic per-pixel irregularity so cleared trails don't look like sterile circles
                    float jitter = (((x * 73856093 ^ y * 19349663) & 255) / 255f - 0.5f) * 0.16f;
                    float falloff = 1f - Mathf.SmoothStep(inner, 1f, Mathf.Clamp01(d + jitter));
                    float erase = falloff * power;
                    if (erase <= 0.001f)
                        continue;

                    int idx = y * maskWidth + x;
                    Color32 c = _pixels[idx];
                    byte newFrost = (byte)Mathf.Max(0, Mathf.RoundToInt(c.r - erase * 255f));
                    if (newFrost < c.r)
                    {
                        clearedAccum += (c.r - newFrost) / 255f;
                        c.r = newFrost;
                        c.g = (byte)Mathf.Min(255, Mathf.Max(c.g, Mathf.RoundToInt(falloff * 210f)));
                        _pixels[idx] = c;
                        _lastClearedTime[idx] = now;
                    }
                    else if (c.r < 120)
                    {
                        _lastClearedTime[idx] = now;
                    }
                }
            }

            return clearedAccum;
        }

        public void UpdateSimulation(float dt)
        {
            EnsureInitialized();
            if (dt <= 0f)
                return;

            bool changed = false;
            int condStep = Mathf.Max(1, Mathf.RoundToInt(condensationFadeSpeed * dt * 255f));
            int refreezeStep = enableRefreezing ? Mathf.Max(1, Mathf.RoundToInt(refreezeSpeed * dt * 255f)) : 0;
            float now = Time.unscaledTime;

            for (int i = 0; i < _pixels.Length; i++)
            {
                Color32 c = _pixels[i];
                if (c.g > 0)
                {
                    c.g = (byte)Mathf.Max(0, c.g - condStep);
                    changed = true;
                }

                if (enableRefreezing && _frostableMask[i] && c.r < 255 && now - _lastClearedTime[i] >= refreezeDelaySeconds)
                {
                    c.r = (byte)Mathf.Min(255, c.r + refreezeStep);
                    changed = true;
                }

                _pixels[i] = c;
            }

            if (changed)
            {
                _textureDirty = true;
                _version++;
            }

            ApplyIfDirty();
        }

        public void ApplyIfDirty()
        {
            if (!_textureDirty || _maskTexture == null)
                return;

            _maskTexture.SetPixels32(_pixels);
            _maskTexture.Apply(false, false);
            _textureDirty = false;
        }

        public float GetRectClearRatio(RectTransform rt, Camera uiCamera)
        {
            if (rt == null || _pixels == null)
                return 0f;

            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);

            Vector2 minScreen = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 maxScreen = new Vector2(float.MinValue, float.MinValue);

            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[i]);
                minScreen = Vector2.Min(minScreen, sp);
                maxScreen = Vector2.Max(maxScreen, sp);
            }

            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);

            int minX = Mathf.Clamp(Mathf.FloorToInt((minScreen.x / sw) * maskWidth), 0, maskWidth - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt((maxScreen.x / sw) * maskWidth), 0, maskWidth - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt((minScreen.y / sh) * maskHeight), 0, maskHeight - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt((maxScreen.y / sh) * maskHeight), 0, maskHeight - 1);

            int total = 0;
            float clearedSum = 0f;

            for (int y = minY; y <= maxY; y++)
            {
                int row = y * maskWidth;
                for (int x = minX; x <= maxX; x++)
                {
                    clearedSum += 1f - (_pixels[row + x].r / 255f);
                    total++;
                }
            }

            return total > 0 ? Mathf.Clamp01(clearedSum / total) : 0f;
        }
    }
}
