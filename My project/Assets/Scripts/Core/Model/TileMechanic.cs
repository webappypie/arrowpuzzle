namespace ArrowPuzzle.Core.Model
{
    /// <summary>
    /// Represents a special mechanic tile on the grid (blocker, turn gate, fragile bridge, or portal).
    /// </summary>
    public sealed class TileMechanic
    {
        public CellCoord Coord { get; }
        public MechanicType Type { get; private set; }
        public string PortalPairId { get; }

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

        public TileMechanic Clone() => new TileMechanic(Coord, Type, PortalPairId);
    }
}
