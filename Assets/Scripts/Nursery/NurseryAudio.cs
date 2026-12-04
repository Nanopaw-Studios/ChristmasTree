using UnityEngine;

namespace ChristmasTree.Nursery
{
    public class NurseryAudio : MonoBehaviour
    {
        public static NurseryAudio Instance { get; private set; }

        private AudioSource _sfxSource;
        private AudioClip _plantClip;
        private AudioClip _waterClip;
        private AudioClip _grownClip;
        private AudioClip _axeSwingClip;
        private AudioClip _axeChopClip;
        private AudioClip _axeCleaveClip;
        private AudioClip _knifeScrapeClip;
        private AudioClip _knifeSlipClip;
        private AudioClip _shearsSnapClip;
        private AudioClip _sawStrokeClip;
        private AudioClip _stumpClearClip;
        private AudioClip _unlockClip;

        public static NurseryAudio EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var existing = FindAnyObjectByType<NurseryAudio>();
            if (existing != null)
                return existing;

            var go = GameObject.Find("/GameSystems");
            if (go == null)
                go = new GameObject("NurseryAudio");
            return go.AddComponent<NurseryAudio>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            BuildClips();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void BuildClips()
        {
            _plantClip = CreateTone("SFX_PlantSapling", 0.20f, t =>
            {
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 70f, t * 5f) * t) * Mathf.Exp(-14f * t) * 0.45f;
                float rustle = Mathf.Sin(t * 6200f) * Mathf.Sin(Mathf.PI * t / 0.20f) * 0.12f;
                return thump + rustle;
            });

            _waterClip = CreateTone("SFX_WaterPour", 0.48f, t =>
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.48f));
                float n1 = Mathf.Sin(t * 4800f + Mathf.Sin(t * 95f) * 3f);
                float n2 = Mathf.Sin(t * 7300f + Mathf.Cos(t * 140f) * 2f);
                float drip = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(540f, 920f, (t * 4f) % 1f) * t) * 0.22f;
                return ((n1 + n2) * 0.14f + drip) * env;
            });

            _grownClip = CreateTone("SFX_TreeGrown", 0.55f, t =>
            {
                float f = t < 0.16f ? 523.25f : (t < 0.32f ? 659.25f : 783.99f);
                float tone = Mathf.Sin(2f * Mathf.PI * f * t) * 0.30f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.10f;
                return tone * Mathf.Exp(-3.8f * (t % 0.17f));
            });

            _axeSwingClip = CreateTone("SFX_AxeSwing", 0.16f, t =>
            {
                float f = Mathf.Lerp(320f, 110f, t / 0.16f);
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.16f));
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.22f + Mathf.Sin(t * 5400f) * 0.12f) * env;
            });

            _axeChopClip = CreateTone("SFX_AxeChop", 0.24f, t =>
            {
                float wood = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 68f, Mathf.Clamp01(t * 9f)) * t) * Mathf.Exp(-14f * t) * 0.65f;
                float crack = Mathf.Sin(t * 8900f) * Mathf.Exp(-26f * t) * 0.35f;
                return wood + crack;
            });

            _axeCleaveClip = CreateTone("SFX_AxeCleave", 0.32f, t =>
            {
                float bass = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(230f, 52f, Mathf.Clamp01(t * 7f)) * t) * Mathf.Exp(-10f * t) * 0.72f;
                float snap = Mathf.Sin(t * 10500f) * Mathf.Exp(-20f * t) * 0.40f;
                return bass + snap;
            });

            _knifeScrapeClip = CreateTone("SFX_KnifeScrape", 0.10f, t =>
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.10f));
                float metal = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(1600f, 2300f, t / 0.10f) * t) * 0.18f;
                float rasp = Mathf.Sin(t * 9600f) * 0.22f;
                return (metal + rasp) * env;
            });

            _knifeSlipClip = CreateTone("SFX_KnifeSlip", 0.22f, t =>
            {
                float ping = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(980f, 420f, t / 0.22f) * t) * Mathf.Exp(-12f * t) * 0.38f;
                return ping;
            });

            _shearsSnapClip = CreateTone("SFX_ShearsSnap", 0.14f, t =>
            {
                float click = Mathf.Sin(2f * Mathf.PI * 1950f * t) * Mathf.Exp(-34f * t) * 0.45f;
                float snip = Mathf.Sin(t * 11200f) * Mathf.Exp(-28f * t) * 0.35f;
                float wood = Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-18f * t) * 0.25f;
                return click + snip + wood;
            });

            _sawStrokeClip = CreateTone("SFX_SawStroke", 0.18f, t =>
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f));
                float teeth = Mathf.Sin(2f * Mathf.PI * 360f * t + Mathf.Sin(t * 280f) * 2.5f) * 0.22f;
                float grit = Mathf.Sin(t * 7800f) * 0.24f;
                return (teeth + grit) * env;
            });

            _stumpClearClip = CreateTone("SFX_StumpClear", 0.28f, t =>
            {
                float f = Mathf.Lerp(280f, 140f, t / 0.28f);
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-8f * t) * 0.35f;
            });

            _unlockClip = CreateTone("SFX_ToolUnlocked", 0.65f, t =>
            {
                float f = t < 0.13f ? 523.25f : (t < 0.26f ? 659.25f : (t < 0.39f ? 783.99f : 1046.50f));
                float seg = t < 0.39f ? (t % 0.13f) : (t - 0.39f);
                float wave = Mathf.Sin(2f * Mathf.PI * f * t) * 0.30f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.10f;
                return wave * Mathf.Exp(-5.0f * seg);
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

        public void PlayPlantSapling() => Play(_plantClip, 0.94f, 1.08f, 0.72f);
        public void PlayWaterPour() => Play(_waterClip, 0.94f, 1.06f, 0.72f);
        public void PlayTreeGrown() => Play(_grownClip, 0.98f, 1.04f, 0.70f);
        public void PlayAxeSwing() => Play(_axeSwingClip, 0.92f, 1.08f, 0.60f);
        public void PlayAxeChop() => Play(_axeChopClip, 0.90f, 1.12f, 0.85f);
        public void PlayAxeCleave() => Play(_axeCleaveClip, 0.94f, 1.06f, 0.90f);
        public void PlayKnifeScrape() => Play(_knifeScrapeClip, 0.92f, 1.12f, 0.68f);
        public void PlayKnifeSlip() => Play(_knifeSlipClip, 0.90f, 1.08f, 0.62f);
        public void PlayShearsSnap() => Play(_shearsSnapClip, 0.92f, 1.10f, 0.82f);
        public void PlaySawStroke() => Play(_sawStrokeClip, 0.88f, 1.14f, 0.72f);
        public void PlayStumpClear() => Play(_stumpClearClip, 0.95f, 1.05f, 0.60f);
        public void PlayToolUnlocked() => Play(_unlockClip, 0.99f, 1.01f, 0.78f);

        private void Play(AudioClip clip, float minPitch, float maxPitch, float volume)
        {
            if (_sfxSource == null || clip == null)
                return;
            _sfxSource.pitch = Random.Range(minPitch, maxPitch);
            _sfxSource.PlayOneShot(clip, volume);
        }
    }
}
