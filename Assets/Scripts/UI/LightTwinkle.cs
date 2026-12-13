using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.UI
{
    [RequireComponent(typeof(Image))]
    public class LightTwinkle : MonoBehaviour
    {
        public float period = 3f;
        public float minAlpha = 0.7f;
        public float offset;

        private Image _img;

        private void Awake() => _img = GetComponent<Image>();

        private void Update()
        {
            if (_img == null || period <= 0.01f)
                return;
            float p = Mathf.Repeat((Time.unscaledTime + offset) / period, 1f);
            float a = Mathf.Lerp(1f, minAlpha, 1f - Mathf.Abs(p * 2f - 1f));
            Color c = _img.color;
            c.a = a;
            _img.color = c;
        }
    }
}
