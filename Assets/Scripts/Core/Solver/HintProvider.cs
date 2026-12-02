using ArrowPuzzle.Core.Model;

namespace ArrowPuzzle.Core.Solver
{
    /// <summary>
    /// Provides a solver-verified optimal next arrow ID from any live GridState.
    /// </summary>
    public static class HintProvider
    {
        public static bool TryGetNextHint(GridState currentState, out int arrowId)
        {
            var result = PuzzleSolver.Solve(currentState);
            if (result.IsSolvable && result.SolutionArrowIds.Count > 0)
            {
                arrowId = result.SolutionArrowIds[0];
                return true;
            }

            arrowId = 0;
            return false;
        }
    }
}
