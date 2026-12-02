using System;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Core.Solver;

namespace ArrowPuzzle.Core.Generation
{
    public sealed class ChapterProfile
    {
        public int Chapter;
        public int Count;
        public int MinWidth;
        public int MaxWidth;
        public int MinHeight;
        public int MaxHeight;
        public int MinPaths;
        public int MaxPaths;
        public int MinPathLength = 3;
        public int MaxPathLength = 9;
        public float TurnProbability = 0.45f;
        public int MaxValidFirstMoves = 99;
        public int MinDependencyWaves = 2;
        public string[] Silhouettes = { "Square" };
    }

    /// <summary>
    /// Deterministic reverse-constructive multi-path arrow maze generator.
    /// Builds interlocking L, U, Z, S, zigzag, spiral, and winding arrow paths
    /// inside varied board silhouettes, then verifies dependency depth and uniqueness.
    /// </summary>
    public static class ProceduralLevelGenerator
    {
        /// <summary>
        /// 10-tier progression (5 levels each = 50 levels) escalating via path length,
        /// winding geometry, dependency depth, and 13+ distinct board silhouettes.
        /// </summary>
        public static List<ChapterProfile> BuildMilestone50Profiles()
        {
            return new List<ChapterProfile>
            {
                // Tier 1 (1-5): Tutorial & Very Easy
                new ChapterProfile
                {
                    Chapter = 1, Count = 5, MinWidth = 4, MaxWidth = 5, MinHeight = 4, MaxHeight = 5,
                    MinPaths = 3, MaxPaths = 5, MinPathLength = 3, MaxPathLength = 5, TurnProbability = 0.35f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 1,
                    Silhouettes = new[] { "Square", "Rectangle", "Square", "Diamond", "Circle" }
                },
                // Tier 2 (6-10): Easy
                new ChapterProfile
                {
                    Chapter = 2, Count = 5, MinWidth = 5, MaxWidth = 6, MinHeight = 5, MaxHeight = 6,
                    MinPaths = 5, MaxPaths = 7, MinPathLength = 3, MaxPathLength = 6, TurnProbability = 0.42f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 2,
                    Silhouettes = new[] { "Rectangle", "Diamond", "Circle", "Triangle", "Hexagon" }
                },
                // Tier 3 (11-15): Easy to Medium
                new ChapterProfile
                {
                    Chapter = 3, Count = 5, MinWidth = 6, MaxWidth = 7, MinHeight = 6, MaxHeight = 7,
                    MinPaths = 6, MaxPaths = 8, MinPathLength = 3, MaxPathLength = 7, TurnProbability = 0.48f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 3,
                    Silhouettes = new[] { "Triangle", "Hexagon", "Cross", "Heart", "Diamond" }
                },
                // Tier 4 (16-20): Medium
                new ChapterProfile
                {
                    Chapter = 4, Count = 5, MinWidth = 6, MaxWidth = 7, MinHeight = 6, MaxHeight = 7,
                    MinPaths = 7, MaxPaths = 9, MinPathLength = 4, MaxPathLength = 8, TurnProbability = 0.52f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 3,
                    Silhouettes = new[] { "Heart", "Star", "Spiral", "Zigzag", "Circle" }
                },
                // Tier 5 (21-25): Medium to Hard
                new ChapterProfile
                {
                    Chapter = 5, Count = 5, MinWidth = 7, MaxWidth = 8, MinHeight = 7, MaxHeight = 8,
                    MinPaths = 8, MaxPaths = 10, MinPathLength = 4, MaxPathLength = 9, TurnProbability = 0.56f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 4,
                    Silhouettes = new[] { "Star", "Spiral", "Irregular", "Abstract", "Hexagon" }
                },
                // Tier 6 (26-30): Hard
                new ChapterProfile
                {
                    Chapter = 6, Count = 5, MinWidth = 7, MaxWidth = 8, MinHeight = 7, MaxHeight = 8,
                    MinPaths = 9, MaxPaths = 11, MinPathLength = 4, MaxPathLength = 10, TurnProbability = 0.58f,
                    MaxValidFirstMoves = 2, MinDependencyWaves = 4,
                    Silhouettes = new[] { "Cross", "Zigzag", "Diamond", "Spiral", "Heart" }
                },
                // Tier 7 (31-35): Very Hard
                new ChapterProfile
                {
                    Chapter = 7, Count = 5, MinWidth = 8, MaxWidth = 9, MinHeight = 8, MaxHeight = 9,
                    MinPaths = 10, MaxPaths = 12, MinPathLength = 4, MaxPathLength = 11, TurnProbability = 0.60f,
                    MaxValidFirstMoves = 2, MinDependencyWaves = 5,
                    Silhouettes = new[] { "Triangle", "Heart", "Star", "Irregular", "Abstract" }
                },
                // Tier 8 (36-40): Advanced
                new ChapterProfile
                {
                    Chapter = 8, Count = 5, MinWidth = 9, MaxWidth = 10, MinHeight = 9, MaxHeight = 10,
                    MinPaths = 10, MaxPaths = 13, MinPathLength = 4, MaxPathLength = 12, TurnProbability = 0.62f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 5,
                    Silhouettes = new[] { "Circle", "Hexagon", "Spiral", "Zigzag", "Irregular" }
                },
                // Tier 9 (41-45): Expert
                new ChapterProfile
                {
                    Chapter = 9, Count = 5, MinWidth = 9, MaxWidth = 11, MinHeight = 9, MaxHeight = 11,
                    MinPaths = 11, MaxPaths = 14, MinPathLength = 4, MaxPathLength = 13, TurnProbability = 0.64f,
                    MaxValidFirstMoves = 2, MinDependencyWaves = 5,
                    Silhouettes = new[] { "Star", "Heart", "Cross", "Abstract", "Irregular" }
                },
                // Tier 10 (46-50): Master Challenges
                new ChapterProfile
                {
                    Chapter = 10, Count = 5, MinWidth = 10, MaxWidth = 12, MinHeight = 10, MaxHeight = 12,
                    MinPaths = 12, MaxPaths = 15, MinPathLength = 4, MaxPathLength = 14, TurnProbability = 0.66f,
                    MaxValidFirstMoves = 2, MinDependencyWaves = 6,
                    Silhouettes = new[] { "Spiral", "Star", "Heart", "Abstract", "Irregular" }
                }
            };
        }

