namespace ArrowPuzzle.Core.Model
{
    /// <summary>
    /// Represents a special mechanic tile on the grid (blocker, turn gate, fragile bridge, portal, switch, or gate).
    /// </summary>
    public sealed class TileMechanic
    {
        public CellCoord Coord { get; }
        public MechanicType Type { get; private set; }
        public string PortalPairId { get; }

        /// <summary>
        /// Alias for PortalPairId used by Switch/Gate groups.
        /// </summary>
        public string GroupTag => PortalPairId;

        public TileMechanic(CellCoord coord, MechanicType type, string portalPairId = "")
        {
            Coord = coord;
            Type = type;
            PortalPairId = portalPairId ?? string.Empty;
        }

        /// <summary>
        /// Collapses a FragileBridge into an impassable Blocker after an arrow passes over it.
        /// </summary>
        public void CollapseBridge()
        {
            if (Type == MechanicType.FragileBridge)
            {
                Type = MechanicType.Blocker;
            }
        }

        /// <summary>
        /// Toggles a GateClosed <-> GateOpen tile when a matching Switch is activated.
        /// </summary>
        public void ToggleGate()
        {
            if (Type == MechanicType.GateClosed)
            {
                Type = MechanicType.GateOpen;
            }
            else if (Type == MechanicType.GateOpen)
            {
                Type = MechanicType.GateClosed;
            }
        }

        public TileMechanic Clone() => new TileMechanic(Coord, Type, PortalPairId);
    }
}
