using System;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Core.Solver;

namespace ArrowPuzzle.Core.Generation
{
    public readonly struct DifficultyMetrics
    {
        public readonly float Score;
        public readonly int ValidFirstMoves;
        public readonly int DeadlockFirstMoves;
        public readonly int DependencyWaves;
        public readonly int TotalTurns;

        public DifficultyMetrics(
            float score,
            int validFirstMoves,
            int deadlockFirstMoves,
            int dependencyWaves,
            int totalTurns)
        {
            Score = score;
            ValidFirstMoves = validFirstMoves;
            DeadlockFirstMoves = deadlockFirstMoves;
            DependencyWaves = dependencyWaves;
            TotalTurns = totalTurns;
        }
    }

    public static class DifficultyAnalyzer
    {
        public static DifficultyMetrics Analyze(LevelDefinition level, SolveResult solve, bool checkDeadlocks = false)
        {
            if (level == null || solve == null || !solve.IsSolvable)
            {
                return new DifficultyMetrics(0f, 0, 0, 0, 0);
            }

            var initialState = GridState.FromDefinition(level);
            int pathCount = initialState.Arrows.Count;
            int totalTurns = 0;
            int totalCells = 0;

            foreach (var arrow in initialState.Arrows.Values)
            {
                totalTurns += arrow.TurnCount;
                totalCells += arrow.Points.Count;
            }

            int waves = ComputeDependencyWaves(initialState);

            int deadlockFirstMoves = 0;
            if (checkDeadlocks && solve.ValidFirstMoves > 1)
            {
                foreach (var arrow in initialState.Arrows.Values)
                {
                    var eval = PathTracer.EvaluateMove(initialState, arrow.Id);
                    if (!eval.IsValid) continue;

                    var branch = initialState.Clone();
                    PathTracer.ExecuteMove(branch, arrow.Id);
                    if (!PuzzleSolver.Solve(branch, maxStates: 64).IsSolvable)
                    {
                        deadlockFirstMoves++;
                    }
                }
            }

            float avgTurns = pathCount > 0 ? (float)totalTurns / pathCount : 0f;
            float score = (pathCount * 3.0f) +
                          (waves * 5.0f) +
                          (totalTurns * 1.4f) +
                          (avgTurns * 2.5f) +
                          (totalCells * 0.25f) -
                          (solve.ValidFirstMoves * 0.9f);

            return new DifficultyMetrics(
                Math.Max(5f, score),
                solve.ValidFirstMoves,
                deadlockFirstMoves,
                waves,
                totalTurns);
        }

        public static int ComputeDependencyWaves(GridState initialState)
        {
            var sim = initialState.Clone();
            int waves = 0;
            var removable = new List<int>(sim.Arrows.Count);

            while (!sim.IsComplete && waves < 100)
            {
                removable.Clear();
                foreach (var arrow in sim.Arrows.Values)
                {
                    if (PathTracer.EvaluateMove(sim, arrow.Id).IsValid)
                    {
                        removable.Add(arrow.Id);
                    }
                }

                if (removable.Count == 0)
                {
                    break;
                }

                foreach (int id in removable)
                {
                    PathTracer.ExecuteMove(sim, id);
                }

                waves++;
            }

            return waves;
        }
    }
}