        public static List<LevelDefinition> Generate50Levels(int seed = 20261130)
        {
            var rng = new Random(seed);
            var profiles = BuildMilestone50Profiles();
            var allLevels = new List<LevelDefinition>(50);
            var seenHashes = new HashSet<string>(StringComparer.Ordinal);

            int nextId = 1;
            foreach (var profile in profiles)
            {
                var chapterLevels = new List<LevelDefinition>(profile.Count);
                int attempts = 0;
                int maxAttempts = profile.Count * 600;

                while (chapterLevels.Count < profile.Count && attempts < maxAttempts)
                {
                    attempts++;
                    bool relaxed = attempts > profile.Count * 80;
                    bool ultraRelaxed = attempts > profile.Count * 240;

                    var activeProfile = profile;
                    if (ultraRelaxed)
                    {
                        activeProfile = new ChapterProfile
                        {
                            Chapter = profile.Chapter,
                            Count = profile.Count,
                            MinWidth = profile.MinWidth + 1,
                            MaxWidth = profile.MaxWidth + 1,
                            MinHeight = profile.MinHeight + 1,
                            MaxHeight = profile.MaxHeight + 1,
                            MinPaths = Math.Max(4, profile.MinPaths - 3),
                            MaxPaths = profile.MaxPaths,
                            MinPathLength = Math.Max(3, profile.MinPathLength - 1),
                            MaxPathLength = profile.MaxPathLength,
                            TurnProbability = profile.TurnProbability,
                            MaxValidFirstMoves = 5,
                            MinDependencyWaves = Math.Max(2, profile.MinDependencyWaves - 2),
                            Silhouettes = profile.Silhouettes
                        };
                    }

                    // Cycle through the tier's silhouettes deterministically so every tier showcases variety
                    string forcedSil = activeProfile.Silhouettes[chapterLevels.Count % activeProfile.Silhouettes.Length];
                    var candidate = CreateMultiPathCandidate(activeProfile, rng, forcedSil);
                    if (candidate == null || !candidate.IsValidStructure(out _)) continue;

                    var solve = PuzzleSolver.Solve(candidate, maxStates: 15000);
                    if (!solve.IsSolvable) continue;

                    var metrics = DifficultyAnalyzer.Analyze(candidate, solve, checkDeadlocks: false);
                    if (!relaxed)
                    {
                        if (metrics.ValidFirstMoves > activeProfile.MaxValidFirstMoves) continue;
                        if (metrics.DependencyWaves < activeProfile.MinDependencyWaves) continue;
                    }

                    string hash = PatternHasher.ComputeCanonicalHash(candidate);
                    if (!seenHashes.Add(hash)) continue;

                    candidate.id = nextId++;
                    candidate.chapter = profile.Chapter;
                    candidate.parMoves = solve.OptimalMoves;
                    candidate.difficultyScore = metrics.Score;
                    candidate.fingerprint = hash;
                    chapterLevels.Add(candidate);
                }

                chapterLevels.Sort((a, b) => a.difficultyScore.CompareTo(b.difficultyScore));
                allLevels.AddRange(chapterLevels);
            }

            for (int i = 0; i < allLevels.Count; i++)
            {
                allLevels[i].id = i + 1;
            }

            return allLevels;
        }

