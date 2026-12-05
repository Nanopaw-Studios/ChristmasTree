using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>
    /// The heavy two-leaf gate in the nursery archway. It cracks open with a groan, swings wide,
    /// slams into its stops and floods the hall with nursery light, then shuts itself once the
    /// player wanders off. Everything you hear is synthesised at runtime, so the component needs
    /// no audio assets.
    /// </summary>
    [DisallowMultipleComponent]
    public class WarehouseDoor : MonoBehaviour
    {
        [Header("Rig")]
        [SerializeField] private Transform hingeA;
        [SerializeField] private Transform hingeB;

        [Header("Swing")]
        [SerializeField, Range(60f, 130f)] private float openAngle = 100f;
        [SerializeField] private float crackAngle = 1.8f;
        [SerializeField] private float unlatchDuration = 0.95f;
        [SerializeField] private float swingDuration = 2.05f;
        [SerializeField] private float overshoot = 3.6f;
        [SerializeField] private float settleDuration = 0.6f;
        [SerializeField] private float closeDuration = 2.5f;

        [Header("Trigger")]
        [SerializeField] private Vector3 doorCentre = new Vector3(43.21f, 6.4f, 8f);
        [SerializeField] private float openRadius = 9f;
        [SerializeField] private float closeRadius = 15f;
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
            Swinging,
            Settling,
            Open,
            Closing
        }

        private State _state = State.Closed;
        private float _timer;
        private float _angle;
        private float _awayTime;
        private float _light;
        private float _flash;
        private float _scanTimer;

        private readonly List<ElfPlayerController> _players = new List<ElfPlayerController>();

        private AudioSource _oneShot;
        private AudioSource _loop;
        private AudioClip _latchClip;
        private AudioClip _groanClip;
        private AudioClip _rumbleClip;
        private AudioClip _slamClip;

        public State CurrentState => _state;
        public bool IsOpen => _state == State.Open;
        public bool IsMoving => _state == State.Unlatching || _state == State.Swinging || _state == State.Closing;

        public void Configure(Transform a, Transform b, Vector3 centre, Light light)
        {
            hingeA = a;
            hingeB = b;
            doorCentre = centre;
            interiorLight = light;
        }

        private void Awake()
        {
            BuildAudio();
            ApplyAngle(0f);
            if (interiorLight != null)
                interiorLight.intensity = 0f;
        }

        private void Start()
        {
            RefreshPlayers();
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

                case State.Swinging:
                    TickSwing(dt);
                    break;

                case State.Settling:
                    TickSettle(dt);
                    break;

                case State.Open:
                    _angle = openAngle;
                    ApplyAngle(_angle);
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
            if (_state == State.Swinging || _state == State.Unlatching)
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
            float shiver = Mathf.Sin(_timer * 41f) * 0.45f * (1f - t) + Mathf.Sin(_timer * 7.3f) * 0.18f;
            _angle = crackAngle * Mathf.SmoothStep(0f, 1f, t) + shiver;
            ApplyAngle(_angle);

            if (_timer >= unlatchDuration * 0.35f && !_groaned)
            {
                _groaned = true;
                Play(_groanClip, 0.82f, 0.92f, 0.9f);
            }

            if (t >= 1f)
            {
                _state = State.Swinging;
                _timer = 0f;
            }
        }

        private bool _groaned;

        private void TickSwing(float dt)
        {
            _timer += dt;
            float t = Mathf.Clamp01(_timer / Mathf.Max(0.01f, swingDuration));

            // slow, heavy push that runs away from you and crashes into the stops
            float eased = Mathf.Pow(t, 1.85f);
            _angle = Mathf.Lerp(crackAngle, openAngle + overshoot, eased);
            ApplyAngle(_angle);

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
            _angle = openAngle + overshoot * recoil;
            ApplyAngle(_angle);

            if (t >= 1f)
            {
                _state = State.Open;
                _angle = openAngle;
                ApplyAngle(_angle);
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
            _angle = Mathf.Lerp(openAngle, 0f, eased);
            ApplyAngle(_angle);

            if (t >= 1f)
            {
                _state = State.Closed;
                _angle = 0f;
                ApplyAngle(0f);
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

        private void ApplyAngle(float angle)
        {
            if (hingeA != null)
                hingeA.localRotation = Quaternion.AngleAxis(-angle, Vector3.up);
            if (hingeB != null)
                hingeB.localRotation = Quaternion.AngleAxis(angle, Vector3.up);
        }

        private void RefreshPlayers()
        {
            _scanTimer -= Time.deltaTime;
            if (_scanTimer > 0f)
                return;

            _scanTimer = 0.35f;
            _players.Clear();
            _players.AddRange(FindObjectsByType<ElfPlayerController>(FindObjectsSortMode.None));
        }

        private bool PlayerWithin(float radius)
        {
            for (int i = 0; i < _players.Count; i++)
            {
                ElfPlayerController p = _players[i];
                if (p == null)
                    continue;

                Vector3 pos = p.transform.position;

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

            float distance = Vector3.Distance(local.transform.position, doorCentre);
            float falloff = Mathf.Clamp01(1f - distance / 55f);
            if (falloff <= 0.001f)
                return;

            local.AddCameraShake(amount * falloff);
        }

        private void UpdateLight(float dt)
        {
            if (interiorLight == null)
                return;

            float target = _state == State.Open || _state == State.Swinging || _state == State.Settling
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
            if (_state == State.Swinging || _state == State.Closing)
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

            _latchClip = CreateTone("SFX_DoorLatch", 0.34f, t =>
            {
                float click = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 1450f * t)) * Mathf.Exp(-46f * t) * 0.30f;
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 54f, Mathf.Clamp01(t * 6f)) * t) * Mathf.Exp(-9f * t) * 0.55f;
                float grit = Mathf.Sin(t * 9400f) * Mathf.Exp(-30f * t) * 0.18f;
                return click + body + grit;
            });

            _groanClip = CreateTone("SFX_DoorGroan", 1.25f, t =>
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.25f));
                float f = Mathf.Lerp(62f, 41f, t) + Mathf.Sin(t * 9.4f) * 3.5f;
                float body = Mathf.Sin(2f * Mathf.PI * f * t) * 0.34f
                           + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.14f
                           + Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.07f;
                float scrape = Mathf.Sin(t * 3100f + Mathf.Sin(t * 210f) * 4f) * 0.10f;
                return (body + scrape) * env;
            });

            _rumbleClip = BuildRumbleClip();

            _slamClip = CreateTone("SFX_DoorSlam", 1.6f, t =>
            {
                float drop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(96f, 28f, Mathf.Clamp01(t * 5f)) * t) * Mathf.Exp(-5.5f * t) * 0.78f;
                float ring1 = Mathf.Sin(2f * Mathf.PI * 138f * t) * Mathf.Exp(-4.2f * t) * 0.22f;
                float ring2 = Mathf.Sin(2f * Mathf.PI * 287f * t) * Mathf.Exp(-6.0f * t) * 0.13f;
                float ring3 = Mathf.Sin(2f * Mathf.PI * 611f * t) * Mathf.Exp(-9.5f * t) * 0.07f;
                float crack = Mathf.Sin(t * 12500f) * Mathf.Exp(-38f * t) * 0.30f;
                return drop + ring1 + ring2 + ring3 + crack;
            });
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

        private static AudioClip BuildRumbleClip()
        {
            const int sampleRate = 44100;
            const float duration = 2f;
            int count = Mathf.RoundToInt(duration * sampleRate);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;

                // whole numbers of cycles over the 2 s window keep the loop seamless
                float low = Mathf.Sin(2f * Mathf.PI * 30f * t) * 0.34f
                          + Mathf.Sin(2f * Mathf.PI * 45f * t) * 0.22f
                          + Mathf.Sin(2f * Mathf.PI * 58f * t) * 0.14f;
                float grain = Mathf.Sin(2f * Mathf.PI * 210f * t) * Mathf.Sin(2f * Mathf.PI * 2f * t) * 0.06f
                            + Mathf.Sin(2f * Mathf.PI * 331f * t) * Mathf.Sin(2f * Mathf.PI * 4f * t) * 0.04f;
                float wobble = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 1f * t);
                data[i] = Mathf.Clamp((low + grain) * wobble, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("SFX_DoorRumble", count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTone(string clipName, float duration, Func<float, float> sampleFunc)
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
    }
}
