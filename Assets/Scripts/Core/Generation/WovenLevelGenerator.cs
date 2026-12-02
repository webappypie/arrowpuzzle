using System;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;

namespace ArrowPuzzle.Core.Generation
{
    /// <summary>
    /// "Pack, then orient" generator used for the campaign.
    ///
    /// 1. PACK — the silhouette is tiled almost completely with winding snake paths of controlled length
    ///    and turn frequency (a Warnsdorff-style walk avoids stranding single cells).
    /// 2. ORIENT — every path can point either way. A randomised local search chooses each arrow's
    ///    direction so that the board is solvable (the dependency graph is acyclic) while the number of
    ///    initially free arrows is pushed down to <see cref="DenseLevelSpec.TargetFree"/> and the
    ///    dependency depth (peel layers) is pushed up. Blockers that sit far down an exit ray are
    ///    rewarded by <see cref="DenseLevelSpec.Deception"/>: those arrows look free but are not.
    ///
    /// Evaluation is a Kahn topological sort over precomputed ray-occupancy lists, so thousands of
    /// candidate orientations are cheap. Final boards are verified by <see cref="LayeredSolver"/>.
    /// </summary>
    public static class WovenLevelGenerator
    {
        private static readonly int[] Dx = { 0, 1, 0, -1 };
        private static readonly int[] Dy = { 1, 0, -1, 0 };

        private sealed class PathInfo
        {
            public List<(int x, int y)> Cells; // in walk order
            public readonly int[][] Deps = new int[2][];   // arrows on the exit ray, per orientation
            public readonly int[][] DepDist = new int[2][]; // distance from head to each of those arrows
            public readonly int[] NearDist = new int[2];   // distance to first blocker (0 = free)
            public readonly bool[] Valid = new bool[2];    // orientation does not hit its own body
        }

        public static DenseLevelResult Generate(DenseLevelSpec spec)
        {
            DenseLevelResult best = null;
            double bestScore = double.MinValue;
            int attempts = Math.Max(1, spec.Attempts);
            for (int a = 0; a < attempts; a++)
            {
                var rng = new Random(spec.Seed * 7919 + a * 104729 + 31);
                var cand = GenerateOnce(spec, rng);
                if (cand == null || !cand.Analysis.Solvable) continue;
                int n = Math.Max(1, cand.Analysis.ArrowCount);
                double score = cand.FillRatio * 60
                               + cand.Analysis.Layers * (spec.TargetFree > 0 ? 1.0 : 0.1)
                               - Math.Max(0, cand.Analysis.InitialFree - Math.Max(1, spec.TargetFree)) * 3.0
                               + cand.Analysis.AverageTurns;
                if (spec.TargetFree == 0) score += cand.Analysis.InitialFree * 0.5; // tutorials: friendlier
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }
            return best;
        }

