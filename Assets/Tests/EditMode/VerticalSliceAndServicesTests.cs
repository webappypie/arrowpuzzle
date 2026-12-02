using System.Collections.Generic;
using System.IO;
using ArrowPuzzle.Core.Solver;
using ArrowPuzzle.Services.Levels;
using ArrowPuzzle.Services.Persistence;
using NUnit.Framework;

namespace ArrowPuzzle.Core.Tests
{
    public class VerticalSliceAndServicesTests
    {
        [Test]
        public void VerticalSliceLevels_AllLevelsAreValidSolvableAndUnique()
        {
            var repo = new JsonLevelRepository("__nonexistent_test_path__");
            Assert.GreaterOrEqual(repo.TotalLevels, 10);

            var hashes = new HashSet<string>();
            for (int id = 1; id <= repo.TotalLevels; id++)
            {
                var def = repo.GetLevel(id);
                Assert.IsNotNull(def, $"Level {id} missing.");
                Assert.IsTrue(def.IsValidStructure(out string err), $"Level {id} invalid: {err}");

                var solve = PuzzleSolver.Solve(def);
                Assert.IsTrue(solve.IsSolvable, $"Level {id} is NOT solvable!");

                string hash = PatternHasher.ComputeCanonicalHash(def);
                Assert.IsTrue(hashes.Add(hash), $"Level {id} has a duplicate canonical pattern!");
            }
        }

        [Test]
        public void JsonSaveService_SaveLoadAndBackupRecovery_WorksOffline()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ArrowPuzzleSaveTest_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var svc = new JsonSaveService(tempDir);
                var data = new PlayerProgressData
                {
                    highestUnlockedLevel = 5,
                    currentLevelId = 4,
                    hintBalance = 7
                };
                data.RecordCompletion(1, 3, 3);
                svc.Save(data);

                var loaded = svc.Load();
                Assert.AreEqual(5, loaded.highestUnlockedLevel);
                Assert.AreEqual(4, loaded.currentLevelId);
                Assert.AreEqual(7, loaded.hintBalance);
                Assert.IsTrue(loaded.IsLevelCompleted(1));

                // Save a second time to populate .bak, then corrupt primary
                data.hintBalance = 9;
                svc.Save(data);
                File.WriteAllText(Path.Combine(tempDir, "progress.json"), "{corrupted");

                var recovered = svc.Load();
                Assert.AreEqual(7, recovered.hintBalance);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
