using System;
using System.Collections;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Presentation;
using ArrowPuzzle.Services.Analytics;
using ArrowPuzzle.Services.Audio;
using ArrowPuzzle.Services.Haptics;
using ArrowPuzzle.Services.Levels;
using ArrowPuzzle.Services.Monetization;
using ArrowPuzzle.Services.Persistence;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ArrowPuzzle.UI
{
    public enum AppScreen { Home, Levels, Themes, Game, Journey }

    /// <summary>
    /// Application coordinator: owns services, the board, and every screen.
    /// UI is built in code on a small design system (<see cref="UiKit"/>) so themes can re-skin live.
    /// </summary>
    public sealed class GameRootController : MonoBehaviour
    {
        public const int BaseHearts = 3;
        private const int LevelsPerPage = 25;
        private const string Wordmark = "arrow freeway";

        // Services
        private ISaveService _save;
        private PlayerProgressData _progress;
        private ILevelRepository _levels;
        private IAudioService _audio;
        private IHapticsService _haptics;
        private IAnalyticsService _analytics;
        private IMonetizationService _monetization;
        private ProgressionMode _mode;

        // Presentation
        private Camera _cam;
        private BoardView _board;
        private UiKit _kit;
        private UiSprites _sprites;
        private ThemePalette _theme;
        private Canvas _canvas;
        private RectTransform _safe;

        // Screens
        private AppScreen _screen;
        private readonly Dictionary<AppScreen, CanvasGroup> _screens = new Dictionary<AppScreen, CanvasGroup>();
        private CanvasGroup _activeSheet;
        private readonly Stack<CanvasGroup> _sheetStack = new Stack<CanvasGroup>();

        // Gameplay state
        private GameSession _session;
        private LevelDefinition _def;
        private bool _isDaily;
        private int _hearts;
        private int _mistakes;
        private int _hintsUsedThisLevel;
        private float _levelStartTime;
        private bool _resolved;

        // Home refs
        private TextMeshProUGUI _homeLevelNumber, _homeLevelMeta, _homeStars;
        private RectTransform _homeEmblem;

        // Game refs
        private TextMeshProUGUI _gameTitle, _gameSubtitle, _hintBadgeText, _coachText;
        private Image[] _heartImages;
        private RectTransform _heartsRow;
        private AmbientBackdrop _ambient;

        // Milestones / journey
        private TextMeshProUGUI _homeMilestoneTitle, _homeMilestoneReward;
        private Image _homeMilestoneFill;
        private RectTransform _journeyList;
        private TextMeshProUGUI[] _journeyStats;
        private CanvasGroup _milestoneSheet;
        private TextMeshProUGUI _msTitle, _msBadge, _msHeartsLabel, _msThemeName, _msThemeSub;
        private RectTransform _msHeartsRow, _msThemeCard;
        private Image _msThemeBg;
        private Image[] _msThemeMarks;
        private Button _msTryTheme;
        private WorldThemeId _msThemeId;
        private Image _progressFill;
        private RectTransform _boardArea, _progressTrack, _controlBar, _bottomBand;
        private const float ControlBarY = 72f;      // bottom of the 152-tall control bar
        private const float ProgressBarY = 258f;    // 34 above the bar's top (224)
        private const float BoardBottomInset = 294f; // 28 above the progress bar
        private Button _fitButton;
        private CanvasGroup _zoomBands;
        private Button _lightSeg, _darkSeg;
        private CanvasGroup _coachGroup;

        // Levels refs
        private int _levelsChapter = 1;
        private RectTransform _levelsGrid;
        private TextMeshProUGUI _levelsChapterLabel, _levelsSummary, _levelsPage;

        // Themes refs
        private RectTransform _themesList;
        private ThemePalette _previewTheme;
        private Button _themeApplyButton;
        private TextMeshProUGUI _themeApplyLabel;

        // Sheets
        private CanvasGroup _completeSheet, _failSheet, _settingsSheet;
        private TextMeshProUGUI _completeTitle, _completeSub, _completeStats, _failHintLabel;
        private Image[] _completeStars;
        private RectTransform _unlockChip;
        private TextMeshProUGUI _unlockChipText;
        private Button _failHintButton;
        private RectTransform _settingsGameRow, _settingsMenuRow;

        // Toast
        private CanvasGroup _toast;
        private TextMeshProUGUI _toastText;
        private Coroutine _toastRoutine;

        private Coroutine _themeRoutine;
        private Vector2 _lastScreen;
        private bool _fitShownZoomed = true;

        public AppScreen CurrentScreen => _screen;
        public BoardView Board => _board;
        public GameSession Session => _session;
        public int Hearts => _hearts;
        public int MaxHeartsNow => _progress.MaxHearts;

        // ═════════════════════════════════════════════════════════════════════════════
        // Boot
        // ═════════════════════════════════════════════════════════════════════════════
        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Input.multiTouchEnabled = true;
            EnsureEventSystem();

            _save = new JsonSaveService();
            _progress = _save.Load();
            _progress.EnsureDefaults();
            _levels = new JsonLevelRepository();
            _monetization = new LocalMonetizationService(_progress, _save);
            _analytics = new LocalPrivacyAnalyticsService(_progress);
            _mode = (Debug.isDebugBuild || Application.isEditor) ? ProgressionConfig.DefaultMode : ProgressionMode.Production;

            var sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            var bgm = gameObject.AddComponent<AudioSource>();
            bgm.playOnAwake = false;
            _audio = new ProceduralAudioService(sfx, bgm)
            {
                SfxVolume = _progress.settings.sfxVolume,
                MusicVolume = _progress.settings.musicVolume
            };
            _haptics = new MobileHapticsService { IsEnabled = _progress.settings.hapticsEnabled };
            MobileHapticsService.EnsurePermissionReference();

            int themeId = Mathf.Clamp(_progress.settings.selectedThemeId, 0, ThemePalette.ThemeCount - 1);
            if (!_progress.IsThemeUnlocked(themeId)) themeId = 0;
            _theme = ThemePalette.CreateForWorld((WorldThemeId)themeId);
            _audio.SetWorldAtmosphere(themeId % 5);

            _cam = Camera.main;
            if (_cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                _cam = camGo.AddComponent<Camera>();
            }
            var vol = GameObject.Find("Global Volume");
            if (vol != null) vol.SetActive(false);
            _cam.allowHDR = false;
            _cam.allowMSAA = false;
            // The board is flat vector ink: no post-processing (vignette/tonemapping would grey the paper).
            var urp = _cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (urp != null)
            {
                urp.renderPostProcessing = false;
                urp.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
            }

            var ambientGo = new GameObject("Ambient");
            ambientGo.transform.SetParent(transform, false);
            _ambient = ambientGo.AddComponent<AmbientBackdrop>();
            _ambient.Initialize(_cam, _theme, _progress.settings.reducedMotion);

            var boardGo = new GameObject("Board");
            boardGo.transform.SetParent(transform, false);
            _board = boardGo.AddComponent<BoardView>();
            _board.Initialize(_cam, _theme, _audio, _haptics, _progress.settings.reducedMotion);
            _board.SetShowGrid(_progress.settings.showGrid);
            _board.OnMistake += HandleMistake;
            _board.OnSealedTap += HandleSealedTap;
            _board.OnArrowReleased += HandleArrowReleased;
            _board.OnBoardCleared += HandleBoardCleared;

            _sprites = new UiSprites();
            _kit = new UiKit(_sprites, _theme);
            _kit.OnClick = () => _audio.PlayUiClick();

            BuildCanvas();
            ShowScreen(AppScreen.Home, instant: true);
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildCanvas()
        {
            var go = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.3f;

            _safe = UiKit.Stretch(UiKit.Rect("Safe", go.transform));
            _safe.gameObject.AddComponent<SafeAreaFitter>();

            BuildHome();
            BuildGame();
            BuildLevels();
            BuildThemes();
            BuildJourney();
            BuildCompleteSheet();
            BuildMilestoneSheet();
            BuildFailSheet();
            BuildSettingsSheet();
            BuildToast();
        }

        private CanvasGroup NewScreen(AppScreen id)
        {
            var rt = UiKit.Stretch(UiKit.Rect(id.ToString(), _safe));
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            _screens[id] = cg;
            rt.gameObject.SetActive(false);
            return cg;
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Home
        // ═════════════════════════════════════════════════════════════════════════════
        private void BuildHome()
        {
            var root = NewScreen(AppScreen.Home).transform;

            var themesBtn = _kit.IconButton("Themes", root, _sprites.Palette, () => ShowScreen(AppScreen.Themes));
            UiKit.Place((RectTransform)themesBtn.transform, 0, 1, 48, -40, 112, 112);
            var settingsBtn = _kit.IconButton("Settings", root, _sprites.Gear, () => OpenSettings(false));
            UiKit.Place((RectTransform)settingsBtn.transform, 1, 1, -48, -40, 112, 112);

            var emblem = _kit.Icon("Emblem", root, _sprites.Emblem, Role.Text, 210);
            _homeEmblem = emblem.rectTransform;
            UiKit.Place(_homeEmblem, 0.5f, 0.5f, 0, 560, 190, 190);
            var emblemAccent = _kit.Icon("EmblemGlow", _homeEmblem, _sprites.SoftDot, Role.Accent, 60, 0.0f);
            emblemAccent.rectTransform.anchoredPosition = new Vector2(44, 76);

            var word = _kit.Text("Wordmark", root, Wordmark, 132, Weight.Light, Role.Text, TextAlignmentOptions.Center, 2f);
            UiKit.Place(word.rectTransform, 0.5f, 0.5f, 0, 360, 900, 200);
            var tag = _kit.Text("Tagline", root, "ARROW  PUZZLE", 30, Weight.Medium, Role.TextMuted, TextAlignmentOptions.Center, 22f);
            UiKit.Place(tag.rectTransform, 0.5f, 0.5f, 0, 250, 900, 50);

            var lvlCaption = _kit.Text("LevelCaption", root, "LEVEL", 28, Weight.Medium, Role.TextMuted, TextAlignmentOptions.Center, 18f);
            UiKit.Place(lvlCaption.rectTransform, 0.5f, 0.5f, 0, 40, 600, 44);
            _homeLevelNumber = _kit.Text("LevelNumber", root, "1", 148, Weight.Light, Role.Text);
            UiKit.Place(_homeLevelNumber.rectTransform, 0.5f, 0.5f, 0, -60, 600, 170);
            _homeLevelMeta = _kit.Text("LevelMeta", root, "", 34, Weight.Regular, Role.TextMuted);
            UiKit.Place(_homeLevelMeta.rectTransform, 0.5f, 0.5f, 0, -162, 900, 50);

            // Next-milestone card: always something concrete to look forward to.
            var card = _kit.Button("Milestone", root, _sprites.RoundedLarge, Role.Surface, () => ShowScreen(AppScreen.Journey));
            var crt = UiKit.Place((RectTransform)card.transform, 0.5f, 0, 0, 500, 820, 168);
            _kit.Stroke(card.transform, _sprites.RoundedLarge);
            var trophy = _kit.Icon("Trophy", card.transform, _sprites.Trophy, Role.Accent, 64);
            UiKit.Place(trophy.rectTransform, 0, 0.5f, 40, 0, 64, 64);
            _homeMilestoneTitle = _kit.Text("Title", card.transform, "", 32, Weight.Medium, Role.Text, TextAlignmentOptions.Left);
            UiKit.Place(_homeMilestoneTitle.rectTransform, 0, 1, 132, -26, 640, 44);
            _homeMilestoneReward = _kit.Text("Reward", card.transform, "", 27, Weight.Regular, Role.TextMuted, TextAlignmentOptions.Left);
            UiKit.Place(_homeMilestoneReward.rectTransform, 0, 1, 132, -72, 640, 40);
            var track = _kit.Box("Track", card.transform, _sprites.Pill, Role.Text, 0.08f, 6f);
            UiKit.Place(track.rectTransform, 0, 0, 132, 30, 640, 10);
            _homeMilestoneFill = _kit.Box("Fill", track.rectTransform, _sprites.Pill, Role.Accent, 1f, 6f);
            var frt = _homeMilestoneFill.rectTransform;
            frt.anchorMin = new Vector2(0, 0);
            frt.anchorMax = new Vector2(0, 1);
            frt.pivot = new Vector2(0, 0.5f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = new Vector2(10, 0);

            var play = _kit.PrimaryButton("Play", root, "Play", _sprites.Play, () => StartLevel(_progress.currentLevelId));
            UiKit.Place((RectTransform)play.transform, 0.5f, 0, 0, 300, 720, 152);
            _kit.Shadow(root, (RectTransform)play.transform, 30, -14, 0.16f);

            var levelsBtn = _kit.SoftButton("Levels", root, "Levels", _sprites.Levels, () => ShowScreen(AppScreen.Levels));
            UiKit.Place((RectTransform)levelsBtn.transform, 0.5f, 0, -186, 140, 348, 124);
            var dailyBtn = _kit.SoftButton("Daily", root, "Daily", _sprites.Calendar, StartDaily);
            UiKit.Place((RectTransform)dailyBtn.transform, 0.5f, 0, 186, 140, 348, 124);

            _homeStars = _kit.Text("Stars", root, "", 28, Weight.Regular, Role.TextMuted);
            UiKit.Place(_homeStars.rectTransform, 0.5f, 0, 0, 56, 900, 44);
        }

        private void RefreshHome()
        {
            int id = Mathf.Clamp(_progress.currentLevelId, 1, _levels.TotalLevels);
            _homeLevelNumber.text = id.ToString();
            var def = _levels.GetLevel(id);
            int chapter = (id - 1) / PlayerProgressData.MilestoneInterval + 1;
            _homeLevelMeta.text = def != null ? $"{def.silhouette}  ·  {TierOf(def)}  ·  Chapter {chapter}" : $"Chapter {chapter}";
            int stars = _progress.GetTotalStars();
            _homeStars.text = $"{_progress.completedLevels.Count} of {_levels.TotalLevels} cleared  ·  {stars} stars  ·  {_progress.MaxHearts} hearts";

            int next = NextMilestone();
            if (next <= 0)
            {
                _homeMilestoneTitle.text = "Every milestone reached";
                _homeMilestoneReward.text = $"Master of all {_levels.TotalLevels} levels";
                SetFill(_homeMilestoneFill, 1f);
            }
            else
            {
                int from = next - PlayerProgressData.MilestoneInterval;
                int done = 0;
                for (int l = from + 1; l <= next; l++) if (_progress.IsLevelCompleted(l)) done++;
                _homeMilestoneTitle.text = $"Next milestone  ·  Level {next}";
                _homeMilestoneReward.text = $"+1 heart  ·  {ThemeForMilestone(next).WorldName} theme  ·  {BadgeName(next)} badge";
                SetFill(_homeMilestoneFill, done / (float)PlayerProgressData.MilestoneInterval);
            }
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Game HUD
        // ═════════════════════════════════════════════════════════════════════════════
        private void BuildGame()
        {
            var root = NewScreen(AppScreen.Game).transform;
            // Let taps fall through to the board everywhere except on controls.
            root.GetComponent<CanvasGroup>().blocksRaycasts = true;

            var back = _kit.IconButton("Back", root, _sprites.Back, GoHome);
            UiKit.Place((RectTransform)back.transform, 0, 1, 48, -40, 112, 112);
            var pause = _kit.IconButton("Settings", root, _sprites.Gear, () => OpenSettings(true));
            UiKit.Place((RectTransform)pause.transform, 1, 1, -48, -40, 112, 112);

            _gameTitle = _kit.Text("Title", root, "Level 1", 50, Weight.Medium, Role.Text);
            UiKit.Place(_gameTitle.rectTransform, 0.5f, 1, 0, -44, 600, 64);
            _gameSubtitle = _kit.Text("Subtitle", root, "", 26, Weight.Medium, Role.TextMuted, TextAlignmentOptions.Center, 14f);
            UiKit.Place(_gameSubtitle.rectTransform, 0.5f, 1, 0, -112, 600, 40);

            _heartsRow = UiKit.Place(UiKit.Rect("Hearts", root), 0.5f, 1, 0, -176, 900, 56);
            _heartImages = new Image[PlayerProgressData.HeartCap];
            for (int i = 0; i < _heartImages.Length; i++)
            {
                var h = _kit.Icon($"Heart{i}", _heartsRow, _sprites.Heart, Role.Danger, 54);
                _heartImages[i] = h;
            }

            // Bottom section, measured from the safe-area bottom edge (canvas units):
            //   buttons 72..224 · 34 gap · progress bar 258..266 · 28 gap · board area from 294.
            // The board is bottom-aligned inside its area (BoardView), so it sits right on the progress bar.
            _boardArea = UiKit.Stretch(UiKit.Rect("BoardArea", root), 28, BoardBottomInset, 28, 276);

            // While zoomed, the board can pan under the header and bottom bar: soft backdrop bands
            // (fading in only then) keep the HUD legible.
            var bands = UiKit.Stretch(UiKit.Rect("ZoomBands", root));
            bands.SetAsFirstSibling();
            _zoomBands = bands.gameObject.AddComponent<CanvasGroup>();
            _zoomBands.blocksRaycasts = false;
            _zoomBands.alpha = 0f;
            var topBand = _kit.Box("Top", bands, null, Role.Background, 0.96f);
            topBand.rectTransform.anchorMin = new Vector2(0, 1);
            topBand.rectTransform.anchorMax = new Vector2(1, 1);
            topBand.rectTransform.offsetMin = new Vector2(0, -276);
            topBand.rectTransform.offsetMax = new Vector2(0, 400);
            var bottomBand = _kit.Box("Bottom", bands, null, Role.Background, 0.96f);
            bottomBand.rectTransform.anchorMin = new Vector2(0, 0);
            bottomBand.rectTransform.anchorMax = new Vector2(1, 0);
            bottomBand.rectTransform.offsetMin = new Vector2(0, -400);
            bottomBand.rectTransform.offsetMax = new Vector2(0, BoardBottomInset - 10);
            _bottomBand = bottomBand.rectTransform;

            _progressTrack = UiKit.Place(_kit.Box("ProgressTrack", root, _sprites.Pill, Role.SurfaceStroke, 1f, 6f).rectTransform, 0.5f, 0, 0, ProgressBarY, 520, 8);
            _kit.SetRole(_progressTrack.GetComponent<Image>(), Role.Text, 0.08f);
            _progressFill = _kit.Box("ProgressFill", _progressTrack, _sprites.Pill, Role.Text, 0.55f, 6f);
            var pf = _progressFill.rectTransform;
            pf.anchorMin = new Vector2(0, 0);
            pf.anchorMax = new Vector2(0, 1);
            pf.pivot = new Vector2(0, 0.5f);
            pf.offsetMin = Vector2.zero;
            pf.offsetMax = new Vector2(8, 0);

            // Control bar: three icon-only buttons on one shared centre line, evenly spaced. The bar is
            // a fixed-width group centred at the bottom, so spacing stays balanced on every aspect ratio
            // (the canvas scales with screen size; on wide screens the group simply stays centred).
            var bar = UiKit.Place(UiKit.Rect("ControlBar", root), 0.5f, 0, 0, ControlBarY, 600, 152);
            _controlBar = bar;
            const float side = 224f;

            var restart = _kit.IconButton("Restart", bar, _sprites.Restart, () => RestartLevel(true));
            UiKit.Place((RectTransform)restart.transform, 0.5f, 0.5f, -side, 0, 116, 116);

            var hint = _kit.Button("Hint", bar, _sprites.Circle, Role.Primary, UseHint);
            UiKit.Place((RectTransform)hint.transform, 0.5f, 0.5f, 0, 0, 152, 152);
            _kit.Shadow(bar, (RectTransform)hint.transform, 26, -12, 0.18f);
            var bulb = _kit.Icon("Bulb", hint.transform, _sprites.Bulb, Role.PrimaryText, 70);
            bulb.rectTransform.anchoredPosition = new Vector2(0, 2);
            var badge = _kit.Box("Badge", hint.transform, _sprites.Circle, Role.Accent);
            UiKit.Place(badge.rectTransform, 1, 1, 6, 6, 56, 56);
            _hintBadgeText = _kit.Text("Count", badge.transform, "5", 30, Weight.SemiBold, Role.Background);
            UiKit.Stretch(_hintBadgeText.rectTransform);
            _hintBadgeText.color = Color.white;

            // Zoom toggle: magnifier-plus zooms into the board centre; while zoomed it shows
            // magnifier-minus and returns to the full board. Always available.
            _fitButton = _kit.IconButton("Zoom", bar, _sprites.ZoomIn, () => { _board.ToggleZoom(); _fitShownZoomed = !_board.IsZoomed; });
            UiKit.Place((RectTransform)_fitButton.transform, 0.5f, 0.5f, side, 0, 116, 116);

            // Coach tips sit under the hearts: the board now hugs the bottom controls, and any spare
            // height is above it.
            var coach = UiKit.Place(UiKit.Rect("Coach", root), 0.5f, 1, 0, -226, 960, 44);
            _coachGroup = coach.gameObject.AddComponent<CanvasGroup>();
            _coachGroup.blocksRaycasts = false;
            _coachText = _kit.Text("CoachText", coach, "", 30, Weight.Regular, Role.TextMuted);
            UiKit.Stretch(_coachText.rectTransform);
            _coachGroup.alpha = 0f;
        }

        private void RefreshHud()
        {
            if (_def == null) return;
            _gameTitle.text = _isDaily ? "Daily puzzle" : $"Level {_def.id}";
            _gameSubtitle.text = $"{(_def.silhouette ?? "").ToUpperInvariant()}  ·  {TierOf(_def).ToUpperInvariant()}";
            int max = _progress.MaxHearts;
            float size = max <= 5 ? 54f : max <= 9 ? 46f : 40f;
            float step = size + (max <= 5 ? 18f : 12f);
            for (int i = 0; i < _heartImages.Length; i++)
            {
                bool shown = i < max;
                _heartImages[i].gameObject.SetActive(shown);
                if (!shown) continue;
                var hr = _heartImages[i].rectTransform;
                hr.sizeDelta = new Vector2(size, size);
                hr.anchoredPosition = new Vector2((i - (max - 1) * 0.5f) * step, 0);
                bool full = i < _hearts;
                _heartImages[i].sprite = full ? _sprites.Heart : _sprites.HeartEmpty;
                _kit.SetRole(_heartImages[i], full ? Role.Danger : Role.TextMuted, full ? 1f : 0.45f);
            }
            _hintBadgeText.text = _progress.hintBalance > 0 ? _progress.hintBalance.ToString() : "+";
            UpdateProgressBar(false);
        }

        private void UpdateProgressBar(bool animate)
        {
            if (_session == null || _def == null) return;
            float total = Mathf.Max(1, _def.paths.Count);
            float done = 1f - _session.CurrentState.Arrows.Count / total;
            float w = _progressTrack.rect.width;
            var pf = _progressFill.rectTransform;
            float target = Mathf.Max(8f, w * done);
            if (!animate)
            {
                pf.offsetMax = new Vector2(target, 0);
                return;
            }
            float from = pf.offsetMax.x;
            StartCoroutine(UiKit.Tween(0.25f, Ease.OutCubic, t => pf.offsetMax = new Vector2(Mathf.Lerp(from, target, t), 0)));
        }

        private void UpdateBoardViewport()
        {
            if (_boardArea == null || _board == null) return;
            ApplyBottomLift(0f);
            PushViewport();
            // Tall screens with a width-limited board: the board sits on the progress bar, so all spare
            // height would pile up under the hearts. Lift the bottom stack (controls, bar, board) by part
            // of it, capped so the controls stay within easy thumb reach.
            if (_screen == AppScreen.Game && _session != null)
            {
                float canvasH = ((RectTransform)_safe).rect.height;
                float spare = _board.SpareHeightFraction * canvasH;
                // Split spare height evenly: half lifts the bottom group, half stays above the board.
                float lift = Mathf.Clamp(spare * 0.5f, 0f, 130f);
                if (lift > 4f)
                {
                    ApplyBottomLift(lift);
                    PushViewport();
                }
            }
        }

        private void ApplyBottomLift(float lift)
        {
            if (_controlBar != null) _controlBar.anchoredPosition = new Vector2(0, ControlBarY + lift);
            if (_progressTrack != null) _progressTrack.anchoredPosition = new Vector2(0, ProgressBarY + lift);
            _boardArea.offsetMin = new Vector2(_boardArea.offsetMin.x, BoardBottomInset + lift);
            if (_bottomBand != null) _bottomBand.offsetMax = new Vector2(0, BoardBottomInset + lift - 10);
        }

        private void PushViewport()
        {
            Canvas.ForceUpdateCanvases();
            // Normalise against the canvas's own rect so both come from the same layout pass.
            var area = new Vector3[4];
            var full = new Vector3[4];
            _boardArea.GetWorldCorners(area);
            ((RectTransform)_canvas.transform).GetWorldCorners(full);
            float w = Mathf.Max(1f, full[2].x - full[0].x), h = Mathf.Max(1f, full[2].y - full[0].y);
            var n = new UnityEngine.Rect((area[0].x - full[0].x) / w, (area[0].y - full[0].y) / h,
                (area[2].x - area[0].x) / w, (area[2].y - area[0].y) / h);
            _board.SetViewportNormalized(n);
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Levels
        // ═════════════════════════════════════════════════════════════════════════════
        private void BuildLevels()
        {
            var root = NewScreen(AppScreen.Levels).transform;
            var back = _kit.IconButton("Back", root, _sprites.Back, () => ShowScreen(AppScreen.Home));
            UiKit.Place((RectTransform)back.transform, 0, 1, 48, -40, 112, 112);
            var title = _kit.Text("Title", root, "Levels", 56, Weight.Medium, Role.Text);
            UiKit.Place(title.rectTransform, 0.5f, 1, 0, -64, 600, 70);
            _levelsSummary = _kit.Text("Summary", root, "", 30, Weight.Regular, Role.TextMuted);
            UiKit.Place(_levelsSummary.rectTransform, 0.5f, 1, 0, -138, 900, 44);

            _levelsChapterLabel = _kit.Text("Chapter", root, "", 30, Weight.Medium, Role.TextMuted, TextAlignmentOptions.Center, 14f);
            UiKit.Place(_levelsChapterLabel.rectTransform, 0.5f, 1, 0, -236, 900, 44);

            _levelsGrid = UiKit.Place(UiKit.Rect("Grid", root), 0.5f, 0.5f, 0, -10, 960, 1000);

            var prev = _kit.IconButton("Prev", root, _sprites.Back, () => ChangeChapter(-1), 120, 52);
            UiKit.Place((RectTransform)prev.transform, 0.5f, 0, -150, 110, 120, 120);
            var next = _kit.IconButton("Next", root, _sprites.Back, () => ChangeChapter(1), 120, 52);
            UiKit.Place((RectTransform)next.transform, 0.5f, 0, 150, 110, 120, 120);
            next.transform.Find("Icon").localScale = new Vector3(-1, 1, 1);
            _levelsPage = _kit.Text("Page", root, "", 30, Weight.Medium, Role.TextMuted);
            UiKit.Place(_levelsPage.rectTransform, 0.5f, 0, 0, 140, 200, 60);
        }

        private int ChapterCount => Mathf.Max(1, (_levels.TotalLevels + LevelsPerPage - 1) / LevelsPerPage);

        private void ChangeChapter(int delta)
        {
            _levelsChapter = Mathf.Clamp(_levelsChapter + delta, 1, ChapterCount);
            RefreshLevels(animate: true);
        }

        private bool IsUnlocked(int id) => _mode == ProgressionMode.Development || id <= _progress.highestUnlockedLevel;

        private void RefreshLevels(bool animate)
        {
            for (int i = _levelsGrid.childCount - 1; i >= 0; i--) Destroy(_levelsGrid.GetChild(i).gameObject);
            int pageStart = (_levelsChapter - 1) * LevelsPerPage + 1;
            int chapterNo = (pageStart - 1) / PlayerProgressData.MilestoneInterval + 1;
            _levelsChapterLabel.text = $"CHAPTER {chapterNo}  ·  {pageStart}–{Mathf.Min(_levels.TotalLevels, pageStart + LevelsPerPage - 1)}";
            _levelsPage.text = $"{_levelsChapter} / {ChapterCount}";
            _levelsSummary.text = $"{_progress.completedLevels.Count} cleared  ·  {_progress.GetTotalStars()} stars";

            const int cols = 5;
            const float cell = 164f, gap = 26f;
            float gridW = cols * cell + (cols - 1) * gap;
            int start = pageStart;
            for (int k = 0; k < LevelsPerPage; k++)
            {
                int id = start + k;
                if (id > _levels.TotalLevels) break;
                int r = k / cols, c = k % cols;
                float x = -gridW * 0.5f + cell * 0.5f + c * (cell + gap);
                float y = 400f - r * (cell + gap + 8f);
                bool done = _progress.IsLevelCompleted(id);
                bool current = id == _progress.currentLevelId;
                bool open = IsUnlocked(id);

                Role bg = current ? Role.Primary : Role.Surface;
                var b = _kit.Button($"L{id}", _levelsGrid, _sprites.RoundedLarge, bg, () =>
                {
                    if (IsUnlocked(id)) StartLevel(id);
                    else Toast("Finish earlier levels to unlock");
                });
                var rt = UiKit.Place((RectTransform)b.transform, 0.5f, 0.5f, x, y, cell, cell);
                if (!current) _kit.Stroke(b.transform, _sprites.RoundedLarge);

                if (open)
                {
                    if (id % PlayerProgressData.MilestoneInterval == 0)
                    {
                        var mk = _kit.Icon("Milestone", b.transform, _sprites.Trophy, current ? Role.PrimaryText : Role.Accent, 30);
                        UiKit.Place(mk.rectTransform, 1, 1, -14, -14, 30, 30);
                    }
                    var n = _kit.Text("N", b.transform, id.ToString(), 50, Weight.Regular, current ? Role.PrimaryText : Role.Text);
                    UiKit.Place(n.rectTransform, 0.5f, 0.5f, 0, done ? 14 : 0, cell, 80);
                    if (done)
                    {
                        int stars = _progress.GetLevelRecord(id)?.stars ?? 0;
                        for (int s = 0; s < 3; s++)
                        {
                            var dot = _kit.Icon("S", b.transform, s < stars ? _sprites.Star : _sprites.StarEmpty,
                                current ? Role.PrimaryText : (s < stars ? Role.Accent : Role.TextMuted), 30, s < stars ? 1f : 0.5f);
                            dot.rectTransform.anchoredPosition = new Vector2((s - 1) * 30, -42);
                        }
                    }
                }
                else
                {
                    _kit.Icon("Lock", b.transform, _sprites.Lock, Role.TextMuted, 52, 0.7f);
                }

                if (animate && !_progress.settings.reducedMotion)
                {
                    var cg = b.gameObject.AddComponent<CanvasGroup>();
                    cg.alpha = 0f;
                    float delay = k * 0.012f;
                    StartCoroutine(Delayed(delay, () => StartCoroutine(UiKit.Tween(0.22f, Ease.OutCubic, t =>
                    {
                        if (cg == null) return;
                        cg.alpha = t;
                        rt.anchoredPosition = new Vector2(x, y - 18f * (1 - t));
                    }))));
                }
            }
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Themes
        // ═════════════════════════════════════════════════════════════════════════════
        private void BuildThemes()
        {
            var root = NewScreen(AppScreen.Themes).transform;
            var back = _kit.IconButton("Back", root, _sprites.Back, () => { RevertPreview(); ShowScreen(AppScreen.Home); });
            UiKit.Place((RectTransform)back.transform, 0, 1, 48, -40, 112, 112);
            var title = _kit.Text("Title", root, "Themes", 56, Weight.Medium, Role.Text);
            UiKit.Place(title.rectTransform, 0.5f, 1, 0, -64, 600, 70);
            var sub = _kit.Text("Sub", root, "Tap to preview", 30, Weight.Regular, Role.TextMuted);
            UiKit.Place(sub.rectTransform, 0.5f, 1, 0, -138, 900, 44);

            // Appearance: Light and Dark are standard and free. One tap switches.
            var seg = UiKit.Place(UiKit.Rect("Appearance", root), 0.5f, 1, 0, -230, 600, 96);
            var segBg = _kit.Box("Bg", seg, _sprites.Pill, Role.Text, 0.07f);
            UiKit.Stretch(segBg.rectTransform);
            _lightSeg = _kit.Button("Light", seg, _sprites.Pill, Role.Surface, () => SetDarkMode(false));
            UiKit.Place((RectTransform)_lightSeg.transform, 0, 0.5f, 8, 0, 288, 80);
            var lt = _kit.Text("L", _lightSeg.transform, "Light", 32, Weight.Medium, Role.Text);
            UiKit.Stretch(lt.rectTransform);
            _darkSeg = _kit.Button("Dark", seg, _sprites.Pill, Role.Surface, () => SetDarkMode(true));
            UiKit.Place((RectTransform)_darkSeg.transform, 1, 0.5f, -8, 0, 288, 80);
            var dt = _kit.Text("D", _darkSeg.transform, "Dark", 32, Weight.Medium, Role.Text);
            UiKit.Stretch(dt.rectTransform);

            _themesList = UiKit.Place(UiKit.Rect("List", root), 0.5f, 0.5f, 0, -10, 980, 1400);

            _themeApplyButton = _kit.PrimaryButton("Apply", root, "Use theme", null, ApplyPreviewedTheme);
            UiKit.Place((RectTransform)_themeApplyButton.transform, 0.5f, 0, 0, 110, 720, 140);
            _themeApplyLabel = _themeApplyButton.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void RefreshThemes()
        {
            for (int i = _themesList.childCount - 1; i >= 0; i--) Destroy(_themesList.GetChild(i).gameObject);
            var previewId = (_previewTheme ?? _theme).WorldId;
            const float w = 470f, h = 196f, gap = 20f;
            bool darkNow = (_previewTheme ?? _theme).IsDark;
            if (_lightSeg != null)
            {
                _kit.SetRole(_lightSeg.GetComponent<Image>(), darkNow ? Role.None : Role.Surface, darkNow ? 0f : 1f);
                _kit.SetRole(_darkSeg.GetComponent<Image>(), darkNow ? Role.Surface : Role.None, darkNow ? 1f : 0f);
            }
            // Light and Dark (the two standard themes) lead the grid; milestone rewards follow.
            var order = new List<int> { (int)WorldThemeId.Porcelain, (int)WorldThemeId.Night };
            for (int k = 1; k < ThemePalette.ThemeCount; k++) if (k != (int)WorldThemeId.Night) order.Add(k);
            for (int slot = 0; slot < order.Count; slot++)
            {
                int i = order[slot];
                var pal = ThemePalette.CreateForWorld((WorldThemeId)i);
                bool unlocked = _progress.IsThemeUnlocked(i);
                int r = slot / 2, c = slot % 2;
                float x = (c == 0 ? -1 : 1) * (w + gap) * 0.5f;
                float y = 560f - r * (h + gap);
                if (slot == order.Count - 1 && order.Count % 2 == 1) x = 0;

                int captured = i;
                var card = _kit.Button($"Theme{i}", _themesList, _sprites.RoundedLarge, Role.None, () => PreviewTheme((WorldThemeId)captured));
                var rt = UiKit.Place((RectTransform)card.transform, 0.5f, 0.5f, x, y, w, h);
                var bg = card.GetComponent<Image>();
                bg.color = pal.Background;
                bool selected = (int)previewId == i;
                var ring = _kit.Box("Ring", _themesList, _sprites.RoundedLarge, selected ? Role.Text : Role.SurfaceStroke, selected ? 1f : 1f);
                var follow = ring.gameObject.AddComponent<FollowRect>();
                follow.Target = rt;
                follow.Pad = selected ? 5f : 2f;
                ring.rectTransform.SetSiblingIndex(rt.GetSiblingIndex());

                // Miniature: three winding marks in the theme's own inks.
                for (int k = 0; k < 3; k++)
                {
                    var mark = new GameObject("Mark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    mark.transform.SetParent(card.transform, false);
                    mark.sprite = _sprites.Emblem;
                    mark.color = pal.Inks[k * 2 % pal.Inks.Length];
                    mark.raycastTarget = false;
                    UiKit.Place(mark.rectTransform, 0.5f, 0.5f, -96 + k * 96, 44, 78, 78);
                    mark.rectTransform.localEulerAngles = new Vector3(0, 0, k == 1 ? 180 : 0);
                }

                var name = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                name.transform.SetParent(card.transform, false);
                name.font = _kit.Font(Weight.Medium);
                name.fontSize = 38;
                name.text = pal.WorldName;
                name.color = pal.Text;
                name.alignment = TextAlignmentOptions.Left;
                name.raycastTarget = false;
                UiKit.Place(name.rectTransform, 0, 0, 30, 56, 400, 46);

                var subT = new GameObject("Sub", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                subT.transform.SetParent(card.transform, false);
                subT.font = _kit.Font(Weight.Regular);
                subT.fontSize = 25;
                subT.text = unlocked ? pal.WorldSubtitle : $"Milestone reward · level {pal.UnlockLevel}";
                subT.color = pal.TextMuted;
                subT.alignment = TextAlignmentOptions.Left;
                subT.raycastTarget = false;
                UiKit.Place(subT.rectTransform, 0, 0, 30, 20, 420, 36);

                if (!unlocked)
                {
                    var lockImg = new GameObject("Lock", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    lockImg.transform.SetParent(card.transform, false);
                    lockImg.sprite = _sprites.Lock;
                    lockImg.color = pal.TextMuted;
                    lockImg.raycastTarget = false;
                    UiKit.Place(lockImg.rectTransform, 1, 1, -28, -28, 44, 44);
                }
                else if (i == (int)_theme.WorldId)
                {
                    var check = new GameObject("Check", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    check.transform.SetParent(card.transform, false);
                    check.sprite = _sprites.Check;
                    check.color = pal.Accent;
                    check.raycastTarget = false;
                    UiKit.Place(check.rectTransform, 1, 1, -28, -28, 48, 48);
                }
            }

            var shown = _previewTheme ?? _theme;
            bool canApply = _progress.IsThemeUnlocked((int)shown.WorldId);
            bool isCurrent = shown.WorldId == _theme.WorldId && _previewTheme == null;
            _themeApplyButton.interactable = canApply && !isCurrent;
            _themeApplyLabel.text = isCurrent ? $"{shown.WorldName} in use" : canApply ? $"Use {shown.WorldName}" : $"Reach milestone {shown.UnlockLevel} to unlock";
            var applyBg = _themeApplyButton.GetComponent<Image>();
            bool active = canApply && !isCurrent;
            _kit.SetRole(applyBg, active ? Role.Primary : Role.Text, active ? 1f : 0.07f);
            _kit.SetRole(_themeApplyLabel, active ? Role.PrimaryText : Role.TextMuted);
        }

        /// <summary>Light/Dark switch (Themes screen and Settings). Both are free standard themes.</summary>
        private void SetDarkMode(bool dark)
        {
            if (_theme == null || _theme.IsDark == dark && _previewTheme == null) { RefreshThemesIfShown(); return; }
            if (!_theme.IsDark) _progress.settings.lastLightThemeId = (int)_theme.WorldId;
            int target = dark ? (int)WorldThemeId.Night : _progress.settings.lastLightThemeId;
            if (!_progress.IsThemeUnlocked(target)) target = 0;
            _previewTheme = null;
            _theme = ThemePalette.CreateForWorld((WorldThemeId)target);
            _progress.settings.selectedThemeId = target;
            _progress.settings.darkTheme = dark;
            _save.Save(_progress);
            _audio.SetWorldAtmosphere(target % 5);
            AnimateTheme(_theme);
            RefreshThemesIfShown();
        }

        private void RefreshThemesIfShown()
        {
            if (_screen == AppScreen.Themes) RefreshThemes();
        }

        private void PreviewTheme(WorldThemeId id)
        {
            var target = ThemePalette.CreateForWorld(id);
            _previewTheme = id == _theme.WorldId ? null : target;
            AnimateTheme(target);
            RefreshThemes();
        }

        private void RevertPreview()
        {
            if (_previewTheme == null) return;
            _previewTheme = null;
            AnimateTheme(_theme);
        }

        private void ApplyPreviewedTheme()
        {
            if (_previewTheme == null) return;
            if (!_progress.IsThemeUnlocked((int)_previewTheme.WorldId)) return;
            _theme = _previewTheme;
            _previewTheme = null;
            _progress.settings.selectedThemeId = (int)_theme.WorldId;
            _progress.settings.darkTheme = _theme.IsDark;
            if (!_theme.IsDark) _progress.settings.lastLightThemeId = (int)_theme.WorldId;
            _save.Save(_progress);
            _audio.SetWorldAtmosphere((int)_theme.WorldId % 5);
            _audio.PlayThemeUnlock();
            RefreshThemes();
            Toast($"{_theme.WorldName} applied");
        }

        private void AnimateTheme(ThemePalette target)
        {
            if (_themeRoutine != null) StopCoroutine(_themeRoutine);
            var from = _kit.Theme;
            if (_progress.settings.reducedMotion)
            {
                _kit.ApplyTheme(target);
                _board.ApplyTheme(target);
                _ambient.ApplyTheme(target);
                return;
            }
            _themeRoutine = StartCoroutine(UiKit.Tween(0.42f, Ease.InOutSine, t =>
            {
                var p = ThemePalette.Blend(from, target, t);
                _kit.ApplyTheme(p);
                _board.ApplyTheme(p);
                _ambient.ApplyTheme(p);
            }, () =>
            {
                _kit.ApplyTheme(target);
                _board.ApplyTheme(target);
                _ambient.ApplyTheme(target);
            }));
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Sheets
        // ═════════════════════════════════════════════════════════════════════════════
        private RectTransform NewSheet(string name, float height, out CanvasGroup group, Action onScrim)
        {
            var host = UiKit.Stretch(UiKit.Rect(name, _canvas.transform));
            group = host.gameObject.AddComponent<CanvasGroup>();
            var scrim = _kit.Box("Scrim", host, null, Role.Scrim);
            UiKit.Stretch(scrim.rectTransform, 0, 0, 0, 0);
            scrim.raycastTarget = true;
            if (onScrim != null)
            {
                var sb = scrim.gameObject.AddComponent<Button>();
                sb.transition = Selectable.Transition.None;
                sb.onClick.AddListener(() => onScrim());
            }

            var sheet = _kit.Box("Sheet", host, _sprites.RoundedLarge, Role.Surface, 1f, 0.6f);
            sheet.raycastTarget = true;
            var rt = sheet.rectTransform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = new Vector2(16, -140);
            rt.offsetMax = new Vector2(-16, height);
            var grip = _kit.Box("Grip", rt, _sprites.Pill, Role.TextMuted, 0.3f, 4f);
            UiKit.Place(grip.rectTransform, 0.5f, 1, 0, -22, 88, 10);
            host.gameObject.SetActive(false);
            return rt;
        }

        private void OpenSheet(CanvasGroup g)
        {
            if (_activeSheet == g) return;
            if (_activeSheet != null) CloseSheet(_activeSheet, instant: true);
            _activeSheet = g;
            _board.IsInputEnabled = false;
            g.gameObject.SetActive(true);
            g.transform.SetAsLastSibling();
            var sheet = (RectTransform)g.transform.Find("Sheet");
            float h = sheet.rect.height;
            if (_progress.settings.reducedMotion)
            {
                g.alpha = 1f;
                return;
            }
            StartCoroutine(UiKit.Tween(0.36f, Ease.OutCubic, t =>
            {
                g.alpha = Mathf.Clamp01(t * 2f);
                sheet.anchoredPosition = new Vector2(0, -h * (1f - t) - 0f);
            }));
        }

        private void CloseSheet(CanvasGroup g, bool instant = false)
        {
            if (g == null || !g.gameObject.activeSelf) return;
            if (_activeSheet == g) _activeSheet = null;
            if (_screen == AppScreen.Game && _activeSheet == null && !_resolved) _board.IsInputEnabled = true;
            if (instant || _progress.settings.reducedMotion)
            {
                g.gameObject.SetActive(false);
                return;
            }
            var sheet = (RectTransform)g.transform.Find("Sheet");
            float h = sheet.rect.height;
            StartCoroutine(UiKit.Tween(0.22f, Ease.InCubic, t =>
            {
                g.alpha = 1f - t;
                sheet.anchoredPosition = new Vector2(0, -h * t * 0.5f);
            }, () => g.gameObject.SetActive(false)));
        }

        private void BuildCompleteSheet()
        {
            var s = NewSheet("Complete", 980, out _completeSheet, null);
            _completeTitle = _kit.Text("Title", s, "Road clear", 96, Weight.Light, Role.Text);
            UiKit.Place(_completeTitle.rectTransform, 0.5f, 1, 0, -96, 900, 120);
            _completeSub = _kit.Text("Sub", s, "", 32, Weight.Regular, Role.TextMuted);
            UiKit.Place(_completeSub.rectTransform, 0.5f, 1, 0, -214, 900, 48);

            _completeStars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var st = _kit.Icon($"Star{i}", s, _sprites.Star, Role.Accent, i == 1 ? 120 : 96);
                UiKit.Place(st.rectTransform, 0.5f, 1, (i - 1) * 150, i == 1 ? -310 : -330, i == 1 ? 120 : 96, i == 1 ? 120 : 96);
                _completeStars[i] = st;
            }

            _completeStats = _kit.Text("Stats", s, "", 30, Weight.Regular, Role.TextMuted);
            UiKit.Place(_completeStats.rectTransform, 0.5f, 1, 0, -470, 900, 44);

            var chip = _kit.Button("UnlockChip", s, _sprites.Pill, Role.Accent, () =>
            {
                CloseSheet(_completeSheet, true);
                _resolved = true;
                ShowScreen(AppScreen.Themes);
            }, 0.14f);
            _unlockChip = UiKit.Place((RectTransform)chip.transform, 0.5f, 1, 0, -540, 620, 84);
            var chipIcon = _kit.Icon("Icon", chip.transform, _sprites.Palette, Role.Accent, 40);
            chipIcon.rectTransform.anchoredPosition = new Vector2(-250, 0);
            _unlockChipText = _kit.Text("Label", chip.transform, "", 30, Weight.Medium, Role.Text);
            UiKit.Stretch(_unlockChipText.rectTransform, 40, 0, 0, 0);

            var next = _kit.PrimaryButton("Next", s, "Continue", null, NextLevel);
            UiKit.Place((RectTransform)next.transform, 0.5f, 1, 0, -680, 720, 148);
            var home = _kit.Button("Home", s, null, Role.None, () => { CloseSheet(_completeSheet); GoHome(); });
            home.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            UiKit.Place((RectTransform)home.transform, 0.5f, 1, 0, -840, 400, 90);
            var hl = _kit.Text("L", home.transform, "Home", 36, Weight.Medium, Role.TextMuted);
            UiKit.Stretch(hl.rectTransform);
        }

        private void BuildFailSheet()
        {
            var s = NewSheet("Fail", 860, out _failSheet, null);
            var title = _kit.Text("Title", s, "Tangled", 96, Weight.Light, Role.Text);
            UiKit.Place(title.rectTransform, 0.5f, 1, 0, -96, 900, 120);
            var sub = _kit.Text("Sub", s, "Out of hearts — every board can be cleared.", 32, Weight.Regular, Role.TextMuted);
            UiKit.Place(sub.rectTransform, 0.5f, 1, 0, -214, 960, 48);

            var retry = _kit.PrimaryButton("Retry", s, "Try again", _sprites.Restart, () =>
            {
                CloseSheet(_failSheet, true);
                RestartLevel(false);
            });
            UiKit.Place((RectTransform)retry.transform, 0.5f, 1, 0, -340, 720, 148);

            _failHintButton = _kit.SoftButton("Continue", s, "Use a hint  ·  +1 heart", _sprites.Bulb, ContinueWithHint, 36);
            UiKit.Place((RectTransform)_failHintButton.transform, 0.5f, 1, 0, -520, 720, 132);
            _failHintLabel = _failHintButton.GetComponentInChildren<TextMeshProUGUI>();

            var home = _kit.Button("Home", s, null, Role.None, () => { CloseSheet(_failSheet); GoHome(); });
            home.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            UiKit.Place((RectTransform)home.transform, 0.5f, 1, 0, -680, 400, 90);
            var hl = _kit.Text("L", home.transform, "Home", 36, Weight.Medium, Role.TextMuted);
            UiKit.Stretch(hl.rectTransform);
        }

        private void BuildSettingsSheet()
        {
            var s = NewSheet("Settings", 1300, out _settingsSheet, () => CloseSheet(_settingsSheet));
            var title = _kit.Text("Title", s, "Settings", 56, Weight.Medium, Role.Text);
            UiKit.Place(title.rectTransform, 0.5f, 1, 0, -74, 900, 70);

            float y = -190;
            SliderRow(s, _sprites.Music, "Music", y, _progress.settings.musicVolume, v =>
            {
                _progress.settings.musicVolume = v;
                _progress.settings.musicEnabled = v > 0.005f;
                _audio.MusicVolume = v;
            });
            y -= 130;
            SliderRow(s, _sprites.Sound, "Sound", y, _progress.settings.sfxVolume, v =>
            {
                _progress.settings.sfxVolume = v;
                _progress.settings.sfxEnabled = v > 0.005f;
                _audio.SfxVolume = v;
            });
            y -= 140;
            ToggleRow(s, _sprites.Vibrate, "Haptics", y, () => _progress.settings.hapticsEnabled, v =>
            {
                _progress.settings.hapticsEnabled = v;
                _haptics.IsEnabled = v;
            });
            y -= 120;
            ToggleRow(s, _sprites.Grid, "Grid dots", y, () => _progress.settings.showGrid, v =>
            {
                _progress.settings.showGrid = v;
                _board.SetShowGrid(v);
            });
            y -= 120;
            ToggleRow(s, _sprites.Fit, "Reduce motion", y, () => _progress.settings.reducedMotion, v =>
            {
                _progress.settings.reducedMotion = v;
                _board.SetReducedMotion(v);
                _ambient.SetReducedMotion(v);
            });

            y -= 120;
            ToggleRow(s, _sprites.Palette, "Dark mode", y, () => _theme != null && _theme.IsDark, SetDarkMode);

            _settingsGameRow = UiKit.Place(UiKit.Rect("GameRow", s), 0.5f, 1, 0, -1050, 960, 148);
            var restart = _kit.SoftButton("Restart", _settingsGameRow, "Restart", _sprites.Restart, () =>
            {
                CloseSheet(_settingsSheet, true);
                RestartLevel(false);
            }, 36);
            UiKit.Place((RectTransform)restart.transform, 0.5f, 0.5f, -246, 0, 440, 132);
            var resume = _kit.PrimaryButton("Resume", _settingsGameRow, "Resume", _sprites.Play, () => CloseSheet(_settingsSheet));
            UiKit.Place((RectTransform)resume.transform, 0.5f, 0.5f, 246, 0, 440, 140);

            _settingsMenuRow = UiKit.Place(UiKit.Rect("MenuRow", s), 0.5f, 1, 0, -930, 960, 148);
            var done = _kit.PrimaryButton("Done", _settingsMenuRow, "Done", null, () => CloseSheet(_settingsSheet));
            UiKit.Place((RectTransform)done.transform, 0.5f, 0.5f, 0, 0, 720, 140);

            var ver = _kit.Text("Version", s, $"{Wordmark} · {Application.version}", 24, Weight.Regular, Role.TextMuted, TextAlignmentOptions.Center, 0, 0.7f);
            UiKit.Place(ver.rectTransform, 0.5f, 1, 0, -1080, 900, 36);
        }

        private void RowLabel(RectTransform parent, Sprite icon, string label, float y)
        {
            var ic = _kit.Icon("Icon", parent, icon, Role.Text, 48, 0.85f);
            UiKit.Place(ic.rectTransform, 0, 1, 72, y, 48, 48);
            var t = _kit.Text("Label", parent, label, 38, Weight.Regular, Role.Text, TextAlignmentOptions.Left);
            UiKit.Place(t.rectTransform, 0, 1, 150, y, 400, 56);
        }

        private void SliderRow(RectTransform parent, Sprite icon, string label, float y, float value, Action<float> onChange)
        {
            RowLabel(parent, icon, label, y);
            var host = UiKit.Place(UiKit.Rect($"{label}Slider", parent), 1, 1, -72, y + 6, 470, 72);
            var track = _kit.Box("Track", host, _sprites.Pill, Role.Text, 0.1f, 4f);
            var trt = track.rectTransform;
            trt.anchorMin = new Vector2(0, 0.5f);
            trt.anchorMax = new Vector2(1, 0.5f);
            trt.sizeDelta = new Vector2(0, 12);
            var fillArea = UiKit.Rect("FillArea", host);
            fillArea.anchorMin = new Vector2(0, 0.5f);
            fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.sizeDelta = new Vector2(0, 12);
            var fill = _kit.Box("Fill", fillArea, _sprites.Pill, Role.Text, 0.85f, 4f);
            UiKit.Stretch(fill.rectTransform);
            var handleArea = UiKit.Rect("HandleArea", host);
            handleArea.anchorMin = new Vector2(0, 0.5f);
            handleArea.anchorMax = new Vector2(1, 0.5f);
            handleArea.sizeDelta = new Vector2(-40, 0);
            var handle = _kit.Box("Handle", handleArea, _sprites.Circle, Role.Surface);
            handle.rectTransform.sizeDelta = new Vector2(64, 64);
            handle.rectTransform.anchoredPosition = Vector2.zero;
            var handleRing = _kit.Box("Ring", handle.rectTransform, _sprites.Circle, Role.Text, 0.85f);
            UiKit.Stretch(handleRing.rectTransform, 16, 16, 16, 16);
            var slider = host.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.transition = Selectable.Transition.None;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.value = value;
            var hitArea = _kit.Box("Hit", host, null, Role.None);
            hitArea.color = new Color(0, 0, 0, 0);
            hitArea.raycastTarget = true;
            UiKit.Stretch(hitArea.rectTransform);
            hitArea.rectTransform.SetAsFirstSibling();
            slider.onValueChanged.AddListener(v =>
            {
                onChange(v);
                _save.Save(_progress);
            });
        }

        private void ToggleRow(RectTransform parent, Sprite icon, string label, float y, Func<bool> get, Action<bool> set)
        {
            RowLabel(parent, icon, label, y);
            var b = _kit.Button($"{label}Toggle", parent, _sprites.Pill, Role.Text, null, 0.12f);
            var rt = UiKit.Place((RectTransform)b.transform, 1, 1, -72, y + 4, 120, 68);
            var knob = _kit.Box("Knob", rt, _sprites.Circle, Role.Surface);
            knob.rectTransform.sizeDelta = new Vector2(54, 54);
            Action refresh = () =>
            {
                bool on = get();
                _kit.SetRole(b.GetComponent<Image>(), on ? Role.Text : Role.Text, on ? 0.9f : 0.12f);
                knob.rectTransform.anchoredPosition = new Vector2(on ? 26 : -26, 0);
            };
            refresh();
            b.onClick.AddListener(() =>
            {
                bool v = !get();
                set(v);
                _save.Save(_progress);
                float from = knob.rectTransform.anchoredPosition.x, to = v ? 26 : -26;
                _kit.SetRole(b.GetComponent<Image>(), Role.Text, v ? 0.9f : 0.12f);
                StartCoroutine(UiKit.Tween(0.18f, Ease.OutCubic, t => knob.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(from, to, t), 0)));
            });
        }

        private void OpenSettings(bool inGame)
        {
            _settingsGameRow.gameObject.SetActive(inGame);
            _settingsMenuRow.gameObject.SetActive(!inGame);
            OpenSheet(_settingsSheet);
        }

        private void BuildToast()
        {
            var rt = UiKit.Place(UiKit.Rect("Toast", _canvas.transform), 0.5f, 1, 0, -260, 760, 96);
            _toast = rt.gameObject.AddComponent<CanvasGroup>();
            _toast.blocksRaycasts = false;
            var bg = _kit.Box("Bg", rt, _sprites.Pill, Role.Primary, 0.94f);
            UiKit.Stretch(bg.rectTransform);
            _toastText = _kit.Text("Text", rt, "", 32, Weight.Medium, Role.PrimaryText);
            UiKit.Stretch(_toastText.rectTransform, 24, 0, 24, 0);
            _toast.alpha = 0f;
        }

        private void Toast(string msg)
        {
            _toastText.text = msg;
            _toastText.ForceMeshUpdate();
            var rt = (RectTransform)_toast.transform;
            rt.sizeDelta = new Vector2(Mathf.Clamp(_toastText.preferredWidth + 96, 360, 980), 96);
            rt.SetAsLastSibling();
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastRoutine());
        }

        private IEnumerator ToastRoutine()
        {
            yield return UiKit.Tween(0.2f, Ease.OutCubic, t => _toast.alpha = t);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return UiKit.Tween(0.3f, Ease.InOutSine, t => _toast.alpha = 1f - t);
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Navigation
        // ═════════════════════════════════════════════════════════════════════════════
        public void ShowScreen(AppScreen screen, bool instant = false)
        {
            var prev = _screen;
            _screen = screen;
            foreach (var kv in _screens)
            {
                if (kv.Key == screen) continue;
                kv.Value.gameObject.SetActive(false);
            }

            bool inGame = screen == AppScreen.Game;
            _board.gameObject.SetActive(inGame);
            _board.IsInputEnabled = inGame && _activeSheet == null && !_resolved;

            switch (screen)
            {
                case AppScreen.Home: RefreshHome(); break;
                case AppScreen.Levels:
                    _levelsChapter = Mathf.Clamp((_progress.currentLevelId - 1) / LevelsPerPage + 1, 1, ChapterCount);
                    RefreshLevels(animate: true);
                    break;
                case AppScreen.Themes: _previewTheme = null; RefreshThemes(); break;
                case AppScreen.Game: RefreshHud(); break;
                case AppScreen.Journey: RefreshJourney(); break;
            }

            var cg = _screens[screen];
            cg.gameObject.SetActive(true);
            if (instant || _progress.settings.reducedMotion)
            {
                cg.alpha = 1f;
                return;
            }
            var rt = (RectTransform)cg.transform;
            StartCoroutine(UiKit.Tween(0.3f, Ease.OutCubic, t =>
            {
                cg.alpha = t;
                rt.anchoredPosition = new Vector2(0, -22f * (1f - t));
            }));
        }

        private void GoHome()
        {
            if (_activeSheet != null) CloseSheet(_activeSheet, true);
            _resolved = true;
            ShowScreen(AppScreen.Home);
        }

        private void Update()
        {
            var size = new Vector2(Screen.width, Screen.height);
            if (size != _lastScreen)
            {
                _lastScreen = size;
                if (_screen == AppScreen.Game) StartCoroutine(Delayed(0f, UpdateBoardViewport));
            }

            if (_homeEmblem != null && _screen == AppScreen.Home && !_progress.settings.reducedMotion)
            {
                float t = Time.unscaledTime;
                _homeEmblem.anchoredPosition = new Vector2(0, 560 + Mathf.Sin(t * 0.9f) * 8f);
                _homeEmblem.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * 0.6f) * 2.5f);
            }

            if (_fitButton != null && _screen == AppScreen.Game)
            {
                bool canZoom = _board.CanZoom;
                float bandTarget = _board.IsZoomed ? 1f : 0f;
                _zoomBands.alpha = Mathf.MoveTowards(_zoomBands.alpha, bandTarget, Time.unscaledDeltaTime * 6f);
                if (canZoom && _board.IsZoomed != _fitShownZoomed)
                {
                    _fitShownZoomed = _board.IsZoomed;
                    var img = _fitButton.transform.Find("Icon")?.GetComponent<Image>();
                    if (img != null)
                    {
                        img.sprite = _fitShownZoomed ? _sprites.ZoomOut : _sprites.ZoomIn;
                        _kit.SetRole(img, Role.Text, 1f);
                    }
                }
            }

            bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);
            if (back) HandleBack();
        }

        private void HandleBack()
        {
            if (_activeSheet == _settingsSheet) { CloseSheet(_settingsSheet); return; }
            if (_activeSheet != null) return;
            switch (_screen)
            {
                case AppScreen.Game: OpenSettings(true); break;
                case AppScreen.Levels: ShowScreen(AppScreen.Home); break;
                case AppScreen.Journey: ShowScreen(AppScreen.Home); break;
                case AppScreen.Themes: RevertPreview(); ShowScreen(AppScreen.Home); break;
            }
        }

        private static IEnumerator Delayed(float s, Action a)
        {
            if (s > 0) yield return new WaitForSecondsRealtime(s);
            else yield return null;
            a();
        }

        // ═════════════════════════════════════════════════════════════════════════════
        // Gameplay flow
        // ═════════════════════════════════════════════════════════════════════════════
        public void StartLevel(int levelId)
        {
            var def = _levels.GetLevel(levelId);
            if (def == null) return;
            _isDaily = false;
            Begin(def);
            _progress.currentLevelId = def.id;
            _save.Save(_progress);
        }

        private void StartDaily()
        {
            var def = _levels.GetDailyLevel(DateTime.Now);
            if (def == null) return;
            _isDaily = true;
            Begin(def);
        }

        private void Begin(LevelDefinition def)
        {
            if (_activeSheet != null) CloseSheet(_activeSheet, true);
            _def = def;
            _session = new GameSession(def);
            _hearts = _progress.MaxHearts;
            _mistakes = 0;
            _hintsUsedThisLevel = 0;
            _resolved = false;
            _levelStartTime = Time.unscaledTime;
            ShowScreen(AppScreen.Game);
            UpdateBoardViewport();
            _board.Bind(_session, def.id);
            UpdateBoardViewport();
            RefreshHud();
            _analytics.LogLevelStarted(def.id);
            ShowCoachIfNeeded();
        }

        private static bool HasSeals(LevelDefinition def)
        {
            if (def?.paths == null) return false;
            foreach (var p in def.paths) if (!string.IsNullOrEmpty(p.lockTag)) return true;
            return false;
        }

        private void HandleSealedTap(int arrowId)
        {
            Toast("Locked · first remove the highlighted arrow with the matching key");
        }

        private void ShowCoachIfNeeded()
        {
            string msg = null;
            if (!_isDaily)
            {
                if (_def.id == 1) msg = "Tap an arrow whose path to the edge is clear";
                else if (_def.id == 2) msg = "A blocked tap costs a heart — look before you tap";
                else if (_def.id == 3) msg = "Press and hold an arrow to preview its path";
                else if (_def.id == 12 && _board.CanZoom) msg = "Pinch to zoom · drag to pan";
                else if (_def.id == 21) msg = "From now on, holding an arrow only traces its path — you judge if it's clear";
                else if (HasSeals(_def) && !_progress.IsLevelCompleted(201) && _def.id <= 210)
                    msg = "New: Locks — a padlocked arrow opens once the arrow with the same-colour key leaves";
            }
            if (msg == null)
            {
                _coachGroup.alpha = 0f;
                return;
            }
            _coachText.text = msg;
            StartCoroutine(Delayed(0.7f, () => StartCoroutine(UiKit.Tween(0.4f, Ease.OutCubic, t => _coachGroup.alpha = t))));
        }

        private void HideCoach()
        {
            if (_coachGroup.alpha > 0.01f)
            {
                float from = _coachGroup.alpha;
                StartCoroutine(UiKit.Tween(0.3f, Ease.InOutSine, t => _coachGroup.alpha = from * (1 - t)));
            }
        }

        private void RestartLevel(bool confirmIfProgress)
        {
            if (_def == null) return;
            _isDaily = _isDaily && true;
            Begin(_def);
        }

        private void NextLevel()
        {
            CloseSheet(_completeSheet, true);
            if (_isDaily)
            {
                GoHome();
                return;
            }
            int next = _def.id + 1;
            if (next > _levels.TotalLevels) next = 1;
            StartLevel(next);
        }

        private void HandleArrowReleased(MoveResult result)
        {
            if (_def.id == 1 || _session.CurrentState.Arrows.Count < _def.paths.Count - 1) HideCoach();
            UpdateProgressBar(true);
        }

        private void HandleMistake(int arrowId, int blockerId)
        {
            if (_resolved) return;
            _mistakes++;
            _hearts = Mathf.Max(0, _hearts - 1);
            var img = _heartImages[_hearts];
            StartCoroutine(HeartLoss(img));
            if (_hearts == 0)
            {
                _resolved = true;
                _board.IsInputEnabled = false;
                StartCoroutine(Delayed(0.75f, ShowFail));
            }
        }

        private IEnumerator HeartLoss(Image img)
        {
            var rt = img.rectTransform;
            yield return UiKit.Tween(0.12f, Ease.OutCubic, t => rt.localScale = Vector3.one * (1f + 0.35f * t));
            img.sprite = _sprites.HeartEmpty;
            _kit.SetRole(img, Role.TextMuted, 0.45f);
            yield return UiKit.Tween(0.35f, Ease.OutBack, t => rt.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, t));
        }

        private void ShowFail()
        {
            bool canContinue = _progress.hintBalance > 0;
            _failHintButton.gameObject.SetActive(true);
            _failHintButton.interactable = canContinue;
            _failHintLabel.text = canContinue ? $"Use a hint  ·  +1 heart  ({_progress.hintBalance})" : "No hints left";
            _kit.SetRole(_failHintButton.GetComponent<Image>(), Role.Surface, canContinue ? 1f : 0.5f);
            OpenSheet(_failSheet);
        }

        private void ContinueWithHint()
        {
            if (_progress.hintBalance <= 0) return;
            _progress.hintBalance--;
            _save.Save(_progress);
            _hearts = 1;
            _resolved = false;
            CloseSheet(_failSheet);
            RefreshHud();
            _board.IsInputEnabled = true;
            _board.ShowHint();
        }

        private void UseHint()
        {
            if (_resolved || _session == null) return;
            if (_progress.hintBalance <= 0)
            {
                Toast("Earn a hint every 3 levels you clear");
                return;
            }
            if (_board.ShowHint())
            {
                _progress.hintBalance--;
                _hintsUsedThisLevel++;
                _analytics.LogHintUsed(_def.id);
                _save.Save(_progress);
                _audio.PlaySwitchToggle();
                RefreshHud();
            }
        }

        private void HandleBoardCleared()
        {
            if (_resolved && _hearts > 0) return;
            _resolved = true;
            _board.IsInputEnabled = false;
            int stars = _mistakes == 0 ? 3 : _mistakes <= 2 ? 2 : 1;
            int heartsBefore = _progress.MaxHearts;
            bool newBest = false;
            bool milestoneFirst = false;
            int prevUnlocked = _progress.highestUnlockedLevel;
            var unlockedBefore = new List<int>(_progress.unlockedThemeIds);
            bool firstClear = false;

            if (_isDaily)
            {
                string today = DateTime.Now.ToString("yyyy-MM-dd");
                if (_progress.lastDailyCompletedDate != today)
                {
                    _progress.lastDailyCompletedDate = today;
                    _progress.dailyChallengesCompleted++;
                    _progress.hintBalance += 2;
                }
            }
            else
            {
                firstClear = !_progress.IsLevelCompleted(_def.id);
                _progress.RecordResult(_def.id, stars, _session.CurrentState.MovesCount);
                if (_def.id >= _progress.highestUnlockedLevel) _progress.highestUnlockedLevel = Mathf.Min(_def.id + 1, _levels.TotalLevels);
                _progress.currentLevelId = Mathf.Min(_def.id + 1, _levels.TotalLevels);
                if (firstClear && _progress.completedLevels.Count % 3 == 0) _progress.hintBalance++;
                newBest = _progress.RecordPersonalBest(_def.id, Time.unscaledTime - _levelStartTime, _mistakes == 0) && !firstClear;
                _progress.SyncThemeUnlocksWithProgress();
                if (_def.id % PlayerProgressData.MilestoneInterval == 0 && !_progress.celebratedMilestones.Contains(_def.id))
                {
                    milestoneFirst = true;
                    _progress.celebratedMilestones.Add(_def.id);
                    string badge = "milestone_" + _def.id;
                    if (!_progress.unlockedAchievements.Contains(badge)) _progress.unlockedAchievements.Add(badge);
                    _progress.hintBalance += 3;
                }
                _ = _progress.MaxHearts; // persists the high-water mark
            }
            _save.Save(_progress);
            _analytics.LogLevelCompleted(_def.id, _session.CurrentState.MovesCount, _def.parMoves);

            // Populate the sheet.
            float secs = Time.unscaledTime - _levelStartTime;
            _completeTitle.text = _mistakes == 0 ? "Flawless" : "Road clear";
            _completeSub.text = _isDaily ? "Daily puzzle complete  ·  +2 hints" : $"Level {_def.id}  ·  {_def.silhouette}";
            _completeStats.text = $"{_def.paths.Count} arrows  ·  {FormatTime(secs)}{(newBest ? " (best)" : "")}  ·  {(_mistakes == 0 ? "no mistakes" : _mistakes == 1 ? "1 mistake" : _mistakes + " mistakes")}";

            if (milestoneFirst)
            {
                ShowMilestone(_def.id, heartsBefore, _progress.MaxHearts);
                return;
            }

            string unlockName = null;
            foreach (int id in _progress.unlockedThemeIds)
            {
                if (!unlockedBefore.Contains(id)) unlockName = ThemePalette.CreateForWorld((WorldThemeId)id).WorldName;
            }
            _unlockChip.gameObject.SetActive(unlockName != null);
            if (unlockName != null) _unlockChipText.text = $"New theme unlocked · {unlockName}";

            OpenSheet(_completeSheet);
            for (int i = 0; i < 3; i++)
            {
                var st = _completeStars[i];
                bool on = i < stars;
                st.sprite = on ? _sprites.Star : _sprites.StarEmpty;
                _kit.SetRole(st, on ? Role.Accent : Role.TextMuted, on ? 1f : 0.35f);
                st.rectTransform.localScale = Vector3.zero;
                int k = i;
                StartCoroutine(Delayed(0.25f + i * 0.14f, () =>
                {
                    if (k < stars) _audio.PlayExit(k + 2);
                    StartCoroutine(UiKit.Tween(0.45f, Ease.OutBack, t => st.rectTransform.localScale = Vector3.one * t));
                }));
            }
        }


        // ═════════════════════════════════════════════════════════════════════════════
        // Milestones & journey
        // ═════════════════════════════════════════════════════════════════════════════
        private static readonly string[] BadgeNames =
        {
            "Untangler", "Pathfinder", "Knot Breaker", "Line Reader", "Weaver",
            "Cartographer", "Labyrinth Mind", "Grandmaster", "Virtuoso", "Freeway Legend"
        };

        private static string BadgeName(int milestoneLevel)
        {
            int i = milestoneLevel / PlayerProgressData.MilestoneInterval - 1;
            return i >= 0 && i < BadgeNames.Length ? BadgeNames[i] : "Master";
        }

        private static ThemePalette ThemeForMilestone(int milestoneLevel)
        {
            int id = milestoneLevel / PlayerProgressData.MilestoneInterval;
            return ThemePalette.CreateForWorld((WorldThemeId)Mathf.Clamp(id, 0, ThemePalette.ThemeCount - 1));
        }

        private int NextMilestone()
        {
            for (int m = PlayerProgressData.MilestoneInterval; m <= _levels.TotalLevels; m += PlayerProgressData.MilestoneInterval)
                if (!_progress.IsLevelCompleted(m)) return m;
            return -1;
        }

        private static string TierOf(LevelDefinition def)
        {
            if (def == null) return "";
            string tier = string.IsNullOrEmpty(def.tier) ? ArrowPuzzle.Core.Generation.LevelProgression.TierLabel(def.id) : def.tier;
            if (def.milestone || def.id % PlayerProgressData.MilestoneInterval == 0) return $"{tier} Milestone";
            return tier;
        }

        private static void SetFill(Image fill, float t)
        {
            var rt = fill.rectTransform;
            float w = ((RectTransform)rt.parent).rect.width;
            if (w <= 1f) w = ((RectTransform)rt.parent).sizeDelta.x;
            rt.offsetMax = new Vector2(Mathf.Max(10f, w * Mathf.Clamp01(t)), 0);
        }

        private void BuildJourney()
        {
            var root = NewScreen(AppScreen.Journey).transform;
            var back = _kit.IconButton("Back", root, _sprites.Back, () => ShowScreen(AppScreen.Home));
            UiKit.Place((RectTransform)back.transform, 0, 1, 48, -40, 112, 112);
            var title = _kit.Text("Title", root, "Journey", 56, Weight.Medium, Role.Text);
            UiKit.Place(title.rectTransform, 0.5f, 1, 0, -64, 600, 70);
            var sub = _kit.Text("Sub", root, "Every 50 levels: a heart, a theme, a badge", 30, Weight.Regular, Role.TextMuted);
            UiKit.Place(sub.rectTransform, 0.5f, 1, 0, -138, 960, 44);

            // Personal records
            string[] labels = { "Cleared", "Flawless", "Stars", "Hearts" };
            _journeyStats = new TextMeshProUGUI[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                var tile = _kit.Box($"Stat{i}", root, _sprites.RoundedLarge, Role.Surface);
                UiKit.Place(tile.rectTransform, 0.5f, 1, (i - 1.5f) * 236, -210, 216, 150);
                _kit.Stroke(tile.transform, _sprites.RoundedLarge);
                var v = _kit.Text("Value", tile.transform, "0", 52, Weight.Regular, Role.Text);
                UiKit.Place(v.rectTransform, 0.5f, 1, 0, -22, 216, 64);
                var l = _kit.Text("Label", tile.transform, labels[i].ToUpperInvariant(), 22, Weight.Medium, Role.TextMuted, TextAlignmentOptions.Center, 10f);
                UiKit.Place(l.rectTransform, 0.5f, 0, 0, 22, 216, 32);
                _journeyStats[i] = v;
            }

            _journeyList = UiKit.Place(UiKit.Rect("Milestones", root), 0.5f, 1, 0, -400, 980, 1500);
        }

        private void RefreshJourney()
        {
            _journeyStats[0].text = _progress.completedLevels.Count.ToString();
            _journeyStats[1].text = _progress.flawlessCount.ToString();
            _journeyStats[2].text = _progress.GetTotalStars().ToString();
            _journeyStats[3].text = _progress.MaxHearts.ToString();

            for (int i = _journeyList.childCount - 1; i >= 0; i--) Destroy(_journeyList.GetChild(i).gameObject);
            int next = NextMilestone();
            int rows = _levels.TotalLevels / PlayerProgressData.MilestoneInterval;
            const float rowH = 112f, gapH = 14f;
            for (int i = 0; i < rows; i++)
            {
                int level = (i + 1) * PlayerProgressData.MilestoneInterval;
                bool done = _progress.IsLevelCompleted(level);
                bool isNext = level == next;
                var row = _kit.Box($"M{level}", _journeyList, _sprites.RoundedLarge, isNext ? Role.Primary : Role.Surface, done || isNext ? 1f : 0.6f);
                UiKit.Place(row.rectTransform, 0.5f, 1, 0, -i * (rowH + gapH), 980, rowH);
                Role fg = isNext ? Role.PrimaryText : Role.Text;
                Role fgMuted = isNext ? Role.PrimaryText : Role.TextMuted;
                var icon = _kit.Icon("Icon", row.transform, done ? _sprites.Check : isNext ? _sprites.Trophy : _sprites.Lock, done ? Role.Success : isNext ? Role.PrimaryText : Role.TextMuted, 44, done || isNext ? 1f : 0.6f);
                UiKit.Place(icon.rectTransform, 0, 0.5f, 34, 0, 44, 44);
                var t = _kit.Text("Title", row.transform, $"Level {level}  ·  {BadgeName(level)}", 32, Weight.Medium, fg, TextAlignmentOptions.Left);
                UiKit.Place(t.rectTransform, 0, 1, 104, -16, 600, 44);
                var theme = ThemeForMilestone(level);
                int hearts = Mathf.Min(PlayerProgressData.HeartCap, PlayerProgressData.BaseHearts + i + 1);
                var r = _kit.Text("Reward", row.transform, $"{hearts} hearts  ·  {theme.WorldName} theme", 25, Weight.Regular, fgMuted, TextAlignmentOptions.Left, 0, isNext ? 0.8f : 1f);
                UiKit.Place(r.rectTransform, 0, 0, 104, 16, 600, 36);
                // Theme swatch: the actual reward colours.
                var sw = new GameObject("Swatch", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                sw.transform.SetParent(row.transform, false);
                sw.sprite = _sprites.Circle;
                sw.color = theme.Background;
                sw.raycastTarget = false;
                UiKit.Place(sw.rectTransform, 1, 0.5f, -36, 0, 64, 64);
                var mark = new GameObject("Mark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                mark.transform.SetParent(sw.transform, false);
                mark.sprite = _sprites.Emblem;
                mark.color = theme.Inks[0];
                mark.raycastTarget = false;
                UiKit.Place(mark.rectTransform, 0.5f, 0.5f, 0, 0, 40, 40);
            }
        }

        private void BuildMilestoneSheet()
        {
            var s = NewSheet("Milestone", 1240, out _milestoneSheet, null);
            var cap = _kit.Text("Cap", s, "MILESTONE REACHED", 26, Weight.Medium, Role.Accent, TextAlignmentOptions.Center, 18f);
            UiKit.Place(cap.rectTransform, 0.5f, 1, 0, -74, 900, 40);
            _msTitle = _kit.Text("Title", s, "Level 50", 88, Weight.Light, Role.Text);
            UiKit.Place(_msTitle.rectTransform, 0.5f, 1, 0, -130, 900, 110);
            _msBadge = _kit.Text("Badge", s, "", 32, Weight.Medium, Role.TextMuted);
            UiKit.Place(_msBadge.rectTransform, 0.5f, 1, 0, -248, 900, 44);

            _msHeartsRow = UiKit.Place(UiKit.Rect("Hearts", s), 0.5f, 1, 0, -330, 960, 70);
            _msHeartsLabel = _kit.Text("HeartsLabel", s, "", 30, Weight.Regular, Role.TextMuted);
            UiKit.Place(_msHeartsLabel.rectTransform, 0.5f, 1, 0, -404, 900, 44);

            _msThemeBg = _kit.Box("ThemeCard", s, _sprites.RoundedLarge, Role.None);
            _msThemeCard = UiKit.Place(_msThemeBg.rectTransform, 0.5f, 1, 0, -480, 760, 300);
            _msThemeMarks = new Image[3];
            for (int k = 0; k < 3; k++)
            {
                var mark = new GameObject("Mark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                mark.transform.SetParent(_msThemeCard, false);
                mark.sprite = _sprites.Emblem;
                mark.raycastTarget = false;
                UiKit.Place(mark.rectTransform, 0.5f, 1, -120 + k * 120, -85, 110, 110);
                mark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                mark.rectTransform.localEulerAngles = new Vector3(0, 0, k == 1 ? 180 : 0);
                _msThemeMarks[k] = mark;
            }
            _msThemeName = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            _msThemeName.transform.SetParent(_msThemeCard, false);
            _msThemeName.font = _kit.Font(Weight.Medium);
            _msThemeName.fontSize = 40;
            _msThemeName.alignment = TextAlignmentOptions.Center;
            _msThemeName.raycastTarget = false;
            UiKit.Place(_msThemeName.rectTransform, 0.5f, 0, 0, 70, 700, 52);
            _msThemeSub = new GameObject("Sub", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            _msThemeSub.transform.SetParent(_msThemeCard, false);
            _msThemeSub.font = _kit.Font(Weight.Regular);
            _msThemeSub.fontSize = 26;
            _msThemeSub.alignment = TextAlignmentOptions.Center;
            _msThemeSub.raycastTarget = false;
            UiKit.Place(_msThemeSub.rectTransform, 0.5f, 0, 0, 28, 700, 38);

            _msTryTheme = _kit.SoftButton("TryTheme", s, "Preview theme", _sprites.Palette, () =>
            {
                CloseSheet(_milestoneSheet, true);
                ShowScreen(AppScreen.Themes);
                PreviewTheme(_msThemeId);
            }, 36);
            UiKit.Place((RectTransform)_msTryTheme.transform, 0.5f, 1, 0, -820, 720, 124);
            var next = _kit.PrimaryButton("Continue", s, "Continue", null, () =>
            {
                CloseSheet(_milestoneSheet, true);
                NextLevel();
            });
            UiKit.Place((RectTransform)next.transform, 0.5f, 1, 0, -980, 720, 148);
        }

        private void ShowMilestone(int level, int heartsBefore, int heartsAfter)
        {
            _msTitle.text = $"Level {level}";
            _msBadge.text = $"{BadgeName(level)} badge  ·  +3 hints";
            var theme = ThemeForMilestone(level);
            _msThemeId = theme.WorldId;
            _msThemeBg.color = theme.Background;
            for (int k = 0; k < 3; k++) _msThemeMarks[k].color = theme.Inks[(k * 2) % theme.Inks.Length];
            _msThemeName.text = $"New theme  ·  {theme.WorldName}";
            _msThemeName.color = theme.Text;
            _msThemeSub.text = theme.WorldSubtitle;
            _msThemeSub.color = theme.TextMuted;
            _msHeartsLabel.text = heartsAfter > heartsBefore ? $"Maximum hearts  {heartsBefore} \u2192 {heartsAfter}" : $"Maximum hearts  {heartsAfter}";

            for (int i = _msHeartsRow.childCount - 1; i >= 0; i--) Destroy(_msHeartsRow.GetChild(i).gameObject);
            float size = heartsAfter <= 6 ? 56f : heartsAfter <= 10 ? 48f : 40f;
            float step = size + 14f;
            for (int i = 0; i < heartsAfter; i++)
            {
                var h = _kit.Icon($"H{i}", _msHeartsRow, _sprites.Heart, Role.Danger, size);
                h.rectTransform.anchoredPosition = new Vector2((i - (heartsAfter - 1) * 0.5f) * step, 0);
                bool isNew = i >= heartsBefore;
                h.rectTransform.localScale = isNew ? Vector3.zero : Vector3.one;
                if (isNew)
                {
                    var rt = h.rectTransform;
                    StartCoroutine(Delayed(0.7f + (i - heartsBefore) * 0.2f, () =>
                    {
                        _audio.PlayThemeUnlock();
                        _haptics.MediumSuccess();
                        StartCoroutine(UiKit.Tween(0.6f, Ease.OutBack, t => rt.localScale = Vector3.one * (t * 1.0f)));
                    }));
                }
            }

            _ambient.Celebrate();
            OpenSheet(_milestoneSheet);
            _msThemeCard.localScale = Vector3.one * 0.9f;
            var card = _msThemeCard;
            StartCoroutine(Delayed(0.35f, () => StartCoroutine(UiKit.Tween(0.5f, Ease.OutBack, t => card.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, t)))));
        }

        private static string FormatTime(float secs)
        {
            int s = Mathf.RoundToInt(secs);
            return s < 60 ? $"{s}s" : $"{s / 60}:{s % 60:00}";
        }

        // ── Test / tooling hooks ─────────────────────────────────────────────────────
        public void DebugSolveStep()
        {
            if (_session == null) return;
            if (ArrowPuzzle.Core.Solver.LayeredSolver.TryGetHint(_session.CurrentState, out int id))
            {
                _board.ShowHint();
            }
        }

        public void DebugApplyTheme(int id)
        {
            _theme = ThemePalette.CreateForWorld((WorldThemeId)id);
            _kit.ApplyTheme(_theme);
            _board.ApplyTheme(_theme);
            _ambient.ApplyTheme(_theme);
        }
    }
}
