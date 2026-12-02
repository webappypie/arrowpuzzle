using System.Collections.Generic;
using ArrowPuzzle.Core.Generation;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Core.Solver;
using ArrowPuzzle.Services.Levels;
using NUnit.Framework;

namespace ArrowPuzzle.Tests.EditMode
{
    /// <summary>
    /// Acceptance checks for the 2026-12 difficulty redesign. The "legacy level 500" figures are the stricter of old level 500 and the
    /// old 401-500 band medians (see docs/DIFFICULTY_DESIGN.md).
    /// </summary>
    public class DifficultyRedesignTests
    {
        // Old levels 401-500 medians: 95 arrows, 41 layers, score 252. Old level 500 itself: 86 / 32 / 369.
        private const float LegacyL500Arrows = 95f, LegacyL500Layers = 41f, LegacyL500Score = 369f;

        [Test]
        public void Level5_StaysApproachable()
        {
            var r = ChallengeMetrics.Measure(new JsonLevelRepository().GetLevel(5), 3, 5);
            Assert.LessOrEqual(r.Arrows, 14);
            Assert.Greater(r.FreeRatio, 0.4f);
        }

        [Test]
        public void Level200_MatchesOrBeatsLegacyLevel500()
        {
            var repo = new JsonLevelRepository();
            var r = ChallengeMetrics.Measure(repo.GetLevel(200), 3, 200);
            Assert.GreaterOrEqual(r.Arrows, LegacyL500Arrows, "Level 200 needs at least the old level-500 arrow count.");
            Assert.GreaterOrEqual(r.Layers, LegacyL500Layers, "Level 200 needs at least the old level-500 dependency depth.");
            Assert.Greater(r.Score, LegacyL500Score, "Level 200 must out-score the old level 500.");
        }

        [Test]
        public void TierMedians_ClimbThroughTheRoadmap()
        {
            var repo = new JsonLevelRepository();
            int[] edges = { 5, 20, 50, 75, 100, 150, 200, 300, 400, 500 };
            float prev = 0;
            for (int b = 1; b < edges.Length; b++)
            {
                var s = new List<float>();
                for (int i = edges[b - 1] + 1; i <= edges[b]; i++) s.Add(repo.GetLevel(i).difficultyScore);
                s.Sort();
                float med = s[s.Count / 2];
                Assert.Greater(med, prev, $"Tier ending at {edges[b]} must be harder than the one before.");
                Assert.AreEqual(LevelProgression.TierLabel(edges[b]), repo.GetLevel(edges[b]).tier);
                prev = med;
            }
        }

        [Test]
        public void Seals_AppearFromLevel201_AndKeepEveryBoardSolvable()
        {
            var repo = new JsonLevelRepository();
            for (int id = 150; id <= 500; id += 7)
            {
                var def = repo.GetLevel(id);
                int locks = 0, keys = 0;
                foreach (var p in def.paths)
                {
                    if (!string.IsNullOrEmpty(p.lockTag)) locks++;
                    if (!string.IsNullOrEmpty(p.keyId)) keys++;
                }
                Assert.AreEqual(locks, keys, $"Level {id}: every seal needs exactly one key.");
                if (id <= 200) Assert.AreEqual(0, locks, $"Level {id} predates seals.");
                Assert.IsTrue(LayeredSolver.Analyze(GridState.FromDefinition(def)).Solvable, $"Level {id}");
            }
            int seen = 0;
            for (int id = 201; id <= 500; id++)
                foreach (var p in repo.GetLevel(id).paths) if (!string.IsNullOrEmpty(p.lockTag)) { seen++; break; }
            Assert.Greater(seen, 250, "Nearly every level from 201 should carry seals.");
        }

        [Test]
        public void SealedArrow_CannotMoveUntilKeyLeaves_AndHintsRespectIt()
        {
            // 1 (key) exits down; 2 is sealed although its ray up is clear.
            var def = new LevelDefinition { id = 1, width = 4, height = 3 };
            def.paths.Add(new ArrowPathDefinition { id = 1, keyId = "s1", points = { new GridPointDto(1, 1), new GridPointDto(1, 0) } });
            def.paths.Add(new ArrowPathDefinition { id = 2, lockTag = "s1", points = { new GridPointDto(3, 0), new GridPointDto(3, 1) } });
            var session = new GameSession(def);
            var blocked = session.TryMove(2);
            Assert.IsFalse(blocked.IsValid);
            Assert.AreEqual(BlockReason.LockedByKey, blocked.Reason);
            Assert.IsTrue(LayeredSolver.TryGetHint(session.CurrentState, out int hint));
            Assert.AreEqual(1, hint, "The hint must point at the key holder.");
            Assert.IsTrue(session.TryMove(1).IsValid);
            Assert.IsTrue(session.TryMove(2).IsValid);
            var a = LayeredSolver.Analyze(GridState.FromDefinition(def));
            Assert.AreEqual(2, a.Layers, "Seal adds a dependency layer.");
        }

        [Test]
        public void SealedBoards_HintsSolveToTheEnd()
        {
            var def = new JsonLevelRepository().GetLevel(260);
            var session = new GameSession(def);
            int guard = 2000;
            while (!session.IsComplete && guard-- > 0)
            {
                Assert.IsTrue(LayeredSolver.TryGetHint(session.CurrentState, out int id));
                Assert.IsTrue(session.TryMove(id).IsValid, "Hint suggested a blocked or sealed arrow.");
            }
            Assert.IsTrue(session.IsComplete);
        }
    }
}
