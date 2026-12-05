using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.UI.FrostMenu
{
    public class FrostParticleOverlay : MonoBehaviour
    {
        private struct Particle
        {
            public Image Image;
            public RectTransform Rect;
            public Vector2 Velocity;
            public float Life;
            public float MaxLife;
            public float Spin;
            public Color BaseColor;
        }

        [SerializeField] private int poolSize = 36;
        [Range(0f, 2f)] [SerializeField] private float iceParticleIntensity = 1.0f;
        [SerializeField] private Color crystalColor = new Color(0.86f, 0.95f, 1.0f, 0.85f);

        private readonly List<Particle> _pool = new List<Particle>();
        private int _nextIndex;
        private bool _initialized;

        private void Awake()
        {
            EnsurePool();
        }

        public void EnsurePool()
        {
            if (_initialized)
                return;
            _initialized = true;

            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"IceShard_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(transform, false);
                var rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(8f, 8f);
                var img = go.GetComponent<Image>();
                img.color = crystalColor;
                img.raycastTarget = false;
                img.enabled = false;

                _pool.Add(new Particle
                {
                    Image = img,
                    Rect = rt,
                    Life = 0f,
                    MaxLife = 0.4f,
                    BaseColor = crystalColor
                });
            }
        }

        public void EmitWipeCrystals(Vector2 screenPos, Vector2 velocity, float clearedAmount)
        {
            if (iceParticleIntensity <= 0.01f || clearedAmount <= 0.02f)
                return;

            EnsurePool();
            int count = Mathf.Clamp(Mathf.RoundToInt(clearedAmount * 0.45f * iceParticleIntensity), 1, 3);
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = velocity.sqrMagnitude > 1f ? -velocity.normalized : Random.insideUnitCircle.normalized;
                Vector2 vel = dir * Random.Range(45f, 130f) + Random.insideUnitCircle * 70f + Vector2.down * 30f;
                SpawnParticle(screenPos + Random.insideUnitCircle * 18f, vel, Random.Range(5f, 10f), Random.Range(0.25f, 0.5f));
            }
        }

        public void EmitCrackBurst(Vector2 screenPos)
        {
            if (iceParticleIntensity <= 0.01f)
                return;

            EnsurePool();
            int count = Mathf.Clamp(Mathf.RoundToInt(10 * iceParticleIntensity), 4, 16);
            for (int i = 0; i < count; i++)
            {
                float angle = (Mathf.PI * 2f * i) / count + Random.Range(-0.2f, 0.2f);
                Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(110f, 230f);
                SpawnParticle(screenPos, vel, Random.Range(6f, 13f), Random.Range(0.32f, 0.58f));
            }
        }

        private void SpawnParticle(Vector2 pos, Vector2 vel, float size, float duration)
        {
            if (_pool.Count == 0)
                return;

            int idx = _nextIndex;
            _nextIndex = (_nextIndex + 1) % _pool.Count;

            Particle p = _pool[idx];
            p.Rect.position = pos;
            p.Rect.sizeDelta = new Vector2(size, size);
            p.Rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            p.Velocity = vel;
            p.Life = duration;
            p.MaxLife = duration;
            p.Spin = Random.Range(-280f, 280f);
            p.Image.color = crystalColor;
            p.Image.enabled = true;
            _pool[idx] = p;
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                Particle p = _pool[i];
                if (p.Life <= 0f)
                    continue;

                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    p.Image.enabled = false;
                    _pool[i] = p;
                    continue;
                }

                p.Velocity += Vector2.down * (220f * dt);
                p.Rect.position += (Vector3)(p.Velocity * dt);
                p.Rect.Rotate(0f, 0f, p.Spin * dt);
                float alpha = Mathf.Clamp01(p.Life / Mathf.Max(0.01f, p.MaxLife)) * crystalColor.a;
                p.Image.color = new Color(crystalColor.r, crystalColor.g, crystalColor.b, alpha);
                _pool[i] = p;
            }
        }
    }
}