        public static List<ChapterProfile> BuildDefault13ChapterProfiles()
        {
            return new List<ChapterProfile>
            {
                new ChapterProfile
                {
                    Chapter = 1, Count = 40, MinWidth = 5, MaxWidth = 6, MinHeight = 5, MaxHeight = 6,
                    MinPaths = 4, MaxPaths = 6, MinPathLength = 3, MaxPathLength = 6, TurnProbability = 0.35f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 2,
                    Silhouettes = new[] { "Square", "Horizontal", "Vertical" }
                },
                new ChapterProfile
                {
                    Chapter = 2, Count = 40, MinWidth = 6, MaxWidth = 7, MinHeight = 5, MaxHeight = 7,
                    MinPaths = 5, MaxPaths = 8, MinPathLength = 3, MaxPathLength = 7, TurnProbability = 0.42f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 3,
                    Silhouettes = new[] { "Square", "Horizontal", "Vertical", "Diamond" }
                },
                new ChapterProfile
                {
                    Chapter = 3, Count = 40, MinWidth = 6, MaxWidth = 8, MinHeight = 6, MaxHeight = 8,
                    MinPaths = 7, MaxPaths = 10, MinPathLength = 3, MaxPathLength = 8, TurnProbability = 0.46f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 3,
                    Silhouettes = new[] { "Diamond", "Circle", "Horizontal", "Vertical" }
                },
                new ChapterProfile
                {
                    Chapter = 4, Count = 40, MinWidth = 7, MaxWidth = 9, MinHeight = 7, MaxHeight = 9,
                    MinPaths = 8, MaxPaths = 11, MinPathLength = 4, MaxPathLength = 9, TurnProbability = 0.50f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 4,
                    Silhouettes = new[] { "Circle", "Triangle", "Diamond", "Cross" }
                },
                new ChapterProfile
                {
                    Chapter = 5, Count = 40, MinWidth = 7, MaxWidth = 9, MinHeight = 7, MaxHeight = 9,
                    MinPaths = 9, MaxPaths = 12, MinPathLength = 4, MaxPathLength = 10, TurnProbability = 0.52f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 4,
                    Silhouettes = new[] { "Hourglass", "Triangle", "Circle", "Irregular" }
                },
                new ChapterProfile
                {
                    Chapter = 6, Count = 40, MinWidth = 8, MaxWidth = 10, MinHeight = 8, MaxHeight = 10,
                    MinPaths = 10, MaxPaths = 14, MinPathLength = 4, MaxPathLength = 11, TurnProbability = 0.54f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 4,
                    Silhouettes = new[] { "Hourglass", "Cross", "Diamond", "Irregular" }
                },
                new ChapterProfile
                {
                    Chapter = 7, Count = 40, MinWidth = 8, MaxWidth = 10, MinHeight = 8, MaxHeight = 11,
                    MinPaths = 12, MaxPaths = 15, MinPathLength = 4, MaxPathLength = 12, TurnProbability = 0.56f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 5,
                    Silhouettes = new[] { "Square", "Circle", "Hourglass", "Irregular" }
                },
                new ChapterProfile
                {
                    Chapter = 8, Count = 40, MinWidth = 9, MaxWidth = 11, MinHeight = 9, MaxHeight = 11,
                    MinPaths = 13, MaxPaths = 17, MinPathLength = 4, MaxPathLength = 12, TurnProbability = 0.58f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 5,
                    Silhouettes = new[] { "Triangle", "Cross", "Hourglass", "Irregular" }
                },
                new ChapterProfile
                {
                    Chapter = 9, Count = 40, MinWidth = 9, MaxWidth = 11, MinHeight = 9, MaxHeight = 12,
                    MinPaths = 14, MaxPaths = 18, MinPathLength = 4, MaxPathLength = 13, TurnProbability = 0.60f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 5,
                    Silhouettes = new[] { "Circle", "Diamond", "Hourglass", "Irregular" }
                },
                new ChapterProfile
                {
                    Chapter = 10, Count = 40, MinWidth = 10, MaxWidth = 12, MinHeight = 10, MaxHeight = 12,
                    MinPaths = 15, MaxPaths = 20, MinPathLength = 4, MaxPathLength = 14, TurnProbability = 0.62f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 6,
                    Silhouettes = new[] { "Square", "Hourglass", "Triangle", "Irregular" }
                },
                new ChapterProfile
                {
                    Chapter = 11, Count = 40, MinWidth = 10, MaxWidth = 12, MinHeight = 10, MaxHeight = 13,
                    MinPaths = 16, MaxPaths = 22, MinPathLength = 4, MaxPathLength = 15, TurnProbability = 0.62f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 6,
                    Silhouettes = new[] { "Circle", "Cross", "Hourglass", "Irregular" }
                },
                new ChapterProfile
                {
                    Chapter = 12, Count = 40, MinWidth = 11, MaxWidth = 13, MinHeight = 11, MaxHeight = 13,
                    MinPaths = 18, MaxPaths = 24, MinPathLength = 4, MaxPathLength = 16, TurnProbability = 0.64f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 6,
                    Silhouettes = new[] { "Diamond", "Triangle", "Hourglass", "Irregular" }
                },
                new ChapterProfile
                {
                    Chapter = 13, Count = 40, MinWidth = 11, MaxWidth = 14, MinHeight = 11, MaxHeight = 14,
                    MinPaths = 18, MaxPaths = 26, MinPathLength = 4, MaxPathLength = 16, TurnProbability = 0.65f,
                    MaxValidFirstMoves = 3, MinDependencyWaves = 6,
                    Silhouettes = new[] { "Square", "Circle", "Hourglass", "Triangle", "Irregular" }
                }
            };
        }

