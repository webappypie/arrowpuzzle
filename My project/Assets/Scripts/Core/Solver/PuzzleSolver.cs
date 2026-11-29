using System;
using System.Collections.Generic;
using System.Text;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;

namespace ArrowPuzzle.Core.Solver
{
    public sealed class SolveResult
    {
        public bool IsSolvable { get; }
        public IReadOnlyList<int> SolutionArrowIds { get; }
        public int OptimalMoves => SolutionArrowIds.Count;
        public int StatesExplored { get; }
        public int ValidFirstMoves { get; }
        public float AverageBranchingFactor { get; }

        public SolveResult(
            bool isSolvable,
            IReadOnlyList<int> solutionArrowIds,
            int statesExplored,
            int validFirstMoves,
            float averageBranchingFactor)
        {
            IsSolvable = isSolvable;
            SolutionArrowIds = solutionArrowIds;
            StatesExplored = statesExplored;
            ValidFirstMoves = validFirstMoves;
            AverageBranchingFactor = averageBranchingFactor;
        }
    }

    /// <summary>
    /// Exact BFS puzzle solver with state deduplication.
    /// Guarantees finding a minimum-move solution if one exists within the state budget.
    /// </summary>
    public static class PuzzleSolver
    {
        private readonly struct SearchNode
        {
            public readonly GridState State;
            public readonly int ParentIndex;
            public readonly int MoveArrowId;

            public SearchNode(GridState state, int parentIndex, int moveArrowId)
            {
                State = state;
                ParentIndex = parentIndex;
                MoveArrowId = moveArrowId;
            }
        }

        public static SolveResult Solve(LevelDefinition definition, int maxStates = 50000)
        {
            return Solve(GridState.FromDefinition(definition), maxStates);
        }

        public static SolveResult Solve(GridState initialState, int maxStates = 50000)
        {
            if (initialState == null) throw new ArgumentNullException(nameof(initialState));

            if (initialState.IsComplete)
            {
                return new SolveResult(true, Array.Empty<int>(), 1, 0, 0f);
            }

            var nodes = new List<SearchNode>(256);
            var queue = new Queue<int>();
            var visited = new HashSet<string>(StringComparer.Ordinal);

            var rootCopy = initialState.Clone();
            nodes.Add(new SearchNode(rootCopy, -1, 0));
            queue.Enqueue(0);
            visited.Add(ComputeStateKey(rootCopy));

            int statesExplored = 0;
            int validFirstMoves = 0;
            int totalBranches = 0;
            int branchSamples = 0;

            var sortedIds = new List<int>(32);

            while (queue.Count > 0 && statesExplored < maxStates)
            {
                int currentIdx = queue.Dequeue();
                var currentState = nodes[currentIdx].State;
                statesExplored++;

                sortedIds.Clear();
                foreach (var id in currentState.Arrows.Keys)
                {
                    sortedIds.Add(id);
                }
                sortedIds.Sort();

                int validFromCurrent = 0;

                foreach (int arrowId in sortedIds)
                {
                    var eval = PathTracer.EvaluateMove(currentState, arrowId);
                    if (!eval.IsValid)
                    {
                        continue;
                    }

                    validFromCurrent++;
                    var nextState = currentState.Clone();
                    PathTracer.ExecuteMove(nextState, arrowId);

                    if (nextState.IsComplete)
                    {
                        if (currentIdx == 0)
                        {
                            validFirstMoves++;
                        }

                        var path = ReconstructPath(nodes, currentIdx, arrowId);
                        float avgBranch = branchSamples > 0 ? (float)totalBranches / branchSamples : validFirstMoves;
                        return new SolveResult(true, path, statesExplored, Math.Max(validFirstMoves, 1), avgBranch);
                    }

                    string key = ComputeStateKey(nextState);
                    if (visited.Add(key))
                    {
                        int nextIdx = nodes.Count;
                        nodes.Add(new SearchNode(nextState, currentIdx, arrowId));
                        queue.Enqueue(nextIdx);
                    }
                }

                if (currentIdx == 0)
                {
                    validFirstMoves = validFromCurrent;
                }

                totalBranches += validFromCurrent;
                branchSamples++;
            }

            float avgFailBranch = branchSamples > 0 ? (float)totalBranches / branchSamples : 0f;
            return new SolveResult(false, Array.Empty<int>(), statesExplored, validFirstMoves, avgFailBranch);
        }

        private static IReadOnlyList<int> ReconstructPath(List<SearchNode> nodes, int parentIdx, int lastArrowId)
        {
            var reversed = new List<int> { lastArrowId };
            int idx = parentIdx;
            while (idx > 0)
            {
                reversed.Add(nodes[idx].MoveArrowId);
                idx = nodes[idx].ParentIndex;
            }
            reversed.Reverse();
            return reversed;
        }

        /// <summary>
        /// Compact canonical key of remaining arrows and collapsed bridges for BFS deduplication.
        /// </summary>
        private static string ComputeStateKey(GridState state)
        {
            var sb = new StringBuilder(64);
            // Remaining arrow IDs (sorted) uniquely identify arrows & unlocked keys
            var arrowIds = new List<int>(state.Arrows.Count);
            foreach (int id in state.Arrows.Keys)
            {
                arrowIds.Add(id);
            }
            arrowIds.Sort();
            for (int i = 0; i < arrowIds.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(arrowIds[i]);
            }

            // Include collapsed bridges (any tile that was FragileBridge and became Blocker)
            sb.Append('|');
            var collapsed = new List<int>();
            foreach (var tile in state.Tiles.Values)
            {
                if (tile.Type == MechanicType.Blocker)
                {
                    collapsed.Add(tile.Coord.Y * state.Width + tile.Coord.X);
                }
            }
            collapsed.Sort();
            for (int i = 0; i < collapsed.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(collapsed[i]);
            }

            return sb.ToString();
        }
    }
}
