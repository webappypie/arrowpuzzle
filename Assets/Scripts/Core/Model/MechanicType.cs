namespace ArrowPuzzle.Core.Model
{
    /// <summary>
    /// Static or stateful tile types that can occupy a board cell.
    /// </summary>
    public enum MechanicType
    {
        Empty = 0,
        Blocker = 1,
        TurnCW = 2,
        TurnCCW = 3,
        FragileBridge = 4,
        Portal = 5,
        Switch = 6,
        GateClosed = 7,
        GateOpen = 8
    }
}
