using System;
using System.Collections.Generic;

namespace ArrowPuzzle.Core.Generation
{
    /// <summary>
    /// Authored 500-level difficulty curve.
    ///
    /// Difficulty in a monotone arrow puzzle comes from *scarcity and deception of safe moves*, so the
    /// main dial is <see cref="DenseLevelSpec.TargetFree"/> (how many arrows may be free at once),
    /// followed by board size, arrow length/winding, and how far from the head blockers hide.
    ///
    /// Rhythm: every level ending in 5 is a breather, every level ending in 0 is a spike, and every
    /// 50th level is a milestone "boss" board on a showcase silhouette.
    /// </summary>
    public static class LevelProgression
    {
        public const int LevelsPerChapter = 50;
        public const int CampaignLength = 500;

        private static readonly string[] Opening = { "Square", "Rectangle", "Diamond", "Circle", "Heart" };

        private static readonly string[] Showcase = { "Heart", "Butterfly", "Mushroom", "Tree", "Arrow", "Bell", "Shield", "Hourglass", "Cross", "Diamond" };

        // Milestone "boss" boards use the densest showcase silhouettes so they are true peaks.
        private static readonly string[] MilestoneShapes = { "Heart", "Mushroom", "Butterfly", "Shield", "Tree", "Hexagon", "Hourglass", "Circle", "Shield", "Butterfly" };

        // Maze-weave boards need solid interiors: thin-armed silhouettes (spiral, ring, star, bloom…)
        // break into voids at maze resolution, so every pool keeps bold, filled shapes.
        private static readonly string[] EverydayLate =
        {
            "Square", "Rectangle", "Circle", "Hexagon", "Octagon", "Shield", "Steps", "Butterfly", "Hourglass",
            "Cross", "Heart", "Diamond", "Triangle", "Mushroom", "Tree", "Arrow", "Bell", "Frame"
        };

        private static readonly string[] Everyday =
        {
            "Square", "Circle", "Diamond", "Hexagon", "Octagon", "Triangle", "Cross", "Heart", "Hourglass", "Steps",
            "Rectangle", "Shield", "Butterfly", "Mushroom", "Tree", "Arrow", "Bell", "Frame"
        };

        private static readonly string[] Compact = { "Square", "Rectangle", "Diamond", "Circle", "Hexagon", "Octagon", "Heart", "Shield" };

        private static readonly string[] ShowcaseLate = { "Butterfly", "Hourglass", "Cross", "Heart", "Mushroom", "Tree", "Arrow", "Bell", "Diamond" };

        public static List<DenseLevelSpec> BuildCampaign(int count)
        {
            var list = new List<DenseLevelSpec>(count);
            var recent = new Queue<string>();
            for (int i = 1; i <= count; i++)
            {
                var spec = SpecFor(i, count, recent);
                recent.Enqueue(spec.Shape);
                if (recent.Count > 6) recent.Dequeue();
                list.Add(spec);
            }
            return list;
        }