        private static DenseLevelResult GenerateOnce(DenseLevelSpec spec, Random rng)
        {
            var mask = ShapeLibrary.Build(spec.Shape, spec.Width, spec.Height, spec.Seed);
            int maskCount = ShapeLibrary.Count(mask);
            if (maskCount < 6) return null;
            if (spec.Lanes > 0) maskCount -= CarveLanes(mask, spec, rng, maskCount);

            var paths = spec.MazeWeave ? PackMaze(mask, spec, rng, out int[,] owner) : Pack(mask, spec, rng, out owner);
            if (paths.Count < 2) return null;
            int packed = paths.Count;
            Precompute(paths, owner, spec.Width, spec.Height);
            for (int pass = 0; pass < 6 && SplitCoils(paths, owner); pass++)
                Precompute(paths, owner, spec.Width, spec.Height);
            int afterCoils = paths.Count;
            int fixes = 0;

            // Large boards occasionally contain mutual blocks no orientation can untie. Repair them by
            // splitting (or, for short pieces, lifting out) arrows caught in a cycle, then re-orient.
            int[] orient = null;
            for (int fix = 0; fix < (spec.MazeWeave ? 28 : 14); fix++)
            {
                orient = Orient(paths, spec, rng, out var stuck);
                if (orient != null) break;
                fixes++;
                if (stuck == null || stuck.Count == 0) return null;
                int picks = Math.Min(stuck.Count, 1 + stuck.Count / 6);
                var chosen = new HashSet<int>();
                if (spec.MazeWeave)
                {
                    // Never punch holes into a woven board: split the longest stuck arrows instead.
                    var splittable = stuck.FindAll(ix => paths[ix].Cells.Count >= 4);
                    if (splittable.Count > 0)
                    {
                        splittable.Sort((x, y) => paths[y].Cells.Count.CompareTo(paths[x].Cells.Count));
                        int take = Math.Min(splittable.Count, picks);
                        for (int t = 0; t < take; t++) chosen.Add(splittable[rng.Next(Math.Min(splittable.Count, take * 2))]);
                    }
                }
                while (chosen.Count < picks) chosen.Add(stuck[rng.Next(stuck.Count)]);
                var removed = new List<int>(chosen);
                removed.Sort();
                for (int k = removed.Count - 1; k >= 0; k--)
                {
                    var p = paths[removed[k]];
                    if (p.Cells.Count >= 4)
                    {
                        int mid = p.Cells.Count / 2 + rng.Next(-1, 2);
                        mid = Math.Max(2, Math.Min(p.Cells.Count - 2, mid));
                        paths.Add(new PathInfo { Cells = p.Cells.GetRange(mid, p.Cells.Count - mid) });
                        p.Cells.RemoveRange(mid, p.Cells.Count - mid);
                    }
                    else
                    {
                        paths.RemoveAt(removed[k]);
                    }
                }
                RebuildOwner(paths, owner);
                Precompute(paths, owner, spec.Width, spec.Height);
                for (int pass = 0; pass < 6 && SplitCoils(paths, owner); pass++)
                    Precompute(paths, owner, spec.Width, spec.Height);
            }
            if (orient == null) return null;
            int beforeMerge = paths.Count;
            if (spec.MazeWeave)
            {
                orient = MergePass(paths, owner, orient, spec, rng);
                var tuned = Orient(paths, spec, rng, out _, orient);
                if (tuned != null) orient = tuned;
            }
            LastStats = $"packed={packed} coils->{afterCoils} fixes={fixes} repaired={beforeMerge} merged={paths.Count}";

            int filled = 0;
            foreach (var p in paths) filled += p.Cells.Count;

            var seals = spec.Seals > 0 ? PlaceSeals(paths, orient, spec.Seals, rng) : null;
            var def = BuildDefinition(paths, orient, spec, rng, owner, seals);
            var state = GridState.FromDefinition(def);
            var analysis = LayeredSolver.Analyze(state);
            def.parMoves = analysis.ArrowCount;
            def.difficultyScore = analysis.Difficulty;
            def.fingerprint = PatternHasher.ComputeCanonicalHash(def);
            return new DenseLevelResult { Level = def, Analysis = analysis, FillRatio = (float)filled / maskCount, FinalFree = analysis.InitialFree };
        }

        // ── 1. Packing ─────────────────────────────────────────────────────────────
        private static List<PathInfo> Pack(bool[,] mask, DenseLevelSpec spec, Random rng, out int[,] owner)
        {
            int w = mask.GetLength(0), h = mask.GetLength(1);
            owner = new int[w, h]; // 0 = empty, else path index + 1
            var paths = new List<PathInfo>();
            var o = owner;

            bool Empty(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && mask[x, y] && o[x, y] == 0;
            int Degree(int x, int y)
            {
                int d = 0;
                for (int k = 0; k < 4; k++) if (Empty(x + Dx[k], y + Dy[k])) d++;
                return d;
            }

            while (true)
            {
                // Start where the board is most constrained so corners and pockets get used.
                int sx = -1, sy = -1, bestDeg = int.MaxValue;
                double tie = -1;
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        if (!Empty(x, y)) continue;
                        int d = Degree(x, y);
                        double r = rng.NextDouble();
                        if (d < bestDeg || (d == bestDeg && r > tie))
                        {
                            bestDeg = d;
                            tie = r;
                            sx = x;
                            sy = y;
                        }
                    }
                if (sx < 0) break;

                int span = Math.Max(1, spec.MaxLength - spec.MinLength + 1);
                int target = spec.MinLength + Math.Min(span - 1, (int)(span * Math.Pow(rng.NextDouble(), Math.Max(0.2, spec.LengthSkew))));
                var cells = new List<(int x, int y)> { (sx, sy) };
                o[sx, sy] = paths.Count + 1;
                int dir = -1;
                while (cells.Count < target)
                {
                    var (cx, cy) = cells[cells.Count - 1];
                    int pick = -1;
                    double bestW = double.MinValue;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = cx + Dx[k], ny = cy + Dy[k];
                        if (!Empty(nx, ny)) continue;
                        // Warnsdorff: prefer the neighbour with fewest onward options (avoids stranding),
                        // blended with the straight/turn character of this level.
                        double wgt = -Degree(nx, ny) * 0.8 + rng.NextDouble() * 1.2;
                        if (k == dir) wgt += spec.Straightness * 2.2;
                        else if (dir >= 0) wgt += (1 - spec.Straightness) * 1.2;
                        if (wgt > bestW)
                        {
                            bestW = wgt;
                            pick = k;
                        }
                    }
                    if (pick < 0) break;
                    int px = cx + Dx[pick], py = cy + Dy[pick];
                    o[px, py] = paths.Count + 1;
                    cells.Add((px, py));
                    dir = pick;
                }

                if (cells.Count == 1)
                {
                    // Orphan cell: attach to a neighbouring path end if possible, else leave a gap.
                    var (cx, cy) = cells[0];
                    o[cx, cy] = 0;
                    bool attached = false;
                    for (int k = 0; k < 4 && !attached; k++)
                    {
                        int nx = cx + Dx[k], ny = cy + Dy[k];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h || o[nx, ny] == 0) continue;
                        var p = paths[o[nx, ny] - 1];
                        if (p.Cells.Count >= spec.MaxLength + 3) continue;
                        if (p.Cells[0] == (nx, ny)) { p.Cells.Insert(0, (cx, cy)); attached = true; }
                        else if (p.Cells[p.Cells.Count - 1] == (nx, ny)) { p.Cells.Add((cx, cy)); attached = true; }
                        if (attached) o[cx, cy] = o[nx, ny];
                    }
                    if (!attached) o[cx, cy] = -1; // permanent gap
                    continue;
                }

