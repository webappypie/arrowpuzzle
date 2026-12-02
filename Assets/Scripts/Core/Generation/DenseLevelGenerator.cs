using System;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;

namespace ArrowPuzzle.Core.Generation
{
    public sealed class DenseLevelSpec
    {
        public int Id;
        public int Chapter;
        public int Width;
        public int Height;
        public string Shape = "Square";
        public int MinLength = 2;
        public int MaxLength = 5;
        /// <summary>0..1 probability a body keeps going straight instead of turning.</summary>
        public double Straightness = 0.65;
        /// <summary>Mild preference for heads with long empty rays.</summary>
        public double DepthBias = 0.3;
        /// <summary>
        /// Maximum number of simultaneously free arrows the construction aims for. Low values create
        /// long dependency chains where safe moves are scarce. 0 = unconstrained (tutorial boards).
        /// </summary>
        public int TargetFree = 0;
        /// <summary>0..1 preference for blocking a free arrow far down its ray (it "looks" free).</summary>
        public double Deception = 0.0;
        public int Seed;
        public int Attempts = 10;
        public int PaletteSize = 6;
        /// <summary>Exponent on the random length draw. 1 = uniform, &lt;1 favours long snakes.</summary>
        public double LengthSkew = 1.0;
        /// <summary>Furthest blocker distance (cells) that still counts as deceptive.</summary>
        public int DeceptionCap = 6;
        /// <summary>Penalty per arrow by which a peel layer exceeds TargetFree (keeps safe moves scarce all game).</summary>
        public double LayerPressure = 0.0;
        /// <summary>
        /// Maze-weave composition: the board is covered by one continuous Hamiltonian path traced around a
        /// random spanning-tree maze (on 2x2 blocks), then cut into long arrows. 100% cell utilisation,
        /// cohesive maze look, no isolated fragments.
        /// </summary>
        public bool MazeWeave = false;
        /// <summary>Maze-weave: fragments are re-joined until the average arrow reaches this length.</summary>
        public double TargetAvgLength = 7;
        /// <summary>Maze style: 1 = long corridors (depth-first), 0 = bushy (Prim-like).</summary>
        public double Corridor = 0.6;
        /// <summary>Share of the silhouette carved into thin straight lanes (deceptive sight-lines).</summary>
        public double Lanes = 0.0;
        /// <summary>Number of Seal pairs (a sealed arrow waits for the arrow carrying its key to leave).</summary>
        public int Seals = 0;
        /// <summary>Orientation search budget multiplier.</summary>
        public double SearchEffort = 1.0;
    }

    public sealed class DenseLevelResult
    {
        public LevelDefinition Level;
        public BoardAnalysis Analysis;
        public float FillRatio;
        public int FinalFree;
    }

    /// <summary>
    /// Reverse-constructive chain generator.
    ///
    /// Arrows are placed one at a time; each new arrow's exit ray must be clear of every arrow already
    /// placed, so removing arrows in reverse placement order is always legal (solvable by construction,
    /// verified afterwards by <see cref="LayeredSolver"/>).
    ///
    /// Difficulty is engineered, not sprinkled: we track which placed arrows are still *free* (nothing
    /// on their ray). Each new arrow is chosen so its body cuts across the ray of a free arrow — ideally
    /// far from that arrow's head, so it still looks free — keeping the free set at or below
    /// <see cref="DenseLevelSpec.TargetFree"/>. During play this means few safe moves among many
    /// plausible ones, long dependency chains, and blockers that hide at the far end of a ray.
    /// </summary>
    public static class DenseLevelGenerator
    {
        private static readonly int[] Dx = { 0, 1, 0, -1 }; // matches Direction: Up, Right, Down, Left
        private static readonly int[] Dy = { 1, 0, -1, 0 };

