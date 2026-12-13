using System;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class DigitalSlotMachineController : NetworkBehaviour
    {
        [Header("References")]
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;

        [Header("Slot Rules")]
        [SerializeField] private int spinCostPmc = 20;
        [SerializeField] private float spinDuration = 2.55f;

        private static readonly SyncTypeSettings SlotSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<bool> IsSpinning = new SyncVar<bool>(false, SlotSyncSettings);

        public static readonly string[] SymbolNames =
        {
            "Bauble",
            "Present",
            "Bell",
            "Tree",
            "Star",
            "Candy Cane"
        };

        public static readonly int[] SymbolThreeMatchPayouts = { 50, 75, 120, 180, 300, 500 };
        public static readonly int[] SymbolTwoMatchPayouts = { 15, 15, 25, 25, 35, 50 };
        private static readonly int[] SymbolWeights = { 24, 21, 18, 15, 12, 10 };

        private int _pendingPayout;
        private int _pendingCustomerId = -1;
        private string _pendingResultText = string.Empty;
        private float _spinFinishTime;

        public event Action<int, int, int, int, string, string> OnSpinStarted;
        public event Action<int, string> OnSpinFinished;
        public event Action<string> OnStatusMessage;

        public int SpinCostPmc => spinCostPmc;
        public ShopScanner Scanner => scanner;
        public PlayerCurrency Currency => currency;
        private bool IsAuthority => !IsSpawned || IsServerInitialized;

        private void Awake()
        {
            if (scanner == null)
                scanner = GetComponent<ShopScanner>();
            if (currency == null)
                currency = FindAnyObjectByType<PlayerCurrency>();
        }

        private void Update()
        {
            if (!IsAuthority || !IsSpinning.Value)
                return;

            if (Time.unscaledTime >= _spinFinishTime)
                CompleteSpinAuthority();
        }

        public void RequestSpin()
        {
            if (!IsSpawned)
                AuthorityTryStartSpin();
            else
                RequestSpinServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestSpinServerRpc(NetworkConnection sender = null)
        {
            AuthorityTryStartSpin();
        }

        private void AuthorityTryStartSpin()
        {
            if (!IsAuthority || IsSpinning.Value)
                return;

            if (scanner == null || !scanner.HasActiveCustomer)
            {
                BroadcastStatus("Scan an employee badge first!");
                return;
            }

            if (currency == null)
                currency = FindAnyObjectByType<PlayerCurrency>();

            int customerId = scanner.CustomerClientId;
            string customerName = string.IsNullOrEmpty(scanner.CustomerName) ? $"Elf {customerId}" : scanner.CustomerName;

            if (currency == null || !currency.TrySpendCurrency(customerId, spinCostPmc))
            {
                BroadcastStatus($"{customerName} needs {spinCostPmc} PMC to spin!");
                return;
            }

            int r0 = RollSymbolIndex();
            int r1 = RollSymbolIndex();
            int r2 = RollSymbolIndex();
            int payout = EvaluatePayout(r0, r1, r2, out string resultText);

            _pendingCustomerId = customerId;
            _pendingPayout = payout;
            _pendingResultText = resultText;
            _spinFinishTime = Time.unscaledTime + spinDuration;
            IsSpinning.Value = true;

            if (IsSpawned)
                StartSpinObserversRpc(r0, r1, r2, payout, resultText, customerName);
            else
                OnSpinStarted?.Invoke(r0, r1, r2, payout, resultText, customerName);
        }

        private void CompleteSpinAuthority()
        {
            IsSpinning.Value = false;

            if (_pendingPayout > 0 && currency != null && _pendingCustomerId >= 0)
                currency.AddCurrency(_pendingCustomerId, _pendingPayout);

            int payout = _pendingPayout;
            string resultText = _pendingResultText;
            _pendingPayout = 0;
            _pendingCustomerId = -1;
            _pendingResultText = string.Empty;

            if (IsSpawned)
                FinishSpinObserversRpc(payout, resultText);
            else
                OnSpinFinished?.Invoke(payout, resultText);
        }

        private void BroadcastStatus(string message)
        {
            if (IsSpawned)
                NotifyStatusObserversRpc(message);
            else
                OnStatusMessage?.Invoke(message);
        }

        [ObserversRpc]
        private void StartSpinObserversRpc(int r0, int r1, int r2, int payout, string resultText, string spinnerName)
        {
            OnSpinStarted?.Invoke(r0, r1, r2, payout, resultText, spinnerName);
        }

        [ObserversRpc]
        private void FinishSpinObserversRpc(int payout, string resultText)
        {
            OnSpinFinished?.Invoke(payout, resultText);
        }

        [ObserversRpc]
        private void NotifyStatusObserversRpc(string message)
        {
            OnStatusMessage?.Invoke(message);
        }

        private static int RollSymbolIndex()
        {
            int totalWeight = 0;
            for (int i = 0; i < SymbolWeights.Length; i++)
                totalWeight += SymbolWeights[i];

            int roll = UnityEngine.Random.Range(0, totalWeight);
            int acc = 0;
            for (int i = 0; i < SymbolWeights.Length; i++)
            {
                acc += SymbolWeights[i];
                if (roll < acc)
                    return i;
            }
            return 0;
        }

        private static int EvaluatePayout(int r0, int r1, int r2, out string resultText)
        {
            if (r0 == r1 && r1 == r2)
            {
                int win = SymbolThreeMatchPayouts[r0];
                resultText = r0 == 5
                    ? $"CANDY CANE JACKPOT! +{win} PMC"
                    : $"TRIPLE {SymbolNames[r0].ToUpperInvariant()}! +{win} PMC";
                return win;
            }

            if (r0 == r1 || r1 == r2 || r0 == r2)
            {
                int matched = r0 == r1 ? r0 : (r1 == r2 ? r1 : r0);
                int win = SymbolTwoMatchPayouts[matched];
                resultText = $"PAIR OF {SymbolNames[matched].ToUpperInvariant()}S! +{win} PMC";
                return win;
            }

            resultText = "NO MATCH — TRY AGAIN!";
            return 0;
        }
    }
}
