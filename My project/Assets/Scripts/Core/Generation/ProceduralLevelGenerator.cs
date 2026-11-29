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
        public int MinArrows;
        public int MaxArrows;
        public int MinBlockers;
        public int MaxBlockers;
        public int TurnGates;
        public int LockPairs;
        public int FragileBridges;
        public int PortalPairs;
        public bool RequireDependency;
    }

    /// <summary>
    /// Deterministic reverse-constructive procedural level generator with forward-solver
    /// verification and 8-way dihedral symmetry duplicate rejection.
    /// </summary>
    public static class ProceduralLevelGenerator
    {
        public static List<ChapterProfile> BuildDefault13ChapterProfiles()
        {
            return new List<ChapterProfile>
            {
                new ChapterProfile { Chapter = 1, Count = 40, MinWidth = 4, MaxWidth = 5, MinArrows = 4, MaxArrows = 8, MinBlockers = 0, MaxBlockers = 0, RequireDependency = false },
                new ChapterProfile { Chapter = 2, Count = 40, MinWidth = 5, MaxWidth = 5, MinArrows = 7, MaxArrows = 11, MinBlockers = 1, MaxBlockers = 3, RequireDependency = true },
                new ChapterProfile { Chapter = 3, Count = 40, MinWidth = 5, MaxWidth = 6, MinArrows = 9, MaxArrows = 13, MinBlockers = 2, MaxBlockers = 4, RequireDependency = true },
                new ChapterProfile { Chapter = 4, Count = 40, MinWidth = 5, MaxWidth = 6, MinArrows = 8, MaxArrows = 12, MinBlockers = 1, MaxBlockers = 2, TurnGates = 2, RequireDependency = true },
                new ChapterProfile { Chapter = 5, Count = 40, MinWidth = 6, MaxWidth = 6, MinArrows = 10, MaxArrows = 15, MinBlockers = 1, MaxBlockers = 3, TurnGates = 3, RequireDependency = true },
                new ChapterProfile { Chapter = 6, Count = 40, MinWidth = 5, MaxWidth = 6, MinArrows = 9, MaxArrows = 13, MinBlockers = 1, MaxBlockers = 2, LockPairs = 1, RequireDependency = true },
                new ChapterProfile { Chapter = 7, Count = 40, MinWidth = 6, MaxWidth = 7, MinArrows = 11, MaxArrows = 16, MinBlockers = 2, MaxBlockers = 3, LockPairs = 2, RequireDependency = true },
                new ChapterProfile { Chapter = 8, Count = 40, MinWidth = 6, MaxWidth = 7, MinArrows = 12, MaxArrows = 17, MinBlockers = 1, MaxBlockers = 3, TurnGates = 2, LockPairs = 1, RequireDependency = true },
                new ChapterProfile { Chapter = 9, Count = 40, MinWidth = 6, MaxWidth = 6, MinArrows = 9, MaxArrows = 14, MinBlockers = 1, MaxBlockers = 2, FragileBridges = 2, RequireDependency = true },
                new ChapterProfile { Chapter = 10, Count = 40, MinWidth = 6, MaxWidth = 7, MinArrows = 11, MaxArrows = 17, MinBlockers = 2, MaxBlockers = 3, FragileBridges = 2, LockPairs = 1, RequireDependency = true },
                new ChapterProfile { Chapter = 11, Count = 40, MinWidth = 6, MaxWidth = 7, MinArrows = 12, MaxArrows = 18, MinBlockers = 1, MaxBlockers = 3, FragileBridges = 2, TurnGates = 2, RequireDependency = true },
                new ChapterProfile { Chapter = 12, Count = 40, MinWidth = 6, MaxWidth = 7, MinArrows = 11, MaxArrows = 17, MinBlockers = 1, MaxBlockers = 3, PortalPairs = 1, RequireDependency = true },
                new ChapterProfile { Chapter = 13, Count = 40, MinWidth = 7, MaxWidth = 8, MinArrows = 14, MaxArrows = 22, MinBlockers = 2, MaxBlockers = 4, TurnGates = 2, LockPairs = 1, FragileBridges = 1, PortalPairs = 1, RequireDependency = true }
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
                int maxAttempts = profile.Count * 200;

                while (chapterLevels.Count < profile.Count && attempts < maxAttempts)
                {
                    attempts++;
                    var candidate = CreateConstructiveCandidate(profile, rng);
                    if (candidate == null || !candidate.IsValidStructure(out _)) continue;

                    var solve = PuzzleSolver.Solve(candidate, maxStates: 600);
                    if (!solve.IsSolvable) continue;

                    if (profile.RequireDependency && solve.ValidFirstMoves >= solve.OptimalMoves)
                    {
                        continue;
                    }

                    string hash = PatternHasher.ComputeCanonicalHash(candidate);
                    if (!seenHashes.Add(hash)) continue;

                    candidate.fingerprint = hash;
                    candidate.parMoves = solve.OptimalMoves;
                    candidate.difficultyScore = DifficultyAnalyzer.ComputeScore(candidate, solve);
                    chapterLevels.Add(candidate);
                }

                if (chapterLevels.Count < profile.Count)
                {
                    throw new InvalidOperationException(
                        $"Chapter {profile.Chapter} only generated {chapterLevels.Count}/{profile.Count} valid unique levels after {attempts} attempts.");
                }

                chapterLevels.Sort((a, b) => a.difficultyScore.CompareTo(b.difficultyScore));
                for (int i = 0; i < chapterLevels.Count; i++)
                {
                    chapterLevels[i].id = nextId++;
                    chapterLevels[i].chapter = profile.Chapter;
                    allLevels.Add(chapterLevels[i]);
                }
            }

            return allLevels;
        }

        /// <summary>
        /// Builds a board in reverse exit order: each newly added arrow must have a clear exit
        /// past all previously placed arrows (which will exit AFTER it), guaranteeing solvability.
        /// </summary>
        private static LevelDefinition CreateConstructiveCandidate(ChapterProfile profile, Random rng)
        {
            int size = rng.Next(profile.MinWidth, profile.MaxWidth + 1);
            var def = new LevelDefinition { width = size, height = size };
            var state = new GridState(size, size);
            var used = new HashSet<CellCoord>();

            // 1. Place static mechanics
            int blockers = rng.Next(profile.MinBlockers, profile.MaxBlockers + 1);
            for (int i = 0; i < blockers; i++)
            {
                if (TryPickCell(size, used, rng, interiorOnly: true, out var c))
                {
                    def.cells.Add(new CellDefinition { x = c.X, y = c.Y, type = "Blocker" });
                    state.AddTile(new TileMechanic(c, MechanicType.Blocker));
                }
            }

            for (int i = 0; i < profile.TurnGates; i++)
            {
                if (TryPickCell(size, used, rng, interiorOnly: true, out var c))
                {
                    string gate = rng.Next(2) == 0 ? "TurnCW" : "TurnCCW";
                    def.cells.Add(new CellDefinition { x = c.X, y = c.Y, type = gate });
                    state.AddTile(new TileMechanic(c, gate == "TurnCW" ? MechanicType.TurnCW : MechanicType.TurnCCW));
                }
            }

            for (int i = 0; i < profile.FragileBridges; i++)
            {
                if (TryPickCell(size, used, rng, interiorOnly: true, out var c))
                {
                    def.cells.Add(new CellDefinition { x = c.X, y = c.Y, type = "FragileBridge" });
                    state.AddTile(new TileMechanic(c, MechanicType.FragileBridge));
                }
            }

            for (int p = 0; p < profile.PortalPairs; p++)
            {
                if (TryPickCell(size, used, rng, interiorOnly: false, out var c1) &&
                    TryPickCell(size, used, rng, interiorOnly: false, out var c2))
                {
                    string tag = ((char)('A' + p)).ToString();
                    def.cells.Add(new CellDefinition { x = c1.X, y = c1.Y, type = "Portal", tag = tag });
                    def.cells.Add(new CellDefinition { x = c2.X, y = c2.Y, type = "Portal", tag = tag });
                    state.AddTile(new TileMechanic(c1, MechanicType.Portal, tag));
                    state.AddTile(new TileMechanic(c2, MechanicType.Portal, tag));
                }
            }

            // 2. Place arrows in reverse exit order (0 = exits last, N-1 = exits first)
            int targetArrows = rng.Next(profile.MinArrows, profile.MaxArrows + 1);
            var placedArrowDefs = new List<CellDefinition>(targetArrows);
            int nextArrowId = 1;

            for (int i = 0; i < targetArrows; i++)
            {
                if (!TryFindClearArrowPlacement(state, size, used, rng, out var coord, out var dir))
                {
                    break;
                }

                var arrowEntity = new ArrowEntity(nextArrowId++, coord, dir, i % 5);
                state.AddArrow(arrowEntity);
                used.Add(coord);

                var arrowDef = new CellDefinition
                {
                    x = coord.X,
                    y = coord.Y,
                    type = "Arrow",
                    dir = dir.ToString(),
                    colorId = i % 5
                };
                def.cells.Add(arrowDef);
                placedArrowDefs.Add(arrowDef);
            }

            if (placedArrowDefs.Count < profile.MinArrows)
            {
                return null;
            }

            // 3. Assign Lock & Key pairs respecting reverse exit order:
            // Higher index exits EARLIER, so higher index = Key, lower index = Locked!
            int locks = Math.Min(profile.LockPairs, placedArrowDefs.Count / 2);
            for (int k = 0; k < locks; k++)
            {
                string keyTag = $"K{k + 1}";
                int keyIdx = placedArrowDefs.Count - 1 - k;
                int lockIdx = k;
                placedArrowDefs[keyIdx].tag = keyTag;
                placedArrowDefs[lockIdx].lockTag = keyTag;
            }

            return def;
        }

        private static bool TryFindClearArrowPlacement(
            GridState state,
            int size,
            HashSet<CellCoord> used,
            Random rng,
            out CellCoord coord,
            out Direction dir)
        {
            const int testArrowId = 99999;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var c = new CellCoord(rng.Next(0, size), rng.Next(0, size));
                if (used.Contains(c)) continue;

                int startDir = rng.Next(4);
                for (int d = 0; d < 4; d++)
                {
                    var candidateDir = (Direction)((startDir + d) & 3);
                    // Temporarily probe exit on current state
                    var probe = state.Clone();
                    probe.AddArrow(new ArrowEntity(testArrowId, c, candidateDir));
                    var res = PathTracer.EvaluateMove(probe, testArrowId);
                    if (res.IsValid)
                    {
                        coord = c;
                        dir = candidateDir;
                        return true;
                    }
                }
            }

            coord = default;
            dir = Direction.Up;
            return false;
        }

        private static bool TryPickCell(int size, HashSet<CellCoord> used, Random rng, bool interiorOnly, out CellCoord coord)
        {
            int min = interiorOnly && size >= 4 ? 1 : 0;
            int max = interiorOnly && size >= 4 ? size - 1 : size;

            for (int t = 0; t < 24; t++)
            {
                var c = new CellCoord(rng.Next(min, max), rng.Next(min, max));
                if (used.Add(c))
                {
                    coord = c;
                    return true;
                }
            }

            coord = default;
            return false;
        }
    }
}