        public static List<LevelDefinition> GenerateLibrary(int seed = 20261130)
        {
            var rng = new Random(seed);
            var profiles = BuildDefault13ChapterProfiles();
            var allLevels = new List<LevelDefinition>(520);
            var seenHashes = new HashSet<string>(StringComparer.Ordinal);

            int nextId = 1;
            foreach (var profile in profiles)
            {
                var chapterLevels = new List<LevelDefinition>(profile.Count);
                int attempts = 0;
                int maxAttempts = profile.Count * 100;

                while (chapterLevels.Count < profile.Count && attempts < maxAttempts)
                {
                    attempts++;
                    bool relaxed = attempts > profile.Count * 40;
                    var candidate = CreateMultiPathCandidate(profile, rng);
                    if (candidate == null || !candidate.IsValidStructure(out _)) continue;

                    var solve = PuzzleSolver.Solve(candidate, maxStates: 4000);
                    if (!solve.IsSolvable) continue;

                    var metrics = DifficultyAnalyzer.Analyze(candidate, solve, checkDeadlocks: false);
                    if (!relaxed)
                    {
                        if (metrics.ValidFirstMoves > profile.MaxValidFirstMoves) continue;
                        if (metrics.DependencyWaves < profile.MinDependencyWaves) continue;
                    }

                    string hash = PatternHasher.ComputeCanonicalHash(candidate);
                    if (!seenHashes.Add(hash)) continue;

                    candidate.id = nextId++;
                    candidate.chapter = profile.Chapter;
                    candidate.parMoves = solve.OptimalMoves;
                    candidate.difficultyScore = metrics.Score;
                    candidate.fingerprint = hash;
                    chapterLevels.Add(candidate);
                }

                chapterLevels.Sort((a, b) => a.difficultyScore.CompareTo(b.difficultyScore));
                allLevels.AddRange(chapterLevels);
            }

            // Re-number sequentially 1..N
            for (int i = 0; i < allLevels.Count; i++)
            {
                allLevels[i].id = i + 1;
            }

            return allLevels;
        }

