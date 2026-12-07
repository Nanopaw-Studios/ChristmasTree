using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Shifts
{
    public class ShiftManager : NetworkBehaviour
    {
        public static ShiftManager Instance { get; private set; }

        [Header("Schedule Timings (Real Seconds)")]
        [SerializeField] private float workingDurationRealSeconds = 480f;
        [SerializeField] private float bedtimeCountdownSeconds = 30f;
        [SerializeField] private float sleepDurationRealSeconds = 12f;
        [SerializeField] private bool accelerateWhenAllAsleep = true;
        [SerializeField] private float allAsleepDurationSeconds = 5f;
        [SerializeField] private float wakeUpTransitionSeconds = 2.5f;
        [SerializeField] private float passOutMorningDelaySeconds = 2.8f;
        [SerializeField] private float timeScaleMultiplier = 1f;

        [Header("In-Game Clock (Hours 0..24)")]
        [SerializeField] private float shiftStartHour = 0f;
        [SerializeField] private float warningStartHour = 20f;
        [SerializeField] private float sleepStartHour = 20.5f;
        [SerializeField] private float wakeUpHour = 24f;

        private static readonly SyncTypeSettings ReliableServerOnly = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        private static readonly SyncTypeSettings ClockUnreliable = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0.2f,
            Channel.Unreliable);

        public readonly SyncVar<ShiftPhase> CurrentPhase = new SyncVar<ShiftPhase>(ReliableServerOnly);
        public readonly SyncVar<int> CurrentShiftNumber = new SyncVar<int>(ReliableServerOnly);
        public readonly SyncVar<float> InGameTimeHours = new SyncVar<float>(ClockUnreliable);
        public readonly SyncVar<float> BedtimeCountdownRemaining = new SyncVar<float>(ClockUnreliable);
        public readonly SyncVar<bool> IsQuartersLocked = new SyncVar<bool>(ReliableServerOnly);

        private float _phaseElapsed;
        private float _passOutAdvanceTimer;
        private int _lastBroadcastCountdownSec = -1;

        public ShiftPhase Phase => CurrentPhase.Value;
        public int ShiftNumber => Mathf.Max(1, CurrentShiftNumber.Value);
        public float TimeHours => InGameTimeHours.Value;
        public float CountdownRemaining => BedtimeCountdownRemaining.Value;
        public bool QuartersLocked => IsQuartersLocked.Value;
        public bool CanPlayerSleep => CurrentPhase.Value == ShiftPhase.BedtimeWarning && !IsQuartersLocked.Value;
        public bool IsAuthority => !IsSpawned || IsServerInitialized;

        public double ElapsedInGameHours
        {
            get
            {
                int completedDays = Mathf.Max(0, ShiftNumber - 1);
                float hours = CurrentPhase.Value == ShiftPhase.WakingUp
                    ? 0f
                    : Mathf.Clamp(InGameTimeHours.Value, 0f, 24f);
                return completedDays * 24.0 + hours;
            }
        }

        public string FormattedTime
        {
            get
            {
                float h24 = Mathf.Repeat(InGameTimeHours.Value, 24f);
                int totalMins = Mathf.FloorToInt(h24 * 60f);
                int hour24 = (totalMins / 60) % 24;
                int min = totalMins % 60;
                string suffix = hour24 >= 12 ? "PM" : "AM";
                int hour12 = hour24 % 12;
                if (hour12 == 0)
                    hour12 = 12;
                return $"{hour12:00}:{min:00} {suffix}";
            }
        }

        public string FormattedCountdown
        {
            get
            {
                int secs = Mathf.CeilToInt(Mathf.Max(0f, BedtimeCountdownRemaining.Value));
                return $"00:{secs:00}";
            }
        }

        public event Action<ShiftPhase> OnPhaseChanged;
        public event Action<int> OnShiftStarted;
        public event Action OnBedtimeWarningStarted;
        public event Action<bool> OnQuartersLockChanged;
        public event Action OnSleepPeriodStarted;
        public event Action<int> OnWakeUpTriggered;
        public event Action<int> OnCountdownTick;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            CurrentPhase.OnChange += HandlePhaseSynced;
            IsQuartersLocked.OnChange += HandleLockSynced;
            BedtimeCountdownRemaining.OnChange += HandleCountdownSynced;
        }

        private void Start()
        {
            if (!IsSpawned)
                InitializeShiftState(1);
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            InitializeShiftState(1);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized)
            {
                OnPhaseChanged?.Invoke(CurrentPhase.Value);
                OnQuartersLockChanged?.Invoke(IsQuartersLocked.Value);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            CurrentPhase.OnChange -= HandlePhaseSynced;
            IsQuartersLocked.OnChange -= HandleLockSynced;
            BedtimeCountdownRemaining.OnChange -= HandleCountdownSynced;
        }

        private void InitializeShiftState(int shiftNum)
        {
            CurrentShiftNumber.Value = shiftNum;
            CurrentPhase.Value = ShiftPhase.Working;
            InGameTimeHours.Value = shiftStartHour;
            BedtimeCountdownRemaining.Value = bedtimeCountdownSeconds;
            IsQuartersLocked.Value = false;
            _phaseElapsed = 0f;
            _lastBroadcastCountdownSec = -1;

            OnPhaseChanged?.Invoke(ShiftPhase.Working);
            OnQuartersLockChanged?.Invoke(false);
            OnShiftStarted?.Invoke(shiftNum);
        }

        private void Update()
        {
            if (!IsAuthority)
                return;

            float dt = Time.deltaTime * Mathf.Max(0f, timeScaleMultiplier);
            if (dt <= 0f)
                return;

            switch (CurrentPhase.Value)
            {
                case ShiftPhase.Working:
                    UpdateWorkingPhase(dt);
                    break;
                case ShiftPhase.BedtimeWarning:
                    UpdateBedtimeWarningPhase(dt);
                    break;
                case ShiftPhase.Sleeping:
                    UpdateSleepingPhase(dt);
                    break;
                case ShiftPhase.WakingUp:
                    UpdateWakingUpPhase(dt);
                    break;
            }
        }

        private void UpdateWorkingPhase(float dt)
        {
            if (CheckAllPassedOutAdvance(dt))
                return;

            _phaseElapsed += dt;
            float dur = Mathf.Max(1f, workingDurationRealSeconds);
            float t = Mathf.Clamp01(_phaseElapsed / dur);
            InGameTimeHours.Value = Mathf.Lerp(shiftStartHour, warningStartHour, t);

            if (_phaseElapsed >= dur)
                EnterBedtimeWarning();
        }

        private void UpdateBedtimeWarningPhase(float dt)
        {
            if (CheckAllPassedOutAdvance(dt))
                return;

            float remaining = Mathf.Max(0f, BedtimeCountdownRemaining.Value - dt);
            BedtimeCountdownRemaining.Value = remaining;

            float countdownDur = Mathf.Max(0.1f, bedtimeCountdownSeconds);
            float progress = 1f - Mathf.Clamp01(remaining / countdownDur);
            InGameTimeHours.Value = Mathf.Lerp(warningStartHour, sleepStartHour, progress);

            if (remaining <= 0f)
                EnterSleepingPhase();
        }

        private bool CheckAllPassedOutAdvance(float dt)
        {
            if (AnyPlayerPassedOut() && AreAllPlayersAsleep())
            {
                _passOutAdvanceTimer += dt;
                if (_passOutAdvanceTimer >= Mathf.Max(0.5f, passOutMorningDelaySeconds))
                {
                    _passOutAdvanceTimer = 0f;
                    EnterWakingUpPhase();
                    return true;
                }
            }
            else
            {
                _passOutAdvanceTimer = 0f;
            }
            return false;
        }

        private bool AnyPlayerPassedOut()
        {
            var sleepControllers = FindObjectsByType<PlayerSleepController>();
            for (int i = 0; i < sleepControllers.Length; i++)
            {
                if (sleepControllers[i] != null && sleepControllers[i].HasPassedOut)
                    return true;
            }
            return false;
        }

        private void UpdateSleepingPhase(float dt)
        {
            _phaseElapsed += dt;
            float effectiveDur = (accelerateWhenAllAsleep && AreAllPlayersAsleep())
                ? Mathf.Min(sleepDurationRealSeconds, allAsleepDurationSeconds)
                : sleepDurationRealSeconds;
            effectiveDur = Mathf.Max(1f, effectiveDur);

            float t = Mathf.Clamp01(_phaseElapsed / effectiveDur);
            InGameTimeHours.Value = Mathf.Lerp(sleepStartHour, wakeUpHour, t);

            if (_phaseElapsed >= effectiveDur)
                EnterWakingUpPhase();
        }

        private void UpdateWakingUpPhase(float dt)
        {
            _phaseElapsed += dt;
            if (_phaseElapsed >= Mathf.Max(0.5f, wakeUpTransitionSeconds))
                StartNextShift();
        }

        public void SkipToBedtimeWarning()
        {
            if (!IsAuthority)
                return;
            EnterBedtimeWarning();
        }

        public void ForceEndCountdown()
        {
            if (!IsAuthority)
                return;
            if (CurrentPhase.Value == ShiftPhase.Working)
                EnterBedtimeWarning();
            EnterSleepingPhase();
        }

        public void ForceWakeUp()
        {
            if (!IsAuthority)
                return;
            if (CurrentPhase.Value != ShiftPhase.WakingUp)
                EnterWakingUpPhase();
        }

        public void SetTimeScale(float multiplier)
        {
            timeScaleMultiplier = Mathf.Max(0f, multiplier);
        }

        private void EnterBedtimeWarning()
        {
            if (CurrentPhase.Value == ShiftPhase.BedtimeWarning)
                return;

            _phaseElapsed = 0f;
            _lastBroadcastCountdownSec = -1;
            InGameTimeHours.Value = warningStartHour;
            BedtimeCountdownRemaining.Value = bedtimeCountdownSeconds;
            IsQuartersLocked.Value = false;
            CurrentPhase.Value = ShiftPhase.BedtimeWarning;

            if (!IsSpawned)
                HandlePhaseSynced(ShiftPhase.Working, ShiftPhase.BedtimeWarning, true);
        }

        private void EnterSleepingPhase()
        {
            if (CurrentPhase.Value == ShiftPhase.Sleeping)
                return;

            _phaseElapsed = 0f;
            InGameTimeHours.Value = sleepStartHour;
            BedtimeCountdownRemaining.Value = 0f;
            IsQuartersLocked.Value = true;
            CurrentPhase.Value = ShiftPhase.Sleeping;

            if (!IsSpawned)
            {
                HandleLockSynced(false, true, true);
                HandlePhaseSynced(ShiftPhase.BedtimeWarning, ShiftPhase.Sleeping, true);
            }
        }

        private void EnterWakingUpPhase()
        {
            _phaseElapsed = 0f;
            InGameTimeHours.Value = 0f;
            IsQuartersLocked.Value = false;
            CurrentPhase.Value = ShiftPhase.WakingUp;

            EvaluatePlayersOnWakeUp();

            int nextShift = CurrentShiftNumber.Value + 1;
            CurrentShiftNumber.Value = nextShift;

            if (!IsSpawned)
            {
                HandleLockSynced(true, false, true);
                HandlePhaseSynced(ShiftPhase.Sleeping, ShiftPhase.WakingUp, true);
            }
        }

        private void StartNextShift()
        {
            _phaseElapsed = 0f;
            InGameTimeHours.Value = shiftStartHour;
            BedtimeCountdownRemaining.Value = bedtimeCountdownSeconds;
            IsQuartersLocked.Value = false;
            CurrentPhase.Value = ShiftPhase.Working;

            if (!IsSpawned)
                HandlePhaseSynced(ShiftPhase.WakingUp, ShiftPhase.Working, true);

            OnShiftStarted?.Invoke(CurrentShiftNumber.Value);
        }

        private void EvaluatePlayersOnWakeUp()
        {
            var sleepControllers = FindObjectsByType<PlayerSleepController>();
            for (int i = 0; i < sleepControllers.Length; i++)
            {
                PlayerSleepController sleeper = sleepControllers[i];
                if (sleeper == null)
                    continue;

                var fatigue = sleeper.GetComponent<PlayerFatigue>();
                if (sleeper.IsPlayerSleeping)
                {
                    if (fatigue != null)
                    {
                        if (sleeper.HasPassedOut)
                            fatigue.ServerApplyPassOutRecovery();
                        else
                            fatigue.ServerApplySleepRecovery();
                    }
                    sleeper.ServerWakeUp();
                }
                else
                {
                    if (fatigue != null)
                        fatigue.ServerApplyMissedSleep();
                    sleeper.ServerEnsureAwakeControlRestored();
                }
            }
        }

        private bool AreAllPlayersAsleep()
        {
            var sleepControllers = FindObjectsByType<PlayerSleepController>();
            if (sleepControllers.Length == 0)
                return false;

            for (int i = 0; i < sleepControllers.Length; i++)
            {
                if (sleepControllers[i] != null && !sleepControllers[i].IsPlayerSleeping)
                    return false;
            }
            return true;
        }

        private void HandlePhaseSynced(ShiftPhase prev, ShiftPhase next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            OnPhaseChanged?.Invoke(next);

            switch (next)
            {
                case ShiftPhase.BedtimeWarning:
                    OnBedtimeWarningStarted?.Invoke();
                    if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayBedtimeWarning();
                    break;
                case ShiftPhase.Sleeping:
                    OnSleepPeriodStarted?.Invoke();
                    break;
                case ShiftPhase.WakingUp:
                    OnWakeUpTriggered?.Invoke(CurrentShiftNumber.Value);
                    if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayWakeUpChime();
                    break;
            }
        }

        private void HandleLockSynced(bool prev, bool next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            OnQuartersLockChanged?.Invoke(next);
            if (next && ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayQuartersLocked();
        }

        private void HandleCountdownSynced(float prev, float next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            if (CurrentPhase.Value != ShiftPhase.BedtimeWarning)
                return;

            int sec = Mathf.CeilToInt(Mathf.Max(0f, next));
            if (sec != _lastBroadcastCountdownSec)
            {
                _lastBroadcastCountdownSec = sec;
                OnCountdownTick?.Invoke(sec);
                if (sec <= 5 && sec > 0 && ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayCountdownTick();
            }
        }
    }
}
