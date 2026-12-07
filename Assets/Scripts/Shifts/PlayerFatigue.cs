using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Shifts
{
    public class PlayerFatigue : NetworkBehaviour
    {
        [Header("Fatigue Progression (0..100)")]
        [SerializeField] private float maxFatigue = 100f;
        [SerializeField] private float sleepRecoveryAmount = 65f;
        [SerializeField] private float passOutRecoveryAmount = 55f;
        [SerializeField] private float baseMissedSleepGain = 30f;
        [SerializeField] private float consecutiveMissedBonus = 15f;
        [SerializeField] private float baseFatiguePerMinute = 3.2f;
        [SerializeField] private float exertionFatiguePerMinute = 4.5f;
        [SerializeField] private float passOutThreshold = 100f;

        [Header("Tier Thresholds")]
        [SerializeField] private float slightlyTiredThreshold = 25f;
        [SerializeField] private float tiredThreshold = 50f;
        [SerializeField] private float exhaustedThreshold = 75f;

        [Header("Tier Speed Multipliers")]
        [SerializeField] private float wellRestedSpeed = 1.0f;
        [SerializeField] private float slightlyTiredSpeed = 0.93f;
        [SerializeField] private float tiredSpeed = 0.84f;
        [SerializeField] private float exhaustedSpeed = 0.72f;
        [SerializeField] private float maxFatigueSpeed = 0.65f;

        [Header("Tier Interaction Delays (Seconds)")]
        [SerializeField] private float tiredInteractionDelay = 0.12f;
        [SerializeField] private float exhaustedInteractionDelay = 0.25f;
        [SerializeField] private float maxFatigueInteractionDelay = 0.35f;

        [Header("Audio Feedback")]
        [SerializeField] private float tiredBreathInterval = 14f;

        private static readonly SyncTypeSettings FatigueSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<float> FatigueValue = new SyncVar<float>(FatigueSyncSettings);
        public readonly SyncVar<int> ConsecutiveMissedSleeps = new SyncVar<int>(FatigueSyncSettings);

        private ElfPlayerController _playerController;
        private PlayerGrabber _playerGrabber;
        private PlayerSleepController _sleepController;
        private float _serverAccumulatedFatigue;
        private float _breathTimer;

        public float CurrentFatigue => FatigueValue.Value;
        public float NormalizedFatigue => maxFatigue > 0f ? Mathf.Clamp01(FatigueValue.Value / maxFatigue) : 0f;
        public int MissedStreak => ConsecutiveMissedSleeps.Value;

        public FatigueTier CurrentTier
        {
            get
            {
                float f = FatigueValue.Value;
                if (f >= maxFatigue - 0.01f)
                    return FatigueTier.MaxFatigue;
                if (f >= exhaustedThreshold)
                    return FatigueTier.Exhausted;
                if (f >= tiredThreshold)
                    return FatigueTier.Tired;
                if (f >= slightlyTiredThreshold)
                    return FatigueTier.SlightlyTired;
                return FatigueTier.WellRested;
            }
        }

        public float MoveSpeedMultiplier
        {
            get
            {
                switch (CurrentTier)
                {
                    case FatigueTier.SlightlyTired: return slightlyTiredSpeed;
                    case FatigueTier.Tired: return tiredSpeed;
                    case FatigueTier.Exhausted: return exhaustedSpeed;
                    case FatigueTier.MaxFatigue: return maxFatigueSpeed;
                    default: return wellRestedSpeed;
                }
            }
        }

        public float InteractionDelay
        {
            get
            {
                switch (CurrentTier)
                {
                    case FatigueTier.Tired: return tiredInteractionDelay;
                    case FatigueTier.Exhausted: return exhaustedInteractionDelay;
                    case FatigueTier.MaxFatigue: return maxFatigueInteractionDelay;
                    default: return 0f;
                }
            }
        }

        public float CameraSwayAmplitude
        {
            get
            {
                switch (CurrentTier)
                {
                    case FatigueTier.SlightlyTired: return 0.02f;
                    case FatigueTier.Tired: return 0.05f;
                    case FatigueTier.Exhausted: return 0.10f;
                    case FatigueTier.MaxFatigue: return 0.14f;
                    default: return 0f;
                }
            }
        }

        public event Action<float, FatigueTier> OnFatigueChanged;

        private void Awake()
        {
            _playerController = GetComponent<ElfPlayerController>();
            _playerGrabber = GetComponent<PlayerGrabber>();
            _sleepController = GetComponent<PlayerSleepController>();
            FatigueValue.OnChange += HandleFatigueSynced;
        }

        private void OnDestroy()
        {
            FatigueValue.OnChange -= HandleFatigueSynced;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ApplyEffectsIfOwner();
        }

        public void ServerApplySleepRecovery()
        {
            if (IsSpawned && !IsServerInitialized)
                return;

            ConsecutiveMissedSleeps.Value = 0;
            _serverAccumulatedFatigue = Mathf.Clamp(FatigueValue.Value - sleepRecoveryAmount, 0f, maxFatigue);
            FatigueValue.Value = _serverAccumulatedFatigue;

            if (!IsSpawned)
                HandleFatigueSynced(0f, FatigueValue.Value, true);
        }

        public void ServerApplyPassOutRecovery()
        {
            if (IsSpawned && !IsServerInitialized)
                return;

            ConsecutiveMissedSleeps.Value = 0;
            _serverAccumulatedFatigue = Mathf.Clamp(FatigueValue.Value - passOutRecoveryAmount, 0f, maxFatigue);
            FatigueValue.Value = _serverAccumulatedFatigue;

            if (!IsSpawned)
                HandleFatigueSynced(0f, FatigueValue.Value, true);
        }

        public void ServerAddFatigue(float amount)
        {
            if (IsSpawned && !IsServerInitialized)
                return;

            _serverAccumulatedFatigue = Mathf.Clamp(Mathf.Max(_serverAccumulatedFatigue, FatigueValue.Value) + amount, 0f, maxFatigue);
            FatigueValue.Value = _serverAccumulatedFatigue;

            if (!IsSpawned)
                HandleFatigueSynced(0f, FatigueValue.Value, true);

            CheckPassOutThreshold();
        }

        public void ServerApplyMissedSleep()
        {
            if (IsSpawned && !IsServerInitialized)
                return;

            int streak = ConsecutiveMissedSleeps.Value + 1;
            ConsecutiveMissedSleeps.Value = streak;
            float gain = baseMissedSleepGain + Mathf.Max(0, streak - 1) * consecutiveMissedBonus;
            _serverAccumulatedFatigue = Mathf.Clamp(FatigueValue.Value + gain, 0f, maxFatigue);
            FatigueValue.Value = _serverAccumulatedFatigue;

            if (!IsSpawned)
                HandleFatigueSynced(0f, FatigueValue.Value, true);

            CheckPassOutThreshold();
        }

        private void CheckPassOutThreshold()
        {
            float limit = Mathf.Min(maxFatigue, passOutThreshold) - 0.01f;
            if (FatigueValue.Value >= limit && _sleepController != null && !_sleepController.IsPlayerSleeping)
                _sleepController.ServerPassOutFromFatigue();
        }

        private void HandleFatigueSynced(float prev, float next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            ApplyEffectsIfOwner();
            OnFatigueChanged?.Invoke(next, CurrentTier);
        }

        private void ApplyEffectsIfOwner()
        {
            if (IsSpawned && !IsOwner)
                return;

            if (_playerController != null)
                _playerController.SetFatigueEffects(MoveSpeedMultiplier, CameraSwayAmplitude);
            if (_playerGrabber != null)
                _playerGrabber.SetFatigueInteractionDelay(InteractionDelay);
        }

        private void Update()
        {
            bool isAuthority = !IsSpawned || IsServerInitialized;
            if (isAuthority && (_sleepController == null || !_sleepController.IsPlayerSleeping))
            {
                ShiftManager sm = ShiftManager.Instance;
                if (sm != null && (sm.Phase == ShiftPhase.Working || sm.Phase == ShiftPhase.BedtimeWarning))
                {
                    float speedNorm = _playerController != null ? _playerController.NormalizedSpeed : 0f;
                    float carryingBonus = (_playerController != null && _playerController.IsCarrying) ? 0.35f : 0f;
                    float exertionFactor = Mathf.Clamp01(speedNorm * 0.85f + carryingBonus);
                    float gainPerSec = (baseFatiguePerMinute + exertionFatiguePerMinute * exertionFactor) / 60f;

                    _serverAccumulatedFatigue = Mathf.Clamp(Mathf.Max(_serverAccumulatedFatigue, FatigueValue.Value) + gainPerSec * Time.deltaTime, 0f, maxFatigue);
                    if (_serverAccumulatedFatigue - FatigueValue.Value >= 0.5f || (_serverAccumulatedFatigue >= maxFatigue - 0.01f && FatigueValue.Value < maxFatigue - 0.01f))
                    {
                        FatigueValue.Value = _serverAccumulatedFatigue;
                        if (!IsSpawned)
                            HandleFatigueSynced(0f, FatigueValue.Value, true);
                    }
                    CheckPassOutThreshold();
                }
            }

            if (IsSpawned && !IsOwner)
                return;

            if (CurrentTier >= FatigueTier.Tired && _playerController != null && !_playerController.IsSleepLocked)
            {
                _breathTimer += Time.deltaTime;
                float interval = CurrentTier >= FatigueTier.Exhausted ? tiredBreathInterval * 0.65f : tiredBreathInterval;
                if (_breathTimer >= interval)
                {
                    _breathTimer = 0f;
                    if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayTiredBreath();
                }
            }
            else
            {
                _breathTimer = 0f;
            }
        }
    }
}
