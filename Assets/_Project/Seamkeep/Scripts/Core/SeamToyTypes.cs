namespace Seamkeep.Core
{
    /// <summary>
    /// Autonomous daily home routines and 14 cm POV Field Squad Rally roles for living SEAMKEEP toys.
    /// </summary>
    public enum SeamToyRole
    {
        Idle = 0,
        Rest = 1,
        Wander = 2,
        HaulScrap = 3,
        WorkStation = 4,
        Guard = 5,
        RallyFollow = 6,
        RallyCharge = 7,
        RallyDefend = 8,
        Repair = 9,
        ChatWithBulu = 10
    }

    /// <summary>
    /// Direct 14 cm doll-perspective Field Squad Rally whistle commands (replaces top-down RTS view).
    /// </summary>
    public enum SeamRallyCommand
    {
        Follow = 0,
        Charge = 1,
        Defend = 2,
        Repair = 3,
        Dismiss = 4
    }
}
