using System;
using System.Collections.Generic;
using ChristmasTree.Networking;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class UpgradeManager : NetworkBehaviour
    {
        public static UpgradeManager Instance { get; private set; }

        [SerializeField] private ShopCatalogue catalogue;

        private static readonly SyncTypeSettings UpgradeSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncDictionary<string, int> OwnedUpgrades = new SyncDictionary<string, int>(UpgradeSyncSettings);
        private readonly Dictionary<string, int> _offlineUpgrades = new Dictionary<string, int>();

        public event Action<int, string, int> OnUpgradeChanged;

        public bool IsAuthority => !IsSpawned || IsServerInitialized;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            OwnedUpgrades.OnChange += HandleUpgradesChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            OwnedUpgrades.OnChange -= HandleUpgradesChanged;
        }

        private void HandleUpgradesChanged(SyncDictionaryOperation op, string key, int value, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            if (TryParseKey(key, out int clientId, out string upgradeId))
            {
                int lvl = (op == SyncDictionaryOperation.Remove) ? 0 : value;
                ApplyAllUpgradesToClient(clientId);
                OnUpgradeChanged?.Invoke(clientId, upgradeId, lvl);
            }
        }

        public int GetUpgradeLevel(int clientId, string upgradeId)
        {
            if (clientId < 0 || string.IsNullOrEmpty(upgradeId))
                return 0;

            string key = MakeKey(clientId, upgradeId);
            if (IsSpawned)
                return OwnedUpgrades.TryGetValue(key, out int lvl) ? Mathf.Max(0, lvl) : 0;

            return _offlineUpgrades.TryGetValue(key, out int offLvl) ? Mathf.Max(0, offLvl) : 0;
        }

        public bool CanPurchaseUpgrade(int clientId, ShopUpgradeDefinition upgrade, out string reason)
        {
            reason = string.Empty;
            if (clientId < 0 || upgrade == null || !upgrade.Available)
            {
                reason = "Unavailable";
                return false;
            }

            int current = GetUpgradeLevel(clientId, upgrade.EntryId);
            if (!upgrade.Repeatable && current >= 1)
            {
                reason = "Owned";
                return false;
            }

            if (current >= upgrade.MaxLevel)
            {
                reason = "Maxed";
                return false;
            }

            return true;
        }

        public bool ServerGrantUpgrade(int clientId, ShopUpgradeDefinition upgrade)
        {
            if (!IsAuthority || !CanPurchaseUpgrade(clientId, upgrade, out _))
                return false;

            int nextLevel = GetUpgradeLevel(clientId, upgrade.EntryId) + 1;
            string key = MakeKey(clientId, upgrade.EntryId);

            if (IsSpawned)
            {
                OwnedUpgrades[key] = nextLevel;
                if (!IsClientInitialized)
                {
                    ApplyAllUpgradesToClient(clientId);
                    OnUpgradeChanged?.Invoke(clientId, upgrade.EntryId, nextLevel);
                }
            }
            else
            {
                _offlineUpgrades[key] = nextLevel;
                ApplyAllUpgradesToClient(clientId);
                OnUpgradeChanged?.Invoke(clientId, upgrade.EntryId, nextLevel);
            }

            return true;
        }

        public void ApplyAllUpgradesToClient(int clientId)
        {
            if (catalogue == null || clientId < 0)
                return;

            NetworkElfPlayer player = FindPlayerForClient(clientId);
            if (player == null)
                return;

            var upgrades = catalogue.Upgrades;
            for (int i = 0; i < upgrades.Count; i++)
            {
                ShopUpgradeDefinition upg = upgrades[i];
                if (upg == null)
                    continue;

                int lvl = GetUpgradeLevel(clientId, upg.EntryId);
                if (lvl > 0)
                    upg.ApplyToPlayer(player, lvl);
            }
        }

        private static NetworkElfPlayer FindPlayerForClient(int clientId)
        {
            var players = FindObjectsByType<NetworkElfPlayer>();
            for (int i = 0; i < players.Length; i++)
            {
                NetworkElfPlayer p = players[i];
                if (p != null && (!p.IsSpawned || p.OwnerId == clientId))
                    return p;
            }
            return null;
        }

        private static string MakeKey(int clientId, string upgradeId) => $"{clientId}:{upgradeId}";

        private static bool TryParseKey(string key, out int clientId, out string upgradeId)
        {
            clientId = -1;
            upgradeId = string.Empty;
            if (string.IsNullOrEmpty(key))
                return false;

            int sep = key.IndexOf(':');
            if (sep <= 0 || sep >= key.Length - 1)
                return false;

            if (!int.TryParse(key.Substring(0, sep), out clientId))
                return false;

            upgradeId = key.Substring(sep + 1);
            return true;
        }
    }
}
