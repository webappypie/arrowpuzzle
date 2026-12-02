using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using NUnit.Framework;

namespace ArrowPuzzle.Core.Tests
{
    public class PathTracerTests
    {
        private static ArrowEntity Path(int id, params (int x, int y)[] pts)
        {
            var list = new CellCoord[pts.Length];
            for (int i = 0; i < pts.Length; i++) list[i] = new CellCoord(pts[i].x, pts[i].y);
            return new ArrowEntity(id, list);
        }

        [Test]
        public void EvaluateMove_ClearExitRays_ReturnsValid()
        {
            var state = new GridState(5, 5);
            state.AddArrow(Path(1, (1, 3), (2, 3), (2, 4))); // Up
            state.AddArrow(Path(2, (3, 2), (4, 2)));         // Right
            state.AddArrow(Path(3, (2, 1), (2, 0)));         // Down
            state.AddArrow(Path(4, (1, 2), (0, 2)));         // Left

            Assert.IsTrue(PathTracer.EvaluateMove(state, 1).IsValid);
            Assert.IsTrue(PathTracer.EvaluateMove(state, 2).IsValid);
            Assert.IsTrue(PathTracer.EvaluateMove(state, 3).IsValid);
            Assert.IsTrue(PathTracer.EvaluateMove(state, 4).IsValid);
        }

        [Test]
        public void EvaluateMove_BlockedByOtherArrowBody_ReturnsBlockedAtBodyCell()
        {
            var state = new GridState(5, 5);
            // Arrow 1 L-shape pointing Right at (2,2)
            state.AddArrow(Path(1, (0, 4), (0, 3), (0, 2), (1, 2), (2, 2)));
            // Arrow 2 vertical body crossing (3,2)
            state.AddArrow(Path(2, (3, 0), (3, 1), (3, 2), (3, 3), (4, 3)));

            var blocked = PathTracer.EvaluateMove(state, 1);
            Assert.IsFalse(blocked.IsValid);
            Assert.AreEqual(BlockReason.BlockedByArrow, blocked.Reason);
            Assert.AreEqual(new CellCoord(3, 2), blocked.BlockedAt);

            Assert.IsTrue(PathTracer.ExecuteMove(state, 2).IsValid);

            var nowValid = PathTracer.EvaluateMove(state, 1);
            Assert.IsTrue(nowValid.IsValid);
        }

        [Test]
        public void EvaluateMove_SelfBlockingUShape_ReturnsBlocked()
        {
            var state = new GridState(5, 5);
            // U-shape that wraps around and points at its own tail (1,1)
            state.AddArrow(Path(1, (1, 1), (1, 2), (1, 3), (2, 3), (3, 3), (3, 2), (3, 1), (2, 1)));

            var res = PathTracer.EvaluateMove(state, 1);
            Assert.IsFalse(res.IsValid);
            Assert.AreEqual(BlockReason.BlockedByArrow, res.Reason);
            Assert.AreEqual(new CellCoord(1, 1), res.BlockedAt);
        }
    }
}
