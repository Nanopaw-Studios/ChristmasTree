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
        Axe = 2
    }

    public static class NurseryDefaults
    {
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
