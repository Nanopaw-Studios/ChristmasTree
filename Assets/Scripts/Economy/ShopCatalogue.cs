using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree.Economy
{
    [CreateAssetMenu(fileName = "ShopCatalogue", menuName = "Christmas Tree/Shop/Shop Catalogue")]
    public class ShopCatalogue : ScriptableObject
    {
        [SerializeField] private List<ShopItemDefinition> items = new List<ShopItemDefinition>();
        [SerializeField] private List<ShopUpgradeDefinition> upgrades = new List<ShopUpgradeDefinition>();

        public IReadOnlyList<ShopItemDefinition> Items => items;
        public IReadOnlyList<ShopUpgradeDefinition> Upgrades => upgrades;

        public void SetEntries(IEnumerable<ShopItemDefinition> itemDefs, IEnumerable<ShopUpgradeDefinition> upgradeDefs)
        {
            items.Clear();
            if (itemDefs != null)
            {
                foreach (var item in itemDefs)
                {
                    if (item != null)
                        items.Add(item);
                }
            }

            upgrades.Clear();
            if (upgradeDefs != null)
            {
                foreach (var upg in upgradeDefs)
                {
                    if (upg != null)
                        upgrades.Add(upg);
                }
            }
        }

        public ShopItemDefinition FindItemById(string entryId)
        {
            if (string.IsNullOrEmpty(entryId))
                return null;

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && string.Equals(items[i].EntryId, entryId, StringComparison.Ordinal))
                    return items[i];
            }
            return null;
        }

        public ShopUpgradeDefinition FindUpgradeById(string entryId)
        {
            if (string.IsNullOrEmpty(entryId))
                return null;

            for (int i = 0; i < upgrades.Count; i++)
            {
                if (upgrades[i] != null && string.Equals(upgrades[i].EntryId, entryId, StringComparison.Ordinal))
                    return upgrades[i];
            }
            return null;
        }
    }
}
