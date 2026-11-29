using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Core.Solver;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Phase 1 playable prototype controller. Renders a discrete GridState with procedural
    /// sprites and routes pointer/keyboard input to ArrowPuzzle.Core.GameSession.
    /// </summary>
    public sealed class PrototypeBoardController : MonoBehaviour
    {
        [Header("Board Layout")]
        [SerializeField] private float cellSpacing = 1.15f;
        [SerializeField] private float arrowScale = 0.92f;

        private GameSession _session;
        private Camera _mainCam;
        private readonly Dictionary<int, GameObject> _arrowObjects = new Dictionary<int, GameObject>();
        private readonly Dictionary<CellCoord, SpriteRenderer> _tileRenderers = new Dictionary<CellCoord, SpriteRenderer>();
        private Transform _boardRoot;

        private Sprite _roundedSquareSprite;
        private Sprite _arrowSprite;
        private int _sampleLevelIndex;
        private int? _hintedArrowId;
        private string _statusMessage = "Tap an arrow to exit. [Z] Undo  [R] Restart  [H] Hint  [N] Next";

        private static readonly Color BgColor = new Color(0.965f, 0.961f, 0.945f, 1f);
        private static readonly Color WellColor = new Color(0.902f, 0.890f, 0.855f, 1f);
        private static readonly Color TileColor = new Color(1f, 1f, 1f, 1f);
        private static readonly Color BlockerColor = new Color(0.24f, 0.27f, 0.33f, 1f);
        private static readonly Color BridgeColor = new Color(0.55f, 0.78f, 0.85f, 0.85f);
        private static readonly Color TurnColor = new Color(0.92f, 0.68f, 0.22f, 1f);
        private static readonly Color PortalColor = new Color(0.45f, 0.38f, 0.78f, 1f);

        private static readonly Color[] ArrowColors =
        {
            new Color(0.91f, 0.36f, 0.29f, 1f), // Coral Red
            new Color(0.12f, 0.54f, 0.55f, 1f), // Ocean Teal
            new Color(0.90f, 0.60f, 0.14f, 1f), // Amber Gold
            new Color(0.29f, 0.39f, 0.72f, 1f), // Indigo Slate
            new Color(0.18f, 0.62f, 0.42f, 1f)  // Sage Emerald
        };

        private void Awake()
        {
            _mainCam = Camera.main;
            if (_mainCam != null)
            {
                _mainCam.clearFlags = CameraClearFlags.SolidColor;
                _mainCam.backgroundColor = BgColor;
                _mainCam.orthographic = true;
            }

            _roundedSquareSprite = CreateRoundedSquareSprite(128, 24);
            _arrowSprite = CreateArrowChevronSprite(128);
            LoadSampleLevel(0);
        }

        public void LoadSampleLevel(int index)
        {
            var samples = BuildSampleLevels();
            _sampleLevelIndex = ((index % samples.Length) + samples.Length) % samples.Length;
            _session = new GameSession(samples[_sampleLevelIndex]);
            _hintedArrowId = null;
            _statusMessage = $"Level {_session.Definition.id} — Tap an arrow to clear the board.";
            RebuildVisuals();
        }

        private void Update()
        {
            HandleKeyboardShortcuts();
            HandlePointerTap();
        }

        private void HandleKeyboardShortcuts()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.zKey.wasPressedThisFrame && _session.Undo())
            {
                _hintedArrowId = null;
                _statusMessage = "Undid last move.";
                RebuildVisuals();
            }
            else if (kb.rKey.wasPressedThisFrame)
            {
                _session.Restart();
                _hintedArrowId = null;
                _statusMessage = "Level restarted.";
                RebuildVisuals();
            }
            else if (kb.hKey.wasPressedThisFrame)
            {
                if (HintProvider.TryGetNextHint(_session.CurrentState, out int hintId))
                {
                    _hintedArrowId = hintId;
                    _statusMessage = $"Hint: Try arrow #{hintId}.";
                    RefreshHighlights();
                }
                else
                {
                    _statusMessage = "No valid hint from current state — try Undo or Restart.";
                }
            }
            else if (kb.nKey.wasPressedThisFrame)
            {
                LoadSampleLevel(_sampleLevelIndex + 1);
            }
        }

        private void HandlePointerTap()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame || _mainCam == null)
            {
                return;
            }

            Vector2 screenPos = pointer.position.ReadValue();
            Vector3 worldPos = _mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));

            if (TryWorldToCoord(worldPos, out var coord) &&
                _session.CurrentState.TryGetArrowAt(coord, out var arrow))
            {
                var result = _session.TryMove(arrow.Id);
                if (result.IsValid)
                {
                    _hintedArrowId = null;
                    _statusMessage = _session.IsComplete
                        ? $"Level {_session.Definition.id} Complete in {_session.CurrentState.MovesCount} moves! Press [N] for next."
                        : $"Cleared arrow #{arrow.Id} ({_session.CurrentState.Arrows.Count} left).";
                    RebuildVisuals();
                }
                else
                {
                    _statusMessage = $"Blocked ({result.Reason})!";
                }
            }
        }

        private bool TryWorldToCoord(Vector3 worldPos, out CellCoord coord)
        {
            int w = _session.CurrentState.Width;
            int h = _session.CurrentState.Height;
            float offsetX = (w - 1) * 0.5f * cellSpacing;
            float offsetY = (h - 1) * 0.5f * cellSpacing;

            int x = Mathf.RoundToInt((worldPos.x + offsetX) / cellSpacing);
            int y = Mathf.RoundToInt((worldPos.y + offsetY) / cellSpacing);
            coord = new CellCoord(x, y);
            return _session.CurrentState.IsInBounds(coord);
        }

        private Vector3 CoordToWorld(CellCoord coord)
        {
            int w = _session.CurrentState.Width;
            int h = _session.CurrentState.Height;
            float offsetX = (w - 1) * 0.5f * cellSpacing;
            float offsetY = (h - 1) * 0.5f * cellSpacing;
            return new Vector3(coord.X * cellSpacing - offsetX, coord.Y * cellSpacing - offsetY, 0f);
        }

        private void RebuildVisuals()
        {
            if (_boardRoot != null)
            {
                Destroy(_boardRoot.gameObject);
            }

            _boardRoot = new GameObject("PrototypeBoard").transform;
            _arrowObjects.Clear();
            _tileRenderers.Clear();

            var state = _session.CurrentState;
            if (_mainCam != null)
            {
                float boardW = state.Width * cellSpacing + 0.35f;
                float boardH = state.Height * cellSpacing + 0.35f;
                float aspect = _mainCam.aspect > 0.01f ? _mainCam.aspect : (9f / 16f);
                float sizeForWidth = (boardW * 1.18f) / (2f * aspect);
                float sizeForHeight = (boardH * 1.35f) * 0.5f;
                _mainCam.orthographicSize = Mathf.Max(sizeForWidth, sizeForHeight);
            }

            // Background well
            var well = new GameObject("BoardWell");
            well.transform.SetParent(_boardRoot, false);
            var wellSr = well.AddComponent<SpriteRenderer>();
            wellSr.sprite = _roundedSquareSprite;
            wellSr.color = WellColor;
            wellSr.sortingOrder = -2;
            well.transform.localScale = new Vector3(state.Width * cellSpacing + 0.35f, state.Height * cellSpacing + 0.35f, 1f);

            // Grid cells & mechanics
            for (int x = 0; x < state.Width; x++)
            {
                for (int y = 0; y < state.Height; y++)
                {
                    var coord = new CellCoord(x, y);
                    var cellGo = new GameObject($"Cell_{x}_{y}");
                    cellGo.transform.SetParent(_boardRoot, false);
                    cellGo.transform.position = CoordToWorld(coord);
                    cellGo.transform.localScale = Vector3.one * arrowScale;

                    var sr = cellGo.AddComponent<SpriteRenderer>();
                    sr.sprite = _roundedSquareSprite;
                    sr.color = TileColor;
                    sr.sortingOrder = 0;

                    if (state.TryGetTileAt(coord, out var tile))
                    {
                        sr.color = tile.Type switch
                        {
                            MechanicType.Blocker => BlockerColor,
                            MechanicType.FragileBridge => BridgeColor,
                            MechanicType.TurnCW => TurnColor,
                            MechanicType.TurnCCW => new Color(0.86f, 0.48f, 0.20f, 1f),
                            MechanicType.Portal => PortalColor,
                            _ => TileColor
                        };
                    }

                    _tileRenderers[coord] = sr;
                }
            }

            // Arrows
            foreach (var arrow in state.Arrows.Values)
            {
                var arrowGo = new GameObject($"Arrow_{arrow.Id}");
                arrowGo.transform.SetParent(_boardRoot, false);
                arrowGo.transform.position = CoordToWorld(arrow.Coord);
                arrowGo.transform.localScale = Vector3.one * (arrowScale * 0.65f);
                arrowGo.transform.rotation = Quaternion.Euler(0f, 0f, DirectionToDegrees(arrow.Direction));

                var sr = arrowGo.AddComponent<SpriteRenderer>();
                sr.sprite = _arrowSprite;
                sr.color = state.IsArrowLocked(arrow)
                    ? Color.gray
                    : ArrowColors[Mathf.Abs(arrow.ColorId) % ArrowColors.Length];
                sr.sortingOrder = 2;

                _arrowObjects[arrow.Id] = arrowGo;
            }

            RefreshHighlights();
        }

        private void RefreshHighlights()
        {
            foreach (var kvp in _arrowObjects)
            {
                bool isHint = _hintedArrowId.HasValue && _hintedArrowId.Value == kvp.Key;
                kvp.Value.transform.localScale = Vector3.one * (arrowScale * (isHint ? 0.80f : 0.65f));
            }
        }

        private void OnGUI()
        {
            GUIStyle style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.Box(new Rect(16, 16, Screen.width - 32, 46),
                $"Arrow Escape Prototype | Level {_session.Definition.id} | Moves: {_session.CurrentState.MovesCount} | {_statusMessage}",
                style);
        }

        private static float DirectionToDegrees(Direction dir) => dir switch
        {
            Direction.Up => 0f,
            Direction.Right => -90f,
            Direction.Down => 180f,
            Direction.Left => 90f,
            _ => 0f
        };

        private static Sprite CreateRoundedSquareSprite(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (size - 1) * 0.5f) - (size * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (size - 1) * 0.5f) - (size * 0.5f - radius));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateArrowChevronSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float ny = (y / (float)(size - 1)) * 2f - 1f;
                    // Vertical shaft + chevron head pointing +Y
                    bool inShaft = Mathf.Abs(nx) < 0.14f && ny > -0.65f && ny < 0.45f;
                    bool inHead = ny >= 0.05f && ny <= 0.72f && Mathf.Abs(nx) <= (0.72f - ny) * 0.95f;
                    tex.SetPixel(x, y, (inShaft || inHead) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static LevelDefinition[] BuildSampleLevels()
        {
            return new[]
            {
                new LevelDefinition
                {
                    id = 1, chapter = 1, width = 4, height = 4, parMoves = 3,
                    cells =
                    {
                        new CellDefinition { x = 0, y = 2, type = "Arrow", dir = "Right", colorId = 0 },
                        new CellDefinition { x = 3, y = 2, type = "Arrow", dir = "Down", colorId = 1 },
                        new CellDefinition { x = 3, y = 0, type = "Arrow", dir = "Right", colorId = 2 }
                    }
                },
                new LevelDefinition
                {
                    id = 2, chapter = 4, width = 5, height = 5, parMoves = 4,
                    cells =
                    {
                        new CellDefinition { x = 0, y = 2, type = "Arrow", dir = "Right", colorId = 0 },
                        new CellDefinition { x = 2, y = 2, type = "TurnCW" },
                        new CellDefinition { x = 2, y = 0, type = "Arrow", dir = "Right", colorId = 1 },
                        new CellDefinition { x = 4, y = 2, type = "Blocker" },
                        new CellDefinition { x = 1, y = 4, type = "Arrow", dir = "Up", colorId = 3 },
                        new CellDefinition { x = 4, y = 4, type = "Arrow", dir = "Left", colorId = 4 }
                    }
                }
            };
        }
    }
}