        public static LevelDefinition CreateMultiPathCandidate(ChapterProfile profile, Random rng, string forcedSilhouette = null)
        {
            string silhouette = forcedSilhouette ?? profile.Silhouettes[rng.Next(profile.Silhouettes.Length)];
            int w = rng.Next(profile.MinWidth, profile.MaxWidth + 1);
            int h = rng.Next(profile.MinHeight, profile.MaxHeight + 1);

            if ((silhouette == "Horizontal" || silhouette == "Rectangle") && w <= h) w = Math.Min(16, h + 2);
            if (silhouette == "Vertical" && h <= w) h = Math.Min(16, w + 2);

            var activeCells = BuildSilhouetteMask(silhouette, w, h, rng);
            if (activeCells.Count < 8) return null;

            var activeSet = new HashSet<CellCoord>(activeCells);
            var occupied = new HashSet<CellCoord>();
            var placedPaths = new List<List<CellCoord>>();
            var blockingTargets = new HashSet<CellCoord>(); // Exit-ray cells of already placed paths

            int targetPaths = rng.Next(profile.MinPaths, profile.MaxPaths + 1);
            int maxTries = targetPaths * 18;

            for (int t = 0; t < maxTries && placedPaths.Count < targetPaths; t++)
            {
                int effectiveMinLen = t > targetPaths * 8 ? Math.Max(2, profile.MinPathLength - 1) : profile.MinPathLength;
                var path = TryBuildReversePath(
                    w, h, activeCells, activeSet, occupied, blockingTargets,
                    effectiveMinLen, profile.MaxPathLength, profile.TurnProbability, rng);

                if (path == null) continue;

                placedPaths.Add(path);
                foreach (var c in path)
                {
                    occupied.Add(c);
                }

                // Add this path's exit ray to blockingTargets so future (earlier-removed) paths aim to cross it!
                var head = path[path.Count - 1];
                var exitDir = ArrowEntity.ComputeDirection(path[path.Count - 2], head);
                var ray = head.Step(exitDir);
                while (ray.X >= 0 && ray.X < w && ray.Y >= 0 && ray.Y < h)
                {
                    if (activeSet.Contains(ray) && !occupied.Contains(ray))
                    {
                        blockingTargets.Add(ray);
                    }
                    ray = ray.Step(exitDir);
                }
            }

            if (placedPaths.Count < Math.Max(3, profile.MinPaths - 1))
            {
                return null;
            }

            var def = new LevelDefinition
            {
                width = w,
                height = h,
                silhouette = silhouette
            };

            if (silhouette != "Square" && silhouette != "Rectangle" && silhouette != "Horizontal" && silhouette != "Vertical")
            {
                foreach (var c in activeCells)
                {
                    def.boardMask.Add(GridPointDto.FromCoord(c));
                }
            }

            // Assign colors with simple neighbor-avoidance so adjacent paths stay visually distinct
            var cellToIndex = new Dictionary<CellCoord, int>();
            for (int i = 0; i < placedPaths.Count; i++)
            {
                foreach (var c in placedPaths[i]) cellToIndex[c] = i;
            }

            int[] colors = new int[placedPaths.Count];
            var dirs = new[] { Direction.Up, Direction.Right, Direction.Down, Direction.Left };
            for (int i = 0; i < placedPaths.Count; i++)
            {
                var neighborColors = new HashSet<int>();
                foreach (var c in placedPaths[i])
                {
                    foreach (var d in dirs)
                    {
                        var n = c.Step(d);
                        if (cellToIndex.TryGetValue(n, out int nIdx) && nIdx < i)
                        {
                            neighborColors.Add(colors[nIdx]);
                        }
                    }
                }

                int chosenColor = i % 5;
                for (int cId = 0; cId < 5; cId++)
                {
                    int candidateColor = (i + cId) % 5;
                    if (!neighborColors.Contains(candidateColor))
                    {
                        chosenColor = candidateColor;
                        break;
                    }
                }
                colors[i] = chosenColor;
            }

            for (int i = 0; i < placedPaths.Count; i++)
            {
                var dto = new ArrowPathDefinition
                {
                    id = i + 1,
                    colorId = colors[i]
                };
                foreach (var c in placedPaths[i])
                {
                    dto.points.Add(GridPointDto.FromCoord(c));
                }
                def.paths.Add(dto);
            }

            return def;
        }

