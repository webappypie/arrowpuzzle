using System;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;

namespace ArrowPuzzle.Core.Solver
{
    /// <summary>
    /// Player-centric difficulty measurement for pure arrow boards.
    ///
    /// The game is monotone (removing an arrow never blocks another), so difficulty is not about
    /// finding "the" order — it is about *finding a safe arrow* among many plausible ones without
    /// losing hearts, again and again. We therefore measure:
    ///  • Depth         — layers of the parallel peel (longest dependency chain).
    ///  • FreeRatio     — mean share of remaining arrows that are actually free during play
    ///                    (lower = needle in a haystack).
    ///  • Deception     — share of blocked arrows whose first 3 ray cells are empty (they *look* free).
    ///  • GlanceErrors  — mean mistakes of a simulated casual player who only checks 3 cells ahead.
    ///  • CarefulErrors — same player but checking 6 cells (an experienced, not exhaustive, player).
    ///  • ExpertErrors  — same player checking 12 cells (a genre veteran tracing long rays).
    ///  • SearchLoad    — mean (remaining / free) per move: how many arrows a flawless player must
    ///                    inspect, on average, to find each safe move.
    /// </summary>
    public sealed class ChallengeReport
    {
        public int Arrows, Cells, Layers, InitialFree;
        public float Density, AvgLength, AvgTurns;
        public float FreeRatio, MinFreeAvg, Deception;
        public float GlanceErrors, CarefulErrors, ExpertErrors;
        public float SearchLoad;
        public float Score;

        public override string ToString() =>
            $"arrows={Arrows} cells={Cells} dens={Density:F2} len={AvgLength:F1} turns={AvgTurns:F1} layers={Layers} free0={InitialFree} " +
            $"freeRatio={FreeRatio:F2} decep={Deception:F2} glanceErr={GlanceErrors:F1} carefulErr={CarefulErrors:F1} expertErr={ExpertErrors:F1} load={SearchLoad:F1} score={Score:F0}";
    }

    public static class ChallengeMetrics
    {
        public static ChallengeReport Measure(LevelDefinition def, int runs = 6, int seed = 1)
        {
            var state = GridState.FromDefinition(def);
            var analysis = LayeredSolver.Analyze(state);
            var r = new ChallengeReport
            {
                Arrows = analysis.ArrowCount,
                Layers = analysis.Layers,
                InitialFree = analysis.InitialFree,
                AvgLength = analysis.AverageLength,
                AvgTurns = analysis.AverageTurns
            };
            foreach (var a in state.Arrows.Values) r.Cells += a.Points.Count;
            int maskCells = def.boardMask != null && def.boardMask.Count > 0 ? def.boardMask.Count : def.width * def.height;
            r.Density = (float)r.Cells / Math.Max(1, def.width * def.height);

            var rng = new Random(seed);
            float freeSum = 0, deceptionSum = 0, glance = 0, careful = 0, expert = 0, loadSum = 0;
            int samples = 0, deceptionSamples = 0;
            for (int run = 0; run < runs; run++)
            {
                var s = state.Clone();
                var free = new List<ArrowEntity>();
                int blocked = 0, deceptive = 0;
                while (s.Arrows.Count > 0)
                {
                    free.Clear();
                    blocked = 0;
                    deceptive = 0;
                    foreach (var a in s.Arrows.Values)
                    {
                        if (s.IsArrowLocked(a)) { blocked++; continue; }
                        if (!LayeredSolver.TryFindBlocker(s, a, out _, out var at)) free.Add(a);
                        else
                        {
                            blocked++;
                            if (Distance(a.Head, at) > 3) deceptive++;
                        }
                    }
                    if (free.Count == 0) break;
                    freeSum += (float)free.Count / s.Arrows.Count;
                    loadSum += (float)s.Arrows.Count / free.Count;
                    samples++;
                    if (blocked > 0)
                    {
                        deceptionSum += (float)deceptive / blocked;
                        deceptionSamples++;
                    }
                    var pick = free[rng.Next(free.Count)];
                    s.RemoveArrow(pick.Id);
                }

                glance += SimulateGlancePlayer(state, 3, rng);
                careful += SimulateGlancePlayer(state, 6, rng);
                expert += SimulateGlancePlayer(state, 12, rng);
            }

            r.FreeRatio = samples > 0 ? freeSum / samples : 1f;
            r.Deception = deceptionSamples > 0 ? deceptionSum / deceptionSamples : 0f;
            r.GlanceErrors = glance / runs;
            r.CarefulErrors = careful / runs;
            r.ExpertErrors = expert / runs;
            r.SearchLoad = samples > 0 ? loadSum / samples : 1f;
            r.Score = Score(r);
            return r;
        }

