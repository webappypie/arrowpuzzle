using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;
using NUnit.Framework;

namespace ArrowPuzzle.Core.Tests
{
    public class PuzzleSolverTests
    {
        [Test]
        public void Solve_ThreePathDependencyChain_FindsExactOrder()
        {
            var def = new LevelDefinition
            {
                width = 5,
                height = 5,
                paths =
                {
                    // Path 1 points Right at (1,2), blocked by Path 2 at (2,2)
                    new ArrowPathDefinition { id = 1, points = { new GridPointDto(0, 2), new GridPointDto(1, 2) } },
                    // Path 2 points Down at (2,1), blocked by Path 3 at (2,0)
                    new ArrowPathDefinition { id = 2, points = { new GridPointDto(2, 2), new GridPointDto(2, 1) } },
                    // Path 3 points Right at (3,0), free!
                    new ArrowPathDefinition { id = 3, points = { new GridPointDto(2, 0), new GridPointDto(3, 0) } }
                }
            };

            var result = PuzzleSolver.Solve(def);
            Assert.IsTrue(result.IsSolvable);
            Assert.AreEqual(3, result.OptimalMoves);
            Assert.AreEqual(1, result.ValidFirstMoves);
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, result.SolutionArrowIds);
        }

        [Test]
        public void Solve_MutualDeadlock_ReturnsUnsolvable()
        {
            var def = new LevelDefinition
            {
                width = 4,
                height = 4,
                paths =
                {
                    new ArrowPathDefinition { id = 1, points = { new GridPointDto(0, 2), new GridPointDto(1, 2) } },
                    new ArrowPathDefinition { id = 2, points = { new GridPointDto(3, 2), new GridPointDto(2, 2) } }
                }
            };

            var result = PuzzleSolver.Solve(def);
            Assert.IsFalse(result.IsSolvable);
        }
    }
}
