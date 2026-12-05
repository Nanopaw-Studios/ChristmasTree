using UnityEngine;

namespace ChristmasTree.Economy
{
    [CreateAssetMenu(fileName = "EconomyConfig", menuName = "Christmas Tree/Economy/Economy Config")]
    public class EconomyConfig : ScriptableObject
    {
        [Header("Starting Balance")]
        [Min(0)] public int startingBalance = 0;

        [Header("End-of-Shift Payout")]
        [Min(0)] public int shiftCompletionBaseBonus = 25;

        [Header("Minigame Rewards")]
        [Min(0)] public int minigameBaseReward = 15;
        [Min(0)] public int minigameMaxPerformanceBonus = 25;
        [Min(0f)] public float minigameServerCooldownSeconds = 1.0f;

        [Header("Tree Decorating Rewards")]
        [Min(0)] public int decorationAttachReward = 10;
        [Min(0)] public int branchAttachReward = 12;
        [Min(0)] public int starTopperAttachReward = 50;

        [Header("Sell Depot Pricing")]
        [Range(0.1f, 1.0f)] public float shopItemResellMultiplier = 0.6f;
        [Min(1)] public int sellBranchPrice = 15;
        [Min(1)] public int sellBaublePrice = 12;
        [Min(1)] public int sellFairyLightsPrice = 20;
        [Min(1)] public int sellPresentPrice = 18;
        [Min(1)] public int sellStarPrice = 60;
        [Min(1)] public int sellSaplingPrice = 8;
        [Min(1)] public int sellDefaultPrice = 10;

        public static bool CanSell(GrabbableItem item)
        {
            if (item == null || item.State != GrabbableItem.ItemState.Loose)
                return false;

            return item.Category != ItemCategory.Tool && item.Category != ItemCategory.Equipment;
        }

        public int GetSellPrice(GrabbableItem item, ShopCatalogue catalogue = null)
        {
            if (item == null)
                return 0;

            if (catalogue != null)
            {
                var items = catalogue.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    ShopItemDefinition def = items[i];
                    if (def == null || def.ItemPrefab == null)
                        continue;

                    if (string.Equals(def.DisplayName, item.DisplayName, System.StringComparison.OrdinalIgnoreCase))
                        return Mathf.Max(1, Mathf.RoundToInt(def.PricePmc * shopItemResellMultiplier));
                }
            }

            switch (item.Category)
            {
                case ItemCategory.Branch:
                    return sellBranchPrice;
                case ItemCategory.Bauble:
                    return sellBaublePrice;
                case ItemCategory.FairyLights:
                    return sellFairyLightsPrice;
                case ItemCategory.Present:
                    return sellPresentPrice;
                case ItemCategory.Star:
                    return sellStarPrice;
                case ItemCategory.Sapling:
                    return sellSaplingPrice;
                default:
                    return sellDefaultPrice;
            }
        }

        public int ComputeMinigameReward(float quality01)
        {
            float clamped = Mathf.Clamp01(quality01);
            return Mathf.Max(0, minigameBaseReward + Mathf.RoundToInt(minigameMaxPerformanceBonus * clamped));
        }

        public int GetAttachReward(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Bauble:
                case ItemCategory.FairyLights:
                    return decorationAttachReward;
                case ItemCategory.Branch:
                    return branchAttachReward;
                case ItemCategory.Star:
                    return starTopperAttachReward;
                default:
                    return 0;
            }
        }
    }
}
