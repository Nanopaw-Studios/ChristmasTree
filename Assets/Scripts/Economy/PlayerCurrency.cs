using System;
using System.Collections.Generic;
using ChristmasTree.Networking;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class PlayerCurrency : NetworkBehaviour
    {
        public static PlayerCurrency Instance { get; private set; }

        [SerializeField] private EconomyConfig economyConfig;

        private static readonly SyncTypeSettings BalanceSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncDictionary<int, int> Balances = new SyncDictionary<int, int>(BalanceSyncSettings);
        private readonly Dictionary<int, int> _offlineBalances = new Dictionary<int, int>();

        public event Action<int, int> OnBalanceChanged;

        public EconomyConfig Config => economyConfig;
        public bool IsAuthority => !IsSpawned || IsServerInitialized;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Balances.OnChange += HandleBalancesChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Balances.OnChange -= HandleBalancesChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (ServerManager != null)
            {
                ServerManager.OnRemoteConnectionState += HandleRemoteConnectionState;
                foreach (var kvp in ServerManager.Clients)
                {
                    if (kvp.Value != null && kvp.Value.IsActive)
                        EnsureClientInitialized(kvp.Key);
                }
            }
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState -= HandleRemoteConnectionState;
        }

        private void HandleRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (conn == null)
                return;

            if (args.ConnectionState == RemoteConnectionState.Started)
                EnsureClientInitialized(conn.ClientId);
        }

        private void HandleBalancesChanged(SyncDictionaryOperation op, int key, int value, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            if (op == SyncDictionaryOperation.Add || op == SyncDictionaryOperation.Set)
                OnBalanceChanged?.Invoke(key, value);
            else if (op == SyncDictionaryOperation.Remove)
                OnBalanceChanged?.Invoke(key, 0);
        }

        public void EnsureClientInitialized(int clientId)
        {
            if (!IsAuthority || clientId < 0)
                return;

            int startBal = economyConfig != null ? Mathf.Max(0, economyConfig.startingBalance) : 0;
            if (IsSpawned)
            {
                if (!Balances.ContainsKey(clientId))
                    Balances[clientId] = startBal;
            }
            else if (!_offlineBalances.ContainsKey(clientId))
            {
                _offlineBalances[clientId] = startBal;
                OnBalanceChanged?.Invoke(clientId, startBal);
            }
        }

        public int GetBalance(NetworkElfPlayer player)
        {
            if (player == null)
                return 0;
            int id = player.IsSpawned ? player.OwnerId : 0;
            return GetBalance(id);
        }

        public int GetBalance(int clientId)
        {
            if (clientId < 0)
                return 0;

            if (IsSpawned)
                return Balances.TryGetValue(clientId, out int bal) ? Mathf.Max(0, bal) : 0;

            return _offlineBalances.TryGetValue(clientId, out int offBal) ? Mathf.Max(0, offBal) : 0;
        }

        public bool AddCurrency(NetworkElfPlayer player, int amount)
        {
            if (player == null)
                return false;
            return AddCurrency(player.IsSpawned ? player.OwnerId : 0, amount);
        }

        public bool AddCurrency(int clientId, int amount)
        {
            if (!IsAuthority || clientId < 0 || amount <= 0)
                return false;

            EnsureClientInitialized(clientId);
            int current = GetBalance(clientId);
            int next = current + amount;
            WriteBalance(clientId, next);
            return true;
        }

        public bool TrySpendCurrency(NetworkElfPlayer player, int amount)
        {
            if (player == null)
                return false;
            return TrySpendCurrency(player.IsSpawned ? player.OwnerId : 0, amount);
        }

        public bool TrySpendCurrency(int clientId, int amount)
        {
            if (!IsAuthority || clientId < 0 || amount < 0)
                return false;

            EnsureClientInitialized(clientId);
            int current = GetBalance(clientId);
            if (current < amount)
                return false;

            if (amount == 0)
                return true;

            WriteBalance(clientId, current - amount);
            return true;
        }

        public bool SetBalance(NetworkElfPlayer player, int amount)
        {
            if (player == null)
                return false;
            return SetBalance(player.IsSpawned ? player.OwnerId : 0, amount);
        }

        public bool SetBalance(int clientId, int amount)
        {
            if (!IsAuthority || clientId < 0)
                return false;

            WriteBalance(clientId, Mathf.Max(0, amount));
            return true;
        }

        private void WriteBalance(int clientId, int value)
        {
            int clamped = Mathf.Max(0, value);
            if (IsSpawned)
            {
                Balances[clientId] = clamped;
                if (!IsClientInitialized)
                    OnBalanceChanged?.Invoke(clientId, clamped);
            }
            else
            {
                _offlineBalances[clientId] = clamped;
                OnBalanceChanged?.Invoke(clientId, clamped);
            }
        }
    }
}