        private sealed class Work
        {
            public int W, H;
            public bool[,] Mask;
            public int[,] Owner;                 // 0 = empty, otherwise placement order (1-based)
            public List<int>[,] RayOwners;       // arrows whose exit ray crosses the cell
            public readonly List<List<(int x, int y)>> Arrows = new List<List<(int x, int y)>>(); // head first
            public readonly List<int> Dirs = new List<int>();
            public readonly HashSet<int> Free = new HashSet<int>(); // placement orders with clear rays
            public Random Rng;
        }

        public static DenseLevelResult Generate(DenseLevelSpec spec)
        {
            DenseLevelResult best = null;
            float bestScore = float.MinValue;
            for (int attempt = 0; attempt < Math.Max(1, spec.Attempts); attempt++)
            {
                var cand = GenerateOnce(spec, spec.Seed * 7919 + attempt * 104729 + 17);
                if (cand == null || !cand.Analysis.Solvable) continue;

                float freeRatio = (float)cand.Analysis.InitialFree / Math.Max(1, cand.Analysis.ArrowCount);
                float hardness = spec.TargetFree > 0 ? 1f : 0.2f;
                float score = cand.FillRatio * 120f
                              + cand.Analysis.Layers * 1.5f * hardness
                              - freeRatio * 40f * hardness
                              + cand.Analysis.AverageTurns * 2f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }
            return best;
        }

        private static DenseLevelResult GenerateOnce(DenseLevelSpec spec, int seed)
        {
            var wk = new Work
            {
                W = spec.Width,
                H = spec.Height,
                Mask = ShapeLibrary.Build(spec.Shape, spec.Width, spec.Height, seed),
                Owner = new int[spec.Width, spec.Height],
                RayOwners = new List<int>[spec.Width, spec.Height],
                Rng = new Random(seed)
            };

            int maskCount = ShapeLibrary.Count(wk.Mask);
            if (maskCount < 4) return null;

            PlacementPass(wk, spec, spec.MinLength, spec.MaxLength, strict: true);
            ExtendTails(wk, spec.MaxLength + 1);
            PlacementPass(wk, spec, Math.Max(2, spec.MinLength - 1), Math.Max(3, spec.MaxLength * 2 / 3), strict: false);
            ExtendTails(wk, spec.MaxLength + 2);
            PlacementPass(wk, spec, 2, 3, strict: false);
            ExtendTails(wk, spec.MaxLength + 3);

            if (wk.Arrows.Count == 0) return null;

            int filled = 0;
            for (int x = 0; x < wk.W; x++)
                for (int y = 0; y < wk.H; y++)
                    if (wk.Owner[x, y] != 0) filled++;

            var def = BuildDefinition(wk, spec);
            var state = GridState.FromDefinition(def);
            var analysis = LayeredSolver.Analyze(state);
            def.parMoves = analysis.ArrowCount;
            def.difficultyScore = analysis.Difficulty;
            def.fingerprint = PatternHasher.ComputeCanonicalHash(def);

            return new DenseLevelResult
            {
                Level = def,
                Analysis = analysis,
                FillRatio = (float)filled / maskCount,
                FinalFree = wk.Free.Count
            };
        }

        private static bool InBounds(Work wk, int x, int y) => x >= 0 && y >= 0 && x < wk.W && y < wk.H;

        private static bool Free(Work wk, int x, int y) => InBounds(wk, x, y) && wk.Mask[x, y] && wk.Owner[x, y] == 0;

        private static bool RayClear(Work wk, int x, int y, int d, out int emptyCrossed)
        {
            emptyCrossed = 0;
            int cx = x + Dx[d], cy = y + Dy[d];
            while (InBounds(wk, cx, cy))
            {
                if (wk.Owner[cx, cy] != 0) return false;
                if (wk.Mask[cx, cy]) emptyCrossed++;
                cx += Dx[d];
                cy += Dy[d];
            }
            return true;
        }

        private static bool OnRay(int hx, int hy, int d, int x, int y)
        {
            switch (d)
            {
                case 0: return x == hx && y > hy;
                case 1: return y == hy && x > hx;
                case 2: return x == hx && y < hy;
                default: return y == hy && x < hx;
            }
        }

