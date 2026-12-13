using System;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class DigitalCrashMachineController : NetworkBehaviour
    {
        public enum CrashPhase : byte
        {
            Waiting = 0,
            Flying = 1,
            Countdown = 2
        }

        [Header("References")]
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;

        [Header("Crash Rules")]
        [SerializeField] private float maxMultiplier = 50f;
        [SerializeField] private float growthRate = 0.24f;
        [SerializeField] private float countdownDuration = 3.5f;

        private static readonly SyncTypeSettings ReliableSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        private static readonly SyncTypeSettings UnreliableSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0.04f,
            Channel.Unreliable);

        public readonly SyncVar<byte> Phase = new SyncVar<byte>((byte)CrashPhase.Waiting, ReliableSettings);
        public readonly SyncVar<int> SelectedBet = new SyncVar<int>(20, ReliableSettings);
        public readonly SyncVar<float> SyncedMultiplier = new SyncVar<float>(0f, UnreliableSettings);
        public readonly SyncVar<float> CountdownRemaining = new SyncVar<float>(0f, UnreliableSettings);

        private float _flightElapsed;
        private float _crashPoint;
        private int _activeCustomerId = -1;
        private string _activeCustomerName = string.Empty;
        private int _activeBet;
        private bool _cashedOut;
        private float _countdownTimer;

        public event Action<int, string> OnRoundStarted;
        public event Action<string, float, int, int> OnPlayerCashedOut;
        public event Action<float, bool, string, int> OnRoundCrashed;
        public event Action<string> OnStatusMessage;
        public event Action<int> OnBetChanged;

        public ShopScanner Scanner => scanner;
        public PlayerCurrency Currency => currency;
        public CrashPhase CurrentPhase => (CrashPhase)Phase.Value;
        public int CurrentBet => SelectedBet.Value;
        public float CurrentMultiplier => SyncedMultiplier.Value;
        public float MaxMultiplier => maxMultiplier;
        public float CurrentCountdown => CountdownRemaining.Value;
        public bool ActivePlayerCashedOut => _cashedOut;
        public int ActiveRoundBet => _activeBet;
        private bool IsAuthority => !IsSpawned || IsServerInitialized;

        private void Awake()
        {
            if (scanner == null)
                scanner = GetComponent<ShopScanner>();
            if (currency == null)
                currency = FindAnyObjectByType<PlayerCurrency>();

            SelectedBet.OnChange += HandleSelectedBetChanged;
        }

        private void OnDestroy()
        {
            SelectedBet.OnChange -= HandleSelectedBetChanged;
        }

        private void HandleSelectedBetChanged(int prev, int next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;
            OnBetChanged?.Invoke(next);
        }

        private void Update()
        {
            if (!IsAuthority)
                return;

            CrashPhase phase = CurrentPhase;
            if (phase == CrashPhase.Flying)
            {
                _flightElapsed += Time.unscaledDeltaTime;
                float mult = Mathf.Min(maxMultiplier, Mathf.Exp(growthRate * _flightElapsed) - 1f);
                SyncedMultiplier.Value = mult;

                if (mult >= _crashPoint)
                {
                    if (mult >= maxMultiplier && !_cashedOut && _activeCustomerId >= 0)
                    {
                        int jackpot = Mathf.RoundToInt(_activeBet * maxMultiplier);
                        if (currency != null)
                            currency.AddCurrency(_activeCustomerId, jackpot);
                        _cashedOut = true;
                        BroadcastCashOut(_activeCustomerName, maxMultiplier, jackpot, _activeBet);
                    }

                    TriggerCrashAuthority(_crashPoint);
                }
            }
            else if (phase == CrashPhase.Countdown)
            {
                _countdownTimer -= Time.unscaledDeltaTime;
                CountdownRemaining.Value = Mathf.Max(0f, _countdownTimer);
                if (_countdownTimer <= 0f)
                {
                    Phase.Value = (byte)CrashPhase.Waiting;
                    SyncedMultiplier.Value = 0f;
                    CountdownRemaining.Value = 0f;
                }
            }
        }

        public void RequestSelectBet(int amount)
        {
            if (amount != 20 && amount != 50 && amount != 100)
                return;

            if (!IsSpawned)
                AuthoritySelectBet(amount);
            else
                RequestSelectBetServerRpc(amount);
        }

        public void RequestLaunch()
        {
            if (!IsSpawned)
                AuthorityTryLaunch();
            else
                RequestLaunchServerRpc();
        }

        public void RequestCashOut()
        {
            if (!IsSpawned)
                AuthorityTryCashOut();
            else
                RequestCashOutServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestSelectBetServerRpc(int amount, NetworkConnection sender = null)
        {
            AuthoritySelectBet(amount);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestLaunchServerRpc(NetworkConnection sender = null)
        {
            AuthorityTryLaunch();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestCashOutServerRpc(NetworkConnection sender = null)
        {
            AuthorityTryCashOut();
        }

        private void AuthoritySelectBet(int amount)
        {
            if (!IsAuthority || CurrentPhase == CrashPhase.Flying)
                return;
            if (amount != 20 && amount != 50 && amount != 100)
                return;
            SelectedBet.Value = amount;
            if (!IsSpawned || !IsClientInitialized)
                OnBetChanged?.Invoke(amount);
        }

        private void AuthorityTryLaunch()
        {
            if (!IsAuthority || CurrentPhase != CrashPhase.Waiting)
                return;

            if (scanner == null || !scanner.HasActiveCustomer)
            {
                BroadcastStatus("Scan an employee badge first!");
                return;
            }

            if (currency == null)
                currency = FindAnyObjectByType<PlayerCurrency>();

            int bet = SelectedBet.Value;
            int customerId = scanner.CustomerClientId;
            string customerName = string.IsNullOrEmpty(scanner.CustomerName) ? $"Elf {customerId}" : scanner.CustomerName;

            if (currency == null || !currency.TrySpendCurrency(customerId, bet))
            {
                BroadcastStatus($"{customerName} needs {bet} PMC to launch!");
                return;
            }

            _activeCustomerId = customerId;
            _activeCustomerName = customerName;
            _activeBet = bet;
            _cashedOut = false;
            _flightElapsed = 0f;
            _crashPoint = RollCrashPoint();

            SyncedMultiplier.Value = 0f;
            Phase.Value = (byte)CrashPhase.Flying;

            if (IsSpawned)
                RoundStartedObserversRpc(bet, customerName);
            else
                OnRoundStarted?.Invoke(bet, customerName);
        }

        private void AuthorityTryCashOut()
        {
            if (!IsAuthority || CurrentPhase != CrashPhase.Flying || _cashedOut || _activeCustomerId < 0)
                return;

            float mult = Mathf.Max(0f, SyncedMultiplier.Value);
            int payout = Mathf.RoundToInt(_activeBet * mult);
            if (payout > 0 && currency != null)
                currency.AddCurrency(_activeCustomerId, payout);

            _cashedOut = true;
            BroadcastCashOut(_activeCustomerName, mult, payout, _activeBet);
        }

        private void TriggerCrashAuthority(float crashMult)
        {
            Phase.Value = (byte)CrashPhase.Countdown;
            _countdownTimer = countdownDuration;
            CountdownRemaining.Value = countdownDuration;

            bool cashedOut = _cashedOut;
            string playerName = _activeCustomerName;
            int bet = _activeBet;

            _activeCustomerId = -1;
            _activeCustomerName = string.Empty;
            _activeBet = 0;
            _cashedOut = false;

            if (IsSpawned)
                RoundCrashedObserversRpc(crashMult, cashedOut, playerName, bet);
            else
                OnRoundCrashed?.Invoke(crashMult, cashedOut, playerName, bet);
        }

        private void BroadcastCashOut(string playerName, float mult, int payout, int bet)
        {
            if (IsSpawned)
                CashOutObserversRpc(playerName, mult, payout, bet);
            else
                OnPlayerCashedOut?.Invoke(playerName, mult, payout, bet);
        }

        private void BroadcastStatus(string message)
        {
            if (IsSpawned)
                StatusObserversRpc(message);
            else
                OnStatusMessage?.Invoke(message);
        }

        [ObserversRpc]
        private void RoundStartedObserversRpc(int bet, string playerName)
        {
            _activeBet = bet;
            _activeCustomerName = playerName;
            _cashedOut = false;
            OnRoundStarted?.Invoke(bet, playerName);
        }

        [ObserversRpc]
        private void CashOutObserversRpc(string playerName, float mult, int payout, int bet)
        {
            _cashedOut = true;
            OnPlayerCashedOut?.Invoke(playerName, mult, payout, bet);
        }

        [ObserversRpc]
        private void RoundCrashedObserversRpc(float crashMult, bool cashedOut, string playerName, int bet)
        {
            _cashedOut = false;
            OnRoundCrashed?.Invoke(crashMult, cashedOut, playerName, bet);
        }

        [ObserversRpc]
        private void StatusObserversRpc(string message)
        {
            OnStatusMessage?.Invoke(message);
        }

        private float RollCrashPoint()
        {
            // ~4% instant crash at 0.00x; heavy-tailed distribution up to 50.00x (~1.9% chance of 50x)
            if (UnityEngine.Random.value < 0.04f)
                return 0.00f;

            float u = UnityEngine.Random.Range(0.0001f, 0.9999f);
            float raw = 0.96f / (1f - u) - 0.35f;
            return Mathf.Clamp(Mathf.Round(raw * 100f) / 100f, 0.05f, maxMultiplier);
        }
    }
}
