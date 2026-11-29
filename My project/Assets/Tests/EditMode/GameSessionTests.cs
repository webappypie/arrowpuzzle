using NUnit.Framework;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;

namespace ArrowPuzzle.Core.Tests
{
    public class GameSessionTests
    {
        private static LevelDefinition CreateBridgeAndLockLevel()
        {
            return new LevelDefinition
            {
                id = 1,
                chapter = 1,
                width = 5,
                height = 5,
                parMoves = 2,
                cells =
                {
                    new CellDefinition { x = 0, y = 2, type = "Arrow", dir = "Right", tag = "K1" },
                    new CellDefinition { x = 2, y = 2, type = "FragileBridge" },
                    new CellDefinition { x = 4, y = 4, type = "Arrow", dir = "Up", lockTag = "K1" }
                }
            };
        }

        [Test]
        public void Undo_RestoresArrowCollapsedBridgeAndUnlockedKey()
        {
            var session = new GameSession(CreateBridgeAndLockLevel());

            Assert.IsFalse(session.CanUndo);
            var move1 = session.TryMove(1);
            Assert.IsTrue(move1.IsValid);
            Assert.IsTrue(session.CanUndo);
            Assert.AreEqual(1, session.CurrentState.MovesCount);

            // Bridge should be collapsed now
            Assert.IsTrue(session.CurrentState.TryGetTileAt(new CellCoord(2, 2), out var bridgeNow));
            Assert.AreEqual(MechanicType.Blocker, bridgeNow.Type);

            // Undo move 1
            Assert.IsTrue(session.Undo());
            Assert.IsFalse(session.CanUndo);
            Assert.AreEqual(0, session.CurrentState.MovesCount);
            Assert.IsTrue(session.CurrentState.TryGetArrow(1, out _));
            Assert.IsTrue(session.CurrentState.TryGetTileAt(new CellCoord(2, 2), out var bridgeRestored));
            Assert.AreEqual(MechanicType.FragileBridge, bridgeRestored.Type);

            // Lock should be re-enforced
            var lockedMove = session.TryMove(2);
            Assert.IsFalse(lockedMove.IsValid);
            Assert.AreEqual(BlockReason.LockedByKey, lockedMove.Reason);
        }

        [Test]
        public void Restart_ClearsUndoStackAndCompletesFreshSolve()
        {
            var session = new GameSession(CreateBridgeAndLockLevel());
            Assert.IsTrue(session.TryMove(1).IsValid);
            Assert.IsTrue(session.TryMove(2).IsValid);
            Assert.IsTrue(session.IsComplete);

            session.Restart();
            Assert.IsFalse(session.IsComplete);
            Assert.IsFalse(session.CanUndo);
            Assert.AreEqual(0, session.CurrentState.MovesCount);
            Assert.AreEqual(2, session.CurrentState.Arrows.Count);
        }
    }
}
