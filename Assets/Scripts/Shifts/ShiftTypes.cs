namespace ChristmasTree.Shifts
{
    public enum ShiftPhase : byte
    {
        Working = 0,
        BedtimeWarning = 1,
        Sleeping = 2,
        WakingUp = 3
    }

    public enum FatigueTier : byte
    {
        WellRested = 0,
        SlightlyTired = 1,
        Tired = 2,
        Exhausted = 3,
        MaxFatigue = 4
    }
}
