using System;
using System.Collections;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Core.Solver;
using ArrowPuzzle.Services.Audio;
using ArrowPuzzle.Services.Haptics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Board renderer and interaction layer.
    /// Arrows are single continuous vector strokes (see <see cref="StrokeMeshBuilder"/>).
    /// A tap slides an arrow out along its own body like a ribbon; a blocked tap travels to the
    /// point of contact and springs back. Pinch / wheel zoom and drag-pan never register as taps.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private sealed class ArrowVisual
        {
            public ArrowEntity Entity;
            public GameObject Go;
            public Mesh Mesh;
            public List<Vector2> Centre = new List<Vector2>(32); // tail -> head-base (local)
            public float Length;
            public Color BaseColor;
            public Color CurrentColor;
            public bool Busy;
        }

        // ── Dependencies ─────────────────────────────────────────────────────────────
        private Camera _cam;
        private ThemePalette _theme;
        private IAudioService _audio;
        private IHapticsService _haptics;
        private Material _mat;
        private bool _reducedMotion;

        // ── Board state ──────────────────────────────────────────────────────────────
        private GameSession _session;
        private Transform _root;
        private readonly Dictionary<int, ArrowVisual> _visuals = new Dictionary<int, ArrowVisual>();
        private StrokeMeshBuilder.Style _style;
        private Mesh _dotsMesh, _haloMesh, _rayMesh, _fxMesh;
        private MeshRenderer _bgRenderer;
        private Mesh _bgMesh;
        private int? _hintId;
        private int? _keyFlashId;
        private float _keyFlashUntil;
        private Color _keyFlashColor;
        private int? _pressedId;
        private bool _showGrid;
        private int _combo;
        private float _lastExitTime;

        // ── Camera framing ───────────────────────────────────────────────────────────
        private Rect _viewN = new Rect(0, 0, 1, 1); // normalised screen rect the board may occupy
        private float _fitH = 10f;                  // visible world height at zoom 1
        private float _appliedAspect;
        private float _zoom = 1f;
        private Vector2 _pan;
        private float _maxZoom = 3f;
        private float _builtWpp = -1f;

        // ── Input ────────────────────────────────────────────────────────────────────
        private bool _pointerActive;
        private Vector2 _downPos, _lastPos;
        private float _downTime;
        private bool _dragging;
        private bool _pinching;
        private float _pinchStartDist, _pinchStartZoom;
        private bool _longPressShown;
        private ArrowEntity _downArrow;

        // Live FX (ripples, sparks) — rendered into one mesh each frame.
        private struct Fx { public Vector2 Pos; public float Born; public float Life; public float R0, R1; public Color Col; public bool Ring; }
        private readonly List<Fx> _fx = new List<Fx>(64);

        public bool IsInputEnabled { get; set; } = true;
        public int ArrowsRemaining => _session?.CurrentState.Arrows.Count ?? 0;
        public event Action<MoveResult> OnArrowReleased;
        public event Action<int, int> OnMistake; // arrowId, blockerId
        public event Action<int> OnSealedTap;     // a sealed arrow was tapped (no heart lost)
        public event Action OnBoardCleared;

        // ═════════════════════════════════════════════════════════════════════════════
        // Setup
        // ═════════════════════════════════════════════════════════════════════════════
        public void Initialize(Camera cam, ThemePalette theme, IAudioService audio, IHapticsService haptics, bool reducedMotion)
        {
            _cam = cam;
            _theme = theme;
            _audio = audio;
            _haptics = haptics;
            _reducedMotion = reducedMotion;
            _cam.orthographic = true;
            _cam.clearFlags = CameraClearFlags.SolidColor;

            var shader = Shader.Find("Sprites/Default");
            _mat = new Material(shader) { name = "ArrowInk" };

            // Background now lives in AmbientBackdrop (visible on every screen).
            ApplyTheme(theme);
        }

        public void SetReducedMotion(bool on) => _reducedMotion = on;

        public void SetShowGrid(bool show)
        {
            _showGrid = show;
            RebuildDots();
        }

        public void ApplyTheme(ThemePalette theme)
        {
            _theme = theme;
            _cam.backgroundColor = theme.Background;
            UpdateBackground();
            foreach (var v in _visuals.Values)
            {
                v.BaseColor = theme.InkFor(v.Entity.ColorId);
                v.CurrentColor = v.BaseColor;
                RebuildArrow(v);
            }
            RebuildDots();
            RebuildHalo();
        }

        /// <summary>Screen-space rectangle (pixels) that the board may fill, between HUD bars.</summary>
        public void SetViewportNormalized(Rect normalized)
        {
            _viewN = Rect.MinMaxRect(Mathf.Clamp01(normalized.xMin), Mathf.Clamp01(normalized.yMin),
                Mathf.Clamp01(normalized.xMax), Mathf.Clamp01(normalized.yMax));
            if (_session != null) FitCamera(resetZoom: false);
        }

        public void SetViewport(Rect screenRect)
        {
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            _viewN = new Rect(screenRect.x / w, screenRect.y / h, screenRect.width / w, screenRect.height / h);
            if (_session != null) FitCamera(resetZoom: false);
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Binding
        // ═════════════════════════════════════════════════════════════════════════════
        /// <summary>Early levels colour the long-press guide red when blocked; later it is neutral.</summary>
        public bool RevealGuideVerdict { get; private set; } = true;

        public void Bind(GameSession session, int styleLevel)
        {
            RevealGuideVerdict = styleLevel <= 20 || styleLevel >= 10000; // dailies keep the helper
            StopAllCoroutines();
            _fx.Clear();
            _session = session;
            _hintId = null;
            _pressedId = null;
            _combo = 0;
            ClearRay();

            if (_root != null) Destroy(_root.gameObject);
            foreach (var v in _visuals.Values) if (v.Mesh != null) Destroy(v.Mesh);
            _visuals.Clear();

            _root = new GameObject("Board").transform;
            _root.SetParent(transform, false);

            var state = session.CurrentState;
            _style = StyleFor(styleLevel, Mathf.Max(state.Width, state.Height));

            _dotsMesh = MakeLayer("Dots", 0, out _);
            _haloMesh = MakeLayer("Halo", 1, out _);
            _rayMesh = MakeLayer("Guide", 30, out _);
            _fxMesh = MakeLayer("Fx", 40, out _);

            var cells = new List<Vector2>(32);
            int idx = 0;
            foreach (var arrow in state.Arrows.Values)
            {
                var v = new ArrowVisual { Entity = arrow };
                cells.Clear();
                for (int i = 0; i < arrow.Points.Count; i++) cells.Add(CellToLocal(arrow.Points[i]));
                StrokeMeshBuilder.BuildCenterline(cells, CornerRadius, v.Centre, 6);
                v.Length = StrokeMeshBuilder.Length(v.Centre);
                v.BaseColor = _theme.InkFor(arrow.ColorId);
                v.CurrentColor = v.BaseColor;
                v.Go = new GameObject($"Arrow_{arrow.Id}");
                v.Go.transform.SetParent(_root, false);
                v.Mesh = new Mesh { name = $"Arrow_{arrow.Id}" };
                v.Mesh.MarkDynamic();
                v.Go.AddComponent<MeshFilter>().sharedMesh = v.Mesh;
                var mr = v.Go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _mat;
                mr.sortingOrder = 10 + (idx++ % 5);
                _visuals[arrow.Id] = v;
            }

            FitCamera(resetZoom: true);
            RebuildDots();

            if (_reducedMotion)
            {
                foreach (var v in _visuals.Values) RebuildArrow(v);
            }
            else
            {
                StartCoroutine(InkReveal());
            }
        }

        private Mesh MakeLayer(string name, int order, out MeshRenderer mr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.sortingOrder = order;
            return mesh;
        }

        /// <summary>
        /// Progressive stroke styling: bold and friendly early, finer and more architectural later,
        /// with a readability floor that scales with board size.
        /// </summary>
        /// <summary>Tight rounded corners: crisp maze geometry with a soft ink finish (0.5 would turn every bend into a wave).</summary>
        public const float CornerRadius = 0.2f;

        public static StrokeMeshBuilder.Style StyleFor(int level, int maxDim)
        {
            float t = Mathf.Clamp01((level - 1) / 160f);
            t = 1f - (1f - t) * (1f - t);
            // Maze-weave boards are fully packed at one-cell pitch: a stroke of ~1/4 pitch reads as a
            // cohesive maze (competitor boards sit around 0.25-0.3) while leaving clear gaps.
            float hw = Mathf.Lerp(0.145f, 0.12f, t);
            return new StrokeMeshBuilder.Style
            {
                HalfWidth = hw,
                HeadLength = Mathf.Lerp(0.42f, 0.38f, t),
                HeadHalfWidth = Mathf.Lerp(0.3f, 0.27f, t),
                Fringe = 0.02f
            };
        }

        private Vector2 CellToLocal(CellCoord c)
        {
            var s = _session.CurrentState;
            return new Vector2(c.X - (s.Width - 1) * 0.5f, c.Y - (s.Height - 1) * 0.5f);
        }

        private static Vector2 DirVec(Direction d) => d switch
        {
            Direction.Up => Vector2.up,
            Direction.Right => Vector2.right,
            Direction.Down => Vector2.down,
            _ => Vector2.left
        };

        // ═════════════════════════════════════════════════════════════════════════════
        // Mesh building
        // ═════════════════════════════════════════════════════════════════════════════
        /// <summary>World units per screen pixel right now (drives AA fringe and touch radius).</summary>
        private float CurrentWpp => VisibleH / Mathf.Max(1, _cam != null ? _cam.pixelHeight : Screen.height);

        /// <summary>True if the viewport contains this screen point.</summary>
        private bool InViewport(Vector2 screen)
        {
            float w = _cam != null ? _cam.pixelWidth : Screen.width, h = _cam != null ? _cam.pixelHeight : Screen.height;
            return _viewN.Contains(new Vector2(screen.x / Mathf.Max(1f, w), screen.y / Mathf.Max(1f, h)));
        }

        private StrokeMeshBuilder.Style LiveStyle()
        {
            var s = _style;
            s.Fringe = Mathf.Clamp(CurrentWpp * 1.25f, 0.004f, 0.06f);
            return s;
        }

        private void RebuildArrow(ArrowVisual v)
        {
            if (v.Mesh == null) return;
            BuildVisual(v, v.Centre, LiveStyle());
        }

        // ── Seals (lock / key pairs) ─────────────────────────────────────────────────
        // Jewel tones that read on every theme; each pair gets its own colour.
        private static readonly Color[] SealColors =
        {
            new Color(0.89f, 0.60f, 0.16f), // amber
            new Color(0.10f, 0.62f, 0.60f), // teal
            new Color(0.56f, 0.37f, 0.86f), // violet
            new Color(0.88f, 0.33f, 0.47f), // rose
            new Color(0.22f, 0.48f, 0.88f), // cobalt
            new Color(0.36f, 0.66f, 0.30f), // leaf
        };

        public static Color SealColor(string tag)
        {
            int idx = 0;
            if (!string.IsNullOrEmpty(tag) && tag.Length > 1) int.TryParse(tag.Substring(1), out idx);
            return SealColors[Mathf.Abs(idx - 1) % SealColors.Length];
        }

        /// <summary>Arrow stroke plus its seal glyph at the tail: a ring while sealed, a solid dot on a key holder.</summary>
        private void BuildVisual(ArrowVisual v, IReadOnlyList<Vector2> centre, StrokeMeshBuilder.Style st)
        {
            StrokeMeshBuilder.Begin();
            StrokeMeshBuilder.AppendArrow(centre, st, v.CurrentColor);
            var e = v.Entity;
            if (centre.Count >= 2 && _session != null)
            {
                Vector2 tail = centre[0];
                float f = st.Fringe;
                if (e.HasKey) AppendKeyBadge(tail, SealColor(e.KeyId), f);
                else if (e.HasLock && _session.CurrentState.IsArrowLocked(e)) AppendLockBadge(tail, SealColor(e.LockKeyId), f);
            }
            StrokeMeshBuilder.End(v.Mesh);
        }

        private static readonly List<Vector2> GlyphPts = new List<Vector2>(16);

        /// <summary>Coloured badge with a padlock: this arrow is locked until its key leaves.</summary>
        private void AppendLockBadge(Vector2 at, Color c, float f)
        {
            Color bg = _theme.Background;
            StrokeMeshBuilder.AppendDisc(at, 0.47f, f, bg, 28);
            StrokeMeshBuilder.AppendDisc(at, 0.42f, f, c, 28);
            // body
            GlyphPts.Clear();
            GlyphPts.Add(at + new Vector2(-0.11f, -0.09f));
            GlyphPts.Add(at + new Vector2(0.11f, -0.09f));
            StrokeMeshBuilder.AppendPolyline(GlyphPts, 0.115f, f, bg);
            // shackle
            GlyphPts.Clear();
            GlyphPts.Add(at + new Vector2(-0.1f, -0.02f));
            for (int k = 0; k <= 8; k++)
            {
                float a = Mathf.PI * (1f - k / 8f);
                GlyphPts.Add(at + new Vector2(Mathf.Cos(a) * 0.1f, 0.07f + Mathf.Sin(a) * 0.1f));
            }
            GlyphPts.Add(at + new Vector2(0.1f, -0.02f));
            StrokeMeshBuilder.AppendPolyline(GlyphPts, 0.035f, f, bg);
            StrokeMeshBuilder.AppendDisc(at + new Vector2(0f, -0.09f), 0.03f, f, c, 8); // keyhole
        }

        /// <summary>Coloured badge with a key: removing this arrow unlocks the matching padlock.</summary>
        private void AppendKeyBadge(Vector2 at, Color c, float f)
        {
            Color bg = _theme.Background;
            StrokeMeshBuilder.AppendDisc(at, 0.47f, f, bg, 28);
            StrokeMeshBuilder.AppendDisc(at, 0.42f, f, c, 28);
            StrokeMeshBuilder.AppendDisc(at + new Vector2(-0.12f, 0f), 0.12f, f, bg, 16); // bow
            StrokeMeshBuilder.AppendDisc(at + new Vector2(-0.12f, 0f), 0.05f, f, c, 10);
            GlyphPts.Clear();
            GlyphPts.Add(at + new Vector2(-0.02f, 0f));
            GlyphPts.Add(at + new Vector2(0.22f, 0f));
            StrokeMeshBuilder.AppendPolyline(GlyphPts, 0.038f, f, bg);
            GlyphPts.Clear();
            GlyphPts.Add(at + new Vector2(0.17f, 0f));
            GlyphPts.Add(at + new Vector2(0.17f, -0.1f));
            StrokeMeshBuilder.AppendPolyline(GlyphPts, 0.032f, f, bg);
            GlyphPts.Clear();
            GlyphPts.Add(at + new Vector2(0.09f, 0f));
            GlyphPts.Add(at + new Vector2(0.09f, -0.07f));
            StrokeMeshBuilder.AppendPolyline(GlyphPts, 0.032f, f, bg);
        }

        private ArrowVisual KeyHolderFor(ArrowEntity locked)
        {
            foreach (var kv in _visuals)
                if (kv.Value.Entity.HasKey && kv.Value.Entity.KeyId == locked.LockKeyId) return kv.Value;
            return null;
        }

        private void RebuildAll()
        {
            _builtWpp = CurrentWpp;
            foreach (var v in _visuals.Values)
            {
                if (!v.Busy) RebuildArrow(v);
            }
            RebuildDots();
            RebuildHalo();
        }

        private void RebuildDots()
        {
            if (_dotsMesh == null || _session == null) return;
            var s = _session.CurrentState;
            StrokeMeshBuilder.Begin();
            Color c = _theme.GridDot;
            if (!_showGrid) c.a *= 0.55f;
            float r = _showGrid ? 0.055f : 0.04f;
            float f = LiveStyle().Fringe;
            for (int y = 0; y < s.Height; y++)
                for (int x = 0; x < s.Width; x++)
                {
                    var cc = new CellCoord(x, y);
                    if (!s.IsActiveCell(cc)) continue;
                    StrokeMeshBuilder.AppendDisc(CellToLocal(cc), r, f, c, 8);
                }
            StrokeMeshBuilder.End(_dotsMesh);
        }

        private void RebuildHalo()
        {
            if (_haloMesh == null) return;
            StrokeMeshBuilder.Begin();
            if (_keyFlashId.HasValue && Time.unscaledTime < _keyFlashUntil && _visuals.TryGetValue(_keyFlashId.Value, out var kv) && !kv.Busy)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
                Color c = _keyFlashColor;
                c.a = Mathf.Lerp(0.25f, 0.6f, pulse);
                StrokeMeshBuilder.AppendHalo(kv.Centre, _style, 0.34f, c);
            }
            else if (_keyFlashId.HasValue && Time.unscaledTime >= _keyFlashUntil)
            {
                _keyFlashId = null;
            }
            if (_hintId.HasValue && _visuals.TryGetValue(_hintId.Value, out var hv) && !hv.Busy)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
                Color c = _theme.Hint;
                c.a = Mathf.Lerp(0.20f, 0.42f, pulse);
                StrokeMeshBuilder.AppendHalo(hv.Centre, _style, 0.30f, c);
            }
            if (_pressedId.HasValue && _visuals.TryGetValue(_pressedId.Value, out var pv) && !pv.Busy)
            {
                Color c = pv.BaseColor;
                c.a = 0.16f;
                StrokeMeshBuilder.AppendHalo(pv.Centre, _style, 0.22f, c);
            }
            StrokeMeshBuilder.End(_haloMesh);
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Hints
        // ═════════════════════════════════════════════════════════════════════════════
        public bool ShowHint()
        {
            if (_session == null) return false;
            if (!LayeredSolver.TryGetHint(_session.CurrentState, out int id)) return false;
            _hintId = id;
            if (_visuals.TryGetValue(id, out var v)) EnsureVisible(v);
            return true;
        }

        public void ClearHint()
        {
            _hintId = null;
            RebuildHalo();
        }

        private void EnsureVisible(ArrowVisual v)
        {
            if (_zoom <= 1.01f) return;
            // Pan so the hinted arrow's head is on screen.
            Vector2 head = v.Centre[v.Centre.Count - 1];
            _pan = -head;
            ClampPan();
            ApplyCamera();
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Camera
        // ═════════════════════════════════════════════════════════════════════════════
        public void FitCamera(bool resetZoom)
        {
            if (_session == null || _cam == null) return;
            var s = _session.CurrentState;
            float aspect = Aspect;
            float bw = s.Width + 0.9f, bh = s.Height + 0.9f;
            float vw = Mathf.Max(0.05f, _viewN.width), vh = Mathf.Max(0.05f, _viewN.height);
            // Visible world height (at zoom 1) such that the board fits the normalised viewport.
            _fitH = Mathf.Max(bh / vh, bw / (vw * aspect));
            // Tiny tutorial boards: cap cell size at ~1/5.2 of the short screen edge.
            float shortFrac = Mathf.Min(1f, aspect); // short edge as a fraction of screen height
            _fitH = Mathf.Max(_fitH, 5.2f / shortFrac);
            // Allow zooming until a cell is ~1/9 of the short edge (x1.4 headroom), never below 1x.
            float cellFracAtFit = 1f / _fitH;
            float targetCellFrac = shortFrac / 9f;
            // Always allow at least 2x so the Zoom button is never a dead control, even on small boards.
            _maxZoom = Mathf.Max(2f, targetCellFrac / cellFracAtFit * 1.4f);
            if (resetZoom)
            {
                _zoom = 1f;
                _pan = Vector2.zero;
            }
            _zoom = Mathf.Clamp(_zoom, 1f, _maxZoom);
            ClampPan();
            ApplyCamera();
            RebuildAll();
        }

        /// <summary>
        /// Unused board-viewport height at full view, as a fraction of the screen height (0 when the board
        /// fills the viewport's height). The HUD uses it to rebalance the bottom section on tall screens.
        /// </summary>
        public float SpareHeightFraction
        {
            get
            {
                if (_session == null || _fitH <= 0f) return 0f;
                float spare = _viewN.height * _fitH - (_session.CurrentState.Height + 0.9f);
                return Mathf.Max(0f, spare / _fitH);
            }
        }

        public bool CanZoom => _maxZoom > 1.05f;
        public bool IsZoomed => _zoom > 1.02f;

        private float Aspect => _cam != null && _cam.pixelHeight > 0 ? (float)_cam.pixelWidth / _cam.pixelHeight : (float)Screen.width / Mathf.Max(1, Screen.height);

        private float VisibleH => _fitH / Mathf.Max(0.01f, _zoom);

        private void ApplyCamera()
        {
            if (_cam == null) return;
            _appliedAspect = Aspect;
            float h = VisibleH;
            _cam.orthographicSize = h * 0.5f;
            Vector2 off = new Vector2((_viewN.center.x - 0.5f) * h * _appliedAspect, (_viewN.center.y - 0.5f) * h);
            // Bottom-align: when the board is shorter than its viewport, rest it on the bottom edge (just
            // above the progress bar) instead of floating in the middle. Fades out naturally as zoom fills.
            if (_session != null)
            {
                float spare = _viewN.height * h - (_session.CurrentState.Height + 0.9f);
                if (spare > 0f) off.y -= spare * 0.5f;
            }
            _cam.transform.position = new Vector3(-_pan.x - off.x, -_pan.y - off.y, -10f);
            if (_bgRenderer != null)
            {
                _bgRenderer.transform.position = new Vector3(_cam.transform.position.x, _cam.transform.position.y, 5f);
                _bgRenderer.transform.localScale = new Vector3(h * _appliedAspect + 1f, h + 1f, 1f);
            }
        }

        private void ClampPan()
        {
            if (_session == null) return;
            var s = _session.CurrentState;
            float h = VisibleH, aspect = Aspect;
            float slackX = Mathf.Max(0f, (s.Width + 1f) * 0.5f - _viewN.width * h * aspect * 0.5f);
            float slackY = Mathf.Max(0f, (s.Height + 1f) * 0.5f - _viewN.height * h * 0.5f);
            _pan.x = Mathf.Clamp(_pan.x, -slackX, slackX);
            _pan.y = Mathf.Clamp(_pan.y, -slackY, slackY);
        }

        private void ZoomAround(float newZoom, Vector2 screenPivot)
        {
            newZoom = Mathf.Clamp(newZoom, 1f, _maxZoom);
            Vector2 before = ScreenToLocal(screenPivot);
            _zoom = newZoom;
            ApplyCamera();
            Vector2 after = ScreenToLocal(screenPivot);
            _pan += after - before;
            ClampPan();
            ApplyCamera();
        }

        /// <summary>The bottom-bar Zoom button: zoom into the board centre, or fit it back.</summary>
        public void ToggleZoom()
        {
            if (!CanZoom) return;
            if (IsZoomed)
            {
                ResetZoom();
                return;
            }
            float w = _cam != null ? _cam.pixelWidth : Screen.width, h = _cam != null ? _cam.pixelHeight : Screen.height;
            var centre = new Vector2(_viewN.center.x * w, _viewN.center.y * h);
            ZoomAround(Mathf.Min(_maxZoom, 2.2f), centre);
            RebuildAll();
        }

        public void ResetZoom()
        {
            _zoom = 1f;
            _pan = Vector2.zero;
            ApplyCamera();
            RebuildAll();
        }

        private Vector2 ScreenToLocal(Vector2 screen)
        {
            Vector3 w = _cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
            return _root != null ? (Vector2)_root.InverseTransformPoint(w) : (Vector2)w;
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Background
        // ═════════════════════════════════════════════════════════════════════════════
        private void BuildBackground()
        {
            var go = new GameObject("Backdrop");
            go.transform.SetParent(transform, false);
            _bgMesh = new Mesh { name = "Backdrop" };
            go.AddComponent<MeshFilter>().sharedMesh = _bgMesh;
            _bgRenderer = go.AddComponent<MeshRenderer>();
            _bgRenderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            _bgRenderer.sortingOrder = -100;
        }

        private void UpdateBackground()
        {
            if (_bgMesh == null) return;
            // Gentle vertical light falloff: brighter at the top, like paper under a lamp.
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            const int rows = 8;
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows;
                float y = t - 0.5f;
                Color c = (Color)StrokeMeshBuilder.ToVertex(Color.Lerp(_theme.Background, _theme.BackgroundTop, t * t));
                verts.Add(new Vector3(-0.5f, y, 0));
                verts.Add(new Vector3(0.5f, y, 0));
                cols.Add(c);
                cols.Add(c);
                if (r > 0)
                {
                    int b = r * 2;
                    tris.AddRange(new[] { b - 2, b, b - 1, b - 1, b, b + 1 });
                }
            }
            _bgMesh.Clear();
            _bgMesh.SetVertices(verts);
            _bgMesh.SetColors(cols);
            _bgMesh.SetTriangles(tris, 0);
            _bgMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Update / input
        // ═════════════════════════════════════════════════════════════════════════════
        private void Update()
        {
            if (_session == null || _cam == null) return;
            if (Mathf.Abs(Aspect - _appliedAspect) > 0.001f)
            {
                ClampPan();
                ApplyCamera();
            }

            if (_hintId.HasValue || _pressedId.HasValue || _keyFlashId.HasValue) RebuildHalo();
            UpdateFx();

            if (Mathf.Abs(CurrentWpp - _builtWpp) / Mathf.Max(1e-5f, _builtWpp) > 0.18f && !_pinching)
            {
                RebuildAll();
            }

            if (!IsInputEnabled)
            {
                CancelPointer();
                return;
            }

            HandleWheel();
            if (HandlePinch()) return;
            HandlePointer();
        }

        private void HandleWheel()
        {
            if (Mouse.current == null) return;
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && CanZoom)
            {
                ZoomAround(_zoom * (scroll > 0 ? 1.15f : 1f / 1.15f), Mouse.current.position.ReadValue());
            }
        }

        private bool HandlePinch()
        {
            var ts = Touchscreen.current;
            if (ts == null) return false;
            int active = 0;
            Vector2 p0 = default, p1 = default;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                if (active == 0) p0 = t.position.ReadValue();
                else if (active == 1) p1 = t.position.ReadValue();
                active++;
            }

            if (active >= 2)
            {
                float dist = Vector2.Distance(p0, p1);
                Vector2 mid = (p0 + p1) * 0.5f;
                if (!_pinching)
                {
                    _pinching = true;
                    _pinchStartDist = Mathf.Max(1f, dist);
                    _pinchStartZoom = _zoom;
                    _lastPos = mid;
                    CancelPointer();
                }
                if (CanZoom) ZoomAround(_pinchStartZoom * dist / _pinchStartDist, mid);
                Vector2 delta = mid - _lastPos;
                _pan += delta * CurrentWpp;
                _lastPos = mid;
                ClampPan();
                ApplyCamera();
                return true;
            }

            if (_pinching)
            {
                _pinching = false;
                // Swallow the remaining finger until it lifts so it can't trigger a tap.
                _pointerActive = false;
                _swallowUntilRelease = true;
                RebuildAll();
            }
            return false;
        }

        private bool _swallowUntilRelease;

        private void HandlePointer()
        {
            bool down = PointerDown(out Vector2 pos);
            bool held = PointerHeld(out Vector2 heldPos);
            bool up = PointerUp(out Vector2 upPos);

            if (_swallowUntilRelease)
            {
                if (!held) _swallowUntilRelease = false;
                return;
            }

            if (down)
            {
                _pointerActive = true;
                _downPos = pos;
                _lastPos = pos;
                _downTime = Time.unscaledTime;
                _dragging = false;
                _longPressShown = false;
                _downArrow = PickArrow(pos);
                _pressedId = _downArrow?.Id;
                if (_downArrow != null) _haptics?.LightTick();
                RebuildHalo();
                if (!up) return;
                // Press and release arrived in the same frame (very quick tap): fall through to complete it.
            }

            if (!_pointerActive) return;

            float dragThreshold = Mathf.Max(14f, Screen.dpi > 0 ? Screen.dpi * 0.09f : 14f);
            if (held)
            {
                if (!_dragging && Vector2.Distance(heldPos, _downPos) > dragThreshold)
                {
                    _dragging = true;
                    _pressedId = null;
                    ClearRay();
                    RebuildHalo();
                }

                if (_dragging && IsZoomed)
                {
                    _pan += (heldPos - _lastPos) * CurrentWpp;
                    ClampPan();
                    ApplyCamera();
                }
                _lastPos = heldPos;

                if (!_dragging && !_longPressShown && _downArrow != null && Time.unscaledTime - _downTime > 0.38f)
                {
                    _longPressShown = true;
                    ShowGuideRay(_downArrow);
                    _haptics?.LightTick();
                }
            }

            if (up)
            {
                var target = _downArrow;
                bool wasLong = _longPressShown;
                bool wasDrag = _dragging;
                CancelPointer();
                if (!wasDrag && !wasLong && target != null)
                {
                    TapArrow(target);
                }
            }
        }

        private void CancelPointer()
        {
            if (_pointerActive || _pressedId.HasValue)
            {
                _pointerActive = false;
                _pressedId = null;
                _downArrow = null;
                _dragging = false;
                _longPressShown = false;
                ClearRay();
                RebuildHalo();
            }
        }

        private static bool PointerDown(out Vector2 p)
        {
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) { p = ts.primaryTouch.position.ReadValue(); return true; }
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame) { p = m.position.ReadValue(); return true; }
            p = default;
            return false;
        }

        private static bool PointerHeld(out Vector2 p)
        {
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) { p = ts.primaryTouch.position.ReadValue(); return true; }
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) { p = m.position.ReadValue(); return true; }
            p = default;
            return false;
        }

        private static bool PointerUp(out Vector2 p)
        {
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasReleasedThisFrame) { p = ts.primaryTouch.position.ReadValue(); return true; }
            var m = Mouse.current;
            if (m != null && m.leftButton.wasReleasedThisFrame) { p = m.position.ReadValue(); return true; }
            p = default;
            return false;
        }

        /// <summary>
        /// Forgiving hit-test: nearest stroke within a radius that never drops below ~7 mm of finger,
        /// but also never reaches past half a cell, so dense boards don't mis-select neighbours.
        /// </summary>
        private ArrowEntity PickArrow(Vector2 screen)
        {
            if (!InViewport(screen)) return null;
            Vector2 local = ScreenToLocal(screen);
            float fingerPx = Screen.dpi > 0 ? Screen.dpi * 0.12f : 36f;
            float radius = Mathf.Clamp(fingerPx * CurrentWpp, 0.32f, 0.62f);
            float best = radius * radius;
            ArrowEntity hit = null;
            foreach (var v in _visuals.Values)
            {
                if (v.Busy) continue;
                var c = v.Centre;
                for (int i = 1; i < c.Count; i++)
                {
                    float d = DistSq(local, c[i - 1], c[i]);
                    if (d < best) { best = d; hit = v.Entity; }
                }
                // The arrowhead is the most common tap target: give it a small bonus.
                Vector2 tip = c[c.Count - 1] + DirVec(v.Entity.Direction) * _style.HeadLength * 0.5f;
                float dt = (local - tip).sqrMagnitude * 0.8f;
                if (dt < best) { best = dt; hit = v.Entity; }
            }
            return hit;
        }

        private static float DistSq(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l = ab.sqrMagnitude;
            if (l < 1e-8f) return (p - a).sqrMagnitude;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l);
            return (p - (a + ab * t)).sqrMagnitude;
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Guidance ray (long press)
        // ═════════════════════════════════════════════════════════════════════════════
        private void ShowGuideRay(ArrowEntity arrow)
        {
            var state = _session.CurrentState;
            if (state.IsArrowLocked(arrow) && _visuals.TryGetValue(arrow.Id, out var lv))
            {
                var holder = KeyHolderFor(arrow);
                if (holder != null)
                {
                    Color lc = SealColor(arrow.LockKeyId);
                    lc.a = 0.9f;
                    Vector2 a0 = lv.Centre[0], b0 = holder.Centre[0];
                    float dist = Vector2.Distance(a0, b0);
                    int n = Mathf.Max(2, Mathf.FloorToInt(dist / 0.3f));
                    StrokeMeshBuilder.Begin();
                    for (int i = 1; i < n; i++)
                        StrokeMeshBuilder.AppendDisc(Vector2.Lerp(a0, b0, i / (float)n), _style.HalfWidth * 0.6f, LiveStyle().Fringe, lc, 10);
                    StrokeMeshBuilder.End(_rayMesh);
                    return;
                }
            }
            bool blocked = LayeredSolver.TryFindBlocker(state, arrow, out int blockerId, out var at);
            // From level 21 on the guide is a tracing aid only: it runs to the edge in a neutral colour
            // and never gives a free/blocked verdict (that would make every board risk-free).
            if (!RevealGuideVerdict) blocked = false;
            Vector2 dir = DirVec(arrow.Direction);
            Vector2 start = CellToLocal(arrow.Head) + dir * (_style.HeadLength + 0.18f);
            Vector2 end = blocked ? CellToLocal(at) - dir * 0.42f : CellToLocal(EdgeCell(state, arrow)) + dir * 0.9f;
            Color c = blocked ? _theme.Danger : (RevealGuideVerdict ? _theme.Hint : _theme.InkFor(arrow.ColorId));
            c.a = RevealGuideVerdict ? 0.85f : 0.55f;

            StrokeMeshBuilder.Begin();
            float len = Vector2.Distance(start, end);
            int dots = Mathf.Max(1, Mathf.FloorToInt(len / 0.32f));
            for (int i = 0; i <= dots; i++)
            {
                Vector2 p = Vector2.Lerp(start, end, dots == 0 ? 0 : i / (float)dots);
                StrokeMeshBuilder.AppendDisc(p, _style.HalfWidth * 0.55f, LiveStyle().Fringe, c, 10);
            }
            if (blocked) StrokeMeshBuilder.AppendDisc(end + dir * 0.1f, _style.HalfWidth * 1.3f, LiveStyle().Fringe, c, 16);
            StrokeMeshBuilder.End(_rayMesh);
        }

        private static CellCoord EdgeCell(GridState s, ArrowEntity a)
        {
            var c = a.Head;
            while (s.IsInBounds(c.Step(a.Direction))) c = c.Step(a.Direction);
            return c;
        }

        private void ClearRay()
        {
            if (_rayMesh != null) _rayMesh.Clear();
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Moves
        // ═════════════════════════════════════════════════════════════════════════════
        /// <summary>QA / automation hook: performs exactly what a player's tap on this arrow does.</summary>
        public void SimulateTap(int arrowId)
        {
            if (_session != null && _session.CurrentState.TryGetArrow(arrowId, out var a)) TapArrow(a);
        }

        /// <summary>QA hook: screen position of an arrow's head (for device-level input tests).</summary>
        public Vector2 ArrowHeadScreen(int arrowId)
        {
            if (!_visuals.TryGetValue(arrowId, out var v)) return Vector2.zero;
            Vector2 local = v.Centre[v.Centre.Count - 1];
            return _cam.WorldToScreenPoint(_root.TransformPoint(local));
        }

        private void TapArrow(ArrowEntity arrow)
        {
            if (!_visuals.TryGetValue(arrow.Id, out var v) || v.Busy) return;
            var state = _session.CurrentState;
            if (state.IsArrowLocked(arrow))
            {
                // Locks are visible, so a locked tap never costs a heart: highlight its key arrow instead.
                _audio?.PlayBlocked();
                _haptics?.LightTick();
                var sc = SealColor(arrow.LockKeyId);
                SpawnRing(v.Centre[0], sc, 0.2f, 0.75f, 0.45f);
                var holder = KeyHolderFor(arrow);
                if (holder != null)
                {
                    SpawnRing(holder.Centre[0], sc, 0.2f, 1.1f, 0.7f);
                    _keyFlashId = holder.Entity.Id;
                    _keyFlashColor = sc;
                    _keyFlashUntil = Time.unscaledTime + 2.4f;
                    EnsureVisible(holder);
                }
                OnSealedTap?.Invoke(arrow.Id);
                return;
            }
            bool blocked = LayeredSolver.TryFindBlocker(state, arrow, out int blockerId, out var at);

            if (blocked)
            {
                _combo = 0;
                _audio?.PlayBlocked();
                _haptics?.SoftError();
                StartCoroutine(BounceRoutine(v, at, blockerId));
                OnMistake?.Invoke(arrow.Id, blockerId);
                return;
            }

            var result = _session.TryMove(arrow.Id);
            if (!result.IsValid) return; // locked etc.

            if (_hintId == arrow.Id) _hintId = null;
            _combo = Time.unscaledTime - _lastExitTime < 1.6f ? _combo + 1 : 1;
            _lastExitTime = Time.unscaledTime;
            _audio?.PlayExit(_combo);
            _haptics?.LightTick();
            if (arrow.HasKey)
            {
                foreach (var other in _visuals.Values)
                {
                    if (!other.Entity.HasLock || other.Entity.LockKeyId != arrow.KeyId || other.Busy) continue;
                    RebuildArrow(other); // the ring disappears
                    if (!_reducedMotion) SpawnRing(other.Centre[0], SealColor(arrow.KeyId), 0.15f, 0.9f, 0.55f);
                }
            }
            StartCoroutine(ExitRoutine(v));
            OnArrowReleased?.Invoke(result);
        }

        /// <summary>Builds a track = body centreline + straight run far past the board edge.</summary>
        private List<Vector2> BuildTrack(ArrowVisual v, float extra)
        {
            var track = new List<Vector2>(v.Centre.Count + 1);
            track.AddRange(v.Centre);
            Vector2 dir = DirVec(v.Entity.Direction);
            track.Add(v.Centre[v.Centre.Count - 1] + dir * extra);
            return track;
        }

        private IEnumerator ExitRoutine(ArrowVisual v)
        {
            v.Busy = true;
            var state = _session.CurrentState;
            float span = Mathf.Max(state.Width, state.Height) + 4f + CurrentWpp * Mathf.Max(Screen.width, Screen.height);
            var track = BuildTrack(v, span + v.Length);
            var slice = new List<Vector2>(48);
            var st = _style;

            float distance = v.Length + span;
            // Ribbon physics: brief anticipation, then accelerate to a brisk cruise.
            float speed0 = 4f, accel = 95f, maxSpeed = 46f;
            if (_reducedMotion) { speed0 = 30f; accel = 200f; }
            float s = 0f, vel = speed0, t = 0f;
            float anticipation = _reducedMotion ? 0f : 0.05f;
            Vector2 exitPoint = CellToLocal(EdgeCell(state, v.Entity)) + DirVec(v.Entity.Direction) * 0.5f;
            bool popped = false;

            while (s < distance)
            {
                float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
                t += dt;
                if (t > anticipation)
                {
                    vel = Mathf.Min(maxSpeed, vel + accel * dt);
                    s += vel * dt;
                }
                else
                {
                    s = -0.06f * Mathf.Sin(t / anticipation * Mathf.PI); // tiny pull-back
                }

                StrokeMeshBuilder.Slice(track, Mathf.Max(0f, s), Mathf.Max(0f, s) + v.Length, slice);
                if (s < 0f) { slice.Clear(); slice.AddRange(v.Centre); }
                if (slice.Count >= 2) BuildVisual(v, slice, LiveStyle());

                if (!popped && slice.Count >= 2)
                {
                    Vector2 head = slice[slice.Count - 1];
                    if (Vector2.Dot(head - exitPoint, DirVec(v.Entity.Direction)) > 0f)
                    {
                        popped = true;
                        if (!_reducedMotion) SpawnRing(exitPoint, v.BaseColor, 0.18f, 0.7f, 0.42f);
                    }
                }
                yield return null;
            }

            Destroy(v.Go);
            Destroy(v.Mesh);
            _visuals.Remove(v.Entity.Id);

            if (_session.IsComplete && _visuals.Count == 0)
            {
                StartCoroutine(ClearCelebration());
            }
        }

        private IEnumerator BounceRoutine(ArrowVisual v, CellCoord blockedAt, int blockerId)
        {
            v.Busy = true;
            _visuals.TryGetValue(blockerId, out var blocker);
            Vector2 dir = DirVec(v.Entity.Direction);
            Vector2 headBase = v.Centre[v.Centre.Count - 1];
            Vector2 contact = CellToLocal(blockedAt) - dir * (0.5f + _style.HeadLength * 0.2f);
            float travel = Mathf.Max(0.12f, Vector2.Dot(contact - headBase, dir) - _style.HeadLength);
            var track = BuildTrack(v, travel + 1f);
            var slice = new List<Vector2>(48);

            float goTime = _reducedMotion ? 0.06f : Mathf.Clamp(0.07f + travel * 0.035f, 0.08f, 0.22f);
            float backTime = _reducedMotion ? 0.12f : 0.30f;
            float t = 0f;
            bool hit = false;
            while (t < goTime + backTime)
            {
                t += Time.deltaTime;
                float s;
                if (t < goTime)
                {
                    float u = t / goTime;
                    s = travel * u * u; // accelerate into the collision
                }
                else
                {
                    if (!hit)
                    {
                        hit = true;
                        SpawnRing(contact + dir * 0.3f, _theme.Danger, 0.12f, 0.55f, 0.35f);
                        if (blocker != null) StartCoroutine(FlashRoutine(blocker, dir));
                    }
                    float u = Mathf.Clamp01((t - goTime) / backTime);
                    // Damped spring back to rest.
                    s = travel * Mathf.Exp(-6f * u) * Mathf.Cos(u * 9f) * (1f - u);
                }

                float k = t < goTime ? t / goTime : 1f;
                v.CurrentColor = Color.Lerp(v.BaseColor, _theme.Danger, t < goTime ? k : 1f - Mathf.Clamp01((t - goTime) / backTime));
                StrokeMeshBuilder.Slice(track, Mathf.Max(0f, s), Mathf.Max(0f, s) + v.Length, slice);
                if (slice.Count >= 2) BuildVisual(v, slice, LiveStyle());
                yield return null;
            }

            v.CurrentColor = v.BaseColor;
            v.Busy = false;
            RebuildArrow(v);
        }

        private IEnumerator FlashRoutine(ArrowVisual v, Vector2 push)
        {
            float t = 0f, dur = 0.42f;
            Vector3 basePos = v.Go.transform.localPosition;
            while (t < dur && v.Go != null)
            {
                t += Time.deltaTime;
                float u = t / dur;
                v.CurrentColor = Color.Lerp(_theme.Danger, v.BaseColor, Ease.OutCubic(u));
                float nudge = _reducedMotion ? 0f : Mathf.Sin(u * Mathf.PI) * 0.05f * (1f - u);
                v.Go.transform.localPosition = basePos + (Vector3)(push * nudge);
                if (!v.Busy) RebuildArrow(v);
                yield return null;
            }
            if (v.Go != null) v.Go.transform.localPosition = basePos;
            v.CurrentColor = v.BaseColor;
            if (!v.Busy) RebuildArrow(v);
        }

        /// <summary>Arrows are drawn on like ink, rippling outward from the board centre.</summary>
        private IEnumerator InkReveal()
        {
            IsInputEnabled = false;
            var slice = new List<Vector2>(48);
            float maxR = 0.01f;
            foreach (var v in _visuals.Values) maxR = Mathf.Max(maxR, v.Centre[v.Centre.Count - 1].magnitude);
            float spread = Mathf.Clamp(0.25f + _visuals.Count * 0.006f, 0.3f, 0.6f);
            float draw = 0.34f;
            float t = 0f;
            while (t < spread + draw)
            {
                t += Time.deltaTime;
                foreach (var v in _visuals.Values)
                {
                    float delay = v.Centre[v.Centre.Count - 1].magnitude / maxR * spread;
                    float u = Mathf.Clamp01((t - delay) / draw);
                    if (u <= 0f) { v.Mesh.Clear(); continue; }
                    float e = Ease.OutCubic(u);
                    StrokeMeshBuilder.Slice(v.Centre, 0f, Mathf.Max(0.02f, v.Length * e), slice);
                    var st = LiveStyle();
                    st.HeadLength *= Mathf.Lerp(0.4f, 1f, e);
                    st.HeadHalfWidth *= Mathf.Lerp(0.4f, 1f, e);
                    if (slice.Count >= 2) BuildVisual(v, slice, st);
                }
                yield return null;
            }
            foreach (var v in _visuals.Values) RebuildArrow(v);
            IsInputEnabled = true;
        }

        private IEnumerator ClearCelebration()
        {
            _audio?.PlayLevelComplete();
            _haptics?.MediumSuccess();
            if (!_reducedMotion)
            {
                SpawnRing(Vector2.zero, _theme.Accent, 0.3f, 6f, 1.1f);
                SpawnRing(Vector2.zero, _theme.Inks[1], 0.2f, 4.2f, 0.9f);
                // Grid dots shimmer outward in a wave.
                float t = 0f;
                while (t < 0.9f)
                {
                    t += Time.deltaTime;
                    yield return null;
                }
            }
            else
            {
                yield return new WaitForSeconds(0.25f);
            }
            OnBoardCleared?.Invoke();
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // FX
        // ═════════════════════════════════════════════════════════════════════════════
        private void SpawnRing(Vector2 pos, Color col, float r0, float r1, float life)
        {
            _fx.Add(new Fx { Pos = pos, Born = Time.unscaledTime, Life = life, R0 = r0, R1 = r1, Col = col, Ring = true });
        }

        private void UpdateFx()
        {
            if (_fxMesh == null) return;
            if (_fx.Count == 0)
            {
                if (_fxMesh.vertexCount > 0) _fxMesh.Clear();
                return;
            }
            StrokeMeshBuilder.Begin();
            float now = Time.unscaledTime;
            float fr = LiveStyle().Fringe;
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var f = _fx[i];
                float u = (now - f.Born) / f.Life;
                if (u >= 1f) { _fx.RemoveAt(i); continue; }
                float e = Ease.OutCubic(u);
                float r = Mathf.Lerp(f.R0, f.R1, e);
                Color c = f.Col;
                c.a *= (1f - u) * 0.55f;
                // Ring = thin feathered annulus approximated by a disc with a wide fringe ring.
                float thick = Mathf.Lerp(0.07f, 0.015f, e);
                AppendRing(f.Pos, r, thick, fr, c);
            }
            StrokeMeshBuilder.End(_fxMesh);
        }

        private static readonly List<Vector2> RingPts = new List<Vector2>(66);

        private static void AppendRing(Vector2 c, float r, float halfThick, float fringe, Color col)
        {
            RingPts.Clear();
            const int seg = 48;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                RingPts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            StrokeMeshBuilder.AppendPolyline(RingPts, halfThick, fringe, col);
        }
    }
}
