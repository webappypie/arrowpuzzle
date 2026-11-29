using System;

namespace ArrowPuzzle.Core.Model
{
    /// <summary>
    /// Discrete 2D integer coordinate on the puzzle board.
    /// </summary>
    public readonly struct CellCoord : IEquatable<CellCoord>
    {
        public readonly int X;
        public readonly int Y;

        public CellCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public CellCoord Step(Direction dir)
        {
            var offset = dir.ToOffset();
            return new CellCoord(X + offset.X, Y + offset.Y);
        }

        public bool Equals(CellCoord other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is CellCoord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public static bool operator ==(CellCoord left, CellCoord right) => left.Equals(right);
        public static bool operator !=(CellCoord left, CellCoord right) => !left.Equals(right);
        public override string ToString() => $"({X}, {Y})";
    }
}
