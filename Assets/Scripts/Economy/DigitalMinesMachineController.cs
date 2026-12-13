using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class DigitalMinesMachineController : NetworkBehaviour
    {
        public const int GridSize = 25;
        private const string EmptyBoard = "0000000000000000000000000";

        public enum MinesPhase : byte
        {
            Waiting = 0,
            Playing = 1
        }

        [Header("References")]
        [SerializeField] private ShopScanner scanner;
        [SerializeField] private PlayerCurrency currency;

        [Header("Rules")]
        [SerializeField] [Range(0.90f, 0.99f)] private float targetRtp = 0.96f;

        private static readonly SyncTypeSettings ReliableSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<byte> Phase = new SyncVar<byte>((byte)MinesPhase.Waiting, ReliableSettings);
        public readonly SyncVar<int> SelectedBet = new SyncVar<int>(20, ReliableSettings);
        public readonly SyncVar<int> SelectedMines = new SyncVar<int>(3, ReliableSettings);
        public readonly SyncVar<int> SafeReveals = new SyncVar<int>(0, ReliableSettings);
        public readonly SyncVar<float> CurrentMultiplier = new SyncVar<float>(1f, ReliableSettings);
        public readonly SyncVar<string> BoardState = new SyncVar<string>(EmptyBoard, ReliableSettings);

        private readonly bool[] _mineLayout = new bool[GridSize];
        private int _activeCustomerId = -1;
        private string _activeCustomerName = string.Empty;
        private int _activeBet;

        public event Action OnBoardChanged;
        public event Action OnConfigChanged;
        public event Action<bool, int, float, string, int> OnRoundEnded;
        public event Action<string> OnStatusMessage;

        public ShopScanner Scanner => scanner;
        public PlayerCurrency Currency => currency;
        public MinesPhase CurrentPhase => (MinesPhase)Phase.Value;
        public int CurrentBet => SelectedBet.Value;
        public int MineCount => SelectedMines.Value;
        public int SafeRevealCount => SafeReveals.Value;
        public float LiveMultiplier => CurrentMultiplier.Value;
        public string CurrentBoard => string.IsNullOrEmpty(BoardState.Value) || BoardState.Value.Length != GridSize ? EmptyBoard : BoardState.Value;
        public int ActiveRoundBet => _activeBet;
        private bool IsAuthority => !IsSpawned || IsServerInitialized;

        private void Awake()
        {
            if (scanner == null)
                scanner = GetComponent<ShopScanner>();
            if (currency == null)
                currency = FindAnyObjectByType<PlayerCurrency>();

            SelectedBet.OnChange += HandleConfigSync;
            SelectedMines.OnChange += HandleConfigSync;
            Phase.OnChange += HandlePhaseSync;
            SafeReveals.OnChange += HandleBoardSyncInt;
            CurrentMultiplier.OnChange += HandleBoardSyncFloat;
            BoardState.OnChange += HandleBoardSyncString;
        }

        private void OnDestroy()
        {
            SelectedBet.OnChange -= HandleConfigSync;
            SelectedMines.OnChange -= HandleConfigSync;
            Phase.OnChange -= HandlePhaseSync;
            SafeReveals.OnChange -= HandleBoardSyncInt;
            CurrentMultiplier.OnChange -= HandleBoardSyncFloat;
            BoardState.OnChange -= HandleBoardSyncString;
        }

        private void HandleConfigSync(int prev, int next, bool asServer)
        {
            if (asServer && IsClientInitialized) return;
            OnConfigChanged?.Invoke();
        }

        private void HandlePhaseSync(byte prev, byte next, bool asServer)
        {
            if (asServer && IsClientInitialized) return;
            OnBoardChanged?.Invoke();
            OnConfigChanged?.Invoke();
        }

        private void HandleBoardSyncInt(int prev, int next, bool asServer)
        {
            if (asServer && IsClientInitialized) return;
            OnBoardChanged?.Invoke();
        }

        private void HandleBoardSyncFloat(float prev, float next, bool asServer)
        {
            if (asServer && IsClientInitialized) return;
            OnBoardChanged?.Invoke();
        }

        private void HandleBoardSyncString(string prev, string next, bool asServer)
        {
            if (asServer && IsClientInitialized) return;
            OnBoardChanged?.Invoke();
        }

        public float ComputeMultiplier(int mines, int safeCount)
        {
            if (safeCount <= 0)
                return 1.00f;

            mines = Mathf.Clamp(mines, 1, GridSize - 1);
            int maxSafe = GridSize - mines;
            safeCount = Mathf.Clamp(safeCount, 1, maxSafe);

            double prob = 1.0;
            for (int i = 0; i < safeCount; i++)
                prob *= (double)(GridSize - mines - i) / (GridSize - i);

            if (prob <= 0.0)
                return 1.00f;

            float mult = Mathf.Floor((float)(targetRtp / prob) * 100f) / 100f;
            return Mathf.Max(1.01f, mult);
        }

        public void RequestSelectBet(int amount)
        {
            if (amount != 20 && amount != 50 && amount != 100)
                return;
            if (!IsSpawned) AuthoritySelectBet(amount);
            else RequestSelectBetServerRpc(amount);
        }

        public void RequestAdjustMines(int delta)
        {
            if (!IsSpawned) AuthorityAdjustMines(delta);
            else RequestAdjustMinesServerRpc(delta);
        }

        public void RequestStartRound()
        {
            if (!IsSpawned) AuthorityStartRound();
            else RequestStartRoundServerRpc();
        }

        public void RequestRevealTile(int index)
        {
            if (index < 0 || index >= GridSize)
                return;
            if (!IsSpawned) AuthorityRevealTile(index);
            else RequestRevealTileServerRpc(index);
        }

        public void RequestCashOut()
        {
            if (!IsSpawned) AuthorityCashOut();
            else RequestCashOutServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestSelectBetServerRpc(int amount, NetworkConnection sender = null) => AuthoritySelectBet(amount);

        [ServerRpc(RequireOwnership = false)]
        private void RequestAdjustMinesServerRpc(int delta, NetworkConnection sender = null) => AuthorityAdjustMines(delta);

        [ServerRpc(RequireOwnership = false)]
        private void RequestStartRoundServerRpc(NetworkConnection sender = null) => AuthorityStartRound();

        [ServerRpc(RequireOwnership = false)]
        private void RequestRevealTileServerRpc(int index, NetworkConnection sender = null) => AuthorityRevealTile(index);

        [ServerRpc(RequireOwnership = false)]
        private void RequestCashOutServerRpc(NetworkConnection sender = null) => AuthorityCashOut();

        private void AuthoritySelectBet(int amount)
        {
            if (!IsAuthority || CurrentPhase != MinesPhase.Waiting)
                return;
            if (amount != 20 && amount != 50 && amount != 100)
                return;
            SelectedBet.Value = amount;
            if (!IsSpawned || !IsClientInitialized)
                OnConfigChanged?.Invoke();
        }

        private void AuthorityAdjustMines(int delta)
        {
            if (!IsAuthority || CurrentPhase != MinesPhase.Waiting)
                return;
            int next = Mathf.Clamp(SelectedMines.Value + delta, 1, GridSize - 1);
            SelectedMines.Value = next;
            if (!IsSpawned || !IsClientInitialized)
                OnConfigChanged?.Invoke();
        }

        private void AuthorityStartRound()
        {
            if (!IsAuthority || CurrentPhase != MinesPhase.Waiting)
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
                BroadcastStatus($"{customerName} needs {bet} PMC to play!");
                return;
            }

            _activeCustomerId = customerId;
            _activeCustomerName = customerName;
            _activeBet = bet;
            GenerateMines(SelectedMines.Value);

            SafeReveals.Value = 0;
            CurrentMultiplier.Value = 1.00f;
            BoardState.Value = EmptyBoard;
            Phase.Value = (byte)MinesPhase.Playing;

            if (IsSpawned)
                RoundStartedObserversRpc(bet, customerName);
            else
            {
                OnBoardChanged?.Invoke();
                OnConfigChanged?.Invoke();
            }
        }

        private void AuthorityRevealTile(int index)
        {
            if (!IsAuthority || CurrentPhase != MinesPhase.Playing || index < 0 || index >= GridSize)
                return;

            char[] board = CurrentBoard.ToCharArray();
            if (board[index] != '0')
                return;

            if (_mineLayout[index])
            {
                for (int i = 0; i < GridSize; i++)
                {
                    if (_mineLayout[i])
                        board[i] = (i == index) ? '2' : '3';
                }

                BoardState.Value = new string(board);
                FinishRoundAuthority(false, 0);
            }
            else
            {
                board[index] = '1';
                int nextSafe = SafeReveals.Value + 1;
                float nextMult = ComputeMultiplier(SelectedMines.Value, nextSafe);
                SafeReveals.Value = nextSafe;
                CurrentMultiplier.Value = nextMult;
                BoardState.Value = new string(board);

                if (nextSafe >= GridSize - SelectedMines.Value)
                {
                    int payout = Mathf.RoundToInt(_activeBet * nextMult);
                    RevealRemainingMines(board);
                    BoardState.Value = new string(board);
                    FinishRoundAuthority(true, payout);
                }
                else if (!IsSpawned || !IsClientInitialized)
                {
                    OnBoardChanged?.Invoke();
                }
            }
        }

        private void AuthorityCashOut()
        {
            if (!IsAuthority || CurrentPhase != MinesPhase.Playing || SafeReveals.Value <= 0)
                return;

            int payout = Mathf.RoundToInt(_activeBet * CurrentMultiplier.Value);
            char[] board = CurrentBoard.ToCharArray();
            RevealRemainingMines(board);
            BoardState.Value = new string(board);
            FinishRoundAuthority(true, payout);
        }

        private void FinishRoundAuthority(bool won, int payout)
        {
            if (won && payout > 0 && currency != null && _activeCustomerId >= 0)
                currency.AddCurrency(_activeCustomerId, payout);

            float finalMult = CurrentMultiplier.Value;
            string playerName = _activeCustomerName;
            int bet = _activeBet;

            Phase.Value = (byte)MinesPhase.Waiting;
            _activeCustomerId = -1;
            _activeCustomerName = string.Empty;
            _activeBet = 0;

            if (IsSpawned)
                RoundEndedObserversRpc(won, payout, finalMult, playerName, bet);
            else
            {
                OnBoardChanged?.Invoke();
                OnConfigChanged?.Invoke();
                OnRoundEnded?.Invoke(won, payout, finalMult, playerName, bet);
            }
        }

        private void RevealRemainingMines(char[] board)
        {
            for (int i = 0; i < GridSize; i++)
            {
                if (_mineLayout[i] && board[i] == '0')
                    board[i] = '3';
            }
        }

        private void GenerateMines(int mineCount)
        {
            var indices = new List<int>(GridSize);
            for (int i = 0; i < GridSize; i++)
            {
                _mineLayout[i] = false;
                indices.Add(i);
            }

            int count = Mathf.Clamp(mineCount, 1, GridSize - 1);
            for (int i = 0; i < count; i++)
            {
                int pick = UnityEngine.Random.Range(i, indices.Count);
                int tmp = indices[i];
                indices[i] = indices[pick];
                indices[pick] = tmp;
                _mineLayout[indices[i]] = true;
            }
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
            OnBoardChanged?.Invoke();
            OnConfigChanged?.Invoke();
        }

        [ObserversRpc]
        private void RoundEndedObserversRpc(bool won, int payout, float mult, string playerName, int bet)
        {
            _activeBet = 0;
            OnBoardChanged?.Invoke();
            OnConfigChanged?.Invoke();
            OnRoundEnded?.Invoke(won, payout, mult, playerName, bet);
        }

        [ObserversRpc]
        private void StatusObserversRpc(string message)
        {
            OnStatusMessage?.Invoke(message);
        }
    }
}
