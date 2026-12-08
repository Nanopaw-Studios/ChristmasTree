using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>
    /// The heavy two-leaf sliding gate in the nursery archway. It shudders loose, rumbles
    /// sideways into the wall pockets and slams to a stop, flooding the hall with nursery
    /// light, then shuts itself once the player wanders off. Everything you hear is
    /// synthesised at runtime, so the component needs no audio assets.
    /// </summary>
    [DisallowMultipleComponent]
    public class WarehouseDoor : MonoBehaviour
    {
        [Header("Rig")]
        [SerializeField] private Transform leafA;
        [SerializeField] private Transform leafB;

        [Header("Slide")]
        [SerializeField] private float slideDistance = 12.2f;
        [SerializeField] private float crackDistance = 0.14f;
        [SerializeField] private float unlatchDuration = 0.3f;
        [SerializeField] private float slideDuration = 1.05f;
        [SerializeField] private float overshoot = 0.26f;
        [SerializeField] private float settleDuration = 0.3f;
        [SerializeField] private float closeDuration = 2f;

        [Header("Trigger")]
        [SerializeField] private Vector3 doorCentre = new Vector3(45.18f, 6.4f, 8f);
        [SerializeField] private float openRadius = 11f;
        [SerializeField] private float closeRadius = 17f;
        [SerializeField] private float closeDelay = 4f;

        [Header("Feel")]
        [SerializeField] private Light interiorLight;
        [SerializeField] private float interiorIntensity = 7f;
        [SerializeField] private float shakeStrength = 1f;
        [SerializeField] private bool autoTrigger = true;

        public enum State
        {
            Closed,
            Unlatching,
            Sliding,
            Settling,
            Open,
            Closing
        }

        private State _state = State.Closed;
        private float _timer;
        private float _offset;
        private float _awayTime;
        private float _light;
        private float _flash;
        private float _scanTimer;
        private bool _groaned;

        private Vector3 _restA;
        private Vector3 _restB;

        private readonly List<ElfPlayerController> _players = new List<ElfPlayerController>();

        private AudioSource _oneShot;
        private AudioSource _loop;
        private AudioClip _latchClip;
        private AudioClip _groanClip;
        private AudioClip _rumbleClip;
        private AudioClip _slamClip;

        public State CurrentState => _state;
        public bool IsOpen => _state == State.Open;
        public bool IsMoving => _state == State.Unlatching || _state == State.Sliding || _state == State.Closing;

        public void Configure(Transform a, Transform b, Vector3 centre, Light light)
        {
            leafA = a;
            leafB = b;
            doorCentre = centre;
            interiorLight = light;
            CacheRests();
        }

        private void Awake()
        {
            CacheRests();
            BuildAudio();
            ApplyOffset(0f);
            if (interiorLight != null)
                interiorLight.intensity = 0f;
        }

        private void Start()
        {
            RefreshPlayers();
        }

        private void CacheRests()
        {
            if (leafA != null)
                _restA = leafA.localPosition;
            if (leafB != null)
                _restB = leafB.localPosition;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            RefreshPlayers();

            bool near = PlayerWithin(openRadius);
            bool insideKeepOpen = PlayerWithin(closeRadius);

            switch (_state)
            {
                case State.Closed:
                    if (autoTrigger && near)
                        BeginOpen();
                    break;

                case State.Unlatching:
                    TickUnlatch(dt);
                    break;

                case State.Sliding:
                    TickSlide(dt);
                    break;

                case State.Settling:
                    TickSettle(dt);
                    break;

                case State.Open:
                    _offset = slideDistance;
                    ApplyOffset(_offset);
                    if (!insideKeepOpen)
                    {
                        _awayTime += dt;
                        if (_awayTime >= closeDelay)
                            BeginClose();
                    }
                    else
                    {
                        _awayTime = 0f;
                    }
                    break;

                case State.Closing:
                    TickClose(dt);
                    if (near)
                        BeginOpen();
                    break;
            }

            UpdateLight(dt);
            UpdateRumble();
        }

        // ---------------------------------------------------------------- states

        private void BeginOpen()
        {
            if (_state == State.Sliding || _state == State.Unlatching)
                return;

            _state = State.Unlatching;
            _timer = 0f;
            _awayTime = 0f;
            Play(_latchClip, 0.9f, 1.05f, 0.95f);
        }

        private void TickUnlatch(float dt)
        {
            _timer += dt;
            float t = Mathf.Clamp01(_timer / Mathf.Max(0.01f, unlatchDuration));

            // the leaves shiver in their tracks before the latch lets go
            float shiver = Mathf.Sin(_timer * 41f) * 0.05f * (1f - t) + Mathf.Sin(_timer * 7.3f) * 0.02f;
            _offset = crackDistance * Mathf.SmoothStep(0f, 1f, t) + shiver;
            ApplyOffset(_offset);

            if (_timer >= unlatchDuration * 0.35f && !_groaned)
            {
                _groaned = true;
                Play(_groanClip, 0.82f, 0.92f, 0.9f);
            }

            if (t >= 1f)
            {
                _state = State.Sliding;
                _timer = 0f;
            }
        }

        private void TickSlide(float dt)
        {
            _timer += dt;
            float t = Mathf.Clamp01(_timer / Mathf.Max(0.01f, slideDuration));

            // a heavy push that runs away from you and crashes into the wall stops
            float eased = Mathf.Pow(t, 1.6f);
            _offset = Mathf.Lerp(crackDistance, slideDistance + overshoot, eased);
            ApplyOffset(_offset);

            if (t >= 1f)
            {
                _state = State.Settling;
                _timer = 0f;
                Slam();
            }
        }

        private void TickSettle(float dt)
        {
            _timer += dt;
            float t = Mathf.Clamp01(_timer / Mathf.Max(0.01f, settleDuration));
            float recoil = Mathf.Cos(t * Mathf.PI * 1.5f) * (1f - t);
            _offset = slideDistance + overshoot * recoil;
            ApplyOffset(_offset);

            if (t >= 1f)
            {
                _state = State.Open;
                _offset = slideDistance;
                ApplyOffset(_offset);
            }
        }

        private void BeginClose()
        {
            if (_state == State.Closing)
                return;

            _state = State.Closing;
            _timer = 0f;
            _groaned = false;
            Play(_latchClip, 0.72f, 0.85f, 0.6f);
        }

        private void TickClose(float dt)
        {
            _timer += dt;
            float t = Mathf.Clamp01(_timer / Mathf.Max(0.01f, closeDuration));
            float eased = Mathf.Pow(t, 1.35f);
            _offset = Mathf.Lerp(slideDistance, 0f, eased);
            ApplyOffset(_offset);

            if (t >= 1f)
            {
                _state = State.Closed;
                _offset = 0f;
                ApplyOffset(0f);
                Play(_slamClip, 0.88f, 0.96f, 0.7f);
                Shake(shakeStrength * 0.7f);
                _flash = 0.6f;
            }
        }

        private void Slam()
        {
            Play(_slamClip, 0.94f, 1.02f, 1f);
            Shake(shakeStrength);
            _flash = 2.6f;
        }

        // ---------------------------------------------------------------- helpers

        private void ApplyOffset(float offset)
        {
            if (leafA != null)
                leafA.localPosition = _restA + Vector3.forward * offset;
            if (leafB != null)
                leafB.localPosition = _restB - Vector3.forward * offset;
        }

        private void RefreshPlayers()
        {
            _scanTimer -= Time.deltaTime;
            if (_scanTimer > 0f)
                return;

            _scanTimer = 0.35f;
            _players.Clear();
            _players.AddRange(FindObjectsByType<ElfPlayerController>());
        }

        private bool PlayerWithin(float radius)
        {
            for (int i = 0; i < _players.Count; i++)
            {
                ElfPlayerController p = _players[i];
                if (p == null)
                    continue;

                Vector3 pos = p.WorldPosition;

                // only count players standing in the hall or the tunnel itself, not the nursery wing
                float hallSide = doorCentre.x - pos.x;
                if (hallSide < -4.5f || hallSide > radius)
                    continue;
                if (Mathf.Abs(pos.z - doorCentre.z) > 12.5f)
                    continue;
                if (pos.y < -2f || pos.y > 14.5f)
                    continue;

                return true;
            }

            return false;
        }

        private void Shake(float amount)
        {
            ElfPlayerController local = null;
            for (int i = 0; i < _players.Count; i++)
            {
                if (_players[i] != null && !_players[i].IsRemoteProxy)
                {
                    local = _players[i];
                    break;
                }
            }

            if (local == null)
                return;

            float distance = Vector3.Distance(local.WorldPosition, doorCentre);
            float falloff = Mathf.Clamp01(1f - distance / 55f);
            if (falloff <= 0.001f)
                return;

            local.AddCameraShake(amount * falloff);
        }

        private void UpdateLight(float dt)
        {
            if (interiorLight == null)
                return;

            float target = _state == State.Open || _state == State.Sliding || _state == State.Settling
                ? interiorIntensity
                : 0f;

            _light = Mathf.MoveTowards(_light, target, dt * 4.5f);
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 5.5f);
            interiorLight.intensity = _light + _flash;
        }

        private void UpdateRumble()
        {
            if (_loop == null)
                return;

            float speed = 0f;
            if (_state == State.Sliding || _state == State.Closing)
                speed = Mathf.Clamp01(Mathf.Abs(Mathf.Sin(_timer * 6f)) * 0.6f + 0.55f);
            else if (_state == State.Unlatching)
                speed = 0.28f;

            _loop.volume = Mathf.MoveTowards(_loop.volume, 0.55f * speed, Time.deltaTime * 2.5f);
            _loop.pitch = Mathf.Lerp(0.82f, 1.12f, speed);
            if (_loop.volume > 0.001f && !_loop.isPlaying)
                _loop.Play();
        }

        private void Play(AudioClip clip, float minPitch, float maxPitch, float volume)
        {
            if (_oneShot == null || clip == null)
                return;

            _oneShot.pitch = UnityEngine.Random.Range(minPitch, maxPitch);
            _oneShot.PlayOneShot(clip, volume);
        }

        // ---------------------------------------------------------------- audio

        private void BuildAudio()
        {
            _oneShot = gameObject.AddComponent<AudioSource>();
            ConfigureSource(_oneShot);

            _loop = gameObject.AddComponent<AudioSource>();
            ConfigureSource(_loop);
            _loop.loop = true;
            _loop.volume = 0f;

            SFXLibrary lib = SFXLibrary.Load();
            if (lib == null)
            {
                Debug.LogWarning("[WarehouseDoor] SFXLibrary not found at Resources/SFXLibrary.");
                return;
            }

            _latchClip = lib.SFX_DoorLatch;
            _groanClip = lib.SFX_DoorGroan;
            _rumbleClip = lib.SFX_DoorRumble;
            _slamClip = lib.SFX_DoorSlam;
            _loop.clip = _rumbleClip;
        }

        private static void ConfigureSource(AudioSource source)
        {
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 7f;
            source.maxDistance = 110f;
            source.dopplerLevel = 0f;
            source.spread = 40f;
        }
    }
}