        private static int Distance(CellCoord a, CellCoord b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

        /// <summary>
        /// A player who looks <paramref name="sight"/> cells along each arrow's path. Among arrows that
        /// look clear they tap one at random; a wrong tap costs a heart and teaches them that arrow is
        /// blocked (until the board changes). If nothing looks clear they tap a random arrow.
        /// </summary>
        public static int SimulateGlancePlayer(GridState initial, int sight, Random rng)
        {
            var s = initial.Clone();
            var knownBlocked = new HashSet<int>();
            var candidates = new List<ArrowEntity>();
            int mistakes = 0;
            int guard = s.Arrows.Count * 8 + 16;
            while (s.Arrows.Count > 0 && guard-- > 0)
            {
                candidates.Clear();
                foreach (var a in s.Arrows.Values)
                {
                    if (knownBlocked.Contains(a.Id) || s.IsArrowLocked(a)) continue; // seals are visible
                    if (LooksClear(s, a, sight)) candidates.Add(a);
                }
                if (candidates.Count == 0)
                {
                    foreach (var a in s.Arrows.Values) if (!knownBlocked.Contains(a.Id) && !s.IsArrowLocked(a)) candidates.Add(a);
                    if (candidates.Count == 0)
                    {
                        knownBlocked.Clear();
                        continue;
                    }
                }

                var pick = candidates[rng.Next(candidates.Count)];
                if (LayeredSolver.TryFindBlocker(s, pick, out _, out _))
                {
                    mistakes++;
                    knownBlocked.Add(pick.Id);
                }
                else
                {
                    s.RemoveArrow(pick.Id);
                    knownBlocked.Clear(); // the board changed; re-evaluate everything
                }
            }
            return mistakes;
        }

        private static bool LooksClear(GridState s, ArrowEntity a, int sight)
        {
            var c = a.Head;
            for (int i = 0; i < sight; i++)
            {
                c = c.Step(a.Direction);
                if (!s.IsInBounds(c)) return true;
                if (s.TryGetArrowAt(c, out _)) return false;
            }
            return true;
        }

        /// <summary>
        /// Composite 0..~100+ score. Weighted toward what experienced players feel: how often a careful
        /// look still fails, how rare safe moves are, and how long the board keeps you searching.
        /// </summary>
        public static float Score(ChallengeReport r)
        {
            // v2 (2026-12-01): rewards what a genre veteran actually feels — how rarely safe moves
            // appear (scarcity, search load), how often even long careful looks fail (expert errors),
            // how long the board keeps you searching (depth, size) and how hard paths are to trace.
            float scarcity = (1f - r.FreeRatio) * 30f;
            float load = Math.Min(40f, r.SearchLoad) * 2.5f;
            float errors = r.GlanceErrors * 0.4f + r.CarefulErrors * 3f + r.ExpertErrors * 8f;
            float size = (float)Math.Log(1 + r.Arrows, 2) * 4f + r.Cells / 25f;
            float depth = r.Layers * 0.7f;
            float tracing = r.AvgTurns * 3f + r.AvgLength * 1.2f;
            return scarcity + load + errors + size + depth + tracing;
        }
    }
}
