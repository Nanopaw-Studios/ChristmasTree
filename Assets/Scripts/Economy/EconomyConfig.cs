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
