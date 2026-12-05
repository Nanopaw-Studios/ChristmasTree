using ChristmasTree.Networking;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public enum UpgradeEffectType
    {
        MoveSpeedMultiplier = 0,
        InteractionReachMultiplier = 1,
        JumpHeightMultiplier = 2,
        Custom = 3
    }

    [CreateAssetMenu(fileName = "ShopUpgrade", menuName = "Christmas Tree/Shop/Upgrade Definition")]
    public class ShopUpgradeDefinition : ShopEntryDefinition
    {
        [Header("Upgrade Settings")]
        [SerializeField] private UpgradeEffectType effectType = UpgradeEffectType.MoveSpeedMultiplier;
        [SerializeField] private float valuePerLevel = 0.15f;
        [SerializeField] private bool repeatable;
        [Min(1)] [SerializeField] private int maxLevel = 1;

        public UpgradeEffectType EffectType => effectType;
        public float ValuePerLevel => valuePerLevel;
        public bool Repeatable => repeatable;
        public int MaxLevel => repeatable ? Mathf.Max(1, maxLevel) : 1;

        public void ConfigureUpgrade(UpgradeEffectType type, float perLevel, bool isRepeatable = false, int maxLvl = 1)
        {
            effectType = type;
            valuePerLevel = perLevel;
            repeatable = isRepeatable;
            maxLevel = isRepeatable ? Mathf.Max(1, maxLvl) : 1;
            SetCategory(ShopCategory.Upgrades);
        }

        public virtual void ApplyToPlayer(NetworkElfPlayer player, int level)
        {
            if (player == null || level <= 0)
                return;

            float mult = 1f + valuePerLevel * level;
            switch (effectType)
            {
                case UpgradeEffectType.MoveSpeedMultiplier:
                    if (player.TryGetComponent<ElfPlayerController>(out var ctrlSpeed))
                        ctrlSpeed.SetUpgradeSpeedMultiplier(mult);
                    break;
                case UpgradeEffectType.InteractionReachMultiplier:
                    if (player.TryGetComponent<PlayerGrabber>(out var grabber))
                        grabber.SetUpgradeReachMultiplier(mult);
                    break;
                case UpgradeEffectType.JumpHeightMultiplier:
                    if (player.TryGetComponent<ElfPlayerController>(out var ctrlJump))
                        ctrlJump.SetUpgradeJumpMultiplier(mult);
                    break;
            }
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            SetCategory(ShopCategory.Upgrades);
            maxLevel = repeatable ? Mathf.Max(1, maxLevel) : 1;
        }
    }
}
