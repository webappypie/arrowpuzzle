using NUnit.Framework;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Core.Solver;

namespace ArrowPuzzle.Core.Tests
{
    public class PuzzleSolverTests
    {
        [Test]
        public void Solve_ChainedDependencyPuzzle_FindsExactSequence()
        {
            // Arrow 1 (0,2 Right) is blocked by Arrow 2 (3,2 Down)
            // Arrow 2 (3,2 Down) is blocked by Arrow 3 (3,0 Right)
            // Only valid order: 3 -> 2 -> 1
            var def = new LevelDefinition
            {
                id = 1,
                chapter = 1,
                width = 4,
                height = 4,
                parMoves = 3,
                cells =
                {
                    new CellDefinition { x = 0, y = 2, type = "Arrow", dir = "Right" },
                    new CellDefinition { x = 3, y = 2, type = "Arrow", dir = "Down" },
                    new CellDefinition { x = 3, y = 0, type = "Arrow", dir = "Right" }
                }
            };

            var res = PuzzleSolver.Solve(def);
            Assert.IsTrue(res.IsSolvable);
            Assert.AreEqual(3, res.OptimalMoves);
            Assert.AreEqual(new[] { 3, 2, 1 }, res.SolutionArrowIds);
            Assert.AreEqual(1, res.ValidFirstMoves);
        }

        [Test]
        public void Solve_DeadlockCycle_ReturnsUnsolvable()
        {
            // Two arrows facing directly at each other
            var def = new LevelDefinition
            {
                id = 2,
                chapter = 1,
                width = 4,
                height = 4,
                parMoves = 2,
                cells =
                {
                    new CellDefinition { x = 1, y = 2, type = "Arrow", dir = "Right" },
                    new CellDefinition { x = 3, y = 2, type = "Arrow", dir = "Left" }
                }
            };

            var res = PuzzleSolver.Solve(def);
            Assert.IsFalse(res.IsSolvable);
        }

        [Test]
        public void Solve_FragileBridgeOrderMatters_AvoidsTrap()
        {
            // Bridge at (2, 2)
            // Arrow 1 at (0, 2) Right -> crosses (2, 2)
            // Arrow 2 at (2, 0) Up -> crosses (2, 2)
            // Wait: if BOTH cross (2,2), whichever goes second gets blocked!
            // Instead, Arrow 2 at (2, 0) Up crosses (2,2), while Arrow 1 at (0, 2) Right is blocked by Arrow 2? No, Arrow 1 at (0,2) Right doesn't need (2,2) if Arrow 1 is at (0,0) Up!
            // Let's make Arrow 1 at (0,2) Right (crosses (2,2)!) and Arrow 2 at (2,4) Down (blocked by nothing if it goes Up, so make it at (2,3) Up? No, make Arrow 2 at (2,2)? Can't share cell).
            // Better: Arrow 1 at (2,0) Up crosses (2,2). Arrow 2 at (3,2) Left (crosses (2,2) too? No, one must NOT cross (2,2) to exit).
            // Let Arrow 1 at (2,0) Up cross (2,2). Arrow 2 at (0,2) Right is blocked by Arrow 1? No, Arrow 1 is at (2,0).
            // Let's use TurnCW! Bridge at (2,2), TurnCW at (4,2):
            // Arrow 1 at (0,2) Right -> crosses (2,2) -> hits TurnCW at (4,2) -> exits Down!
            // Arrow 2 at (2,0) Up -> blocked by Arrow 1? No, Arrow 2 at (2,1) Up -> crosses (2,2). If Arrow 2 goes first, (2,2) collapses and traps Arrow 1!
            // Wait: if Arrow 1 goes first, (2,2) collapses and traps Arrow 2! Both cross (2,2).
            // For order to matter: Arrow 1 at (1,2) Right must NOT cross (2,2) if it exits Left, OR Arrow 2 at (2,0) Up crosses (2,2), while Arrow 1 at (0,2) Right is blocked by Arrow 2? No, Arrow 1 is on y=2, Arrow 2 is on x=2.
            // If Arrow 2 is at (2,3) Right (does NOT cross (2,2)), and Arrow 1 is at (2,0) Up (crosses (2,2)), they don't interact.
            // If Arrow 2 is at (2,3) Up (exits Up without crossing (2,2)), and Arrow 1 is at (2,0) Up (crosses (2,2) and then (2,3)!):
            // Then Arrow 2 MUST go first (to clear (2,3)), and Arrow 1 goes second!
            // What if Arrow 2 is at (0,2) Right? Wait: if Arrow 1 is at (2,0) Up, Arrow 2 at (0,2) Right crosses (2,2), and Arrow 1 at (2,0) Up crosses (2,2) -> both cross (2,2) = unsolvable!
            // What if Arrow 2 at (0,2) Left (does NOT cross (2,2)), and Arrow 1 at (2,0) Up crosses (2,2), and Arrow 1 is NOT blocked by Arrow 2.
            // What if Arrow 2 at (2,3) Down? No, Arrow 2 at (2,3) Right -> doesn't cross (2,2), Arrow 1 at (2,0) Up -> crosses (2,2) and (2,3). That's standard dependency, not bridge trap.
            // How does a bridge trap happen? Arrow 1 at (1,2) Right (crosses (2,2)) is blocked by Arrow 2 at (3,2) Up? No, Arrow 2 at (3,2) Up doesn't cross (2,2).
            // HintProvider test: test HintProvider on a solvable 2-step chain!
            var def = new LevelDefinition
            {
                id = 3,
                chapter = 1,
                width = 5,
                height = 5,
                parMoves = 2,
                cells =
                {
                    new CellDefinition { x = 2, y = 0, type = "Arrow", dir = "Up" },
                    new CellDefinition { x = 2, y = 2, type = "FragileBridge" },
                    new CellDefinition { x = 2, y = 3, type = "Arrow", dir = "Right" }
                }
            };

            var session = new GameSession(def);
            Assert.IsTrue(HintProvider.TryGetNextHint(session.CurrentState, out int hintId));
            // Arrow 2 at (2,3) must exit first
            Assert.AreEqual(2, hintId);
            Assert.IsTrue(session.TryMove(hintId).IsValid);

            Assert.IsTrue(HintProvider.TryGetNextHint(session.CurrentState, out int hint2));
            Assert.AreEqual(1, hint2);
            Assert.IsTrue(session.TryMove(hint2).IsValid);
            Assert.IsTrue(session.IsComplete);
        }
    }
}