        public static DenseLevelSpec SpecFor(int level, int total, IEnumerable<string> recentShapes = null)
        {
            // Map any campaign length onto the 500-level curve.
            double L = total == CampaignLength ? level : 1 + (level - 1) * (CampaignLength - 1.0) / Math.Max(1, total - 1);

            bool tutorial = L <= 5;
            bool milestone = level % 50 == 0;
            bool breather = !tutorial && !milestone && level % 10 == 5;
            bool spike = !tutorial && !milestone && level % 10 == 0;

            // ── Board size by band (piecewise linear). Maze-weave boards are fully packed, so the grid
            //    pitch itself sets visual density: 24 columns at level 200, rising to 30 x 44 at 500.
            double cols = Piecewise(L,
                (1, 4), (5, 6), (6, 8), (20, 12), (50, 16), (75, 18), (100, 20), (150, 22), (200, 24), (300, 26), (400, 28), (500, 30));
            double aspect = Piecewise(L, (1, 1.2), (20, 1.34), (100, 1.42), (500, 1.46));
            if (breather) cols *= 0.88;
            if (spike) cols *= 1.04;
            if (milestone) cols += 2;

            // ── Scarcity of safe moves ─────────────────────────────────────────
            double tf = Piecewise(L, (6, 4.2), (20, 3.2), (50, 2.4), (100, 1.6), (150, 1.0), (500, 1.0));
            if (breather) tf += 2;
            if (spike) tf -= 1;
            if (milestone) tf = 1;
            int targetFree = tutorial ? 0 : Clamp((int)Math.Round(tf), 1, 8);

            double deception = Piecewise(L, (6, 0.2), (50, 0.5), (100, 0.7), (200, 0.9), (500, 1.0));
            if (breather) deception *= 0.6;
            int deceptionCap = (int)Math.Round(Piecewise(L, (6, 4), (50, 8), (100, 12), (200, 16), (500, 22)));
            double layerPressure = tutorial ? 0 : Piecewise(L, (6, 0.5), (50, 2), (150, 4), (500, 6));
            if (breather) layerPressure *= 0.5;

            // Maze-weave boards use every cell; deception comes from long bodies vacating corridors
            // during play, not from carved gaps.
            double lanes = 0;

            // ── Arrow geometry: long, winding snakes ──────────────────────────
            int minLen = tutorial ? 3 : (int)Math.Round(Piecewise(L, (6, 3), (50, 4), (120, 5), (300, 5), (500, 6)));
            int maxLen = Clamp((int)Math.Round(Piecewise(L, (1, 4), (5, 6), (20, 9), (50, 12), (100, 14), (200, 16), (350, 17), (500, 18))), 4, 24);
            if (breather) maxLen = Math.Max(minLen + 2, maxLen - 4);
            double lengthSkew = 1.0;
            // Maze character: share of corridor-style growth, and how strongly corridors run straight.
            var styleRng = new Random(level * 31337 + 7);
            double corridor = 0.45 + styleRng.NextDouble() * 0.45;
            double straight = Piecewise(L, (1, 0.9), (50, 0.7), (200, 0.55), (500, 0.45)) * (0.75 + styleRng.NextDouble() * 0.5);

            // ── Silhouette, avoiding recent repeats ───────────────────────────
            var rng = new Random(level * 7349 + 11);
            string shape;
            if (level <= Opening.Length) shape = Opening[level - 1];
            else
            {
                if (milestone) { shape = MilestoneShapes[(level / 50 - 1) % MilestoneShapes.Length]; goto shaped; }
            bool late = L > 120;
            string[] pool = spike && cols >= 12 ? (late ? ShowcaseLate : Showcase) : cols < 11 ? Compact : (late ? EverydayLate : Everyday);
                var recent = new HashSet<string>(recentShapes ?? Array.Empty<string>());
                int guard = 0;
                do shape = pool[rng.Next(pool.Length)];
                while (recent.Contains(shape) && guard++ < 20);
            }
            shaped:

            // Size the board, growing sparse silhouettes; then enforce the band's woven-cell budget by
            // swapping any shape that still cannot host ~80% of it (no level is starved of arrows).
            int width = 0, height = 0;
            double budget = Math.Round(cols) * Math.Round(cols * aspect) * 0.62;
            string[] swapPool = L > 120 ? EverydayLate : Everyday;
            for (int guardShape = 0; guardShape < 12; guardShape++)
            {
                width = Even(Clamp((int)Math.Round(cols), 4, 32));
                height = Even(Clamp((int)Math.Round(width * aspect), 4, 46));
                if (tutorial) break;
                double fill = ShapeLibrary.Count(ShapeLibrary.Build(shape, width, height, level)) / (double)(width * height);
                double grow = Math.Min(1.3, Math.Sqrt(Math.Max(0.1, 0.86 / Math.Max(0.3, fill))));
                if (grow > 1.02)
                {
                    width = Even(Clamp((int)Math.Round(width * grow), 4, 32));
                    height = Even(Clamp((int)Math.Round(width * aspect), 4, 46));
                }
                if (WovenCells(shape, width, height, level) >= budget * 0.8) break;
                shape = swapPool[rng.Next(swapPool.Length)];
            }

            return new DenseLevelSpec
            {
                Id = level,
                Chapter = (level - 1) / LevelsPerChapter + 1,
                Width = width,
                Height = height,
                Shape = shape,
                MinLength = minLen,
                MaxLength = maxLen,
                Straightness = straight,
                DepthBias = tutorial ? 0.05 : 0.3,
                TargetFree = targetFree,
                Deception = deception,
                DeceptionCap = deceptionCap,
                LayerPressure = layerPressure,
                LengthSkew = lengthSkew,
                SearchEffort = L > 150 ? 1.5 : 1.0,
                Seals = SealsFor(level),
                Lanes = lanes,
                MazeWeave = cols >= 8,
                TargetAvgLength = tutorial ? 3 : Piecewise(L, (6, 4.5), (50, 5.8), (100, 6.5), (200, 7.0), (300, 7.5), (500, 8.5)) * (breather ? 0.85 : 1.0),
                Corridor = corridor,
                Seed = level * 92821 + 5,
                Attempts = tutorial ? 4 : milestone ? 10 : 5,
                PaletteSize = 6
            };
        }

