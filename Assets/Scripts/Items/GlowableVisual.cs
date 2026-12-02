using UnityEngine;

namespace ChristmasTree
{
    public class GlowableVisual : MonoBehaviour
    {
        [SerializeField] private MeshRenderer targetRenderer;
        [SerializeField] private Color glowColor = new Color(1f, 0.8f, 0.35f, 1f);
        [SerializeField] private float offIntensity = 0f;
        [SerializeField] private float onIntensity = 3.2f;
        [SerializeField] private Light optionalLight;
        [SerializeField] private float lightOffIntensity = 0f;
        [SerializeField] private float lightOnIntensity = 2.5f;
        [SerializeField] private bool isTreeElement = true;
        [SerializeField] private bool isStar;
        [SerializeField] private float lerpSpeed = 4.5f;

        private MaterialPropertyBlock _mpb;
        private float _currentLevel;
        private float _targetLevel;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public bool IsTreeElement => isTreeElement;
        public bool IsStar => isStar;

        public void Configure(
            MeshRenderer rendererRef,
            Color color,
            float offVal,
            float onVal,
            Light lightRef = null,
            float lOff = 0f,
            float lOn = 2.5f,
            bool treeElem = true,
            bool star = false)
        {
            targetRenderer = rendererRef;
            glowColor = color;
            offIntensity = offVal;
            onIntensity = onVal;
            optionalLight = lightRef;
            lightOffIntensity = lOff;
            lightOnIntensity = lOn;
            isTreeElement = treeElem;
            isStar = star;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (targetRenderer == null)
                targetRenderer = GetComponent<MeshRenderer>();
            ApplyVisual(0f);
        }

        public void SetGlow(float target, bool instant = false)
        {
            _targetLevel = Mathf.Clamp01(target);
            if (instant)
            {
                _currentLevel = _targetLevel;
                ApplyVisual(_currentLevel);
            }
        }

        private void Update()
        {
            if (Mathf.Approximately(_currentLevel, _targetLevel))
                return;

            _currentLevel = Mathf.MoveTowards(_currentLevel, _targetLevel, lerpSpeed * Time.deltaTime);
            ApplyVisual(_currentLevel);
        }

        private void ApplyVisual(float level)
        {
            if (targetRenderer != null)
            {
                if (_mpb == null)
                    _mpb = new MaterialPropertyBlock();

                float intensity = Mathf.Lerp(offIntensity, onIntensity, level);
                targetRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, glowColor * intensity);
                targetRenderer.SetPropertyBlock(_mpb);
            }

            if (optionalLight != null)
            {
                float lVal = Mathf.Lerp(lightOffIntensity, lightOnIntensity, level);
                optionalLight.intensity = lVal;
                optionalLight.enabled = lVal > 0.01f;
            }
        }
    }
}