        /// <summary>Highest placement order whose ray crosses (x,y), or 0.</summary>
        private static int RayMax(Work wk, int x, int y)
        {
            var l = wk.RayOwners[x, y];
            if (l == null) return 0;
            int m = 0;
            foreach (int k in l) if (k > m) m = k;
            return m;
        }

        private static int RayDistance(Work wk, int k, int x, int y)
        {
            var h = wk.Arrows[k - 1][0];
            return Math.Abs(h.x - x) + Math.Abs(h.y - y);
        }

        private struct Candidate
        {
            public List<(int x, int y)> Body;
            public int Dir;
            public double Score;
            public int Cover;
        }

        private static void PlacementPass(Work wk, DenseLevelSpec spec, int minLen, int maxLen, bool strict)
        {
            var empties = new List<(int x, int y)>();
            var onFreeRay = new List<(int x, int y)>();
            int failures = 0;
            int guard = wk.W * wk.H * 6;
            bool constrained = spec.TargetFree > 0;

            while (guard-- > 0 && failures < 40)
            {
                empties.Clear();
                onFreeRay.Clear();
                for (int x = 0; x < wk.W; x++)
                    for (int y = 0; y < wk.H; y++)
                        if (Free(wk, x, y))
                        {
                            empties.Add((x, y));
                            if (constrained && HitsFreeRay(wk, x, y)) onFreeRay.Add((x, y));
                        }
                if (empties.Count < minLen) return;

                bool needCover = constrained && wk.Free.Count >= spec.TargetFree;
                int samples = Math.Min(constrained ? 64 : 24, empties.Count * 4);
                Candidate best = default;
                best.Score = double.MinValue;
                bool found = false;

                for (int s = 0; s < samples; s++)
                {
                    // When safe moves are at their cap, aim heads into a free arrow's path.
                    bool aim = onFreeRay.Count > 0 && (needCover ? wk.Rng.NextDouble() < 0.85 : wk.Rng.NextDouble() < 0.35);
                    var c = aim ? onFreeRay[wk.Rng.Next(onFreeRay.Count)] : empties[wk.Rng.Next(empties.Count)];
                    int d = wk.Rng.Next(4);
                    int nx = c.x - Dx[d], ny = c.y - Dy[d];
                    if (!Free(wk, nx, ny)) continue;
                    if (!RayClear(wk, c.x, c.y, d, out int crossed)) continue;

                    int target = minLen + wk.Rng.Next(Math.Max(1, maxLen - minLen + 1));
                    var body = GrowBody(wk, c.x, c.y, d, target, spec.Straightness, constrained);
                    if (body == null || body.Count < minLen) continue;

                    EvaluateCover(wk, body, out int cover, out double far);
                    double score = wk.Rng.NextDouble() * 0.6
                                   + spec.DepthBias * crossed / Math.Max(wk.W, wk.H)
                                   + body.Count * 0.05;
                    if (constrained)
                    {
                        score += Math.Min(cover, 2) * 2.0 + far * spec.Deception * 0.35;
                        if (needCover && cover == 0) score -= 6.0;
                        // An exit path that crosses no open board can never be blocked later: that arrow
                        // would stay free for the whole level. Strongly prefer paths across open board.
                        if (crossed == 0) score -= 4.0;
                        else score += Math.Min(crossed, 6) * 0.25;
                    }

                    if (score > best.Score)
                    {
                        best = new Candidate { Body = body, Dir = d, Score = score, Cover = cover };
                        found = true;
                    }
                }

                if (!found)
                {
                    failures++;
                    continue;
                }

                // Never grow the free set past the target. The strict (first) pass may give up after many
                // tries so the board still gets its skeleton; later fill passes simply leave the gap for
                // tail extension instead of adding a guaranteed-free arrow.
                if (needCover && best.Cover == 0)
                {
                    failures++;
                    if (!strict || failures < 25) continue;
                }

                Commit(wk, best.Body, best.Dir);
                failures = 0;
            }
        }

