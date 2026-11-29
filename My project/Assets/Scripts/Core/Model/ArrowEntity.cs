namespace ArrowPuzzle.Core.Model
{
    /// <summary>
    /// Represents an interactive directional arrow on the board.
    /// </summary>
    public sealed class ArrowEntity
    {
        public int Id { get; }
        public CellCoord Coord { get; }
        public Direction Direction { get; }
        public int ColorId { get; }

        /// <summary>
        /// Optional non-empty key identifier emitted when this arrow exits the board.
        /// </summary>
        public string KeyId { get; }

        /// <summary>
        /// Optional non-empty key identifier required to unlock this arrow before it can move.
        /// </summary>
        public string LockKeyId { get; }

        public ArrowEntity(
            int id,
            CellCoord coord,
            Direction direction,
            int colorId = 0,
            string keyId = "",
            string lockKeyId = "")
        {
            Id = id;
            Coord = coord;
            Direction = direction;
            ColorId = colorId;
            KeyId = keyId ?? string.Empty;
            LockKeyId = lockKeyId ?? string.Empty;
        }

        public bool HasKey => !string.IsNullOrEmpty(KeyId);
        public bool HasLock => !string.IsNullOrEmpty(LockKeyId);

        public ArrowEntity Clone() =>
            new ArrowEntity(Id, Coord, Direction, ColorId, KeyId, LockKeyId);
    }
}
