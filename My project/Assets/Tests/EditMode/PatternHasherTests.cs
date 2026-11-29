using NUnit.Framework;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;

namespace ArrowPuzzle.Core.Tests
{
    public class PatternHasherTests
    {
        [Test]
        public void ComputeCanonicalHash_Rotated90CW_ProducesIdenticalHash()
        {
            var original = new LevelDefinition
            {
                id = 1,
                width = 4,
                height = 4,
                cells =
                {
                    new CellDefinition { x = 0, y = 1, type = "Arrow", dir = "Right" },
                    new CellDefinition { x = 2, y = 1, type = "Blocker" }
                }
            };

            // 90 deg CW on 4x4: (x, y) -> (y, 3 - x), Right -> Down
            var rotated = new LevelDefinition
            {
                id = 2,
                width = 4,
                height = 4,
                cells =
                {
                    new CellDefinition { x = 1, y = 3, type = "Arrow", dir = "Down" },
                    new CellDefinition { x = 1, y = 1, type = "Blocker" }
                }
            };

            Assert.AreEqual(
                PatternHasher.ComputeCanonicalHash(original),
                PatternHasher.ComputeCanonicalHash(rotated));
        }

        [Test]
        public void ComputeCanonicalHash_ReflectedWithTurnGate_ProducesIdenticalHash()
        {
            var original = new LevelDefinition
            {
                id = 1,
                width = 4,
                height = 4,
                cells =
                {
                    new CellDefinition { x = 0, y = 2, type = "Arrow", dir = "Right" },
                    new CellDefinition { x = 2, y = 2, type = "TurnCW" }
                }
            };

            // Horizontal flip on 4x4: x -> 3 - x, Right -> Left, TurnCW -> TurnCCW
            var reflected = new LevelDefinition
            {
                id = 2,
                width = 4,
                height = 4,
                cells =
                {
                    new CellDefinition { x = 3, y = 2, type = "Arrow", dir = "Left" },
                    new CellDefinition { x = 1, y = 2, type = "TurnCCW" }
                }
            };

            Assert.AreEqual(
                PatternHasher.ComputeCanonicalHash(original),
                PatternHasher.ComputeCanonicalHash(reflected));
        }

        [Test]
        public void ComputeCanonicalHash_DistinctLayouts_ProduceDifferentHashes()
        {
            var a = new LevelDefinition
            {
                id = 1,
                width = 4,
                height = 4,
                cells = { new CellDefinition { x = 0, y = 0, type = "Arrow", dir = "Up" } }
            };

            var b = new LevelDefinition
            {
                id = 2,
                width = 4,
                height = 4,
                cells = { new CellDefinition { x = 1, y = 1, type = "Arrow", dir = "Up" } }
            };

            Assert.AreNotEqual(
                PatternHasher.ComputeCanonicalHash(a),
                PatternHasher.ComputeCanonicalHash(b));
        }
    }
}
