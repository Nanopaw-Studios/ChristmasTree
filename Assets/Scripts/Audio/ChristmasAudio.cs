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

            LoadClipsFromLibrary();
            _masterVolume = PlayerPrefs.GetFloat(PrefVolume, _masterVolume);
            AudioListener.volume = _masterVolume;
        }

        private void LoadClipsFromLibrary()
        {
            SFXLibrary lib = SFXLibrary.Load();
            if (lib == null)
            {
                Debug.LogWarning("[ChristmasAudio] SFXLibrary not found at Resources/SFXLibrary.");
                return;
            }

            _pickup = lib.SFX_Pickup;
            _drop = lib.SFX_Drop;
            _throwWhoosh = lib.SFX_Throw;
            _attachBranch = lib.SFX_AttachBranch;
            _attachBauble = lib.SFX_AttachBauble;
            _attachLights = lib.SFX_AttachLights;
            _attachStar = lib.SFX_AttachStar;
            _detach = lib.SFX_Detach;
            _logCreak = lib.SFX_LogCreak;
            _logThud = lib.SFX_LogThud;
            _boostBoing = lib.SFX_BoostBoing;
            _switchClunk = lib.SFX_SwitchClunk;
            _switchLocked = lib.SFX_SwitchLocked;
            _rippleChime = lib.SFX_RippleChime;
            _finaleMusic = lib.SFX_FinaleMusic;
            _bedtimeWarning = lib.SFX_BedtimeWarning;
            _countdownTick = lib.SFX_CountdownTick;
            _quartersLocked = lib.SFX_QuartersLocked;
            _wakeUpChime = lib.SFX_WakeUpChime;
            _tiredBreath = lib.SFX_TiredBreath;
            _footstep = lib.SFX_Footstep;
            _jump = lib.SFX_Jump;
            _land = lib.SFX_Land;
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
