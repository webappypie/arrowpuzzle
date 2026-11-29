using NUnit.Framework;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;

namespace ArrowPuzzle.Core.Tests
{
    public class PathTracerTests
    {
        [Test]
        public void EvaluateMove_ClearPathAllDirections_IsValid()
        {
            var state = new GridState(5, 5);
            state.AddArrow(new ArrowEntity(1, new CellCoord(2, 4), Direction.Up));
            state.AddArrow(new ArrowEntity(2, new CellCoord(4, 2), Direction.Right));
            state.AddArrow(new ArrowEntity(3, new CellCoord(2, 0), Direction.Down));
            state.AddArrow(new ArrowEntity(4, new CellCoord(0, 2), Direction.Left));

            Assert.IsTrue(PathTracer.EvaluateMove(state, 1).IsValid);
            Assert.IsTrue(PathTracer.EvaluateMove(state, 2).IsValid);
            Assert.IsTrue(PathTracer.EvaluateMove(state, 3).IsValid);
            Assert.IsTrue(PathTracer.EvaluateMove(state, 4).IsValid);
        }

        [Test]
        public void EvaluateMove_BlockedByAnotherArrow_ReturnsBlockedByArrow()
        {
            var state = new GridState(5, 5);
            state.AddArrow(new ArrowEntity(1, new CellCoord(1, 2), Direction.Right));
            state.AddArrow(new ArrowEntity(2, new CellCoord(3, 2), Direction.Up));

            var res = PathTracer.EvaluateMove(state, 1);
            Assert.IsFalse(res.IsValid);
            Assert.AreEqual(BlockReason.BlockedByArrow, res.Reason);
            Assert.AreEqual(new CellCoord(3, 2), res.BlockedAt);
        }

        [Test]
        public void EvaluateMove_BlockedByBlocker_ReturnsBlockedByBlocker()
        {
            var state = new GridState(5, 5);
            state.AddArrow(new ArrowEntity(1, new CellCoord(1, 2), Direction.Right));
            state.AddTile(new TileMechanic(new CellCoord(4, 2), MechanicType.Blocker));

            var res = PathTracer.EvaluateMove(state, 1);
            Assert.IsFalse(res.IsValid);
            Assert.AreEqual(BlockReason.BlockedByBlocker, res.Reason);
            Assert.AreEqual(new CellCoord(4, 2), res.BlockedAt);
        }

        [Test]
        public void EvaluateMove_TurnGateCW_RedirectsToClearExit()
        {
            var state = new GridState(5, 5);
            // Arrow at (1, 1) facing Right, hits TurnCW at (3, 1) -> turns Down and exits at y < 0
            state.AddArrow(new ArrowEntity(1, new CellCoord(1, 1), Direction.Right));
            state.AddTile(new TileMechanic(new CellCoord(3, 1), MechanicType.TurnCW));

            var res = PathTracer.EvaluateMove(state, 1);
            Assert.IsTrue(res.IsValid);
            Assert.GreaterOrEqual(res.Steps.Count, 4);
            Assert.AreEqual(Direction.Down, res.Steps[res.Steps.Count - 1].Direction);
        }

        [Test]
        public void EvaluateMove_TurnGateInfiniteLoop_DetectsCycleAndBlocks()
        {
            var state = new GridState(5, 5);
            // Arrow at (2, 3) Right -> hits (3,3) Down -> (3,1) Left -> (1,1) Up -> (1,3) Right -> loop!
            state.AddArrow(new ArrowEntity(1, new CellCoord(2, 3), Direction.Right));
            state.AddTile(new TileMechanic(new CellCoord(3, 3), MechanicType.TurnCW));
            state.AddTile(new TileMechanic(new CellCoord(3, 1), MechanicType.TurnCW));
            state.AddTile(new TileMechanic(new CellCoord(1, 1), MechanicType.TurnCW));
            state.AddTile(new TileMechanic(new CellCoord(1, 3), MechanicType.TurnCW));

            var res = PathTracer.EvaluateMove(state, 1);
            Assert.IsFalse(res.IsValid);
            Assert.AreEqual(BlockReason.InfiniteLoop, res.Reason);
        }

