using UnityEngine;

namespace ChristmasTree.UI.FrostMenu
{
    public class FrostMenuAudio : MonoBehaviour
    {
        [Header("Optional Audio Clip Overrides")]
        [SerializeField] private AudioClip wipeLoopClip;
        [SerializeField] private AudioClip hoverShimmerClip;
        [SerializeField] private AudioClip crystalBreakClip;
        [SerializeField] private AudioClip buttonRevealClip;
        [SerializeField] private AudioClip buttonSelectCrackClip;

        [Header("Volumes")]
        [Range(0f, 1f)] [SerializeField] private float wipeMaxVolume = 0.25f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.45f;

        private AudioSource _wipeSource;
        private AudioSource _sfxSource;
        private float _nextCrystalTime;
        private float _nextHoverTime;

        private void Awake()
        {
            _wipeSource = gameObject.AddComponent<AudioSource>();
            _wipeSource.loop = true;
            _wipeSource.playOnAwake = false;
            _wipeSource.spatialBlend = 0f;
            _wipeSource.volume = 0f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            BuildPlaceholderClipsIfMissing();
            _wipeSource.clip = wipeLoopClip;
        }

        private void OnDisable()
        {
            if (_wipeSource != null && _wipeSource.isPlaying)
                _wipeSource.Stop();
        }

        public void UpdateWipeAudio(bool isWiping, float speedNormalized, float dt)
        {
            if (_wipeSource == null || wipeLoopClip == null)
                return;

            if (isWiping && !_wipeSource.isPlaying)
                _wipeSource.Play();

            float targetVol = isWiping ? Mathf.Clamp01(speedNormalized) * wipeMaxVolume : 0f;
            _wipeSource.volume = Mathf.MoveTowards(_wipeSource.volume, targetVol, dt * 3.5f);
            _wipeSource.pitch = Mathf.Lerp(0.88f, 1.18f, Mathf.Clamp01(speedNormalized));

            if (!isWiping && _wipeSource.volume <= 0.005f && _wipeSource.isPlaying)
                _wipeSource.Stop();
        }

        public void PlayHoverShimmer(float speedNormalized)
        {
            if (_sfxSource == null || hoverShimmerClip == null || Time.unscaledTime < _nextHoverTime || speedNormalized < 0.25f)
                return;
            _nextHoverTime = Time.unscaledTime + 0.45f;
            _sfxSource.PlayOneShot(hoverShimmerClip, sfxVolume * 0.2f);
        }

        public void PlayCrystalBreak()
        {
            if (_sfxSource == null || crystalBreakClip == null || Time.unscaledTime < _nextCrystalTime)
                return;
            _nextCrystalTime = Time.unscaledTime + 0.14f;
            _sfxSource.PlayOneShot(crystalBreakClip, sfxVolume * 0.45f);
        }

        public void PlayButtonRevealed()
        {
            if (_sfxSource != null && buttonRevealClip != null)
                _sfxSource.PlayOneShot(buttonRevealClip, sfxVolume * 0.65f);
        }

        public void PlayButtonCrackSelect()
        {
            if (_sfxSource != null && buttonSelectCrackClip != null)
                _sfxSource.PlayOneShot(buttonSelectCrackClip, sfxVolume * 0.85f);
        }

        private void BuildPlaceholderClipsIfMissing()
        {
            if (wipeLoopClip == null)
            {
                wipeLoopClip = CreateNoiseClip("SFX_FrostWipeLoop", 0.8f, t =>
                {
                    float n = Mathf.Sin(t * 14321f) * 0.4f + Mathf.Sin(t * 7913f) * 0.35f + Mathf.Sin(t * 3197f) * 0.25f;
                    return n * 0.22f;
                });
            }

            if (hoverShimmerClip == null)
            {
                hoverShimmerClip = CreateNoiseClip("SFX_FrostHover", 0.14f, t =>
                    Mathf.Sin(2f * Mathf.PI * 1950f * t) * Mathf.Exp(-18f * t) * 0.15f);
            }

            if (crystalBreakClip == null)
            {
                crystalBreakClip = CreateNoiseClip("SFX_IceCrystal", 0.09f, t =>
                    (Mathf.Sin(2f * Mathf.PI * 2800f * t) * 0.5f + Mathf.Sin(t * 19200f) * 0.5f) * Mathf.Exp(-28f * t) * 0.35f);
            }

            if (buttonRevealClip == null)
            {
                buttonRevealClip = CreateNoiseClip("SFX_FrostReveal", 0.25f, t =>
                    (Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.5f) * Mathf.Exp(-10f * t) * 0.28f);
            }

            if (buttonSelectCrackClip == null)
            {
                buttonSelectCrackClip = CreateNoiseClip("SFX_IceCrackSelect", 0.20f, t =>
                    (Mathf.Sin(2f * Mathf.PI * 1650f * t) * 0.45f + Mathf.Sin(t * 14800f) * 0.55f) * Mathf.Exp(-16f * t) * 0.42f);
            }
        }

        private static AudioClip CreateNoiseClip(string name, float duration, System.Func<float, float> sampleFn)
        {
            const int sampleRate = 22050;
            int count = Mathf.Max(64, Mathf.RoundToInt(duration * sampleRate));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
                data[i] = Mathf.Clamp(sampleFn((float)i / sampleRate), -1f, 1f);

            var clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
