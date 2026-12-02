using System;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;

namespace ArrowPuzzle.Core.Simulation
{
    /// <summary>
    /// Stateful gameplay session controller with full Undo/Restart support.
    /// Independent of UnityEngine; UI and Presentation subscribe to its state.
    /// </summary>
    public sealed class GameSession
    {
        private readonly GridState _initialState;
        private readonly Stack<GridState> _undoStack = new Stack<GridState>();

        public LevelDefinition Definition { get; }
        public GridState CurrentState { get; private set; }
        public bool CanUndo => _undoStack.Count > 0;
        public int UndoCount => _undoStack.Count;
        public bool IsComplete => CurrentState.IsComplete;

        public GameSession(LevelDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            _initialState = GridState.FromDefinition(definition);
            CurrentState = _initialState.Clone();
        }

        public MoveResult TryMove(int arrowId)
        {
            var snapshot = CurrentState.Clone();
            var result = PathTracer.ExecuteMove(CurrentState, arrowId);
            if (result.IsValid)
            {
                _undoStack.Push(snapshot);
            }
            return result;
        }

        public bool Undo()
        {
            if (_undoStack.Count == 0)
            {
                return false;
            }

            CurrentState = _undoStack.Pop();
            return true;
        }

        public void Restart()
        {
            _undoStack.Clear();
            CurrentState = _initialState.Clone();
        }
    }
}