        public static bool IsMilestone(int level) => level % 50 == 0;

        /// <summary>
        /// Seals arrive with the Extreme tier (level 201) as a new idea, then multiply: 1 pair at 201,
        /// 2 from 251, 3 from 326, 4 from 401, 5 from 451. Breathers drop one, milestones add one.
        /// </summary>
        public static int SealsFor(int level)
        {
            if (level <= 200) return 0;
            int n = level <= 250 ? 1 : level <= 325 ? 2 : level <= 400 ? 3 : level <= 450 ? 4 : 5;
            if (IsBreather(level)) n = Math.Max(1, n - 1);
            if (IsMilestone(level)) n++;
            return n;
        }

        public static bool IsBreather(int level) => level > 5 && !IsMilestone(level) && level % 10 == 5;
        public static bool IsSpike(int level) => level > 5 && !IsMilestone(level) && level % 10 == 0;

        /// <summary>Player-facing tier label, following the 2026-12 roadmap.</summary>
        public static string TierLabel(int level)
        {
            if (level <= 5) return "Tutorial";
            if (level <= 20) return "Easy";
            if (level <= 50) return "Medium";
            if (level <= 75) return "Medium-Hard";
            if (level <= 100) return "Hard";
            if (level <= 150) return "Expert";
            if (level <= 200) return "Master";
            if (level <= 300) return "Extreme";
            if (level <= 400) return "Advanced Master";
            return "Ultimate";
        }

        /// <summary>
        /// Calibrated ChallengeMetrics score (v2) each level is generated towards. The generator keeps the
        /// variant closest to this target that is not below 90% of it, so the curve rises smoothly instead
        /// of plateauing. Breathers dip, spikes and milestones peak.
        /// Anchor: the previous campaign's level 500 measured ~LegacyLevel500Score; level 200 must beat it.
        /// </summary>
        public static float TargetScore(int level)
        {
            double t = Piecewise(level, TargetCurve);
            if (IsBreather(level)) t *= 0.78;
            else if (IsSpike(level)) t *= 1.08;
            else if (IsMilestone(level)) t *= 1.15;
            return (float)t;
        }

        public static readonly (double x, double y)[] TargetCurve =
        {
            (1, 25), (5, 35), (6, 45), (20, 90), (50, 180), (75, 230), (100, 290), (150, 400), (200, 500), (300, 590), (400, 680), (500, 770)
        };

        private static double Piecewise(double x, params (double x, double y)[] pts)
        {
            if (x <= pts[0].x) return pts[0].y;
            for (int i = 1; i < pts.Length; i++)
            {
                if (x <= pts[i].x)
                {
                    double t = (x - pts[i - 1].x) / (pts[i].x - pts[i - 1].x);
                    return pts[i - 1].y + (pts[i].y - pts[i - 1].y) * t;
                }
            }
            return pts[pts.Length - 1].y;
        }

        private static int Even(int v) => v + (v & 1);

        /// <summary>Cells a maze-weave board can use: complete 2x2 blocks inside the silhouette.</summary>
        private static int WovenCells(string shape, int w, int h, int seed)
        {
            var m = ShapeLibrary.Build(shape, w, h, seed);
            int n = 0;
            for (int x = 0; x + 1 < w; x += 2)
                for (int y = 0; y + 1 < h; y += 2)
                    if (m[x, y] && m[x + 1, y] && m[x, y + 1] && m[x + 1, y + 1]) n += 4;
            return n;
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
