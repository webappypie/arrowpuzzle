using System.Collections.Generic;
using ArrowPuzzle.Core.Generation;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Core.Solver;
using ArrowPuzzle.Services.Levels;
using NUnit.Framework;

namespace ArrowPuzzle.Tests.EditMode
{
    public class CampaignAndSolverTests
    {
        [Test]
        public void ShippedCampaign_EveryLevelIsValidSolvableAndUnique()
        {
            var repo = new JsonLevelRepository();
            Assert.AreEqual(500, repo.TotalLevels, "Campaign bundle should ship all 500 levels.");
            var fingerprints = new HashSet<string>();
            for (int id = 1; id <= repo.TotalLevels; id++)
            {
                var def = repo.GetLevel(id);
                Assert.AreEqual(id, def.id);
                Assert.IsTrue(def.IsValidStructure(out string err), $"Level {id}: {err}");
                var state = GridState.FromDefinition(def);
                Assert.AreEqual(0, state.Tiles.Count, $"Level {id} must be a pure arrow board.");
                var a = LayeredSolver.Analyze(state);
                Assert.IsTrue(a.Solvable, $"Level {id} must be solvable.");
                Assert.AreEqual(def.paths.Count, a.SolutionOrder.Count);
                Assert.IsTrue(fingerprints.Add(def.fingerprint), $"Level {id} duplicates an earlier layout.");
                foreach (var arrow in state.Arrows.Values)
                {
                    bool self = LayeredSolver.TryFindBlocker(state, arrow, out int blocker, out _) && blocker == arrow.Id;
                    Assert.IsFalse(self, $"Level {id} arrow {arrow.Id} blocks itself.");
                }
            }
        }

        [Test]
        public void Campaign_DifficultyRisesBandByBand_AndMilestonesArePeaks()
        {
            var repo = new JsonLevelRepository();
            int[][] bands = { new[] { 6, 20 }, new[] { 21, 50 }, new[] { 51, 100 }, new[] { 101, 150 }, new[] { 151, 200 }, new[] { 201, 300 }, new[] { 301, 400 }, new[] { 401, 500 } };
            float prev = 0f;
            foreach (var b in bands)
            {
                var scores = new List<float>();
                int arrows = 0;
                for (int i = b[0]; i <= b[1]; i++)
                {
                    var d = repo.GetLevel(i);
                    scores.Add(d.difficultyScore);
                    arrows += d.paths.Count;
                }
                scores.Sort();
                float median = scores[scores.Count / 2];
                Assert.Greater(median, prev, $"Band {b[0]}-{b[1]} must be harder than the previous band.");
                prev = median;
            }

            for (int m = 50; m <= 500; m += 50)
            {
                var neighbours = new List<float>();
                for (int i = m - 9; i < m; i++) neighbours.Add(repo.GetLevel(i).difficultyScore);
                neighbours.Sort();
                Assert.Greater(repo.GetLevel(m).difficultyScore, neighbours[neighbours.Count / 2], $"Milestone {m} must out-challenge its run-up.");
                Assert.IsTrue(repo.GetLevel(m).milestone);
            }
        }

        [Test]
        public void Level100_IsGenuinelyHard()
        {
            var repo = new JsonLevelRepository();
            float freeSum = 0, arrows = 0;
            for (int i = 91; i <= 100; i++)
            {
                var r = ChallengeMetrics.Measure(repo.GetLevel(i), 2, i);
                freeSum += r.FreeRatio;
                arrows += r.Arrows;
            }
            Assert.Less(freeSum / 10f, 0.22f, "Around level 100 fewer than ~1 in 5 arrows may be safe at a time.");
            Assert.Greater(arrows / 10f, 30f);
        }

        [Test]
        public void Generator_IsDeterministic()
        {
            var a = WovenLevelGenerator.Generate(LevelProgression.SpecFor(77, 500));
            var b = WovenLevelGenerator.Generate(LevelProgression.SpecFor(77, 500));
            Assert.AreEqual(a.Level.fingerprint, b.Level.fingerprint);
        }

        [Test]
        public void Hints_AlwaysPointAtAFreeArrow_AndSolveTheBoard()
        {
            var def = WovenLevelGenerator.Generate(LevelProgression.SpecFor(150, 500)).Level;
            var session = new GameSession(def);
            int guard = 1000;
            while (!session.IsComplete && guard-- > 0)
            {
                Assert.IsTrue(LayeredSolver.TryGetHint(session.CurrentState, out int id));
                Assert.IsTrue(session.TryMove(id).IsValid, "Hint suggested a blocked arrow.");
            }
            Assert.IsTrue(session.IsComplete);
        }

        [Test]
        public void LayeredSolver_DetectsHeadOnDeadlock()
        {
            var def = new LevelDefinition { id = 1, width = 4, height = 2 };
            def.paths.Add(new ArrowPathDefinition { id = 1, points = { new GridPointDto(0, 0), new GridPointDto(1, 0) } });
            def.paths.Add(new ArrowPathDefinition { id = 2, points = { new GridPointDto(3, 0), new GridPointDto(2, 0) } });
            var a = LayeredSolver.Analyze(GridState.FromDefinition(def));
            Assert.IsFalse(a.Solvable);
            Assert.AreEqual(0, a.InitialFree);
        }

        [Test]
        public void BlockedTap_ReportsFirstBlockingArrow()
        {
            var def = new LevelDefinition { id = 1, width = 5, height = 2 };
            def.paths.Add(new ArrowPathDefinition { id = 1, points = { new GridPointDto(0, 0), new GridPointDto(1, 0) } });
            def.paths.Add(new ArrowPathDefinition { id = 2, points = { new GridPointDto(3, 0), new GridPointDto(4, 0) } });
            var s = GridState.FromDefinition(def);
            Assert.IsTrue(LayeredSolver.TryFindBlocker(s, s.Arrows[1], out int blocker, out var at));
            Assert.AreEqual(2, blocker);
            Assert.AreEqual(new CellCoord(3, 0), at);
            Assert.IsFalse(LayeredSolver.TryFindBlocker(s, s.Arrows[2], out _, out _));
        }

        [Test]
        public void DailyPuzzle_IsDeterministicAndSolvable()
        {
            var repo = new JsonLevelRepository();
            var d = new System.DateTime(2026, 12, 1);
            var a = repo.GetDailyLevel(d);
            var b = repo.GetDailyLevel(d);
            Assert.AreEqual(a.fingerprint, b.fingerprint);
            Assert.IsTrue(LayeredSolver.Analyze(GridState.FromDefinition(a)).Solvable);
        }
    }
}
