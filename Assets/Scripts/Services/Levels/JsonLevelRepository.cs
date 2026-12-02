using System;
using System.Collections.Generic;
using ArrowPuzzle.Core.Generation;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;
using UnityEngine;

namespace ArrowPuzzle.Services.Levels
{
    [Serializable]
    public sealed class LevelBundleDto
    {
        public List<LevelDefinition> levels = new List<LevelDefinition>();
    }

    public interface ILevelRepository
    {
        int TotalLevels { get; }
        LevelDefinition GetLevel(int levelId);
        LevelDefinition GetDailyLevel(DateTime utcOrLocalDate);
        IReadOnlyList<LevelDefinition> GetChapterLevels(int chapter);
    }

    /// <summary>
    /// Loads multi-path arrow maze levels from Resources/Levels/levels_bundle.json
    /// with 10 curated representative levels (Easy -> Expert) as built-in fallback.
    /// </summary>
    public sealed class JsonLevelRepository : ILevelRepository
    {
        private readonly List<LevelDefinition> _levels = new List<LevelDefinition>();
        private readonly Dictionary<int, LevelDefinition> _byId = new Dictionary<int, LevelDefinition>();

        public int TotalLevels => _levels.Count;

        public JsonLevelRepository(string resourcePath = "Levels/levels_bundle")
        {
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset != null && !string.IsNullOrWhiteSpace(asset.text))
            {
                var dto = JsonUtility.FromJson<LevelBundleDto>(asset.text);
                if (dto != null && dto.levels != null && dto.levels.Count > 0 &&
                    dto.levels[0].paths != null && dto.levels[0].paths.Count > 0)
                {
                    SetLevels(dto.levels);
                    return;
                }
            }

            SetLevels(BuildRepresentative10Levels());
        }

        private void SetLevels(List<LevelDefinition> list)
        {
            _levels.Clear();
            _byId.Clear();
            _levels.AddRange(list);
            _levels.Sort((a, b) => a.id.CompareTo(b.id));
            foreach (var lvl in _levels)
            {
                _byId[lvl.id] = lvl;
            }
        }

        public LevelDefinition GetLevel(int levelId)
        {
            if (_byId.TryGetValue(levelId, out var level)) return level;
            return _levels.Count > 0 ? _levels[0] : null;
        }

        public LevelDefinition GetDailyLevel(DateTime date)
        {
            int seed = date.Year * 10000 + date.Month * 100 + date.Day;
            // Daily boards sit in the mid-campaign band and rotate through showcase silhouettes.
            var shapes = new[] { "Heart", "Mushroom", "Butterfly", "Tree", "Shield", "Hexagon", "Arrow", "Hourglass", "Bell", "Circle", "Cross", "Octagon" };
            var spec = LevelProgression.SpecFor(120 + seed % 80, LevelProgression.CampaignLength);
            spec.Id = 10000 + seed % 10000;
            spec.Shape = shapes[seed % shapes.Length];
            spec.Seed = seed;
            spec.Attempts = 2;          // generated on device: keep it quick
            spec.SearchEffort = 0.6;
            var result = WovenLevelGenerator.Generate(spec);
            if (result == null) return GetLevel(Math.Min(TotalLevels, 60));
            result.Level.tier = "Daily";
            return result.Level;
        }

        public IReadOnlyList<LevelDefinition> GetChapterLevels(int chapter)
        {
            var result = new List<LevelDefinition>();
            for (int i = 0; i < _levels.Count; i++)
            {
                if (_levels[i].chapter == chapter) result.Add(_levels[i]);
            }
            return result;
        }

        private static ArrowPathDefinition MakeOrthoPath(int id, int colorId, params (int x, int y)[] corners)
        {
            var p = new ArrowPathDefinition { id = id, colorId = colorId };
            for (int i = 0; i < corners.Length; i++)
            {
                var target = corners[i];
                if (i == 0)
                {
                    p.points.Add(new GridPointDto(target.x, target.y));
                    continue;
                }

                var prev = p.points[p.points.Count - 1];
                int dx = Math.Sign(target.x - prev.x);
                int dy = Math.Sign(target.y - prev.y);
                int cx = prev.x;
                int cy = prev.y;
                while (cx != target.x || cy != target.y)
                {
                    cx += dx;
                    cy += dy;
                    p.points.Add(new GridPointDto(cx, cy));
                }
            }
            return p;
        }

