using System;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;

namespace ArrowPuzzle.Core.Simulation
{
    /// <summary>
    /// Deterministic exit-ray evaluator for continuous multi-cell arrow paths.
    /// An arrow path can safely exit when the ray from its head along its exit direction
    /// is completely clear of any arrow path cells (other arrows or self-blocking) and blockers.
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
                return MoveResult.Blocked(arrowId, BlockReason.LockedByKey, arrow.Head);
            }

            var steps = new List<PathStep>(state.Width + state.Height);
            var collapsedBridges = new List<CellCoord>();
            var triggeredSwitches = new List<string>();
            var visited = new HashSet<(CellCoord, Direction)>();

            var currentCoord = arrow.Head;
            var currentDir = arrow.Direction;
            steps.Add(new PathStep(currentCoord, currentDir));
            visited.Add((currentCoord, currentDir));

            int maxIterations = (state.Width * state.Height * 4) + 8;

            for (int iter = 0; iter < maxIterations; iter++)
            {
                var nextCoord = currentCoord.Step(currentDir);

                // 1. Exited board bounding box -> Valid exit!
                if (!state.IsInBounds(nextCoord))
                {
                    steps.Add(new PathStep(nextCoord, currentDir));
                    return MoveResult.Valid(arrowId, steps, collapsedBridges, arrow.KeyId, triggeredSwitches);
                }

                // 2. Cycle detection
                if (!visited.Add((nextCoord, currentDir)))
                {
                    return MoveResult.Blocked(arrowId, BlockReason.InfiniteLoop, nextCoord);
                }

                // 3. Path occupancy check (blocks against other arrows AND own body if wrapped in front)
                if (state.TryGetArrowAt(nextCoord, out _))
                {
                    return MoveResult.Blocked(arrowId, BlockReason.BlockedByArrow, nextCoord);
                }

                // 4. Optional static/stateful tile mechanic check
                if (state.TryGetTileAt(nextCoord, out var tile))
                {
                    switch (tile.Type)
                    {
                        case MechanicType.Blocker:
                            return MoveResult.Blocked(arrowId, BlockReason.BlockedByBlocker, nextCoord);

                        case MechanicType.GateClosed:
                            return MoveResult.Blocked(arrowId, BlockReason.BlockedByGate, nextCoord);

                        case MechanicType.GateOpen:
                            currentCoord = nextCoord;
                            steps.Add(new PathStep(currentCoord, currentDir));
                            continue;

                        case MechanicType.Switch:
                            if (!string.IsNullOrEmpty(tile.GroupTag))
                            {
                                triggeredSwitches.Add(tile.GroupTag);
                            }
                            currentCoord = nextCoord;
                            steps.Add(new PathStep(currentCoord, currentDir));
                            continue;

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

            var toggledGates = new List<CellCoord>();
            if (result.TriggeredSwitches.Count > 0)
            {
                foreach (string switchTag in result.TriggeredSwitches)
                {
                    foreach (var tile in state.Tiles.Values)
                    {
                        if ((tile.Type == MechanicType.GateClosed || tile.Type == MechanicType.GateOpen) &&
                            string.Equals(tile.GroupTag, switchTag, StringComparison.Ordinal))
                        {
                            tile.ToggleGate();
                            toggledGates.Add(tile.Coord);
                        }
                    }
                }
            }

            state.RemoveArrow(arrowId);
            state.MovesCount++;

            if (toggledGates.Count == 0)
            {
                return result;
            }

            return MoveResult.Valid(
                result.ArrowId,
                result.Steps,
                result.CollapsedBridges,
                result.UnlockedKeyId,
                result.TriggeredSwitches,
                toggledGates);
        }
    }
}
