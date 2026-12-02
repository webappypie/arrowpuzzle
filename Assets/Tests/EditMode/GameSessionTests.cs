using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using NUnit.Framework;

namespace ArrowPuzzle.Core.Tests
{
    public class GameSessionTests
    {
        [Test]
        public void UndoAndRestart_RestoreFullMultiPathBoardState()
        {
            var def = new LevelDefinition
            {
                id = 1,
                chapter = 1,
                width = 5,
                height = 5,
                paths =
                {
                    new ArrowPathDefinition
                    {
                        id = 1, colorId = 0,
                        points = { new GridPointDto(0, 2), new GridPointDto(1, 2), new GridPointDto(2, 2) }
                    },
                    new ArrowPathDefinition
                    {
                        id = 2, colorId = 1,
                        points = { new GridPointDto(3, 0), new GridPointDto(3, 1), new GridPointDto(3, 2), new GridPointDto(3, 3) }
                    }
                }
            };

            var session = new GameSession(def);
            Assert.IsFalse(session.CanUndo);
            Assert.IsFalse(session.TryMove(1).IsValid); // Blocked by path 2
            Assert.IsTrue(session.TryMove(2).IsValid);
            Assert.IsTrue(session.CanUndo);
            Assert.IsTrue(session.TryMove(1).IsValid);
            Assert.IsTrue(session.IsComplete);

            Assert.IsTrue(session.Undo());
            Assert.IsFalse(session.IsComplete);
            Assert.AreEqual(1, session.CurrentState.Arrows.Count);

            session.Restart();
            Assert.IsFalse(session.CanUndo);
            Assert.AreEqual(2, session.CurrentState.Arrows.Count);
        }
    }
}