        private static List<CellCoord> TryBuildReversePath(
            int w,
            int h,
            List<CellCoord> activeCells,
            HashSet<CellCoord> activeSet,
            HashSet<CellCoord> occupied,
            HashSet<CellCoord> blockingTargets,
            int minLen,
            int maxLen,
            float turnProb,
            Random rng)
        {
            var dirs = new[] { Direction.Up, Direction.Right, Direction.Down, Direction.Left };

            // Pick a candidate head cell (prefer cells that are unoccupied and have a clear exit ray)
            CellCoord head = default;
            Direction exitDir = Direction.Up;
            bool foundHead = false;

            for (int attempt = 0; attempt < 24; attempt++)
            {
                var candidate = activeCells[rng.Next(activeCells.Count)];
                if (occupied.Contains(candidate)) continue;

                // Try directions in random order
                int startD = rng.Next(4);
                for (int di = 0; di < 4; di++)
                {
                    var d = dirs[(startD + di) & 3];
                    var neck = candidate.Step(d.Opposite());
                    if (!activeSet.Contains(neck) || occupied.Contains(neck)) continue;

                    if (IsRayClear(candidate, d, w, h, occupied))
                    {
                        head = candidate;
                        exitDir = d;
                        foundHead = true;
                        break;
                    }
                }

                if (foundHead) break;
            }

            if (!foundHead) return null;

            // Compute this path's own exit ray cells so we never walk into our own exit ray
            var ownExitRay = new HashSet<CellCoord>();
            {
                var r = head.Step(exitDir);
                while (r.X >= 0 && r.X < w && r.Y >= 0 && r.Y < h)
                {
                    ownExitRay.Add(r);
                    r = r.Step(exitDir);
                }
            }

            var reversedPath = new List<CellCoord>(maxLen) { head };
            var selfSet = new HashSet<CellCoord> { head };

            var current = head.Step(exitDir.Opposite());
            reversedPath.Add(current);
            selfSet.Add(current);

            var walkDir = exitDir.Opposite();
            int targetLen = rng.Next(minLen, maxLen + 1);

            while (reversedPath.Count < targetLen)
            {
                var candidates = new List<(CellCoord coord, Direction dir, int score)>(3);
                foreach (var d in dirs)
                {
                    if (d == walkDir.Opposite()) continue;
                    var next = current.Step(d);
                    if (!activeSet.Contains(next) || occupied.Contains(next) || selfSet.Contains(next) || ownExitRay.Contains(next))
                        continue;

                    int score = 10;
                    if (blockingTargets.Contains(next)) score += 38; // Encourage blocking earlier paths!
                    bool isTurn = d != walkDir;
                    if (isTurn && rng.NextDouble() < turnProb) score += 24;
                    else if (!isTurn && rng.NextDouble() >= turnProb) score += 15;

                    // Prefer hugging existing occupied cells or board edges to create tight interlocking mazes
                    int adjacentOccupied = 0;
                    foreach (var adj in dirs)
                    {
                        var nb = next.Step(adj);
                        if (!activeSet.Contains(nb) || occupied.Contains(nb)) adjacentOccupied++;
                    }
                    score += adjacentOccupied * 5;

                    score += rng.Next(0, 10);
                    candidates.Add((next, d, score));
                }

                if (candidates.Count == 0) break;

                candidates.Sort((a, b) => b.score.CompareTo(a.score));
                var chosen = candidates[0];
                current = chosen.coord;
                walkDir = chosen.dir;
                reversedPath.Add(current);
                selfSet.Add(current);
            }

            if (reversedPath.Count < minLen) return null;

            reversedPath.Reverse(); // Now ordered Tail -> Head
            return reversedPath;
        }

