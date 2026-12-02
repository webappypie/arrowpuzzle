using System.Collections.Generic;
using ArrowPuzzle.Core.Generation;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;
using UnityEditor;
using UnityEngine;

namespace ArrowPuzzle.Editor
{
    /// <summary>
    /// Interactive Unity EditorWindow for authoring and live-validating custom Arrow Escape levels.
    /// </summary>
    public sealed class LevelAuthoringWindow : EditorWindow
    {
        private int _gridSize = 5;
        private string _brushType = "Arrow";
        private Direction _brushDir = Direction.Right;
        private int _brushColor = 0;
        private string _brushTag = "";
        private string _brushLockTag = "";
        private readonly Dictionary<CellCoord, CellDefinition> _cells = new Dictionary<CellCoord, CellDefinition>();
        private string _validationStatus = "Place cells and click Validate.";

        [MenuItem("ArrowPuzzle/Level Authoring")]
        public static void ShowWindow()
        {
            GetWindow<LevelAuthoringWindow>("Arrow Level Author");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Level Authoring & Live Solver", EditorStyles.boldLabel);
            _gridSize = EditorGUILayout.IntSlider("Grid Size", _gridSize, 4, 8);
            _brushType = EditorGUILayout.TextField("Brush Type (Arrow/Blocker/TurnCW/TurnCCW/FragileBridge/Portal/Erase)", _brushType);
            _brushDir = (Direction)EditorGUILayout.EnumPopup("Arrow Direction", _brushDir);
            _brushColor = EditorGUILayout.IntSlider("Color ID", _brushColor, 0, 4);
            _brushTag = EditorGUILayout.TextField("Tag (Key / Portal)", _brushTag);
            _brushLockTag = EditorGUILayout.TextField("Lock Tag", _brushLockTag);

            EditorGUILayout.Space(8);

            for (int y = _gridSize - 1; y >= 0; y--)
            {
                EditorGUILayout.BeginHorizontal();
                for (int x = 0; x < _gridSize; x++)
                {
                    var coord = new CellCoord(x, y);
                    string label = _cells.TryGetValue(coord, out var c)
                        ? (c.type == "Arrow" ? c.dir.Substring(0, 1) : c.type.Substring(0, 2))
                        : ".";
                    if (GUILayout.Button(label, GUILayout.Width(38), GUILayout.Height(38)))
                    {
                        if (_brushType == "Erase") _cells.Remove(coord);
                        else
                        {
                            _cells[coord] = new CellDefinition
                            {
                                x = x,
                                y = y,
                                type = _brushType,
                                dir = _brushDir.ToString(),
                                colorId = _brushColor,
                                tag = _brushTag,
                                lockTag = _brushLockTag
                            };
                        }
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(8);
            if (GUILayout.Button("Validate with Solver"))
            {
                var def = new LevelDefinition { id = 999, chapter = 1, width = _gridSize, height = _gridSize };
                def.cells.AddRange(_cells.Values);
                if (!def.IsValidStructure(out string err))
                {
                    _validationStatus = $"INVALID: {err}";
                }
                else
                {
                    var solve = PuzzleSolver.Solve(def);
                    float score = DifficultyAnalyzer.Analyze(def, solve).Score;
                    _validationStatus = solve.IsSolvable
                        ? $"SOLVABLE! Par={solve.OptimalMoves}, FirstMoves={solve.ValidFirstMoves}, Score={score:F1}"
                        : "UNSOLVABLE (Deadlock / Cycle)";
                }
            }

            EditorGUILayout.HelpBox(_validationStatus, MessageType.Info);
        }
    }
}
