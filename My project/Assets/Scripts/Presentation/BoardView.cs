using System;
using System.Collections;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Services.Audio;
using ArrowPuzzle.Services.Haptics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Renders the interactive puzzle grid using procedural SDF sprites, handles
    /// responsive camera framing, smooth exit/bump animations, and dispatches taps
    /// to the active GameSession.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private const float CellPitch = 1.10f;
        private const float TileScale = 0.92f;

        private Camera _cam;
        private VectorSpriteFactory _sprites;
        private TweenRunner _tweens;
        private BoardCelebrationFX _celebration;
        private ThemePalette _theme;
        private IAudioService _audio;
        private IHapticsService _haptics;

        private GameSession _session;
        private Transform _boardRoot;
        private SpriteRenderer _wellRenderer;
        private readonly Dictionary<CellCoord, SpriteRenderer> _baseTiles = new Dictionary<CellCoord, SpriteRenderer>();
        private readonly Dictionary<CellCoord, SpriteRenderer> _tileIcons = new Dictionary<CellCoord, SpriteRenderer>();
        private readonly Dictionary<int, GameObject> _arrowRoots = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, SpriteRenderer> _arrowBadges = new Dictionary<int, SpriteRenderer>();
        private GameObject _hintRingObj;
        private SpriteRenderer _hintRingSr;

        private int? _hintedArrowId;
        private int _comboCount;
        private float _lastAspect = -1f;
        private bool _reducedMotion;

        public bool IsInputEnabled { get; set; } = true;
        public event Action<MoveResult> OnMoveExecuted;
        public event Action OnBoardCompleted;

        public void Initialize(
            Camera cam,
            VectorSpriteFactory sprites,
            ThemePalette theme,
            IAudioService audio,
            IHapticsService haptics,
            bool reducedMotion)
        {
            _cam = cam;
            _sprites = sprites;
            _theme = theme;
            _audio = audio;
            _haptics = haptics;
            _reducedMotion = reducedMotion;

            _tweens = gameObject.GetComponent<TweenRunner>() ?? gameObject.AddComponent<TweenRunner>();
            _celebration = gameObject.GetComponent<BoardCelebrationFX>() ?? gameObject.AddComponent<BoardCelebrationFX>();

            ApplyCameraTheme();
        }

        public void SetTheme(ThemePalette theme, bool reducedMotion)
        {
            _theme = theme;
            _reducedMotion = reducedMotion;
            ApplyCameraTheme();
            if (_session != null)
            {
                RebuildBoard(_session);
            }
        }

        public void BindSession(GameSession session)
        {
            _session = session;
            _hintedArrowId = null;
            _comboCount = 0;
            RebuildBoard(session);
        }

        public void ShowHint(int arrowId)
        {
            _hintedArrowId = arrowId;
            if (_hintRingObj == null)
            {
                _hintRingObj = new GameObject("HintRing");
                _hintRingSr = _hintRingObj.AddComponent<SpriteRenderer>();
                _hintRingSr.sprite = _sprites.HintRing;
                _hintRingSr.sortingOrder = 8;
            }

            if (_arrowRoots.TryGetValue(arrowId, out var arrowGo))
            {
                _hintRingObj.transform.SetParent(_boardRoot, false);
                _hintRingObj.transform.position = arrowGo.transform.position;
                _hintRingObj.transform.localScale = Vector3.one * (TileScale * 1.08f);
                _hintRingSr.color = _theme.HintHighlight;
                _hintRingObj.SetActive(true);
            }
        }

        public void ClearHint()
        {
            _hintedArrowId = null;
            if (_hintRingObj != null)
            {
                _hintRingObj.SetActive(false);
            }
        }

        private void ApplyCameraTheme()
        {
            if (_cam == null || _theme == null) return;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = _theme.Background;
            _cam.orthographic = true;
        }

        private void Update()
        {
            if (_cam != null && Mathf.Abs(_cam.aspect - _lastAspect) > 0.005f)
            {
                UpdateCameraFraming();
            }

            if (_hintRingObj != null && _hintRingObj.activeSelf)
            {
                float pulse = _reducedMotion ? 1.05f : 1.03f + 0.07f * Mathf.Sin(Time.time * 4.5f);
                _hintRingObj.transform.localScale = Vector3.one * (TileScale * pulse);
            }

            if (IsInputEnabled && _session != null && !_session.IsComplete)
            {
                HandlePointerInput();
            }
        }

        private void HandlePointerInput()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame || _cam == null) return;

            Vector2 screenPos = pointer.position.ReadValue();
            Vector3 worldPos = _cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));

            if (TryWorldToCoord(worldPos, out var coord) &&
                _session.CurrentState.TryGetArrowAt(coord, out var arrow))
            {
                _audio?.PlayTap();
                _haptics?.LightTick();
                ExecuteTap(arrow.Id);
            }
        }

        private void ExecuteTap(int arrowId)
        {
            if (!_session.CurrentState.TryGetArrow(arrowId, out var tappedArrow)) return;

            var result = _session.TryMove(arrowId);
            if (result.IsValid)
            {
                ClearHint();
                _audio?.PlayExit(_comboCount++);
                _haptics?.MediumSuccess();

                if (_arrowRoots.TryGetValue(arrowId, out var arrowGo))
                {
                    _arrowRoots.Remove(arrowId);
                    _arrowBadges.Remove(arrowId);
                    StartCoroutine(AnimateExitRoutine(arrowGo, result));
                }

                // Collapse any fragile bridges visually
                foreach (var bridgeCoord in result.CollapsedBridges)
                {
                    if (_baseTiles.TryGetValue(bridgeCoord, out var sr))
                    {
                        sr.color = _theme.BlockerTile;
                    }
                    if (_tileIcons.TryGetValue(bridgeCoord, out var iconSr))
                    {
                        iconSr.gameObject.SetActive(false);
                    }
                }

                // Refresh lock states on remaining arrows
                if (!string.IsNullOrEmpty(result.UnlockedKeyId))
                {
                    RefreshLockVisuals();
                }

                OnMoveExecuted?.Invoke(result);

                if (_session.IsComplete)
                {
                    _audio?.PlayLevelComplete();
                    _celebration?.PlayBurst(Vector3.zero, _sprites.Circle, _theme.ArrowAccents, _reducedMotion);
                    OnBoardCompleted?.Invoke();
                }
            }
            else
            {
                _comboCount = 0;
                _audio?.PlayBlocked();
                _haptics?.SoftError();

                if (_arrowRoots.TryGetValue(arrowId, out var arrowGo))
                {
                    StartCoroutine(AnimateBumpRoutine(arrowGo, tappedArrow.Direction));
                }

                if (result.BlockedAt.HasValue && _baseTiles.TryGetValue(result.BlockedAt.Value, out var blockerSr))
                {
                    StartCoroutine(PulseTileRoutine(blockerSr));
                }
            }
        }

        public void RebuildBoard(GameSession session)
        {
            if (_boardRoot != null)
            {
                Destroy(_boardRoot.gameObject);
            }

            _boardRoot = new GameObject("PuzzleBoard").transform;
            _boardRoot.SetParent(transform, false);
            _baseTiles.Clear();
            _tileIcons.Clear();
            _arrowRoots.Clear();
            _arrowBadges.Clear();
            _hintRingObj = null;
            _hintRingSr = null;

            var state = session.CurrentState;
            UpdateCameraFraming();

            // 1. Board Well
            var wellGo = new GameObject("BoardWell");
            wellGo.transform.SetParent(_boardRoot, false);
            _wellRenderer = wellGo.AddComponent<SpriteRenderer>();
            _wellRenderer.sprite = _sprites.RoundedTile;
            _wellRenderer.color = _theme.GridWell;
            _wellRenderer.sortingOrder = -2;
            float pad = 0.28f;
            wellGo.transform.localScale = new Vector3(state.Width * CellPitch + pad, state.Height * CellPitch + pad, 1f);

            // 2. Grid Cells & Static Mechanics
            for (int x = 0; x < state.Width; x++)
            {
                for (int y = 0; y < state.Height; y++)
                {
                    var coord = new CellCoord(x, y);
                    var pos = CoordToWorld(coord, state.Width, state.Height);

                    var cellGo = new GameObject($"Cell_{x}_{y}");
                    cellGo.transform.SetParent(_boardRoot, false);
                    cellGo.transform.position = pos;
                    cellGo.transform.localScale = Vector3.one * TileScale;

                    var sr = cellGo.AddComponent<SpriteRenderer>();
                    sr.sprite = _sprites.RoundedTile;
                    sr.color = _theme.TileSurface;
                    sr.sortingOrder = 0;
                    _baseTiles[coord] = sr;

                    if (state.TryGetTileAt(coord, out var tile))
                    {
                        ApplyMechanicTileVisual(cellGo, sr, tile);
                    }
                }
            }

            // 3. Arrows with elevated shadow + chevron + lock/key badge
            foreach (var arrow in state.Arrows.Values)
            {
                CreateArrowVisual(arrow, state);
            }

            if (_hintedArrowId.HasValue && state.TryGetArrow(_hintedArrowId.Value, out _))
            {
                ShowHint(_hintedArrowId.Value);
            }
        }

        private void ApplyMechanicTileVisual(GameObject cellGo, SpriteRenderer baseSr, TileMechanic tile)
        {
            switch (tile.Type)
            {
                case MechanicType.Blocker:
                    baseSr.color = _theme.BlockerTile;
                    break;
                case MechanicType.FragileBridge:
                    baseSr.color = _theme.BridgeTile;
                    var bridgeIcon = CreateChildIcon(cellGo.transform, "BridgeGlyph", _sprites.BridgeGlyph, new Color(0.15f, 0.55f, 0.65f, 0.78f), 0.58f, 1);
                    _tileIcons[tile.Coord] = bridgeIcon;
                    break;
                case MechanicType.TurnCW:
                    baseSr.color = _theme.TurnTile;
                    var cwIcon = CreateChildIcon(cellGo.transform, "TurnCW", _sprites.TurnGlyph, new Color(0.80f, 0.52f, 0.12f, 0.9f), 0.58f, 1);
                    _tileIcons[tile.Coord] = cwIcon;
                    break;
                case MechanicType.TurnCCW:
                    baseSr.color = _theme.TurnTile;
                    var ccwIcon = CreateChildIcon(cellGo.transform, "TurnCCW", _sprites.TurnGlyph, new Color(0.80f, 0.52f, 0.12f, 0.9f), 0.58f, 1);
                    ccwIcon.flipX = true;
                    _tileIcons[tile.Coord] = ccwIcon;
                    break;
                case MechanicType.Portal:
                    baseSr.color = _theme.PortalTile;
                    Color portalTint = tile.PortalPairId == "B"
                        ? new Color(0.16f, 0.60f, 0.65f, 0.92f)
                        : new Color(0.45f, 0.35f, 0.80f, 0.92f);
                    var portalIcon = CreateChildIcon(cellGo.transform, "Portal", _sprites.PortalGlyph, portalTint, 0.64f, 1);
                    _tileIcons[tile.Coord] = portalIcon;
                    break;
            }
        }

        private void CreateArrowVisual(ArrowEntity arrow, GridState state)
        {
            var root = new GameObject($"Arrow_{arrow.Id}");
            root.transform.SetParent(_boardRoot, false);
            root.transform.position = CoordToWorld(arrow.Coord, state.Width, state.Height);

            // Soft elevation shadow
            var shadow = CreateChildIcon(root.transform, "Shadow", _sprites.SoftShadow, _theme.TileShadow, TileScale * 1.04f, 2);
            shadow.transform.localPosition = new Vector3(0f, -0.055f, 0f);

            // Keycap tile
            CreateChildIcon(root.transform, "Keycap", _sprites.RoundedTile, _theme.TileSurface, TileScale, 3);

            // Directional chevron
            bool locked = state.IsArrowLocked(arrow);
            Color accent = locked
                ? _theme.SecondaryText
                : _theme.ArrowAccents[Mathf.Abs(arrow.ColorId) % _theme.ArrowAccents.Length];

            var chevron = CreateChildIcon(root.transform, "Chevron", _sprites.ArrowChevron, accent, TileScale * 0.62f, 4);
            chevron.transform.localRotation = Quaternion.Euler(0f, 0f, DirectionToDegrees(arrow.Direction));

            // Lock or Key corner badge
            if (arrow.HasLock)
            {
                var badge = CreateChildIcon(root.transform, "Badge", _sprites.LockBadge, _theme.SecondaryText, 0.24f, 5);
                badge.transform.localPosition = new Vector3(0.28f, 0.28f, 0f);
                badge.gameObject.SetActive(locked);
                _arrowBadges[arrow.Id] = badge;
            }
            else if (arrow.HasKey)
            {
                var badge = CreateChildIcon(root.transform, "Badge", _sprites.KeyBadge, accent, 0.24f, 5);
                badge.transform.localPosition = new Vector3(0.28f, 0.28f, 0f);
            }

            _arrowRoots[arrow.Id] = root;
        }

        private void RefreshLockVisuals()
        {
            foreach (var arrow in _session.CurrentState.Arrows.Values)
            {
                if (_arrowRoots.TryGetValue(arrow.Id, out var root))
                {
                    bool locked = _session.CurrentState.IsArrowLocked(arrow);
                    var chevron = root.transform.Find("Chevron")?.GetComponent<SpriteRenderer>();
                    if (chevron != null)
                    {
                        chevron.color = locked
                            ? _theme.SecondaryText
                            : _theme.ArrowAccents[Mathf.Abs(arrow.ColorId) % _theme.ArrowAccents.Length];
                    }
                    if (_arrowBadges.TryGetValue(arrow.Id, out var badge))
                    {
                        badge.gameObject.SetActive(locked);
                    }
                }
            }
        }

        private static SpriteRenderer CreateChildIcon(
            Transform parent,
            string name,
            Sprite sprite,
            Color color,
            float scale,
            int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        public void UpdateCameraFraming()
        {
            if (_cam == null || _session == null) return;
            var state = _session.CurrentState;
            _lastAspect = _cam.aspect > 0.01f ? _cam.aspect : (9f / 16f);

            float boardW = state.Width * CellPitch + 0.35f;
            float boardH = state.Height * CellPitch + 0.35f;

            // Generous side margins (22%) and vertical space for Top HUD + Bottom Dock (55%)
            float sizeForWidth = (boardW * 1.24f) / (2f * _lastAspect);
            float sizeForHeight = (boardH * 1.65f) * 0.5f;
            _cam.orthographicSize = Mathf.Max(sizeForWidth, sizeForHeight);
            _cam.transform.position = new Vector3(0f, -0.1f, -10f);
        }

        private IEnumerator AnimateExitRoutine(GameObject arrowGo, MoveResult result)
        {
            if (_reducedMotion || result.Steps.Count < 2)
            {
                Destroy(arrowGo);
                yield break;
            }

            var state = _session.CurrentState;
            var renderers = arrowGo.GetComponentsInChildren<SpriteRenderer>();
            float totalDuration = Mathf.Clamp(0.18f + result.Steps.Count * 0.035f, 0.22f, 0.40f);
            float segDuration = totalDuration / (result.Steps.Count - 1);

            for (int i = 0; i < result.Steps.Count - 1; i++)
            {
                var fromStep = result.Steps[i];
                var toStep = result.Steps[i + 1];

                Vector3 startPos = CoordToWorld(fromStep.Coord, state.Width, state.Height);
                Vector3 endPos = CoordToWorld(toStep.Coord, state.Width, state.Height);

                if (toStep.IsWarp)
                {
                    arrowGo.transform.position = endPos;
                    continue;
                }

                float elapsed = 0f;
                while (elapsed < segDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / segDuration);
                    arrowGo.transform.position = Vector3.Lerp(startPos, endPos, t);

                    // Fade out on final segment beyond board boundary
                    if (i == result.Steps.Count - 2)
                    {
                        float alpha = 1f - Ease.InCubic(t);
                        for (int r = 0; r < renderers.Length; r++)
                        {
                            var c = renderers[r].color;
                            c.a = alpha;
                            renderers[r].color = c;
                        }
                    }
                    yield return null;
                }
            }

            Destroy(arrowGo);
        }

        private IEnumerator AnimateBumpRoutine(GameObject arrowGo, Direction dir)
        {
            if (_reducedMotion || arrowGo == null) yield break;
            Vector3 origin = arrowGo.transform.position;
            var off = dir.ToOffset();
            Vector3 nudge = origin + new Vector3(off.X, off.Y, 0f) * (CellPitch * 0.16f);

            float elapsed = 0f;
            const float duration = 0.18f;
            while (elapsed < duration && arrowGo != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float wave = Mathf.Sin(t * Mathf.PI);
                arrowGo.transform.position = Vector3.Lerp(origin, nudge, wave);
                yield return null;
            }

            if (arrowGo != null) arrowGo.transform.position = origin;
        }

        private IEnumerator PulseTileRoutine(SpriteRenderer sr)
        {
            if (sr == null) yield break;
            Color orig = sr.color;
            Color flash = Color.Lerp(orig, _theme.ArrowAccents[0], 0.35f);
            sr.color = flash;
            yield return new WaitForSeconds(0.14f);
            if (sr != null) sr.color = orig;
        }

        private bool TryWorldToCoord(Vector3 worldPos, out CellCoord coord)
        {
            int w = _session.CurrentState.Width;
            int h = _session.CurrentState.Height;
            float offsetX = (w - 1) * 0.5f * CellPitch;
            float offsetY = (h - 1) * 0.5f * CellPitch;

            int x = Mathf.RoundToInt((worldPos.x + offsetX) / CellPitch);
            int y = Mathf.RoundToInt((worldPos.y + offsetY) / CellPitch);
            coord = new CellCoord(x, y);
            return _session.CurrentState.IsInBounds(coord);
        }

        private static Vector3 CoordToWorld(CellCoord coord, int width, int height)
        {
            float offsetX = (width - 1) * 0.5f * CellPitch;
            float offsetY = (height - 1) * 0.5f * CellPitch;
            return new Vector3(coord.X * CellPitch - offsetX, coord.Y * CellPitch - offsetY, 0f);
        }

        private static float DirectionToDegrees(Direction dir) => dir switch
        {
            Direction.Up => 0f,
            Direction.Right => -90f,
            Direction.Down => 180f,
            Direction.Left => 90f,
            _ => 0f
        };
    }
}
