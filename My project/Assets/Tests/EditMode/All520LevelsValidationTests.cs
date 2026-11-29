using System.Collections.Generic;
using ArrowPuzzle.Core.Solver;
using ArrowPuzzle.Services.Levels;
using NUnit.Framework;
using UnityEngine;

namespace ArrowPuzzle.Core.Tests
{
    public class All520LevelsValidationTests
    {
        [Test]
        public void LevelsBundle_Contains520ValidSolvableUniqueLevels()
        {
            var asset = Resources.Load<TextAsset>("Levels/levels_bundle");
            Assert.IsNotNull(asset, "Resources/Levels/levels_bundle.json must exist.");

            var repo = new JsonLevelRepository("Levels/levels_bundle");
            Assert.AreEqual(520, repo.TotalLevels, "Launch library must contain exactly 520 levels.");

            var hashes = new HashSet<string>();
            for (int id = 1; id <= 520; id++)
            {
                var def = repo.GetLevel(id);
                Assert.IsNotNull(def, $"Level {id} is missing.");
                Assert.AreEqual(id, def.id, $"Level ID mismatch at {id}.");
                Assert.IsTrue(def.IsValidStructure(out string err), $"Level {id} invalid structure: {err}");

                var solve = PuzzleSolver.Solve(def, maxStates: 25000);
                Assert.IsTrue(solve.IsSolvable, $"Level {id} (Chapter {def.chapter}) is NOT solvable!");
                Assert.Greater(solve.SolutionArrowIds.Count, 0, $"Level {id} has empty solution.");

                var state = Core.Model.GridState.FromDefinition(def);
                Assert.IsTrue(HintProvider.TryGetNextHint(state, out _), $"Level {id} failed HintProvider.");

                string hash = PatternHasher.ComputeCanonicalHash(def);
                Assert.IsTrue(hashes.Add(hash), $"Level {id} is a duplicate canonical pattern!");
            }
        }
    }
}