                paths.Add(new PathInfo { Cells = cells });
            }

            // Clear gap markers.
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    if (o[x, y] < 0) o[x, y] = 0;
            return paths;
        }

        /// <summary>
        /// Carves 1-cell straight lanes inside the silhouette. A head that faces across a lane sees open
        /// board for several cells before the real blocker — readable, fair, and hard to judge at a glance.
        /// Lanes never touch each other side by side, so the board keeps a woven rather than broken look.
        /// </summary>
        private static int CarveLanes(bool[,] mask, DenseLevelSpec spec, Random rng, int maskCount)
        {
            int w = mask.GetLength(0), h = mask.GetLength(1);
            int budget = (int)(maskCount * spec.Lanes);
            int carved = 0, guard = 0;
            var lane = new List<(int x, int y)>(16);
            while (carved < budget && guard++ < budget * 30 + 50)
            {
                int k = rng.Next(4);
                int len = 3 + rng.Next(Math.Max(1, Math.Min(w, h) / 2 - 2));
                int x = 1 + rng.Next(Math.Max(1, w - 2)), y = 1 + rng.Next(Math.Max(1, h - 2));
                lane.Clear();
                bool ok = true;
                for (int i = 0; i < len && ok; i++)
                {
                    int cx = x + Dx[k] * i, cy = y + Dy[k] * i;
                    if (cx <= 0 || cy <= 0 || cx >= w - 1 || cy >= h - 1 || !mask[cx, cy]) { if (i < 3) ok = false; break; }
                    // keep a solid cell on both flanks so lanes stay one cell wide
                    int px = Dy[k] != 0 ? 1 : 0, py = Dx[k] != 0 ? 1 : 0;
                    if (!mask[cx + px, cy + py] || !mask[cx - px, cy - py]) { if (i < 3) ok = false; break; }
                    lane.Add((cx, cy));
                }
                if (!ok || lane.Count < 3) continue;
                foreach (var c in lane) mask[c.x, c.y] = false;
                carved += lane.Count;
            }
            return carved;
        }

        private static void RebuildOwner(List<PathInfo> paths, int[,] owner)
        {
            Array.Clear(owner, 0, owner.Length);
            for (int i = 0; i < paths.Count; i++)
                foreach (var c in paths[i].Cells) owner[c.x, c.y] = i + 1;
        }

        /// <summary>
        /// Long winding snakes sometimes point into their own body both ways (unremovable). Split such
        /// coils at the middle so every path has at least one legal orientation.
        /// </summary>
        private static bool SplitCoils(List<PathInfo> paths, int[,] owner)
        {
            bool changed = false;
            int count = paths.Count;
            for (int i = 0; i < count; i++)
            {
                var p = paths[i];
                if (p.Valid[0] || p.Valid[1] || p.Cells.Count < 4) continue;
                int mid = p.Cells.Count / 2;
                var tail = p.Cells.GetRange(mid, p.Cells.Count - mid);
                p.Cells.RemoveRange(mid, p.Cells.Count - mid);
                var np = new PathInfo { Cells = tail };
                paths.Add(np);
                foreach (var c in tail) owner[c.x, c.y] = paths.Count;
                changed = true;
            }
            return changed;
        }

        // ── 1c. Merge pass ─────────────────────────────────────────────────────────
        /// <summary>
        /// Deadlock repair leaves fragments. Re-join any two arrows whose ends touch (end to end, so the
        /// result is one continuous path) when the merged arrow fits the length budget, has a legal
        /// orientation, and the board stays solvable with no extra free arrows. Produces the long,
        /// continuous paths of a woven maze instead of scattered pieces.
        /// </summary>
        private static int[] MergePass(List<PathInfo> paths, int[,] owner, int[] orient, DenseLevelSpec spec, Random rng)
        {
            int w = owner.GetLength(0), h = owner.GetLength(1);
            int maxLen = spec.MaxLength + 2;
            int n0 = paths.Count;
            var indeg = new int[n0 + 4];
            var rev = new List<int>[n0 + 4];
            for (int i = 0; i < rev.Length; i++) rev[i] = new List<int>(4);
            var q = new Queue<int>();
            int cap = Math.Max(3, spec.DeceptionCap), tgt = Math.Max(1, spec.TargetFree);
            var baseEval = Evaluate(paths, orient, indeg, rev, q, cap, tgt);
            int freeLimit = Math.Max(baseEval.Free0, tgt + 1);

            int totalCells = 0;
            foreach (var p in paths) totalCells += p.Cells.Count;
            int stopAt = Math.Max(2, (int)Math.Round(totalCells / Math.Max(2.0, spec.TargetAvgLength)));
            for (int round = 0; round < 6 && paths.Count > stopAt; round++)
            {
                bool any = false;
                // shortest pieces first: fragments disappear before long arrows grow further
                var order = new List<int>();
                for (int i = 0; i < paths.Count; i++) order.Add(i);
                var keys = new double[paths.Count];
                for (int i = 0; i < keys.Length; i++) keys[i] = paths[i].Cells.Count + rng.NextDouble();
                order.Sort((a, b) => keys[a].CompareTo(keys[b]));
                var ids = new List<PathInfo>();
                foreach (int o in order) ids.Add(paths[o]);
                foreach (var target in ids)
                {
                    if (paths.Count <= stopAt) break;
                    int iRaw = paths.IndexOf(target);
                    if (iRaw < 0) continue;
                    int i = iRaw;
                    bool merged = false;
                    for (int end = 0; end < 2 && !merged; end++)
                    {
                        var ci = paths[i].Cells;
                        var e = end == 0 ? ci[0] : ci[ci.Count - 1];
                        for (int k = 0; k < 4 && !merged; k++)
                        {
                            int nx = e.x + Dx[k], ny = e.y + Dy[k];
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            int j = owner[nx, ny] - 1;
                            if (j < 0 || j == i) continue;
                            var cj = paths[j].Cells;
                            if (ci.Count + cj.Count > maxLen) continue;
                            bool jStart = cj[0] == (nx, ny);
                            bool jEnd = cj[cj.Count - 1] == (nx, ny);
                            if (!jStart && !jEnd) continue;
                            // merged = (i ending at e) + (j starting at (nx, ny))
                            var m = new List<(int x, int y)>(ci.Count + cj.Count);
                            if (end == 1) m.AddRange(ci); else for (int t = ci.Count - 1; t >= 0; t--) m.Add(ci[t]);
                            if (jStart) m.AddRange(cj); else for (int t = cj.Count - 1; t >= 0; t--) m.Add(cj[t]);

                            // trial board
                            var trial = new List<PathInfo>(paths.Count - 1);
                            var trialOrient = new List<int>(paths.Count - 1);
                            for (int t = 0; t < paths.Count; t++)
                            {
                                if (t == i || t == j) continue;
                                trial.Add(paths[t]);
                                trialOrient.Add(orient[t]);
                            }
                            var mp = new PathInfo { Cells = m };
                            trial.Add(mp);
                            trialOrient.Add(0);
                            var trialOwner = new int[w, h];
                            RebuildOwner(trial, trialOwner);
                            Precompute(trial, trialOwner, w, h);
                            var to = trialOrient.ToArray();
                            int best = -1;
                            for (int o = 0; o < 2; o++)
                            {
                                if (!mp.Valid[o]) continue;
                                to[to.Length - 1] = o;
                                var ev = Evaluate(trial, to, indeg, rev, q, cap, tgt);
                                if (ev.Stuck == 0 && ev.Free0 <= freeLimit) { best = o; break; }
                            }
                            if (best < 0)
                            {
                                Precompute(paths, owner, w, h); // restore ray data of the live board
                                continue;
                            }
                            to[to.Length - 1] = best;
                            paths.Clear();
                            paths.AddRange(trial);
                            Array.Copy(trialOwner, owner, owner.Length);
                            orient = to;
                            merged = true;
                            any = true;
                        }
                    }
                }
                if (!any) break;
            }
            Precompute(paths, owner, w, h);
            return orient;
        }

        // ── 1b. Maze-weave packing ────────────────────────────────────────────────
        /// <summary>
        /// 1. Coarse grid of 2x2 blocks fully inside the silhouette.
        /// 2. Random spanning tree per connected component (growing tree: corridor-heavy or bushy).
        /// 3. Trace the tree's outline on the fine grid: every fine cell gets exactly two neighbours, giving
        ///    one Hamiltonian cycle that winds through the whole component like a maze.
        /// 4. Cut the cycle into arrows of the requested lengths, preferring heads on straight approaches.
        /// </summary>
        private static List<PathInfo> PackMaze(bool[,] mask, DenseLevelSpec spec, Random rng, out int[,] owner)
        {
            int w = mask.GetLength(0), h = mask.GetLength(1);
            owner = new int[w, h];
            var paths = new List<PathInfo>();
            int cw = w / 2, ch = h / 2;
            var active = new bool[cw, ch];
            for (int cx = 0; cx < cw; cx++)
                for (int cy = 0; cy < ch; cy++)
                    active[cx, cy] = mask[2 * cx, 2 * cy] && mask[2 * cx + 1, 2 * cy] && mask[2 * cx, 2 * cy + 1] && mask[2 * cx + 1, 2 * cy + 1];

            var right = new bool[cw, ch]; // tree edge (cx,cy)-(cx+1,cy)
            var up = new bool[cw, ch];    // tree edge (cx,cy)-(cx,cy+1)
            var visited = new bool[cw, ch];
            var frontier = new List<(int x, int y, int dir)>();
            for (int sx = 0; sx < cw; sx++)
                for (int sy = 0; sy < ch; sy++)
                {
                    if (!active[sx, sy] || visited[sx, sy]) continue;
                    int compSize = 1;
                    frontier.Clear();
                    frontier.Add((sx, sy, -1));
                    visited[sx, sy] = true;
                    while (frontier.Count > 0)
                    {
                        int idx = rng.NextDouble() < spec.Corridor ? frontier.Count - 1 : rng.Next(frontier.Count);
                        var cell = frontier[idx];
                        int pick = -1;
                        double bestW = double.MinValue;
                        for (int k = 0; k < 4; k++)
                        {
                            int nx = cell.x + Dx[k], ny = cell.y + Dy[k];
                            if (nx < 0 || ny < 0 || nx >= cw || ny >= ch || !active[nx, ny] || visited[nx, ny]) continue;
                            double wgt = rng.NextDouble() + (k == cell.dir ? spec.Straightness * 1.2 : 0);
                            if (wgt > bestW) { bestW = wgt; pick = k; }
                        }
                        if (pick < 0)
                        {
                            frontier.RemoveAt(idx);
                            continue;
                        }
                        int px = cell.x + Dx[pick], py = cell.y + Dy[pick];
                        visited[px, py] = true;
                        compSize++;
                        if (pick == 0) up[cell.x, cell.y] = true;
                        else if (pick == 2) up[px, py] = true;
                        else if (pick == 1) right[cell.x, cell.y] = true;
                        else right[px, py] = true;
                        frontier.Add((px, py, pick));
                    }
                    if (compSize < 2) continue; // a lone 2x2 block would be a tiny loop: leave it blank
                    TraceAndCut(sx, sy, right, up, spec, rng, paths, owner);
                }
            return paths;
        }

        private static void TraceAndCut(int sx, int sy, bool[,] right, bool[,] up, DenseLevelSpec spec, Random rng,
            List<PathInfo> paths, int[,] owner)
        {
            int cw = right.GetLength(0), ch = right.GetLength(1);
            var cycle = new List<(int x, int y)>();
            (int x, int y) start = (2 * sx, 2 * sy), prev = (-99, -99), cur = start;
            int guard = cw * ch * 4 + 8;
            do
            {
                cycle.Add(cur);
                var a = MazeNeighbour(cur.x, cur.y, 0, right, up);
                var b = MazeNeighbour(cur.x, cur.y, 1, right, up);
                var nxt = a == prev ? b : a;
                prev = cur;
                cur = nxt;
            } while (cur != start && guard-- > 0);

            int n = cycle.Count;
            if (n < 4) return;

            bool IsTurn(int i)
            {
                var pa = cycle[(i - 1 + n) % n];
                var pb = cycle[i];
                var pc = cycle[(i + 1) % n];
                return (pb.x - pa.x) != (pc.x - pb.x) || (pb.y - pa.y) != (pc.y - pb.y);
            }

            int offset = rng.Next(n);
            int pos = 0;
            var cuts = new List<int>();
            int minL = Math.Max(2, spec.MinLength), maxL = Math.Max(minL, spec.MaxLength);
            while (n - pos > maxL)
            {
                int span = maxL - minL + 1;
                int len = minL + Math.Min(span - 1, (int)(span * Math.Pow(rng.NextDouble(), Math.Max(0.2, spec.LengthSkew))));
                for (int t = 0; t < 3 && len > minL; t++)
                {
                    int headIdx = (offset + pos + len - 1) % n;
                    if (!IsTurn(headIdx)) break;
                    len--;
                }
                pos += len;
                cuts.Add(pos);
            }
            if (n - pos < minL && cuts.Count > 0) cuts.RemoveAt(cuts.Count - 1);
            cuts.Add(n);

            int from = 0;
            foreach (int to in cuts)
            {
                var seg = new List<(int x, int y)>(to - from);
                for (int k = from; k < to; k++) seg.Add(cycle[(offset + k) % n]);
                from = to;
                if (seg.Count < 2) continue;
                paths.Add(new PathInfo { Cells = seg });
                foreach (var c in seg) owner[c.x, c.y] = paths.Count;
            }
        }

        /// <summary>
        /// The two cycle neighbours of fine cell (fx, fy). Each fine cell is a corner of its 2x2 block and
        /// touches one horizontal and one vertical block side; where the spanning tree crosses that side the
        /// path steps into the neighbouring block, otherwise it runs along the side to the adjacent corner.
        /// </summary>
        private static (int x, int y) MazeNeighbour(int fx, int fy, int which, bool[,] right, bool[,] up)
        {
            int cw = right.GetLength(0), ch = right.GetLength(1);
            int cx = fx / 2, cy = fy / 2, ix = fx & 1, iy = fy & 1;
            if (which == 0)
            {
                // horizontal side: bottom (iy == 0) or top (iy == 1)
                int ty = iy == 0 ? cy - 1 : cy;
                bool open = ty >= 0 && ty < ch && up[cx, ty];
                return open ? (fx, iy == 0 ? fy - 1 : fy + 1) : (ix == 0 ? fx + 1 : fx - 1, fy);
            }
            // vertical side: left (ix == 0) or right (ix == 1)
            int tx = ix == 0 ? cx - 1 : cx;
            bool openH = tx >= 0 && tx < cw && right[tx, cy];
            return openH ? (ix == 0 ? fx - 1 : fx + 1, fy) : (fx, iy == 0 ? fy + 1 : fy - 1);
        }

        // ── 2. Ray precomputation ──────────────────────────────────────────────────
        private static void Precompute(List<PathInfo> paths, int[,] owner, int w, int h)
        {
            var seen = new List<int>(8);
            var dist = new List<int>(8);
            for (int i = 0; i < paths.Count; i++)
            {
                var p = paths[i];
                for (int o = 0; o < 2; o++)
                {
                    var head = o == 0 ? p.Cells[p.Cells.Count - 1] : p.Cells[0];
                    var neck = o == 0 ? p.Cells[p.Cells.Count - 2] : p.Cells[1];
                    int dx = head.x - neck.x, dy = head.y - neck.y;
                    seen.Clear();
                    dist.Clear();
                    bool valid = true;
                    int near = 0, step = 0;
                    int cx = head.x + dx, cy = head.y + dy;
                    while (cx >= 0 && cy >= 0 && cx < w && cy < h)
                    {
                        step++;
                        int ow = owner[cx, cy];
                        if (ow == i + 1) { valid = false; break; }
                        if (ow > 0 && !seen.Contains(ow - 1))
                        {
                            if (seen.Count == 0) near = step;
                            seen.Add(ow - 1);
                            dist.Add(step);
                        }
                        cx += dx;
                        cy += dy;
                    }
                    p.Valid[o] = valid;
                    p.Deps[o] = seen.ToArray();
                    p.DepDist[o] = dist.ToArray();
                    p.NearDist[o] = near;
                }
            }
        }

        // ── 3. Orientation search ──────────────────────────────────────────────────
        private struct Eval
        {
            public int Stuck, Free0, Layers, Excess;
            public double Deception;
        }

        [ThreadStatic] private static int[] _layerOf;

        private static Eval Evaluate(List<PathInfo> paths, int[] orient, int[] indeg, List<int>[] rev, Queue<int> q, int cap = 6, int target = 1)
        {
            int n = paths.Count;
            if (_layerOf == null || _layerOf.Length < n) _layerOf = new int[Math.Max(n, 64)];
            var layerOf = _layerOf;
            for (int i = 0; i < n; i++)
            {
                rev[i].Clear();
                indeg[i] = 0;
                layerOf[i] = -1;
            }
            for (int i = 0; i < n; i++)
            {
                var deps = paths[i].Deps[orient[i]];
                indeg[i] = deps.Length;
                foreach (int j in deps) rev[j].Add(i);
            }
            var e = new Eval();
            q.Clear();
            for (int i = 0; i < n; i++) if (indeg[i] == 0) q.Enqueue(i);
            e.Free0 = q.Count;
            int done = 0;
            while (q.Count > 0)
            {
                int layerSize = q.Count;
                if (layerSize > target) e.Excess += layerSize - target;
                for (int s = 0; s < layerSize; s++)
                {
                    int j = q.Dequeue();
                    layerOf[j] = e.Layers;
                    done++;
                    foreach (int i in rev[j]) if (--indeg[i] == 0) q.Enqueue(i);
                }
                e.Layers++;
            }
            e.Stuck = n - done;

            // Hidden-blocker distance: for each blocked arrow, how far from its head is the blocker that
            // leaves LAST? Once the nearer blockers are gone the arrow looks free over that whole gap.
            double decep = 0;
            for (int i = 0; i < n; i++)
            {
                var deps = paths[i].Deps[orient[i]];
                if (deps.Length == 0) continue;
                var dd = paths[i].DepDist[orient[i]];
                int lastK = 0;
                for (int k = 1; k < deps.Length; k++)
                    if (layerOf[deps[k]] > layerOf[deps[lastK]]) lastK = k;
                decep += Math.Min(cap, dd[lastK] - 1);
            }
            e.Deception = decep / Math.Max(1, n);
            return e;
        }

        private static double Cost(Eval e, DenseLevelSpec spec)
        {
            double c = e.Stuck * 1000.0;
            if (spec.TargetFree <= 0)
            {
                // Tutorial: roughly half the arrows free so the very first boards still teach blocking.
                c += Math.Abs(e.Free0 * 2 - TutorialSize) * 1.0;
                c -= Math.Min(e.Layers, 3) * 1.0;
                return c;
            }
            c += Math.Max(0, e.Free0 - spec.TargetFree) * 12.0;
            c -= e.Layers * 3.0;
            // Average cells between a blocked head and its first blocker (capped at 6 per arrow):
            // high values mean arrows that look free at a glance but are not.
            c -= e.Deception * spec.Deception * 8.0;
            c += e.Excess * spec.LayerPressure;
            return c;
        }

        [ThreadStatic] private static int TutorialSize;
        [ThreadStatic] public static string LastStats;

        private static int[] Orient(List<PathInfo> paths, DenseLevelSpec spec, Random rng, out List<int> stuck, int[] init = null)
        {
            stuck = null;
            int n = paths.Count;
            TutorialSize = n;
            for (int i = 0; i < n; i++)
                if (!paths[i].Valid[0] && !paths[i].Valid[1]) return null; // unremovable coil; re-pack

            var orient = new int[n];
            for (int i = 0; i < n; i++)
                orient[i] = !paths[i].Valid[0] ? 1 : !paths[i].Valid[1] ? 0 : (init != null && i < init.Length ? init[i] : rng.Next(2));

            var indeg = new int[n];
            var rev = new List<int>[n];
            for (int i = 0; i < n; i++) rev[i] = new List<int>(4);
            var q = new Queue<int>(n);

            int cap = Math.Max(3, spec.DeceptionCap), tgt = Math.Max(1, spec.TargetFree);
            var cur = Evaluate(paths, orient, indeg, rev, q, cap, tgt);
            double curCost = Cost(cur, spec);
            int[] best = (int[])orient.Clone();
            double bestCost = curCost;

            int iterations = (int)(Math.Min(9000, 250 + n * 60) * Math.Max(0.25, spec.SearchEffort));
            double temp = 6.0;
            for (int it = 0; it < iterations; it++)
            {
                int i = rng.Next(n);
                if (!paths[i].Valid[1 - orient[i]]) continue;
                orient[i] ^= 1;
                var e = Evaluate(paths, orient, indeg, rev, q, cap, tgt);
                double c = Cost(e, spec);
                double delta = c - curCost;
                if (delta <= 0 || rng.NextDouble() < Math.Exp(-delta / Math.Max(0.05, temp)))
                {
                    curCost = c;
                    if (c < bestCost)
                    {
                        bestCost = c;
                        Array.Copy(orient, best, n);
                    }
                }
                else
                {
                    orient[i] ^= 1;
                }
                temp *= 0.9993;
            }

            var final = Evaluate(paths, best, indeg, rev, q, cap, tgt);
            if (final.Stuck == 0) return best;
            stuck = new List<int>();
            for (int i = 0; i < n; i++) if (indeg[i] > 0) stuck.Add(i);
            return null;
        }

        // ── 4. Output ──────────────────────────────────────────────────────────────
        // ── 3b. Seals ──────────────────────────────────────────────────────────────
        /// <summary>
        /// Picks (lock, key) pairs: an early, easy-looking arrow is sealed until a deep arrow elsewhere
        /// on the board leaves. This forces backward planning ("how do I free the key?") and lengthens
        /// the dependency chain without hiding anything. Every pair keeps the graph acyclic.
        /// </summary>
        private static List<(int lockI, int keyI)> PlaceSeals(List<PathInfo> paths, int[] orient, int count, Random rng)
        {
            int n = paths.Count;
            var extra = new List<int>[n];
            for (int i = 0; i < n; i++) extra[i] = new List<int>(1);
            var layer = LayersWith(paths, orient, extra);
            if (layer == null) return null;
            int maxLayer = 0;
            for (int i = 0; i < n; i++) maxLayer = Math.Max(maxLayer, layer[i]);
            var used = new HashSet<int>();
            var result = new List<(int, int)>();
            for (int s = 0; s < count; s++)
            {
                for (int attempt = 0; attempt < 400; attempt++)
                {
                    int L = rng.Next(n), K = rng.Next(n);
                    if (L == K || used.Contains(L) || used.Contains(K)) continue;
                    if (paths[L].Cells.Count < 3 || paths[K].Cells.Count < 3) continue;
                    if (layer[L] > Math.Max(1, maxLayer * 0.3)) continue;
                    if (layer[K] < layer[L] + Math.Max(2, maxLayer * 0.3)) continue;
                    var tl = Tail(paths[L], orient[L]);
                    var tk = Tail(paths[K], orient[K]);
                    if (Math.Abs(tl.x - tk.x) + Math.Abs(tl.y - tk.y) < 5) continue;
                    extra[L].Add(K);
                    var nl = LayersWith(paths, orient, extra);
                    if (nl == null)
                    {
                        extra[L].Remove(K);
                        continue;
                    }
                    layer = nl;
                    used.Add(L);
                    used.Add(K);
                    result.Add((L, K));
                    break;
                }
            }
            return result;
        }

        private static (int x, int y) Tail(PathInfo p, int o) => o == 0 ? p.Cells[0] : p.Cells[p.Cells.Count - 1];

        /// <summary>Peel layer of every arrow including seal edges, or null if that creates a cycle.</summary>
        private static int[] LayersWith(List<PathInfo> paths, int[] orient, List<int>[] extra)
        {
            int n = paths.Count;
            var indeg = new int[n];
            var rev = new List<int>[n];
            for (int i = 0; i < n; i++) rev[i] = new List<int>(4);
            for (int i = 0; i < n; i++)
            {
                foreach (int j in paths[i].Deps[orient[i]]) { indeg[i]++; rev[j].Add(i); }
                foreach (int j in extra[i]) { indeg[i]++; rev[j].Add(i); }
            }
            var layer = new int[n];
            var q = new Queue<int>();
            for (int i = 0; i < n; i++) if (indeg[i] == 0) q.Enqueue(i);
            int done = 0, depth = 0;
            while (q.Count > 0)
            {
                int size = q.Count;
                for (int k = 0; k < size; k++)
                {
                    int j = q.Dequeue();
                    layer[j] = depth;
                    done++;
                    foreach (int i in rev[j]) if (--indeg[i] == 0) q.Enqueue(i);
                }
                depth++;
            }
            return done == n ? layer : null;
        }

        private static LevelDefinition BuildDefinition(List<PathInfo> paths, int[] orient, DenseLevelSpec spec, Random rng, int[,] owner, List<(int lockI, int keyI)> seals = null)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            foreach (var p in paths)
                foreach (var c in p.Cells)
                {
                    minX = Math.Min(minX, c.x);
                    minY = Math.Min(minY, c.y);
                    maxX = Math.Max(maxX, c.x);
                    maxY = Math.Max(maxY, c.y);
                }

            var def = new LevelDefinition
            {
                id = spec.Id,
                chapter = spec.Chapter,
                width = Math.Max(2, maxX - minX + 1),
                height = Math.Max(2, maxY - minY + 1),
                silhouette = spec.Shape
            };
            foreach (var p in paths)
                foreach (var c in p.Cells)
                    def.boardMask.Add(new GridPointDto(c.x - minX, c.y - minY));

            int n = paths.Count;
            var ids = new int[n];
            for (int i = 0; i < n; i++) ids[i] = i + 1;
            for (int i = n - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (ids[i], ids[j]) = (ids[j], ids[i]);
            }

            var colors = AssignColors(paths, owner, spec.PaletteSize, rng);
            var defs = new ArrowPathDefinition[n];
            for (int i = 0; i < n; i++)
            {
                var cells = paths[i].Cells;
                var a = new ArrowPathDefinition { id = ids[i], colorId = colors[i] };
                if (orient[i] == 0)
                    for (int k = 0; k < cells.Count; k++) a.points.Add(new GridPointDto(cells[k].x - minX, cells[k].y - minY));
                else
                    for (int k = cells.Count - 1; k >= 0; k--) a.points.Add(new GridPointDto(cells[k].x - minX, cells[k].y - minY));
                defs[ids[i] - 1] = a;
            }
            if (seals != null)
            {
                for (int k = 0; k < seals.Count; k++)
                {
                    string tag = "s" + (k + 1);
                    defs[ids[seals[k].lockI] - 1].lockTag = tag;
                    defs[ids[seals[k].keyI] - 1].keyId = tag;
                }
            }
            def.paths.AddRange(defs);
            return def;
        }

        private static int[] AssignColors(List<PathInfo> paths, int[,] owner, int paletteSize, Random rng)
        {
            int w = owner.GetLength(0), h = owner.GetLength(1);
            int n = paths.Count;
            var colors = new int[n];
            for (int i = 0; i < n; i++) colors[i] = -1;
            var used = new bool[Math.Max(1, paletteSize)];
            for (int i = 0; i < n; i++)
            {
                Array.Clear(used, 0, used.Length);
                foreach (var c in paths[i].Cells)
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = c.x + Dx[k], ny = c.y + Dy[k];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int o = owner[nx, ny] - 1;
                        if (o < 0 || o == i || colors[o] < 0) continue;
                        used[colors[o]] = true;
                    }
                int start = rng.Next(used.Length);
                colors[i] = start;
                for (int k = 0; k < used.Length; k++)
                {
                    int cand = (start + k) % used.Length;
                    if (!used[cand]) { colors[i] = cand; break; }
                }
            }
            return colors;
        }
    }
}
