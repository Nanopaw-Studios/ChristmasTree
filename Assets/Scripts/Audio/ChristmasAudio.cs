using UnityEngine;

namespace ChristmasTree
{
    public class ChristmasAudio : MonoBehaviour
    {
        public static ChristmasAudio Instance { get; private set; }

        private AudioSource _sfxSource;
        private AudioSource _musicSource;

        private AudioClip _pickup;
        private AudioClip _drop;
        private AudioClip _throwWhoosh;
        private AudioClip _attachBranch;
        private AudioClip _attachBauble;
        private AudioClip _attachLights;
        private AudioClip _attachStar;
        private AudioClip _detach;
        private AudioClip _logCreak;
        private AudioClip _logThud;
        private AudioClip _boostBoing;
        private AudioClip _switchClunk;
        private AudioClip _switchLocked;
        private AudioClip _rippleChime;
        private AudioClip _finaleMusic;
        private AudioClip _bedtimeWarning;
        private AudioClip _countdownTick;
        private AudioClip _quartersLocked;
        private AudioClip _wakeUpChime;
        private AudioClip _tiredBreath;
        private AudioClip _footstep;
        private AudioClip _jump;
        private AudioClip _land;

        private const string PrefVolume = "Menu_Volume";
        private float _masterVolume = 0.85f;
        public float MasterVolume
        {
            get => _masterVolume;
            set
            {
                _masterVolume = Mathf.Clamp01(value);
                AudioListener.volume = _masterVolume;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.spatialBlend = 0f;
            _musicSource.loop = false;

            BuildProceduralClips();
            _masterVolume = PlayerPrefs.GetFloat(PrefVolume, _masterVolume);
            AudioListener.volume = _masterVolume;
        }

        private void BuildProceduralClips()
        {
            _pickup = CreateTone("SFX_Pickup", 0.11f, t =>
            {
                float f = Mathf.Lerp(360f, 540f, t);
                return Mathf.Sin(2f * Mathf.PI * f * t) * (1f - t) * 0.35f;
            });

            _drop = CreateTone("SFX_Drop", 0.14f, t =>
            {
                float f = Mathf.Lerp(180f, 95f, t);
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-14f * t) * 0.4f;
            });

            _throwWhoosh = CreateTone("SFX_Throw", 0.18f, t =>
            {
                float f = Mathf.Lerp(260f, 120f, t);
                float noise = Mathf.Sin(t * 9700f) * 0.15f;
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.25f + noise) * Mathf.Sin(Mathf.PI * t);
            });

            _attachBranch = CreateTone("SFX_AttachBranch", 0.18f, t =>
            {
                float f1 = Mathf.Lerp(140f, 220f, t * 4f);
                return (Mathf.Sin(2f * Mathf.PI * f1 * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 330f * t))
                    * Mathf.Exp(-11f * t) * 0.42f;
            });

            _attachBauble = CreateTone("SFX_AttachBauble", 0.28f, t =>
            {
                float bell = Mathf.Sin(2f * Mathf.PI * 1180f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 2360f * t);
                return bell * Mathf.Exp(-9f * t) * 0.3f;
            });

            _attachLights = CreateTone("SFX_AttachLights", 0.26f, t =>
            {
                float c1 = Mathf.Sin(2f * Mathf.PI * 784f * t);
                float c2 = Mathf.Sin(2f * Mathf.PI * 1046f * t);
                return (c1 + c2) * 0.5f * Mathf.Exp(-8f * t) * 0.3f;
            });

            _attachStar = CreateTone("SFX_AttachStar", 0.55f, t =>
            {
                float s = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.35f
                        + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.30f
                        + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.30f
                        + Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 0.25f;
                return s * Mathf.Exp(-4f * t) * 0.32f;
            });

            _detach = CreateTone("SFX_Detach", 0.12f, t =>
            {
                float f = Mathf.Lerp(420f, 220f, t * 3f);
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-14f * t) * 0.35f;
            });

            _logCreak = CreateTone("SFX_LogCreak", 0.22f, t =>
            {
                float f = 110f + 25f * Mathf.Sin(t * 42f);
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Sin(Mathf.PI * t) * 0.28f;
            });

