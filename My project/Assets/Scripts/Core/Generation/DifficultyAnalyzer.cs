using System;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;

namespace ArrowPuzzle.Core.Generation
{
    public static class DifficultyAnalyzer
    {
        public static float ComputeScore(LevelDefinition level, SolveResult solve)
        {
            if (level == null || solve == null || !solve.IsSolvable) return 0f;

            int arrows = 0;
            int blockers = 0;
            int turns = 0;
            int locks = 0;
            int bridges = 0;
            int portals = 0;

            foreach (var cell in level.cells)
            {
                if (string.Equals(cell.type, "Arrow", StringComparison.OrdinalIgnoreCase))
                {
                    arrows++;
                    if (!string.IsNullOrEmpty(cell.lockTag)) locks++;
                }
                else if (string.Equals(cell.type, "Blocker", StringComparison.OrdinalIgnoreCase)) blockers++;
                else if (string.Equals(cell.type, "TurnCW", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(cell.type, "TurnCCW", StringComparison.OrdinalIgnoreCase)) turns++;
                else if (string.Equals(cell.type, "FragileBridge", StringComparison.OrdinalIgnoreCase)) bridges++;
                else if (string.Equals(cell.type, "Portal", StringComparison.OrdinalIgnoreCase)) portals++;
            }

            float bottleNeckFactor = 14f / Math.Max(1, solve.ValidFirstMoves);
            float mechanicWeight = blockers * 1.4f + turns * 3.0f + locks * 4.0f + bridges * 4.5f + (portals * 0.5f) * 5.0f;
            float boardArea = level.width * level.height * 0.30f;

            return (arrows * 2.2f) + boardArea + bottleNeckFactor + mechanicWeight;
        }
    }
}
