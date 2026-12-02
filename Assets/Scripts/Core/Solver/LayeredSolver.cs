using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;

namespace ArrowPuzzle.Core.Solver
{
    /// <summary>
    /// Structural analysis of a pure arrow board (no special tiles).
    /// Because removing an arrow can only ever clear cells, the game is monotone:
    /// any arrow that is free stays free, so a greedy layered peel is a complete solver
    /// and a deadlock can only exist in the initial layout. Each "layer" is the set of
    /// arrows that become free together; the layer count is the board's dependency depth.
    /// </summary>
    public sealed class BoardAnalysis
    {
        public bool Solvable;
        public int ArrowCount;
        public int Layers;
        public int InitialFree;
        public int LongestChain;
        public float AverageLength;
        public float AverageTurns;
        public float Difficulty;
        public readonly List<int> SolutionOrder = new List<int>();
        public readonly List<List<int>> LayerSets = new List<List<int>>();
    }

    public static class LayeredSolver
    {
        public static bool IsPure(GridState state) => state.Tiles.Count == 0;

        public static bool IsFree(GridState state, ArrowEntity arrow)
        {
            if (state.IsArrowLocked(arrow)) return false;
            return TryFindBlocker(state, arrow, out _, out _) == false;
        }

        /// <summary>
        /// Walks the exit ray from the arrow head. Returns true and the first blocking arrow id
        /// (and cell) when blocked; false when the ray reaches the board edge.
        /// </summary>
        public static bool TryFindBlocker(GridState state, ArrowEntity arrow, out int blockerId, out CellCoord blockedAt)
        {
            var c = arrow.Head;
            var d = arrow.Direction;
            while (true)
            {
                c = c.Step(d);
                if (!state.IsInBounds(c))
                {
                    blockerId = 0;
                    blockedAt = default;
                    return false;
                }

                if (state.TryGetArrowAt(c, out var other))
                {
                    blockerId = other.Id;
                    blockedAt = c;
                    return true;
                }
            }
        }

        public static BoardAnalysis Analyze(GridState source)
        {
            var result = new BoardAnalysis();
            var state = source.Clone();
            result.ArrowCount = state.Arrows.Count;

            float lenSum = 0, turnSum = 0;
            foreach (var a in state.Arrows.Values)
            {
                lenSum += a.Points.Count;
                turnSum += a.TurnCount;
            }
            if (result.ArrowCount > 0)
            {
                result.AverageLength = lenSum / result.ArrowCount;
                result.AverageTurns = turnSum / result.ArrowCount;
            }

            if (!IsPure(state))
            {
                var solved = PuzzleSolver.Solve(state);
                result.Solvable = solved.IsSolvable;
                if (solved.IsSolvable) result.SolutionOrder.AddRange(solved.SolutionArrowIds);
                result.Layers = result.SolutionOrder.Count;
                result.InitialFree = solved.ValidFirstMoves;
                result.Difficulty = ComputeDifficulty(result);
                return result;
            }

            var free = new List<int>();
            bool first = true;
            while (state.Arrows.Count > 0)
            {
                free.Clear();
                foreach (var a in state.Arrows.Values)
                {
                    // Seals: a locked arrow waits for its key arrow to leave (still monotone).
                    if (!state.IsArrowLocked(a) && !TryFindBlocker(state, a, out _, out _)) free.Add(a.Id);
                }

                if (first)
                {
                    result.InitialFree = free.Count;
                    first = false;
                }

                if (free.Count == 0)
                {
                    result.Solvable = false;
                    result.Difficulty = ComputeDifficulty(result);
                    return result;
                }

                free.Sort();
                result.LayerSets.Add(new List<int>(free));
                foreach (int id in free)
                {
                    state.RemoveArrow(id);
                    result.SolutionOrder.Add(id);
                }
            }

            result.Solvable = true;
            result.Layers = result.LayerSets.Count;
            result.LongestChain = result.Layers;
            result.Difficulty = ComputeDifficulty(result);
            return result;
        }

        private static float ComputeDifficulty(BoardAnalysis a)
        {
            if (a.ArrowCount == 0) return 0f;
            float hiddenRatio = 1f - (float)a.InitialFree / a.ArrowCount;
            return a.Layers * 5.5f + a.ArrowCount * 0.32f + hiddenRatio * 22f + a.AverageTurns * 5f + a.AverageLength * 1.2f;
        }

        /// <summary>
        /// Picks the most useful free arrow: the one whose removal directly unblocks the most
        /// other arrows (ties broken by lowest id for determinism). Never suggests a blocked arrow.
        /// </summary>
        public static bool TryGetHint(GridState state, out int arrowId)
        {
            arrowId = 0;
            if (state.Arrows.Count == 0) return false;

            if (!IsPure(state))
            {
                return HintProvider.TryGetNextHint(state, out arrowId);
            }

            var unblockCount = new Dictionary<int, int>();
            var free = new List<int>();
            var keyHolders = new Dictionary<string, int>();
            foreach (var a in state.Arrows.Values)
                if (a.HasKey) keyHolders[a.KeyId] = a.Id;
            foreach (var a in state.Arrows.Values)
            {
                if (state.IsArrowLocked(a))
                {
                    // Releasing a key holder opens a seal: that counts as unblocking too.
                    if (keyHolders.TryGetValue(a.LockKeyId, out int holder))
                    {
                        unblockCount.TryGetValue(holder, out int k);
                        unblockCount[holder] = k + 2;
                    }
                    continue;
                }
                if (TryFindBlocker(state, a, out int blocker, out _))
                {
                    unblockCount.TryGetValue(blocker, out int n);
                    unblockCount[blocker] = n + 1;
                }
                else
                {
                    free.Add(a.Id);
                }
            }

            if (free.Count == 0) return false;
            free.Sort();
            int best = free[0], bestScore = -1;
            foreach (int id in free)
            {
                unblockCount.TryGetValue(id, out int s);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = id;
                }
            }

            arrowId = best;
            return true;
        }
    }
}