        private static void EvaluateCover(Work wk, List<(int x, int y)> body, out int cover, out double far)
        {
            cover = 0;
            far = 0;
            var seen = new HashSet<int>();
            foreach (var c in body)
            {
                var owners = wk.RayOwners[c.x, c.y];
                if (owners == null) continue;
                foreach (int k in owners)
                {
                    if (!wk.Free.Contains(k) || !seen.Add(k)) continue;
                    cover++;
                    far += Math.Min(8, RayDistance(wk, k, c.x, c.y) - 1);
                }
            }
            if (cover > 0) far /= cover;
        }

        /// <summary>
        /// Random walk backwards from the head. When <paramref name="seekRays"/> is set, steps that land on
        /// the ray of a currently free arrow are favoured so the body naturally blocks something.
        /// Returned list is head first.
        /// </summary>
        private static List<(int x, int y)> GrowBody(Work wk, int hx, int hy, int d, int target, double straightness, bool seekRays)
        {
            var body = new List<(int x, int y)>(target) { (hx, hy) };
            int cx = hx - Dx[d], cy = hy - Dy[d];
            body.Add((cx, cy));
            int walk = (d + 2) & 3;

            var options = new List<int>(4);
            var weights = new List<double>(4);
            while (body.Count < target)
            {
                options.Clear();
                weights.Clear();
                double total = 0;
                for (int k = 0; k < 4; k++)
                {
                    int tx = cx + Dx[k], ty = cy + Dy[k];
                    if (!Free(wk, tx, ty)) continue;
                    if (OnRay(hx, hy, d, tx, ty)) continue;
                    if (body.Contains((tx, ty))) continue;
                    double w = k == walk ? straightness * 3.0 : (1.0 - straightness) * 1.5;
                    if (seekRays && HitsFreeRay(wk, tx, ty)) w += 2.5;
                    options.Add(k);
                    weights.Add(w);
                    total += w;
                }
                if (options.Count == 0) break;

                double r = wk.Rng.NextDouble() * total;
                int pick = options[options.Count - 1];
                for (int i = 0; i < options.Count; i++)
                {
                    r -= weights[i];
                    if (r <= 0) { pick = options[i]; break; }
                }

                cx += Dx[pick];
                cy += Dy[pick];
                walk = pick;
                body.Add((cx, cy));
            }

            return body;
        }

        private static bool HitsFreeRay(Work wk, int x, int y)
        {
            var owners = wk.RayOwners[x, y];
            if (owners == null) return false;
            foreach (int k in owners) if (wk.Free.Contains(k)) return true;
            return false;
        }

        private static void Occupy(Work wk, int x, int y, int order)
        {
            wk.Owner[x, y] = order;
            var owners = wk.RayOwners[x, y];
            if (owners == null) return;
            foreach (int k in owners)
            {
                if (k != order) wk.Free.Remove(k);
            }
        }

        private static void Commit(Work wk, List<(int x, int y)> body, int d)
        {
            wk.Arrows.Add(body);
            wk.Dirs.Add(d);
            int order = wk.Arrows.Count;
            foreach (var c in body) Occupy(wk, c.x, c.y, order);

            var h = body[0];
            int rx = h.x + Dx[d], ry = h.y + Dy[d];
            while (InBounds(wk, rx, ry))
            {
                (wk.RayOwners[rx, ry] ??= new List<int>(4)).Add(order);
                rx += Dx[d];
                ry += Dy[d];
            }
            wk.Free.Add(order); // its ray is clear by construction
        }