            _logThud = CreateTone("SFX_LogThud", 0.42f, t =>
            {
                float f = Mathf.Lerp(115f, 45f, Mathf.Clamp01(t * 4f));
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-7f * t) * 0.65f;
            });

            _boostBoing = CreateTone("SFX_BoostBoing", 0.35f, t =>
            {
                float f = Mathf.Lerp(210f, 680f, t) + 35f * Mathf.Sin(t * 70f);
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-5.5f * t) * 0.4f;
            });

            _switchClunk = CreateTone("SFX_SwitchClunk", 0.20f, t =>
            {
                float f = Mathf.Lerp(260f, 90f, Mathf.Clamp01(t * 5f));
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-13f * t) * 0.55f;
            });

            _switchLocked = CreateTone("SFX_SwitchLocked", 0.18f, t =>
            {
                return Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 150f * t)) * Mathf.Exp(-14f * t) * 0.22f;
            });

            _rippleChime = CreateTone("SFX_RippleChime", 0.32f, t =>
            {
                float s = Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 1760f * t);
                return s * Mathf.Exp(-8f * t) * 0.26f;
            });

            _finaleMusic = BuildFinaleMusicClip();

            _bedtimeWarning = CreateTone("SFX_BedtimeWarning", 0.65f, t =>
            {
                float f = t < 0.30f ? 523.25f : 392.0f;
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-3.5f * (t % 0.32f)) * 0.35f;
            });

            _countdownTick = CreateTone("SFX_CountdownTick", 0.08f, t =>
                Mathf.Sin(2f * Mathf.PI * 980f * t) * Mathf.Exp(-24f * t) * 0.30f);

            _quartersLocked = CreateTone("SFX_QuartersLocked", 0.35f, t =>
                Mathf.Sin(2f * Mathf.PI * 110f * t) * Mathf.Exp(-9f * t) * 0.45f);

            _wakeUpChime = CreateTone("SFX_WakeUpChime", 0.70f, t =>
            {
                float f = t < 0.22f ? 523.25f : (t < 0.44f ? 659.25f : 783.99f);
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-4.0f * (t % 0.23f)) * 0.32f;
            });

            _tiredBreath = CreateTone("SFX_TiredBreath", 0.55f, t =>
            {
                float env = Mathf.Sin(Mathf.PI * (t / 0.55f));
                float noise = Mathf.Sin(t * 1730f) * 0.25f + Mathf.Sin(t * 2910f) * 0.15f;
                return noise * env * 0.14f;
            });

            _footstep = CreateTone("SFX_Footstep", 0.09f, t =>
            {
                float f = Mathf.Lerp(95f, 55f, t / 0.09f);
                float thump = Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f;
                float scuff = Mathf.Sin(t * 3100f) * 0.12f * Mathf.Exp(-35f * t);
                return (thump + scuff) * Mathf.Exp(-26f * t);
            });

            _jump = CreateTone("SFX_Jump", 0.13f, t =>
            {
                float f = Mathf.Lerp(180f, 320f, t / 0.13f);
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Sin(Mathf.PI * (t / 0.13f)) * 0.30f;
            });

            _land = CreateTone("SFX_Land", 0.16f, t =>
            {
                float f = Mathf.Lerp(110f, 48f, Mathf.Clamp01(t / 0.12f));
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-18f * t) * 0.60f;
            });
        }

        private static AudioClip CreateTone(string clipName, float duration, System.Func<float, float> sampleFunc)
        {
            const int sampleRate = 44100;
            int count = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                data[i] = Mathf.Clamp(sampleFunc(t), -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(clipName, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildFinaleMusicClip()
        {
            const int sampleRate = 44100;
            const float duration = 14f;
            int totalSamples = Mathf.RoundToInt(duration * sampleRate);
            float[] data = new float[totalSamples];

            float[] notes =
            {
                523.25f, 659.25f, 783.99f, 1046.50f,
                987.77f, 783.99f, 659.25f, 523.25f,
                587.33f, 698.46f, 880.00f, 1174.66f,
                1046.50f, 783.99f, 659.25f, 523.25f,
                523.25f, 659.25f, 783.99f, 880.00f,
                783.99f, 698.46f, 659.25f, 587.33f,
                523.25f, 659.25f, 783.99f, 1046.50f
            };
            float[] bass = { 130.81f, 130.81f, 174.61f, 130.81f, 146.83f, 196.00f, 130.81f };

            float stepDur = 0.45f;
            for (int n = 0; n < notes.Length; n++)
            {
                float startTime = n * stepDur;
                int startIdx = Mathf.RoundToInt(startTime * sampleRate);
                int len = Mathf.RoundToInt(0.95f * sampleRate);
                float freq = notes[n];
                float bassFreq = bass[Mathf.Min(n / 4, bass.Length - 1)];

                for (int j = 0; j < len && startIdx + j < totalSamples; j++)
                {
                    float lt = (float)j / sampleRate;
                    float env = Mathf.Min(1f, lt * 60f) * Mathf.Exp(-3.4f * lt);
                    float chime = Mathf.Sin(2f * Mathf.PI * freq * lt) * 0.24f
                                + Mathf.Sin(2f * Mathf.PI * freq * 2f * lt) * 0.08f;
                    float pad = Mathf.Sin(2f * Mathf.PI * bassFreq * lt) * 0.14f;
                    data[startIdx + j] = Mathf.Clamp(data[startIdx + j] + (chime + pad) * env, -0.9f, 0.9f);
                }
            }

            AudioClip clip = AudioClip.Create("SFX_FinaleMusic", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void PlayPickup() => Play(_pickup, 0.95f, 1.08f, 0.65f);
        public void PlayDrop() => Play(_drop, 0.9f, 1.1f, 0.55f);
        public void PlayThrow() => Play(_throwWhoosh, 0.95f, 1.12f, 0.65f);
        public void PlayDetach() => Play(_detach, 0.95f, 1.05f, 0.6f);
        public void PlayLogCreak() => Play(_logCreak, 0.9f, 1.15f, 0.45f);
        public void PlayLogThud() => Play(_logThud, 0.95f, 1.05f, 0.9f);
        public void PlayBoostBoing() => Play(_boostBoing, 0.95f, 1.08f, 0.75f);
        public void PlaySwitchClunk() => Play(_switchClunk, 0.95f, 1.05f, 0.85f);
        public void PlaySwitchLocked() => Play(_switchLocked, 0.95f, 1.05f, 0.6f);
        public void PlayStarIgnite() => Play(_attachStar, 1.0f, 1.0f, 0.95f);
        public void PlayBedtimeWarning() => Play(_bedtimeWarning, 1.0f, 1.0f, 0.75f);
        public void PlayCountdownTick() => Play(_countdownTick, 0.98f, 1.02f, 0.55f);
        public void PlayQuartersLocked() => Play(_quartersLocked, 0.96f, 1.02f, 0.80f);
        public void PlayWakeUpChime() => Play(_wakeUpChime, 1.0f, 1.0f, 0.75f);
        public void PlayTiredBreath() => Play(_tiredBreath, 0.92f, 1.08f, 0.45f);
        public void PlayFootstep(bool sprinting) => Play(_footstep, 0.86f, 1.14f, sprinting ? 0.34f : 0.22f);
        public void PlayJump() => Play(_jump, 0.94f, 1.08f, 0.28f);
        public void PlayLand(float impactStrength) => Play(_land, 0.88f, 1.06f, Mathf.Lerp(0.22f, 0.58f, Mathf.Clamp01(impactStrength)));

        public void PlayAttach(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Branch:
                    Play(_attachBranch, 0.92f, 1.10f, 0.75f);
                    break;
                case ItemCategory.Bauble:
                    Play(_attachBauble, 0.90f, 1.18f, 0.70f);
                    break;
                case ItemCategory.FairyLights:
                    Play(_attachLights, 0.95f, 1.08f, 0.75f);
                    break;
                case ItemCategory.Star:
                    Play(_attachStar, 1.0f, 1.0f, 0.9f);
                    break;
                default:
                    Play(_attachBranch, 0.95f, 1.05f, 0.65f);
                    break;
            }
        }

        public void PlayRippleChime(float normalizedHeight)
        {
            _sfxSource.pitch = Mathf.Lerp(0.78f, 1.55f, Mathf.Clamp01(normalizedHeight));
            _sfxSource.PlayOneShot(_rippleChime, 0.45f);
        }

        public void PlayFinaleMusic()
        {
            if (_musicSource != null && _finaleMusic != null)
            {
                _musicSource.volume = 0.72f;
                _musicSource.clip = _finaleMusic;
                _musicSource.Play();
            }
        }

        private void Play(AudioClip clip, float minPitch, float maxPitch, float volume)
        {
            if (_sfxSource == null || clip == null)
                return;
            _sfxSource.pitch = Random.Range(minPitch, maxPitch);
            _sfxSource.PlayOneShot(clip, volume);
        }
    }
}
