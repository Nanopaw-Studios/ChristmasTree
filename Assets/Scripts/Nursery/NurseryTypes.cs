namespace ChristmasTree.Nursery
{
    public enum TreeSize : byte
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    public enum PlotPhase : byte
    {
        Empty = 0,
        PlantedDry = 1,
        Growing = 2,
        Grown = 3,
        Clearing = 4
    }

    public enum NurseryToolType : byte
    {
        None = 0,
        WateringCan = 1,
        Axe = 2,
        ButterKnife = 3,
        PruningShears = 4,
        HandSaw = 5
    }

    public static class NurseryDefaults
    {
        public static bool IsCuttingTool(NurseryToolType type)
        {
            return type == NurseryToolType.ButterKnife
                || type == NurseryToolType.PruningShears
                || type == NurseryToolType.HandSaw
                || type == NurseryToolType.Axe;
        }

        public static string GetToolDisplayName(NurseryToolType type)
        {
            return type switch
            {
                NurseryToolType.WateringCan => "Watering Can",
                NurseryToolType.ButterKnife => "Butter Knife",
                NurseryToolType.PruningShears => "Pruning Shears",
                NurseryToolType.HandSaw => "Hand Saw",
                NurseryToolType.Axe => "Woodcutter Axe",
                _ => "Tool"
            };
        }

        public static int GetUnlockCutsRequired(NurseryToolType type)
        {
            return type switch
            {
                NurseryToolType.WateringCan => 0,
                NurseryToolType.ButterKnife => 0,
                NurseryToolType.PruningShears => 2,
                NurseryToolType.HandSaw => 5,
                NurseryToolType.Axe => 9,
                _ => 0
            };
        }

        public static string GetSizeLabel(TreeSize size)
        {
            return size switch
            {
                TreeSize.Small => "Small",
                TreeSize.Medium => "Medium",
                TreeSize.Large => "Large",
                _ => "Tree"
            };
        }

        public static float GetGrowthDuration(TreeSize size)
        {
            return size switch
            {
                TreeSize.Small => 45f,
                TreeSize.Medium => 55f,
                TreeSize.Large => 60f,
                _ => 50f
            };
        }

        public static float GetBranchToughness(TreeSize size)
        {
            return size switch
            {
                TreeSize.Small => 0.80f,
                TreeSize.Medium => 1.00f,
                TreeSize.Large => 1.25f,
                _ => 1.00f
            };
        }

        public static int GetDefaultBranchCount(TreeSize size)
        {
            return size switch
            {
                TreeSize.Small => 3,
                TreeSize.Medium => 4,
                TreeSize.Large => 5,
                _ => 3
            };
        }
    }
}