        public static List<LevelDefinition> BuildRepresentative10Levels()
        {
            var levels = new List<LevelDefinition>(10);

            // Level 1: Easy Square 5x5 (4 paths: L-shapes & U-shapes)
            levels.Add(new LevelDefinition
            {
                id = 1, chapter = 1, width = 5, height = 5, parMoves = 4, difficultyScore = 12f,
                silhouette = "Square",
                paths =
                {
                    MakeOrthoPath(1, 0, (0, 4), (0, 2), (2, 2)),
                    MakeOrthoPath(2, 1, (3, 4), (3, 1), (4, 1)),
                    MakeOrthoPath(3, 2, (1, 0), (2, 0), (2, 1), (1, 1)),
                    MakeOrthoPath(4, 3, (1, 4), (2, 4), (2, 3), (1, 3))
                }
            });

            // Level 2: Easy Horizontal 7x4 (5 paths: L, U, Z shapes)
            levels.Add(new LevelDefinition
            {
                id = 2, chapter = 1, width = 7, height = 4, parMoves = 5, difficultyScore = 18f,
                silhouette = "Horizontal",
                paths =
                {
                    MakeOrthoPath(1, 0, (0, 0), (0, 2), (2, 2), (2, 3)),
                    MakeOrthoPath(2, 1, (1, 0), (3, 0), (3, 1), (1, 1)),
                    MakeOrthoPath(3, 2, (4, 3), (4, 1), (5, 1), (5, 0)),
                    MakeOrthoPath(4, 3, (6, 0), (6, 2), (5, 2)),
                    MakeOrthoPath(5, 4, (3, 3), (3, 2))
                }
            });

            // Level 3: Easy-Medium Vertical 4x7 (6 paths: S, Z, U, L shapes)
            levels.Add(new LevelDefinition
            {
                id = 3, chapter = 1, width = 4, height = 7, parMoves = 6, difficultyScore = 24f,
                silhouette = "Vertical",
                paths =
                {
                    MakeOrthoPath(1, 0, (0, 6), (2, 6), (2, 5), (3, 5)),
                    MakeOrthoPath(2, 1, (0, 5), (0, 4), (1, 4), (1, 5)),
                    MakeOrthoPath(3, 2, (3, 4), (2, 4), (2, 3), (0, 3)),
                    MakeOrthoPath(4, 3, (3, 3), (3, 1), (2, 1), (2, 2)),
                    MakeOrthoPath(5, 4, (1, 0), (0, 0), (0, 2), (1, 2)),
                    MakeOrthoPath(6, 0, (3, 0), (2, 0))
                }
            });

            // Levels 4..10: Generated deterministically with varied silhouettes and progressive complexity
            var specs = new[]
            {
                (id: 4, ch: 1, sil: "Diamond",    w: 7,  h: 7,  minP: 7,  maxP: 9,  minL: 3, maxL: 8,  turn: 0.48f, waves: 3, seed: 4041),
                (id: 5, ch: 1, sil: "Circle",     w: 8,  h: 8,  minP: 9,  maxP: 11, minL: 4, maxL: 9,  turn: 0.52f, waves: 4, seed: 5051),
                (id: 6, ch: 1, sil: "Triangle",   w: 9,  h: 8,  minP: 10, maxP: 12, minL: 4, maxL: 10, turn: 0.55f, waves: 4, seed: 6061),
                (id: 7, ch: 1, sil: "Hourglass",  w: 9,  h: 11, minP: 12, maxP: 14, minL: 4, maxL: 11, turn: 0.58f, waves: 5, seed: 7071),
                (id: 8, ch: 1, sil: "Cross",      w: 9,  h: 9,  minP: 13, maxP: 15, minL: 4, maxL: 11, turn: 0.60f, waves: 5, seed: 8081),
                (id: 9, ch: 1, sil: "Irregular",  w: 10, h: 10, minP: 15, maxP: 17, minL: 4, maxL: 13, turn: 0.62f, waves: 5, seed: 9091),
                (id: 10,ch: 1, sil: "Square",     w: 11, h: 11, minP: 17, maxP: 20, minL: 4, maxL: 14, turn: 0.65f, waves: 6, seed: 10101)
            };

            foreach (var s in specs)
            {
                var profile = new ChapterProfile
                {
                    Chapter = s.ch,
                    MinWidth = s.w, MaxWidth = s.w,
                    MinHeight = s.h, MaxHeight = s.h,
                    MinPaths = s.minP, MaxPaths = s.maxP,
                    MinPathLength = s.minL, MaxPathLength = s.maxL,
                    TurnProbability = s.turn,
                    MaxValidFirstMoves = 3,
                    MinDependencyWaves = s.waves,
                    Silhouettes = new[] { s.sil }
                };

                var rng = new System.Random(s.seed);
                LevelDefinition best = null;
                float bestScore = -1f;

                for (int attempt = 0; attempt < 200; attempt++)
                {
                    if (attempt == 80)
                    {
                        profile.MinPaths = Math.Max(4, profile.MinPaths - 2);
                        profile.MinPathLength = 2;
                    }
                    var cand = ProceduralLevelGenerator.CreateMultiPathCandidate(profile, rng, s.sil);
                    if (cand == null || !cand.IsValidStructure(out _)) continue;
                    var solve = PuzzleSolver.Solve(cand, maxStates: 4000);
                    if (!solve.IsSolvable) continue;
                    var metrics = DifficultyAnalyzer.Analyze(cand, solve, checkDeadlocks: false);
                    if (metrics.DependencyWaves >= s.waves && metrics.ValidFirstMoves <= 3)
                    {
                        cand.id = s.id;
                        cand.chapter = s.ch;
                        cand.parMoves = solve.OptimalMoves;
                        cand.difficultyScore = metrics.Score;
                        cand.fingerprint = PatternHasher.ComputeCanonicalHash(cand);
                        best = cand;
                        break;
                    }
                    if (metrics.Score > bestScore)
                    {
                        bestScore = metrics.Score;
                        cand.id = s.id;
                        cand.chapter = s.ch;
                        cand.parMoves = solve.OptimalMoves;
                        cand.difficultyScore = metrics.Score;
                        cand.fingerprint = PatternHasher.ComputeCanonicalHash(cand);
                        best = cand;
                    }
                }

                if (best != null)
                {
                    levels.Add(best);
                }
            }

            return levels;
        }
    }
}