        private static bool IsRayClear(CellCoord head, Direction dir, int w, int h, HashSet<CellCoord> occupied)
        {
            var c = head.Step(dir);
            while (c.X >= 0 && c.X < w && c.Y >= 0 && c.Y < h)
            {
                if (occupied.Contains(c)) return false;
                c = c.Step(dir);
            }
            return true;
        }

        public static List<CellCoord> BuildSilhouetteMask(string silhouette, int w, int h, Random rng = null)
        {
            var cells = new List<CellCoord>(w * h);
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float rx = Math.Max(1f, w * 0.5f);
            float ry = Math.Max(1f, h * 0.5f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool include = true;
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;

                    switch (silhouette)
                    {
                        case "Circle":
                            include = (nx * nx + ny * ny) <= 1.05f;
                            break;

                        case "Hexagon":
                        {
                            float ax = Math.Abs(nx);
                            float ay = Math.Abs(ny);
                            include = (ay <= 0.92f) && (ax * 0.866f + ay * 0.5f <= 0.95f);
                            break;
                        }

                        case "Diamond":
                            include = (Math.Abs(nx) + Math.Abs(ny)) <= 1.08f;
                            break;

                        case "Triangle":
                        {
                            float t = (float)y / Math.Max(1, h - 1); // 0 bottom, 1 top
                            float halfWidth = 1.0f - t * 0.85f;
                            include = Math.Abs(nx) <= halfWidth;
                            break;
                        }

                        case "Heart":
                        {
                            // Classic implicit heart curve mapped to grid
                            float hx = nx * 1.18f;
                            float hy = ny * 1.18f + 0.14f;
                            float a = hx * hx + hy * hy - 0.82f;
                            include = (a * a * a - hx * hx * hy * hy * hy) <= 0.08f;
                            break;
                        }

                        case "Star":
                        {
                            // 4/8-point star silhouette with concave pinched diagonals
                            float ax = Math.Abs(nx);
                            float ay = Math.Abs(ny);
                            bool axialArm = (ax <= 0.36f && ay <= 1.02f) || (ay <= 0.36f && ax <= 1.02f);
                            bool diagCore = (ax + ay <= 0.92f) && (Math.Max(ax, ay) <= 0.68f);
                            include = axialArm || diagCore;
                            break;
                        }

                        case "Spiral":
                        {
                            // Sculpted notched spiral-ring composition (keeps cells connected & solvable)
                            float r = (float)Math.Sqrt(nx * nx + ny * ny);
                            bool outer = Math.Max(Math.Abs(nx), Math.Abs(ny)) <= 1.02f;
                            bool innerHole = r < 0.28f && !(nx > 0f && Math.Abs(ny) < 0.25f);
                            bool cornerNotch = (nx < -0.65f && ny > 0.65f) || (nx > 0.65f && ny < -0.65f);
                            include = outer && !innerHole && !cornerNotch;
                            break;
                        }

                        case "Zigzag":
                        {
                            // Stepped diagonal ribbon silhouette
                            float diag = nx - ny * 0.65f;
                            include = Math.Abs(diag) <= 0.68f;
                            break;
                        }

                        case "Hourglass":
                        {
                            float waist = 0.28f + 0.72f * Math.Abs(ny);
                            include = Math.Abs(nx) <= waist;
                            break;
                        }

                        case "Cross":
                        {
                            include = Math.Abs(nx) <= 0.45f || Math.Abs(ny) <= 0.45f;
                            break;
                        }

                        case "Abstract":
                        {
                            // Stepped architectural twin-wing / Z-bracket composition
                            bool topWing = ny > 0.15f && nx > -0.75f;
                            bool botWing = ny < -0.15f && nx < 0.75f;
                            bool bridge = Math.Abs(nx) <= 0.45f && Math.Abs(ny) <= 0.45f;
                            include = topWing || botWing || bridge;
                            break;
                        }

                        case "Irregular":
                        {
                            bool cornerCut = (Math.Abs(nx) > 0.72f && Math.Abs(ny) > 0.72f);
                            bool notch = rng != null && (Math.Abs(nx) > 0.82f || Math.Abs(ny) > 0.82f) && rng.NextDouble() < 0.35;
                            include = !cornerCut && !notch;
                            break;
                        }
                    }

                    if (include)
                    {
                        cells.Add(new CellCoord(x, y));
                    }
                }
            }

            return cells;
        }
    }
}