        [Test]
        public void ExecuteMove_LockAndKey_UnlocksAfterKeyArrowExits()
        {
            var state = new GridState(4, 4);
            state.AddArrow(new ArrowEntity(1, new CellCoord(0, 0), Direction.Left, keyId: "K1"));
            state.AddArrow(new ArrowEntity(2, new CellCoord(3, 3), Direction.Right, lockKeyId: "K1"));

            var lockedAttempt = PathTracer.ExecuteMove(state, 2);
            Assert.IsFalse(lockedAttempt.IsValid);
            Assert.AreEqual(BlockReason.LockedByKey, lockedAttempt.Reason);

            var keyAttempt = PathTracer.ExecuteMove(state, 1);
            Assert.IsTrue(keyAttempt.IsValid);

            var unlockedAttempt = PathTracer.ExecuteMove(state, 2);
            Assert.IsTrue(unlockedAttempt.IsValid);
            Assert.IsTrue(state.IsComplete);
        }

        [Test]
        public void ExecuteMove_FragileBridge_AllowsOnePassThenCollapses()
        {
            var state = new GridState(5, 5);
            var bridgeCoord = new CellCoord(2, 2);
            state.AddTile(new TileMechanic(bridgeCoord, MechanicType.FragileBridge));
            state.AddArrow(new ArrowEntity(1, new CellCoord(0, 2), Direction.Right));
            state.AddArrow(new ArrowEntity(2, new CellCoord(2, 0), Direction.Up));

            // First arrow crosses bridge and exits
            var first = PathTracer.ExecuteMove(state, 1);
            Assert.IsTrue(first.IsValid);
            Assert.AreEqual(1, first.CollapsedBridges.Count);
            Assert.IsTrue(state.TryGetTileAt(bridgeCoord, out var tileAfter));
            Assert.AreEqual(MechanicType.Blocker, tileAfter.Type);

            // Second arrow is now blocked by collapsed bridge
            var second = PathTracer.ExecuteMove(state, 2);
            Assert.IsFalse(second.IsValid);
            Assert.AreEqual(BlockReason.BlockedByBlocker, second.Reason);
            Assert.AreEqual(bridgeCoord, second.BlockedAt);
        }

        [Test]
        public void EvaluateMove_FragileBridge_DoesNotCollapseWhenPathIsBlockedLater()
        {
            var state = new GridState(5, 5);
            var bridgeCoord = new CellCoord(1, 2);
            state.AddTile(new TileMechanic(bridgeCoord, MechanicType.FragileBridge));
            state.AddTile(new TileMechanic(new CellCoord(3, 2), MechanicType.Blocker));
            state.AddArrow(new ArrowEntity(1, new CellCoord(0, 2), Direction.Right));

            var res = PathTracer.ExecuteMove(state, 1);
            Assert.IsFalse(res.IsValid);
            Assert.IsTrue(state.TryGetTileAt(bridgeCoord, out var tileAfter));
            Assert.AreEqual(MechanicType.FragileBridge, tileAfter.Type);
        }

        [Test]
        public void EvaluateMove_PortalPair_WarpsAndExits()
        {
            var state = new GridState(5, 5);
            state.AddTile(new TileMechanic(new CellCoord(2, 0), MechanicType.Portal, "P1"));
            state.AddTile(new TileMechanic(new CellCoord(2, 4), MechanicType.Portal, "P1"));
            state.AddArrow(new ArrowEntity(1, new CellCoord(0, 0), Direction.Right));

            // Arrow at (0,0) -> (2,0) Portal P1 -> warps to (2,4) continuing Right -> exits at (5,4)
            var res = PathTracer.EvaluateMove(state, 1);
            Assert.IsTrue(res.IsValid);
            bool hasWarp = false;
            foreach (var step in res.Steps)
            {
                if (step.IsWarp && step.Coord == new CellCoord(2, 4))
                {
                    hasWarp = true;
                }
            }
            Assert.IsTrue(hasWarp);
        }
    }
}
