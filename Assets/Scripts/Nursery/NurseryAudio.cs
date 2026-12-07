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

            LoadClipsFromLibrary();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void LoadClipsFromLibrary()
        {
            SFXLibrary lib = SFXLibrary.Load();
            if (lib == null)
            {
                Debug.LogWarning("[NurseryAudio] SFXLibrary not found at Resources/SFXLibrary.");
                return;
            }

            _plantClip = lib.SFX_PlantSapling;
            _waterClip = lib.SFX_WaterPour;
            _grownClip = lib.SFX_TreeGrown;
            _axeSwingClip = lib.SFX_AxeSwing;
            _axeChopClip = lib.SFX_AxeChop;
            _axeCleaveClip = lib.SFX_AxeCleave;
            _knifeScrapeClip = lib.SFX_KnifeScrape;
            _knifeSlipClip = lib.SFX_KnifeSlip;
            _shearsSnapClip = lib.SFX_ShearsSnap;
            _sawStrokeClip = lib.SFX_SawStroke;
            _stumpClearClip = lib.SFX_StumpClear;
            _unlockClip = lib.SFX_ToolUnlocked;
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
