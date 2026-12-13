using UnityEngine;

namespace ChristmasTree
{
    public class DormDoorStatusLight : MonoBehaviour
    {
        [SerializeField] private ScanDoor targetDoor;
        [SerializeField] private Renderer[] indicatorRenderers;
        [SerializeField] private Color lockedColor = new Color(0.95f, 0.22f, 0.18f, 1f);
        [SerializeField] private Color unlockedColor = new Color(0.18f, 0.95f, 0.42f, 1f);
        [SerializeField] private float emissionIntensity = 2.4f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock _mpb;
        private bool _initialized;
        private bool _lastOpen;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            ApplyState(targetDoor != null && targetDoor.IsOpen.Value);
        }

        private void Update()
        {
            if (targetDoor == null)
                return;

            bool isOpen = targetDoor.IsOpen.Value;
            if (!_initialized || isOpen != _lastOpen)
                ApplyState(isOpen);
        }

        private void ApplyState(bool isOpen)
        {
            _initialized = true;
            _lastOpen = isOpen;

            if (indicatorRenderers == null || indicatorRenderers.Length == 0)
                return;

            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();

            Color color = isOpen ? unlockedColor : lockedColor;
            Color emission = color * emissionIntensity;

            for (int i = 0; i < indicatorRenderers.Length; i++)
            {
                Renderer r = indicatorRenderers[i];
                if (r == null)
                    continue;

                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, color);
                _mpb.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
