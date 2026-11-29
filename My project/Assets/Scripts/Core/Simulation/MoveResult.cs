using System.Collections.Generic;
using ArrowPuzzle.Core.Model;

namespace ArrowPuzzle.Core.Simulation
{
    public enum BlockReason
    {
        None = 0,
        ArrowNotFound = 1,
        LockedByKey = 2,
        BlockedByArrow = 3,
        BlockedByBlocker = 4,
        InfiniteLoop = 5,
        InvalidPortal = 6
    }

    public readonly struct PathStep
    {
        public readonly CellCoord Coord;
        public readonly Direction Direction;
        public readonly bool IsWarp;

        public PathStep(CellCoord coord, Direction direction, bool isWarp = false)
        {
            Coord = coord;
            Direction = direction;
            IsWarp = isWarp;
        }
    }

    /// <summary>
    /// Result of evaluating or executing an arrow move on a GridState.
    /// </summary>
    public sealed class MoveResult
    {
        public bool IsValid { get; }
        public int ArrowId { get; }
        public BlockReason Reason { get; }
        public CellCoord? BlockedAt { get; }
        public IReadOnlyList<PathStep> Steps { get; }
        public IReadOnlyList<CellCoord> CollapsedBridges { get; }
        public string UnlockedKeyId { get; }

        private MoveResult(
            bool isValid,
            int arrowId,
            BlockReason reason,
            CellCoord? blockedAt,
            IReadOnlyList<PathStep> steps,
            IReadOnlyList<CellCoord> collapsedBridges,
            string unlockedKeyId)
        {
            IsValid = isValid;
            ArrowId = arrowId;
            Reason = reason;
            BlockedAt = blockedAt;
            Steps = steps;
            CollapsedBridges = collapsedBridges;
            UnlockedKeyId = unlockedKeyId;
        }

        public static MoveResult Valid(
            int arrowId,
            IReadOnlyList<PathStep> steps,
            IReadOnlyList<CellCoord> collapsedBridges,
            string unlockedKeyId) =>
            new MoveResult(true, arrowId, BlockReason.None, null, steps, collapsedBridges, unlockedKeyId);

        public static MoveResult Blocked(
            int arrowId,
            BlockReason reason,
            CellCoord? blockedAt = null) =>
            new MoveResult(false, arrowId, reason, blockedAt, System.Array.Empty<PathStep>(), System.Array.Empty<CellCoord>(), string.Empty);
    }
}
