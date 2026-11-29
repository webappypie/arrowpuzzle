using System.Collections.Generic;
using ArrowPuzzle.Core.Model;

namespace ArrowPuzzle.Core.Simulation
{
    /// <summary>
    /// Deterministic step-by-step raycaster and rule evaluator for arrow exit moves.
    /// </summary>
    public static class PathTracer
    {
        public static MoveResult EvaluateMove(GridState state, int arrowId)
        {
            if (!state.TryGetArrow(arrowId, out var arrow))
            {
                return MoveResult.Blocked(arrowId, BlockReason.ArrowNotFound);
            }

            if (state.IsArrowLocked(arrow))
            {
                return MoveResult.Blocked(arrowId, BlockReason.LockedByKey, arrow.Coord);
            }

            var steps = new List<PathStep>(state.Width + state.Height);
            var collapsedBridges = new List<CellCoord>();
            var visited = new HashSet<(CellCoord, Direction)>();

            var currentCoord = arrow.Coord;
            var currentDir = arrow.Direction;
            steps.Add(new PathStep(currentCoord, currentDir));
            visited.Add((currentCoord, currentDir));

            // Guard against any pathological loop beyond grid capacity * 4 directions
            int maxIterations = (state.Width * state.Height * 4) + 8;

            for (int iter = 0; iter < maxIterations; iter++)
            {
                var nextCoord = currentCoord.Step(currentDir);

                // 1. Exited board boundary -> Valid exit!
                if (!state.IsInBounds(nextCoord))
                {
                    steps.Add(new PathStep(nextCoord, currentDir));
                    return MoveResult.Valid(arrowId, steps, collapsedBridges, arrow.KeyId);
                }

                // 2. Cycle detection on (cell, direction)
                if (!visited.Add((nextCoord, currentDir)))
                {
                    return MoveResult.Blocked(arrowId, BlockReason.InfiniteLoop, nextCoord);
                }

                // 3. Arrow occupancy check (ignore the moving arrow's own vacated origin cell)
                if (state.TryGetArrowAt(nextCoord, out var blockingArrow) && blockingArrow.Id != arrowId)
                {
                    return MoveResult.Blocked(arrowId, BlockReason.BlockedByArrow, nextCoord);
                }

                // 4. Static/stateful tile mechanic check
                if (state.TryGetTileAt(nextCoord, out var tile))
                {
                    switch (tile.Type)
                    {
                        case MechanicType.Blocker:
                            return MoveResult.Blocked(arrowId, BlockReason.BlockedByBlocker, nextCoord);

                        case MechanicType.TurnCW:
                            currentCoord = nextCoord;
                            currentDir = currentDir.RotateCW();
                            steps.Add(new PathStep(currentCoord, currentDir));
                            continue;

                        case MechanicType.TurnCCW:
                            currentCoord = nextCoord;
                            currentDir = currentDir.RotateCCW();
                            steps.Add(new PathStep(currentCoord, currentDir));
                            continue;

                        case MechanicType.FragileBridge:
                            collapsedBridges.Add(nextCoord);
                            currentCoord = nextCoord;
                            steps.Add(new PathStep(currentCoord, currentDir));
                            continue;

                        case MechanicType.Portal:
                            steps.Add(new PathStep(nextCoord, currentDir));
                            if (!state.TryGetPortalPartner(nextCoord, tile.PortalPairId, out var partner))
                            {
                                return MoveResult.Blocked(arrowId, BlockReason.InvalidPortal, nextCoord);
                            }

                            if (state.TryGetArrowAt(partner, out _))
                            {
                                return MoveResult.Blocked(arrowId, BlockReason.BlockedByArrow, partner);
                            }

                            if (!visited.Add((partner, currentDir)))
                            {
                                return MoveResult.Blocked(arrowId, BlockReason.InfiniteLoop, partner);
                            }

                            currentCoord = partner;
                            steps.Add(new PathStep(currentCoord, currentDir, isWarp: true));
                            continue;
                    }
                }

                // 5. Empty cell
                currentCoord = nextCoord;
                steps.Add(new PathStep(currentCoord, currentDir));
            }

            return MoveResult.Blocked(arrowId, BlockReason.InfiniteLoop, currentCoord);
        }

        /// <summary>
        /// Evaluates and, if valid, mutates the given GridState in-place.
        /// </summary>
        public static MoveResult ExecuteMove(GridState state, int arrowId)
        {
            var result = EvaluateMove(state, arrowId);
            if (!result.IsValid)
            {
                return result;
            }

            foreach (var bridgeCoord in result.CollapsedBridges)
            {
                if (state.TryGetTileAt(bridgeCoord, out var tile))
                {
                    tile.CollapseBridge();
                }
            }

            state.RemoveArrow(arrowId);
            state.MovesCount++;
            return result;
        }
    }
}
