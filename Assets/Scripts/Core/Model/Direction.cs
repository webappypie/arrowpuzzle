using System;

namespace ArrowPuzzle.Core.Model
{
    /// <summary>
    /// Cardinal movement directions on the discrete 2D puzzle grid.
    /// Grid coordinates use (0, 0) at bottom-left, +X right, +Y up.
    /// </summary>
    public enum Direction
    {
        Up = 0,
        Right = 1,
        Down = 2,
        Left = 3
    }

    public static class DirectionExtensions
    {
        public static CellCoord ToOffset(this Direction dir) => dir switch
        {
            Direction.Up => new CellCoord(0, 1),
            Direction.Right => new CellCoord(1, 0),
            Direction.Down => new CellCoord(0, -1),
            Direction.Left => new CellCoord(-1, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(dir), dir, null)
        };

        public static Direction RotateCW(this Direction dir) => (Direction)(((int)dir + 1) & 3);

        public static Direction RotateCCW(this Direction dir) => (Direction)(((int)dir + 3) & 3);

        public static Direction Opposite(this Direction dir) => (Direction)(((int)dir + 2) & 3);

        /// <summary>
        /// Reflects a direction horizontally (across a vertical axis: Left &lt;-&gt; Right).
        /// </summary>
        public static Direction FlipHorizontal(this Direction dir) => dir switch
        {
            Direction.Left => Direction.Right,
            Direction.Right => Direction.Left,
            _ => dir
        };
    }
}
