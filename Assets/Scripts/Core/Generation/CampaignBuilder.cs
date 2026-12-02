using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;

namespace ArrowPuzzle.Core.Generation
{
    public sealed class CampaignEntry
    {
        public DenseLevelSpec Spec;
        public LevelDefinition Level;
        public ChallengeReport Report;
        public float Target;
        public int Tries;
    }

    /// <summary>
    /// Builds the whole campaign towards the calibrated <see cref="LevelProgression.TargetScore"/> curve.
    /// Every level is generated independently (deterministic per level), so it runs in parallel; the
    /// result is identical whether it is run from the Unity editor or a command-line harness.
    /// </summary>
    public static class CampaignBuilder
    {
        private static readonly string[] DenseFallbacks = { "Square", "Hexagon", "Octagon", "Circle", "Shield", "Rectangle" };

        public static List<CampaignEntry> Build(int count, Action<int> progress = null, int measureRuns = 3)
        {
            var specs = LevelProgression.BuildCampaign(count);
            var result = new CampaignEntry[count];
            int done = 0;
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i =>
            {
                result[i] = BuildLevel(specs[i], measureRuns);
                int d = System.Threading.Interlocked.Increment(ref done);
                progress?.Invoke(d);
            });

            // Guarantee unique layouts (practically never triggers: seeds differ per level).
            var seen = new HashSet<string>();
            for (int i = 0; i < count; i++)
            {
                int guard = 0;
                while (!seen.Add(result[i].Level.fingerprint) && guard++ < 10)
                {
                    specs[i].Seed += 15485863;
                    result[i] = BuildLevel(specs[i], measureRuns);
                }
            }
            return new List<CampaignEntry>(result);
        }

        public static CampaignEntry BuildLevel(DenseLevelSpec spec, int measureRuns = 3)
        {
            int id = spec.Id;
            bool milestone = LevelProgression.IsMilestone(id);
            bool tutorial = id <= 5;
            float target = LevelProgression.TargetScore(id);
            float floor = target * (milestone ? 0.97f : 0.9f);
            int variants = tutorial ? 2 : milestone ? 6 : 3;
            int maxTries = variants + 7;
            string originalShape = spec.Shape;

            LevelDefinition best = null;
            ChallengeReport bestRep = null;
            float bestKey = float.MaxValue;
            int tries = 0, measured = 0;
            while (tries < maxTries)
            {
                tries++;
                if (tries > variants + 4 && !milestone && !tutorial)
                    spec.Shape = DenseFallbacks[(id + tries) % DenseFallbacks.Length];
                var r = WovenLevelGenerator.Generate(spec);
                spec.Seed += 7717;
                if (r == null || !r.Analysis.Solvable) continue;
                var m = ChallengeMetrics.Measure(r.Level, measureRuns, id);
                measured++;
                // Closest to target from above the floor; anything under the floor ranks behind.
                float key = m.Score >= floor ? Math.Abs(m.Score - target) : 100000f - m.Score;
                if (key < bestKey)
                {
                    bestKey = key;
                    best = r.Level;
                    bestRep = m;
                }
                if (measured >= variants && bestRep.Score >= floor) break;
            }
            if (best == null) throw new InvalidOperationException($"Could not generate level {id}");
            if (spec.Shape != originalShape && best.silhouette == originalShape) spec.Shape = originalShape;

            best.id = id;
            best.difficultyScore = bestRep.Score;
            best.milestone = milestone;
            best.tier = LevelProgression.TierLabel(id);
            return new CampaignEntry { Spec = spec, Level = best, Report = bestRep, Target = target, Tries = tries };
        }

        public const string AuditHeader = "level,tier,milestone,shape,w,h,targetFree,arrows,cells,avgLen,turns,layers,free0,freeRatio,searchLoad,deception,glanceErr,carefulErr,expertErr,score,target,tries";

        public static string AuditRow(CampaignEntry e)
        {
            var r = e.Report;
            var l = e.Level;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9:F1},{10:F1},{11},{12},{13:F3},{14:F1},{15:F2},{16:F1},{17:F1},{18:F1},{19:F0},{20:F0},{21}",
                l.id, l.tier, l.milestone ? 1 : 0, l.silhouette, l.width, l.height, e.Spec.TargetFree, r.Arrows, r.Cells, r.AvgLength, r.AvgTurns,
                r.Layers, r.InitialFree, r.FreeRatio, r.SearchLoad, r.Deception, r.GlanceErrors, r.CarefulErrors, r.ExpertErrors, r.Score, e.Target, e.Tries);
        }
    }
}
