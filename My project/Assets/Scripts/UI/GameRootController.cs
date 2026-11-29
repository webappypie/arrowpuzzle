using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Simulation;
using ArrowPuzzle.Core.Solver;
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
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ArrowPuzzle.UI
{
    public enum AppScreen
    {
        Home,
        Gameplay,
        LevelSelect
    }

    /// <summary>
    /// Top-level application coordinator wiring Services, BoardView, and responsive UI screens.
    /// Never contains puzzle rules; delegates all state transitions to GameSession.
    /// </summary>
    public sealed class GameRootController : MonoBehaviour
    {
        private ISaveService _saveService;
        private ILevelRepository _levelRepo;
        private IAudioService _audio;
        private IHapticsService _haptics;
        private IMonetizationService _monetization;
        private IAnalyticsService _analytics;
        private PlayerProgressData _progress;
        private VectorSpriteFactory _sprites;
        private ThemePalette _theme;
        private BoardView _boardView;
        private GameSession _session;

        private Canvas _canvas;
        private RectTransform _safeRoot;
        private RectTransform _homePanel;
        private RectTransform _gameplayPanel;
        private RectTransform _levelSelectPanel;
        private RectTransform _settingsModal;
        private RectTransform _completeSheet;

        private AppScreen _currentScreen = AppScreen.Home;
        private int _levelSelectChapter = 1;

        // Dynamic UI labels & buttons
        private TextMeshProUGUI _homeContinueLabel;
        private TextMeshProUGUI _homeHintLabel;
        private TextMeshProUGUI _homeProgressLabel;
        private TextMeshProUGUI _hudLevelTitle;
        private TextMeshProUGUI _hudMovesText;
        private TextMeshProUGUI _hintBtnLabel;
        private Button _undoBtn;
        private TextMeshProUGUI _completeTitle;
        private TextMeshProUGUI _completeSub;
        private TextMeshProUGUI _chapterHeader;
        private RectTransform _levelGridContainer;

        private readonly List<Image> _themedCards = new List<Image>();
        private readonly List<Image> _themedPrimaryButtons = new List<Image>();
        private readonly List<Image> _themedWellButtons = new List<Image>();
        private readonly List<TextMeshProUGUI> _themedPrimaryTexts = new List<TextMeshProUGUI>();
        private readonly List<TextMeshProUGUI> _themedSecondaryTexts = new List<TextMeshProUGUI>();
        private readonly List<TextMeshProUGUI> _themedPrimaryBtnTexts = new List<TextMeshProUGUI>();

        private static readonly string[] ChapterNames =
        {
            "First Steps", "Quiet Lanes", "Crosswinds", "Cornerstone", "Ricochet",
            "Keyholder", "Vault", "Clockwork", "Glasswork", "Fracture",
            "Shifting Sands", "Wormhole", "Grandmaster"
        };

        public AppScreen CurrentScreen => _currentScreen;

        private void Awake()
        {
            EnsureEventSystem();

            _saveService = new JsonSaveService();
            _progress = _saveService.Load();
            _levelRepo = new JsonLevelRepository();
            _monetization = new LocalMonetizationService(_progress, _saveService);
            _analytics = new LocalPrivacyAnalyticsService(_progress);

            var sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            var bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            _audio = new ProceduralAudioService(sfxSource, bgmSource)
            {
                IsEnabled = _progress.settings.sfxEnabled,
                IsMusicEnabled = _progress.settings.musicEnabled
            };
            _haptics = new MobileHapticsService
            {
                IsEnabled = _progress.settings.hapticsEnabled
            };

            _sprites = new VectorSpriteFactory();
            _theme = _progress.settings.darkTheme ? ThemePalette.CreateDark() : ThemePalette.CreateLight();

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                cam.transform.position = new Vector3(0f, 0f, -10f);
            }
            // Disable template Global Volume (ACES tonemapping/vignette) so 2D UI & Warm Alabaster stay true-to-token
            var templateVol = GameObject.Find("Global Volume");
            if (templateVol != null) templateVol.SetActive(false);

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = _theme.Background;
            cam.orthographic = true;
            cam.allowHDR = false;

            var boardGo = new GameObject("BoardView");
            boardGo.transform.SetParent(transform, false);
            _boardView = boardGo.AddComponent<BoardView>();
            _boardView.Initialize(cam, _sprites, _theme, _audio, _haptics, _progress.settings.reducedMotion);
            _boardView.OnMoveExecuted += HandleMoveExecuted;
            _boardView.OnBoardCompleted += HandleBoardCompleted;

            BuildCanvas();
            ShowScreen(AppScreen.Home);
        }

        private void OnDestroy()
        {
            _sprites?.Dispose();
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
            var canvasGo = new GameObject("UICanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = Camera.main;
            _canvas.planeDistance = 5f;
            _canvas.sortingOrder = 10;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _safeRoot = UiBuilder.CreatePanel("SafeAreaRoot", canvasGo.transform);
            _safeRoot.gameObject.AddComponent<SafeAreaFitter>();

            BuildHomeScreen();
            BuildGameplayScreen();
            BuildLevelSelectScreen();
            BuildLevelCompleteSheet();
            BuildSettingsModal();
        }

        private void BuildHomeScreen()
        {
            _homePanel = UiBuilder.CreatePanel("HomeScreen", _safeRoot);

            // Top bar: Hint pill & Settings button
            var hintPill = UiBuilder.CreateRoundedBox("HintPill", _homePanel, _sprites.UiCard9Slice, _theme.CardSurface);
            _themedCards.Add(hintPill);
            SetTopLeft(hintPill.rectTransform, 48f, -48f, 260f, 88f);
            _homeHintLabel = UiBuilder.CreateText("HintText", hintPill.transform, $"Hints: {_progress.hintBalance}", 32f, FontStyles.Bold, _theme.PrimaryText);
            _themedPrimaryTexts.Add(_homeHintLabel);
            StretchFill(_homeHintLabel.rectTransform);

            var settingsBtn = UiBuilder.CreatePillButton("SettingsBtn", _homePanel, _sprites.UiCard9Slice, _theme.CardSurface, _theme.PrimaryText, "Settings", 30f, OpenSettings, out var settingsTxt);
            _themedCards.Add(settingsBtn.GetComponent<Image>());
            _themedPrimaryTexts.Add(settingsTxt);
            SetTopRight((RectTransform)settingsBtn.transform, -48f, -48f, 220f, 88f);

            // Center emblem (3 minimalist arrow tiles)
            var emblemRoot = UiBuilder.CreatePanel("HomeEmblem", _homePanel);
            emblemRoot.anchorMin = new Vector2(0.28f, 0.72f);
            emblemRoot.anchorMax = new Vector2(0.72f, 0.83f);
            for (int i = 0; i < 3; i++)
            {
                var tileImg = UiBuilder.CreateRoundedBox($"EmblemTile_{i}", emblemRoot, _sprites.UiCard9Slice, _theme.CardSurface);
                _themedCards.Add(tileImg);
                var tr = tileImg.rectTransform;
                float xMin = i * 0.35f;
                tr.anchorMin = new Vector2(xMin, 0.1f);
                tr.anchorMax = new Vector2(xMin + 0.30f, 0.9f);
                tr.offsetMin = Vector2.zero;
                tr.offsetMax = Vector2.zero;

                var arrowGo = new GameObject("EmblemArrow", typeof(RectTransform), typeof(Image));
                arrowGo.transform.SetParent(tileImg.transform, false);
                var aImg = arrowGo.GetComponent<Image>();
                aImg.sprite = _sprites.ArrowChevron;
                aImg.color = _theme.ArrowAccents[i % _theme.ArrowAccents.Length];
                aImg.preserveAspect = true;
                var aRt = aImg.rectTransform;
                aRt.anchorMin = new Vector2(0.2f, 0.2f);
                aRt.anchorMax = new Vector2(0.8f, 0.8f);
                aRt.offsetMin = Vector2.zero;
                aRt.offsetMax = Vector2.zero;
                aRt.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 0f : (i == 1 ? -90f : 90f));
            }

            // Center title
            var title = UiBuilder.CreateText("Title", _homePanel, "ARROW\nESCAPE", 96f, FontStyles.Bold, _theme.PrimaryText);
            _themedPrimaryTexts.Add(title);
            title.rectTransform.anchorMin = new Vector2(0.1f, 0.50f);
            title.rectTransform.anchorMax = new Vector2(0.9f, 0.70f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var subtitle = UiBuilder.CreateText("Subtitle", _homePanel, "TACTILE SPATIAL PUZZLES", 28f, FontStyles.Normal, _theme.SecondaryText);
            _themedSecondaryTexts.Add(subtitle);
            subtitle.rectTransform.anchorMin = new Vector2(0.1f, 0.44f);
            subtitle.rectTransform.anchorMax = new Vector2(0.9f, 0.50f);
            subtitle.rectTransform.offsetMin = Vector2.zero;
            subtitle.rectTransform.offsetMax = Vector2.zero;

            _homeProgressLabel = UiBuilder.CreateText("ProgressLabel", _homePanel, $"Solved: {_progress.completedLevels.Count} / {_levelRepo.TotalLevels}", 26f, FontStyles.Bold, _theme.SecondaryText);
            _themedSecondaryTexts.Add(_homeProgressLabel);
            _homeProgressLabel.rectTransform.anchorMin = new Vector2(0.1f, 0.38f);
            _homeProgressLabel.rectTransform.anchorMax = new Vector2(0.9f, 0.43f);
            _homeProgressLabel.rectTransform.offsetMin = Vector2.zero;
            _homeProgressLabel.rectTransform.offsetMax = Vector2.zero;

            // Primary Continue CTA
            var continueBtn = UiBuilder.CreatePillButton(
                "ContinueBtn",
                _homePanel,
                _sprites.UiCard9Slice,
                _theme.PrimaryButton,
                _theme.PrimaryButtonText,
                $"Continue — Level {_progress.currentLevelId}",
                40f,
                () =>
                {
                    _audio.PlayUiClick();
                    StartLevel(_progress.currentLevelId);
                },
                out _homeContinueLabel);
            _themedPrimaryButtons.Add(continueBtn.GetComponent<Image>());
            _themedPrimaryBtnTexts.Add(_homeContinueLabel);
            var contRt = (RectTransform)continueBtn.transform;
            contRt.anchorMin = new Vector2(0.12f, 0.28f);
            contRt.anchorMax = new Vector2(0.88f, 0.36f);
            contRt.offsetMin = Vector2.zero;
            contRt.offsetMax = Vector2.zero;

            // Secondary Levels button
            var levelsBtn = UiBuilder.CreatePillButton(
                "LevelsBtn",
                _homePanel,
                _sprites.UiCard9Slice,
                _theme.CardSurface,
                _theme.PrimaryText,
                "All Levels",
                36f,
                () =>
                {
                    _audio.PlayUiClick();
                    ShowScreen(AppScreen.LevelSelect);
                },
                out var levelsTxt);
            _themedCards.Add(levelsBtn.GetComponent<Image>());
            _themedPrimaryTexts.Add(levelsTxt);
            var lvlRt = (RectTransform)levelsBtn.transform;
            lvlRt.anchorMin = new Vector2(0.12f, 0.18f);
            lvlRt.anchorMax = new Vector2(0.88f, 0.25f);
            lvlRt.offsetMin = Vector2.zero;
            lvlRt.offsetMax = Vector2.zero;
        }

        private void BuildGameplayScreen()
        {
            _gameplayPanel = UiBuilder.CreatePanel("GameplayScreen", _safeRoot);

            // Top HUD
            var backBtn = UiBuilder.CreatePillButton("BackBtn", _gameplayPanel, _sprites.UiCard9Slice, _theme.CardSurface, _theme.PrimaryText, "Menu", 30f, () =>
            {
                _audio.PlayUiClick();
                ShowScreen(AppScreen.Home);
            }, out var backTxt);
            _themedCards.Add(backBtn.GetComponent<Image>());
            _themedPrimaryTexts.Add(backTxt);
            SetTopLeft((RectTransform)backBtn.transform, 36f, -36f, 180f, 84f);

            _hudLevelTitle = UiBuilder.CreateText("LevelTitle", _gameplayPanel, "Level 1", 46f, FontStyles.Bold, _theme.PrimaryText);
            _themedPrimaryTexts.Add(_hudLevelTitle);
            _hudLevelTitle.rectTransform.anchorMin = new Vector2(0.25f, 0.90f);
            _hudLevelTitle.rectTransform.anchorMax = new Vector2(0.75f, 0.97f);
            _hudLevelTitle.rectTransform.offsetMin = Vector2.zero;
            _hudLevelTitle.rectTransform.offsetMax = Vector2.zero;

            _hudMovesText = UiBuilder.CreateText("MovesText", _gameplayPanel, "Moves: 0  •  Par: 3", 30f, FontStyles.Normal, _theme.SecondaryText);
            _themedSecondaryTexts.Add(_hudMovesText);
            _hudMovesText.rectTransform.anchorMin = new Vector2(0.2f, 0.855f);
            _hudMovesText.rectTransform.anchorMax = new Vector2(0.8f, 0.90f);
            _hudMovesText.rectTransform.offsetMin = Vector2.zero;
            _hudMovesText.rectTransform.offsetMax = Vector2.zero;

            var settingsBtn = UiBuilder.CreatePillButton("GameplaySettingsBtn", _gameplayPanel, _sprites.UiCard9Slice, _theme.CardSurface, _theme.PrimaryText, "Settings", 28f, OpenSettings, out var gSetTxt);
            _themedCards.Add(settingsBtn.GetComponent<Image>());
            _themedPrimaryTexts.Add(gSetTxt);
            SetTopRight((RectTransform)settingsBtn.transform, -36f, -36f, 190f, 84f);

            // Bottom Action Dock (Undo / Restart / Hint)
            _undoBtn = UiBuilder.CreatePillButton("UndoBtn", _gameplayPanel, _sprites.UiCard9Slice, _theme.CardSurface, _theme.PrimaryText, "Undo", 34f, OnUndoClicked, out var undoTxt);
            _themedCards.Add(_undoBtn.GetComponent<Image>());
            _themedPrimaryTexts.Add(undoTxt);
            SetBottomDockButton((RectTransform)_undoBtn.transform, 0.06f, 0.34f);

            var restartBtn = UiBuilder.CreatePillButton("RestartBtn", _gameplayPanel, _sprites.UiCard9Slice, _theme.CardSurface, _theme.PrimaryText, "Restart", 34f, OnRestartClicked, out var resTxt);
            _themedCards.Add(restartBtn.GetComponent<Image>());
            _themedPrimaryTexts.Add(resTxt);
            SetBottomDockButton((RectTransform)restartBtn.transform, 0.36f, 0.64f);

            var hintBtn = UiBuilder.CreatePillButton("HintBtn", _gameplayPanel, _sprites.UiCard9Slice, _theme.PrimaryButton, _theme.PrimaryButtonText, "Hint (5)", 34f, OnHintClicked, out _hintBtnLabel);
            _themedPrimaryButtons.Add(hintBtn.GetComponent<Image>());
            _themedPrimaryBtnTexts.Add(_hintBtnLabel);
            SetBottomDockButton((RectTransform)hintBtn.transform, 0.66f, 0.94f);
        }

        private void BuildLevelSelectScreen()
        {
            _levelSelectPanel = UiBuilder.CreatePanel("LevelSelectScreen", _safeRoot);

            var backBtn = UiBuilder.CreatePillButton("LsBackBtn", _levelSelectPanel, _sprites.UiCard9Slice, _theme.CardSurface, _theme.PrimaryText, "Back", 30f, () =>
            {
                _audio.PlayUiClick();
                ShowScreen(AppScreen.Home);
            }, out var bTxt);
            _themedCards.Add(backBtn.GetComponent<Image>());
            _themedPrimaryTexts.Add(bTxt);
            SetTopLeft((RectTransform)backBtn.transform, 36f, -36f, 180f, 84f);

            _chapterHeader = UiBuilder.CreateText("ChapterHeader", _levelSelectPanel, "Chapter 1", 44f, FontStyles.Bold, _theme.PrimaryText);
            _themedPrimaryTexts.Add(_chapterHeader);
            _chapterHeader.rectTransform.anchorMin = new Vector2(0.22f, 0.89f);
            _chapterHeader.rectTransform.anchorMax = new Vector2(0.78f, 0.96f);
            _chapterHeader.rectTransform.offsetMin = Vector2.zero;
            _chapterHeader.rectTransform.offsetMax = Vector2.zero;

            var prevChap = UiBuilder.CreatePillButton("PrevChap", _levelSelectPanel, _sprites.UiCard9Slice, _theme.CardSurface, _theme.PrimaryText, "<", 36f, () =>
            {
                if (_levelSelectChapter > 1)
                {
                    _levelSelectChapter--;
                    RefreshLevelSelectGrid();
                }
            }, out var pTxt);
            _themedCards.Add(prevChap.GetComponent<Image>());
            _themedPrimaryTexts.Add(pTxt);
            SetBottomDockButton((RectTransform)prevChap.transform, 0.12f, 0.44f);

            var nextChap = UiBuilder.CreatePillButton("NextChap", _levelSelectPanel, _sprites.UiCard9Slice, _theme.CardSurface, _theme.PrimaryText, ">", 36f, () =>
            {
                int maxChap = Mathf.Max(1, Mathf.CeilToInt(_levelRepo.TotalLevels / 40f));
                if (_levelSelectChapter < maxChap)
                {
                    _levelSelectChapter++;
                    RefreshLevelSelectGrid();
                }
            }, out var nTxt);
            _themedCards.Add(nextChap.GetComponent<Image>());
            _themedPrimaryTexts.Add(nTxt);
            SetBottomDockButton((RectTransform)nextChap.transform, 0.56f, 0.88f);

            _levelGridContainer = UiBuilder.CreatePanel("LevelGrid", _levelSelectPanel);
            _levelGridContainer.anchorMin = new Vector2(0.06f, 0.16f);
            _levelGridContainer.anchorMax = new Vector2(0.94f, 0.86f);

            var grid = _levelGridContainer.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.cellSize = new Vector2(142f, 142f);
            grid.spacing = new Vector2(18f, 18f);
            grid.childAlignment = TextAnchor.UpperCenter;
        }

        private void BuildLevelCompleteSheet()
        {
            _completeSheet = UiBuilder.CreatePanel("LevelCompleteSheet", _safeRoot);
            var scrim = _completeSheet.gameObject.AddComponent<Image>();
            scrim.color = new Color(0f, 0f, 0f, 0.40f);

            var card = UiBuilder.CreateRoundedBox("CompleteCard", _completeSheet, _sprites.UiCard9Slice, _theme.CardSurface);
            _themedCards.Add(card);
            card.rectTransform.anchorMin = new Vector2(0.10f, 0.30f);
            card.rectTransform.anchorMax = new Vector2(0.90f, 0.68f);
            card.rectTransform.offsetMin = Vector2.zero;
            card.rectTransform.offsetMax = Vector2.zero;

            _completeTitle = UiBuilder.CreateText("CompleteTitle", card.transform, "Level Cleared!", 54f, FontStyles.Bold, _theme.PrimaryText);
            _themedPrimaryTexts.Add(_completeTitle);
            _completeTitle.rectTransform.anchorMin = new Vector2(0.08f, 0.62f);
            _completeTitle.rectTransform.anchorMax = new Vector2(0.92f, 0.86f);

            _completeSub = UiBuilder.CreateText("CompleteSub", card.transform, "3 Moves • 3 Stars", 34f, FontStyles.Normal, _theme.SecondaryText);
            _themedSecondaryTexts.Add(_completeSub);
            _completeSub.rectTransform.anchorMin = new Vector2(0.08f, 0.44f);
            _completeSub.rectTransform.anchorMax = new Vector2(0.92f, 0.62f);

            var nextBtn = UiBuilder.CreatePillButton("NextLevelBtn", card.transform, _sprites.UiCard9Slice, _theme.PrimaryButton, _theme.PrimaryButtonText, "Next Level", 38f, () =>
            {
                _audio.PlayUiClick();
                _completeSheet.gameObject.SetActive(false);
                int nextId = _session.Definition.id + 1;
                if (nextId > _levelRepo.TotalLevels) nextId = 1;
                StartLevel(nextId);
            }, out var nextTxt);
            _themedPrimaryButtons.Add(nextBtn.GetComponent<Image>());
            _themedPrimaryBtnTexts.Add(nextTxt);
            nextBtn.GetComponent<RectTransform>().anchorMin = new Vector2(0.12f, 0.14f);
            nextBtn.GetComponent<RectTransform>().anchorMax = new Vector2(0.88f, 0.36f);

            _completeSheet.gameObject.SetActive(false);
        }

        private void BuildSettingsModal()
        {
            _settingsModal = UiBuilder.CreatePanel("SettingsModal", _safeRoot);
            var scrim = _settingsModal.gameObject.AddComponent<Image>();
            scrim.color = new Color(0f, 0f, 0f, 0.45f);

            var card = UiBuilder.CreateRoundedBox("SettingsCard", _settingsModal, _sprites.UiCard9Slice, _theme.CardSurface);
            _themedCards.Add(card);
            card.rectTransform.anchorMin = new Vector2(0.08f, 0.22f);
            card.rectTransform.anchorMax = new Vector2(0.92f, 0.78f);
            card.rectTransform.offsetMin = Vector2.zero;
            card.rectTransform.offsetMax = Vector2.zero;

            var header = UiBuilder.CreateText("SettingsHeader", card.transform, "Settings", 52f, FontStyles.Bold, _theme.PrimaryText);
            _themedPrimaryTexts.Add(header);
            header.rectTransform.anchorMin = new Vector2(0.1f, 0.82f);
            header.rectTransform.anchorMax = new Vector2(0.9f, 0.94f);

            AddSettingsToggle(card.transform, "Sound Effects", 0.70f, () => _progress.settings.sfxEnabled, v =>
            {
                _progress.settings.sfxEnabled = v;
                _audio.IsEnabled = v;
                _saveService.Save(_progress);
            });

            AddSettingsToggle(card.transform, "Ambient Music", 0.58f, () => _progress.settings.musicEnabled, v =>
            {
                _progress.settings.musicEnabled = v;
                _audio.IsMusicEnabled = v;
                _saveService.Save(_progress);
            });

            AddSettingsToggle(card.transform, "Haptic Feedback", 0.46f, () => _progress.settings.hapticsEnabled, v =>
            {
                _progress.settings.hapticsEnabled = v;
                _haptics.IsEnabled = v;
                _saveService.Save(_progress);
            });

            AddSettingsToggle(card.transform, "Dark Theme", 0.34f, () => _progress.settings.darkTheme, v =>
            {
                _progress.settings.darkTheme = v;
                _saveService.Save(_progress);
                ApplyTheme(v);
            });

            AddSettingsToggle(card.transform, "Reduced Motion", 0.22f, () => _progress.settings.reducedMotion, v =>
            {
                _progress.settings.reducedMotion = v;
                _boardView.SetTheme(_theme, v);
                _saveService.Save(_progress);
            });

            var closeBtn = UiBuilder.CreatePillButton("CloseSettings", card.transform, _sprites.UiCard9Slice, _theme.PrimaryButton, _theme.PrimaryButtonText, "Done", 36f, CloseSettings, out var closeTxt);
            _themedPrimaryButtons.Add(closeBtn.GetComponent<Image>());
            _themedPrimaryBtnTexts.Add(closeTxt);
            closeBtn.GetComponent<RectTransform>().anchorMin = new Vector2(0.22f, 0.055f);
            closeBtn.GetComponent<RectTransform>().anchorMax = new Vector2(0.78f, 0.148f);

            _settingsModal.gameObject.SetActive(false);
        }

        private void AddSettingsToggle(
            Transform parent,
            string title,
            float yMin,
            System.Func<bool> getter,
            System.Action<bool> setter)
        {
            TextMeshProUGUI labelComp = null;
            string TextFor(bool on) => $"{title}: {(on ? "ON" : "OFF")}";

            var btn = UiBuilder.CreatePillButton(
                $"Toggle_{title}",
                parent,
                _sprites.UiCard9Slice,
                _theme.GridWell,
                _theme.PrimaryText,
                TextFor(getter()),
                32f,
                () =>
                {
                    bool next = !getter();
                    setter(next);
                    if (labelComp != null) labelComp.text = TextFor(next);
                    _audio.PlayUiClick();
                },
                out labelComp);
            _themedWellButtons.Add(btn.GetComponent<Image>());
            _themedPrimaryTexts.Add(labelComp);
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = new Vector2(0.10f, yMin);
            rt.anchorMax = new Vector2(0.90f, yMin + 0.095f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public void ShowScreen(AppScreen screen)
        {
            _currentScreen = screen;
            _homePanel.gameObject.SetActive(screen == AppScreen.Home);
            _gameplayPanel.gameObject.SetActive(screen == AppScreen.Gameplay);
            _levelSelectPanel.gameObject.SetActive(screen == AppScreen.LevelSelect);
            _completeSheet.gameObject.SetActive(false);

            bool isGameplay = screen == AppScreen.Gameplay;
            _boardView.gameObject.SetActive(isGameplay);
            _boardView.IsInputEnabled = isGameplay;

            if (screen == AppScreen.Home)
            {
                _homeContinueLabel.text = $"Continue — Level {_progress.currentLevelId}";
                _homeHintLabel.text = $"Hints: {_progress.hintBalance}";
                if (_homeProgressLabel != null)
                {
                    _homeProgressLabel.text = $"Solved: {_progress.completedLevels.Count} / {_levelRepo.TotalLevels}";
                }
            }
            else if (screen == AppScreen.LevelSelect)
            {
                RefreshLevelSelectGrid();
            }
        }

        public void StartLevel(int levelId)
        {
            var def = _levelRepo.GetLevel(levelId);
            if (def == null) return;

            _progress.currentLevelId = def.id;
            _saveService.Save(_progress);

            _session = new GameSession(def);
            _analytics.LogLevelStarted(def.id);
            ShowScreen(AppScreen.Gameplay);
            _boardView.BindSession(_session);
            UpdateGameplayHud();
        }

        private void RefreshLevelSelectGrid()
        {
            for (int i = _levelGridContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_levelGridContainer.GetChild(i).gameObject);
            }

            int startId = (_levelSelectChapter - 1) * 40 + 1;
            int endId = Mathf.Min(_levelRepo.TotalLevels, startId + 39);
            string chapName = _levelSelectChapter - 1 < ChapterNames.Length ? ChapterNames[_levelSelectChapter - 1] : $"Chapter {_levelSelectChapter}";
            _chapterHeader.text = $"Ch.{_levelSelectChapter} • {chapName}";

            for (int id = startId; id <= endId; id++)
            {
                int capturedId = id;
                bool unlocked = capturedId <= _progress.highestUnlockedLevel;
                bool completed = _progress.IsLevelCompleted(capturedId);

                Color bg = completed ? _theme.ArrowAccents[4] : (unlocked ? _theme.CardSurface : _theme.GridWell);
                Color fg = completed ? Color.white : (unlocked ? _theme.PrimaryText : _theme.SecondaryText);

                var btn = UiBuilder.CreatePillButton(
                    $"Lvl_{capturedId}",
                    _levelGridContainer,
                    _sprites.UiCard9Slice,
                    bg,
                    fg,
                    capturedId.ToString(),
                    36f,
                    () =>
                    {
                        _audio.PlayUiClick();
                        StartLevel(capturedId);
                    },
                    out _);
                btn.interactable = unlocked;
            }
        }

        private void HandleMoveExecuted(MoveResult _) => UpdateGameplayHud();

        private void HandleBoardCompleted()
        {
            _boardView.IsInputEnabled = false;
            int id = _session.Definition.id;
            int moves = _session.CurrentState.MovesCount;
            int par = _session.Definition.parMoves;

            _progress.RecordCompletion(id, moves, par);
            bool isFirstTime = id >= _progress.highestUnlockedLevel;
            if (isFirstTime && id % 10 == 0)
            {
                _progress.hintBalance++;
            }
            if (id >= _progress.highestUnlockedLevel && id < _levelRepo.TotalLevels)
            {
                _progress.highestUnlockedLevel = id + 1;
            }
            _progress.currentLevelId = Mathf.Min(id + 1, _levelRepo.TotalLevels);
            _saveService.Save(_progress);
            _analytics.LogLevelCompleted(id, moves, par);

            int stars = moves <= par ? 3 : (moves <= par + 2 ? 2 : 1);
            string starStr = stars == 3 ? "3 / 3 Stars" : (stars == 2 ? "2 / 3 Stars" : "1 / 3 Stars");
            bool bonusHint = isFirstTime && id % 10 == 0;
            _completeTitle.text = $"Level {id} Cleared!";
            _completeSub.text = bonusHint
                ? $"{moves} Moves  •  {starStr}  •  +1 Hint!"
                : $"{moves} Moves  •  {starStr}";
            _completeSheet.gameObject.SetActive(true);
        }

        private void UpdateGameplayHud()
        {
            if (_session == null) return;
            _hudLevelTitle.text = $"Level {_session.Definition.id}";
            _hudMovesText.text = $"Moves: {_session.CurrentState.MovesCount}  •  Par: {_session.Definition.parMoves}";
            _undoBtn.interactable = _session.CanUndo;
            _hintBtnLabel.text = $"Hint ({_progress.hintBalance})";
        }

        private void OnUndoClicked()
        {
            if (_session == null || !_session.Undo()) return;
            _audio.PlayUiClick();
            _boardView.ClearHint();
            _boardView.RebuildBoard(_session);
            UpdateGameplayHud();
        }

        private void OnRestartClicked()
        {
            if (_session == null) return;
            _audio.PlayUiClick();
            _session.Restart();
            _boardView.ClearHint();
            _boardView.RebuildBoard(_session);
            UpdateGameplayHud();
        }

        private void OnHintClicked()
        {
            if (_session == null) return;
            if (_progress.hintBalance <= 0)
            {
                if (_monetization.IsRewardedAdReady)
                {
                    _monetization.ShowRewardedForHint(ok =>
                    {
                        if (ok) UpdateGameplayHud();
                    });
                }
                return;
            }

            if (HintProvider.TryGetNextHint(_session.CurrentState, out int arrowId))
            {
                _audio.PlayUiClick();
                _progress.hintBalance--;
                _saveService.Save(_progress);
                _analytics.LogHintUsed(_session.Definition.id);
                _boardView.ShowHint(arrowId);
                UpdateGameplayHud();
            }
        }

        private void OpenSettings()
        {
            _audio.PlayUiClick();
            _boardView.IsInputEnabled = false;
            _settingsModal.gameObject.SetActive(true);
        }

        private void CloseSettings()
        {
            _audio.PlayUiClick();
            _settingsModal.gameObject.SetActive(false);
            _boardView.IsInputEnabled = _currentScreen == AppScreen.Gameplay && !_completeSheet.gameObject.activeSelf;
        }

        public void ApplyTheme(bool dark)
        {
            _theme = dark ? ThemePalette.CreateDark() : ThemePalette.CreateLight();
            if (Camera.main != null) Camera.main.backgroundColor = _theme.Background;
            _boardView.SetTheme(_theme, _progress.settings.reducedMotion);
            foreach (var img in _themedCards) if (img != null) img.color = _theme.CardSurface;
            foreach (var img in _themedWellButtons) if (img != null) img.color = _theme.GridWell;
            foreach (var img in _themedPrimaryButtons) if (img != null) img.color = _theme.PrimaryButton;
            foreach (var txt in _themedPrimaryTexts) if (txt != null) txt.color = _theme.PrimaryText;
            foreach (var txt in _themedSecondaryTexts) if (txt != null) txt.color = _theme.SecondaryText;
            foreach (var txt in _themedPrimaryBtnTexts) if (txt != null) txt.color = _theme.PrimaryButtonText;
        }

        private static void StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetTopRight(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetBottomDockButton(RectTransform rt, float xMin, float xMax)
        {
            rt.anchorMin = new Vector2(xMin, 0.045f);
            rt.anchorMax = new Vector2(xMax, 0.115f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
