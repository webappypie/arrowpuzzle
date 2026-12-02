using System;
using System.Collections.Generic;

namespace ArrowPuzzle.Core.Model
{
    /// <summary>
    /// Represents a continuous multi-cell arrow path on the puzzle board.
    /// Points are ordered from tail (index 0) to head/exit tip (index Count - 1).
    /// </summary>
    public sealed class ArrowEntity
    {
        private readonly CellCoord[] _points;

        public int Id { get; }
        public IReadOnlyList<CellCoord> Points => _points;
        public CellCoord Tail => _points[0];
        public CellCoord Head => _points[_points.Length - 1];
        public CellCoord Coord => Head;
        public Direction Direction { get; }
        public int ColorId { get; }
        public int TurnCount { get; }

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
            IReadOnlyList<CellCoord> points,
            int colorId = 0,
            string keyId = "",
            string lockKeyId = "")
        {
            if (points == null || points.Count < 2)
            {
                throw new ArgumentException("ArrowEntity requires at least 2 orthogonal points.", nameof(points));
            }

            Id = id;
            _points = new CellCoord[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                _points[i] = points[i];
            }

            Direction = ComputeDirection(_points[_points.Length - 2], _points[_points.Length - 1]);
            ColorId = colorId;
            KeyId = keyId ?? string.Empty;
            LockKeyId = lockKeyId ?? string.Empty;
            TurnCount = ComputeTurnCount(_points);
        }

        public bool HasKey => !string.IsNullOrEmpty(KeyId);
        public bool HasLock => !string.IsNullOrEmpty(LockKeyId);

        public bool Contains(CellCoord coord)
        {
            for (int i = 0; i < _points.Length; i++)
            {
                if (_points[i] == coord) return true;
            }
            return false;
        }

        public ArrowEntity Clone() =>
            new ArrowEntity(Id, _points, ColorId, KeyId, LockKeyId);

        public static Direction ComputeDirection(CellCoord from, CellCoord to)
        {
            int dx = to.X - from.X;
            int dy = to.Y - from.Y;
            if (dx == 1 && dy == 0) return Direction.Right;
            if (dx == -1 && dy == 0) return Direction.Left;
            if (dx == 0 && dy == 1) return Direction.Up;
            if (dx == 0 && dy == -1) return Direction.Down;
            throw new ArgumentException($"Non-orthogonal segment from {from} to {to}.");
        }

        private static int ComputeTurnCount(CellCoord[] pts)
        {
            if (pts.Length < 3) return 0;
            int turns = 0;
            var prevDir = ComputeDirection(pts[0], pts[1]);
            for (int i = 2; i < pts.Length; i++)
            {
                var nextDir = ComputeDirection(pts[i - 1], pts[i]);
                if (nextDir != prevDir)
                {
                    turns++;
                    prevDir = nextDir;
                }
            }
            return turns;
        }
    }
}