        /// <summary>
        /// Grows tails into empty cells. Cell c may join arrow j only if no arrow placed after j
        /// (and not j itself) aims its exit ray through c — otherwise the construction order breaks.
        /// </summary>
        private static void ExtendTails(Work wk, int maxLen)
        {
            bool changed = true;
            int rounds = 0;
            while (changed && rounds++ < 64)
            {
                changed = false;
                for (int x = 0; x < wk.W; x++)
                {
                    for (int y = 0; y < wk.H; y++)
                    {
                        if (!Free(wk, x, y)) continue;
                        int rayMax = RayMax(wk, x, y);
                        int bestArrow = -1;
                        int bestLen = int.MaxValue;
                        for (int k = 0; k < 4; k++)
                        {
                            int nx = x + Dx[k], ny = y + Dy[k];
                            if (!InBounds(wk, nx, ny) || wk.Owner[nx, ny] == 0) continue;
                            int order = wk.Owner[nx, ny];
                            var body = wk.Arrows[order - 1];
                            var tail = body[body.Count - 1];
                            if (tail.x != nx || tail.y != ny) continue;
                            if (body.Count >= maxLen) continue;
                            if (rayMax >= order) continue;
                            if (body.Count < bestLen)
                            {
                                bestLen = body.Count;
                                bestArrow = order;
                            }
                        }

                        if (bestArrow > 0)
                        {
                            wk.Arrows[bestArrow - 1].Add((x, y));
                            Occupy(wk, x, y, bestArrow);
                            changed = true;
                        }
                    }
                }
            }
        }

        private static LevelDefinition BuildDefinition(Work wk, DenseLevelSpec spec)
        {
            int minX = wk.W, minY = wk.H, maxX = -1, maxY = -1;
            for (int x = 0; x < wk.W; x++)
            {
                for (int y = 0; y < wk.H; y++)
                {
                    if (wk.Owner[x, y] == 0) continue;
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
            }

            var def = new LevelDefinition
            {
                id = spec.Id,
                chapter = spec.Chapter,
                width = Math.Max(2, maxX - minX + 1),
                height = Math.Max(2, maxY - minY + 1),
                silhouette = spec.Shape
            };

            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                    if (wk.Owner[x, y] != 0)
                        def.boardMask.Add(new GridPointDto(x - minX, y - minY));

            int n = wk.Arrows.Count;
            var ids = new int[n];
            for (int i = 0; i < n; i++) ids[i] = i + 1;
            for (int i = n - 1; i > 0; i--)
            {
                int j = wk.Rng.Next(i + 1);
                (ids[i], ids[j]) = (ids[j], ids[i]);
            }

            var colors = AssignColors(wk, spec.PaletteSize);
            var paths = new ArrowPathDefinition[n];
            for (int i = 0; i < n; i++)
            {
                var body = wk.Arrows[i];
                var p = new ArrowPathDefinition { id = ids[i], colorId = colors[i] };
                for (int k = body.Count - 1; k >= 0; k--)
                {
                    p.points.Add(new GridPointDto(body[k].x - minX, body[k].y - minY));
                }
                paths[ids[i] - 1] = p;
            }
            def.paths.AddRange(paths);
            return def;
        }

        private static int[] AssignColors(Work wk, int paletteSize)
        {
            int n = wk.Arrows.Count;
            var colors = new int[n];
            var used = new bool[Math.Max(1, paletteSize)];
            for (int i = 0; i < n; i++)
            {
                Array.Clear(used, 0, used.Length);
                foreach (var c in wk.Arrows[i])
                {
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = c.x + Dx[k], ny = c.y + Dy[k];
                        if (!InBounds(wk, nx, ny)) continue;
                        int o = wk.Owner[nx, ny];
                        if (o == 0 || o - 1 == i || o - 1 > i) continue;
                        used[colors[o - 1]] = true;
                    }
                }

                int start = wk.Rng.Next(used.Length);
                colors[i] = start;
                for (int k = 0; k < used.Length; k++)
                {
                    int cand = (start + k) % used.Length;
                    if (!used[cand])
                    {
                        colors[i] = cand;
                        break;
                    }
                }
            }
            return colors;
        }
    }
}
