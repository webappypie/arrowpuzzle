using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;
using NUnit.Framework;

namespace ArrowPuzzle.Core.Tests
{
    public class PatternHasherTests
    {
        [Test]
        public void ComputeCanonicalHash_Rotation90CW_ProducesIdenticalHash()
        {
            var a = new LevelDefinition
            {
                width = 4,
                height = 4,
                paths =
                {
                    new ArrowPathDefinition
                    {
                        id = 1,
                        points = { new GridPointDto(0, 1), new GridPointDto(1, 1), new GridPointDto(2, 1) }
                    }
                }
            };

            // Rotate 90 CW: (x, y) -> (y, w - 1 - x) => (1, 3), (1, 2), (1, 1)
            var b = new LevelDefinition
            {
                width = 4,
                height = 4,
                paths =
                {
                    new ArrowPathDefinition
                    {
                        id = 1,
                        points = { new GridPointDto(1, 3), new GridPointDto(1, 2), new GridPointDto(1, 1) }
                    }
                }
            };

            Assert.AreEqual(PatternHasher.ComputeCanonicalHash(a), PatternHasher.ComputeCanonicalHash(b));
        }

        [Test]
        public void ComputeCanonicalHash_DifferentShapes_ProduceDifferentHashes()
        {
            var a = new LevelDefinition
            {
                width = 4, height = 4,
                paths = { new ArrowPathDefinition { id = 1, points = { new GridPointDto(0, 0), new GridPointDto(0, 1) } } }
            };
            var b = new LevelDefinition
            {
                width = 4, height = 4,
                paths = { new ArrowPathDefinition { id = 1, points = { new GridPointDto(1, 1), new GridPointDto(1, 2) } } }
            };

            Assert.AreNotEqual(PatternHasher.ComputeCanonicalHash(a), PatternHasher.ComputeCanonicalHash(b));
        }
    }
}
