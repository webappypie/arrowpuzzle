# Technical Architecture Specification

**Project:** Arrow Escape  
**Engine:** Unity 6.3 LTS (`6000.3.28f1`)  
**Render Pipeline:** Universal Render Pipeline (URP `17.3.0`)  

---

## 1. Architectural Principles

1. **Pure C# Domain Core (`ArrowPuzzle.Core`):** Zero `UnityEngine` dependencies. Contains grid representation, mechanics rules, move execution, undo snapshots, raycast/path evaluation, BFS/DFS puzzle solver, difficulty analyzer, and procedural generator. Runs identically inside Unity EditMode tests, PlayMode tests, and standalone `.NET` CLI tools.
2. **Strict Layer Separation:**
   - **Core Domain** (`ArrowPuzzle.Core`) — State, rules, solver, validation.
   - **Application / Services** (`ArrowPuzzle.Services`) — Persistence, level repository, audio/haptics service, hint service, monetization & analytics interfaces.
   - **Presentation / Rendering** (`ArrowPuzzle.Presentation`) — Procedural/vector tile & arrow rendering, URP materials, tweened animations, particle effects, input hit-testing.
   - **UI** (`ArrowPuzzle.UI`) — Screens, HUD, safe-area layout, popups. Never mutates grid state directly; dispatches commands to `GameSessionController`.
   - **Editor Tooling** (`ArrowPuzzle.Editor`) — Level authoring window, batch 520-level generator, solver validator, duplicate detector, build scripts.
3. **Offline-First & Local-First:** All level data ships in `Resources` or `StreamingAssets` (compressed JSON bundle). All saves are local JSON with atomic temp-file swap + backup.

---

## 2. Assembly Definition (`.asmdef`) Structure

```text
Assets/Scripts/
├── Core/                     (ArrowPuzzle.Core.asmdef - noEngineReferences: true)
│   ├── Model/                GridState, Cell, ArrowEntity, MechanicType, LevelDefinition
│   ├── Simulation/           MoveEvaluator, PathTracer, UndoStack, GameSession
│   ├── Solver/               PuzzleSolver, DifficultyMetrics, PatternHasher
│   └── Generation/           ProceduralLevelGenerator, DifficultyProfile
├── Services/                 (ArrowPuzzle.Services.asmdef -> Core)
│   ├── Persistence/          ISaveService, JsonSaveService, PlayerProgressData
│   ├── Levels/               ILevelRepository, JsonLevelRepository
│   ├── Audio/                IAudioService, ProceduralAudioService
│   ├── Haptics/              IHapticsService, MobileHapticsService
│   ├── Monetization/         IMonetizationService, NullMonetizationService (stub/adapter)
│   └── Analytics/            IAnalyticsService, NullAnalyticsService
├── Presentation/             (ArrowPuzzle.Presentation.asmdef -> Core, Services)
│   ├── Rendering/            BoardRenderer, ArrowView, TileView, VectorSpriteFactory
│   ├── Animation/            TweenRunner, ArrowExitAnimator, BoardCelebrationFX
│   └── Input/                BoardInputHandler (Unity Input System 1.20)
├── UI/                       (ArrowPuzzle.UI.asmdef -> Core, Services, Presentation)
│   ├── Navigation/           ScreenManager, ScreenBase
│   ├── Screens/              HomeScreen, GameplayScreen, LevelSelectScreen, SettingsScreen
│   └── Components/           SafeAreaFitter, ThemeStyler, ToastBanner
└── Editor/                   (ArrowPuzzle.Editor.asmdef -> Core, Services, Presentation)
    ├── LevelAuthoringWindow.cs
    ├── LevelBatchGeneratorWindow.cs
    └── LevelValidationMenu.cs
```

---

## 3. Rendering & Visual Pipeline (URP 2D Procedural/Vector)

- **URP Configuration:** `Mobile_RPAsset` configured for 2D/UI crispness (MSAA 4x on mobile where supported or SDF/procedural shader anti-aliasing).
- **Procedural Vector Graphics:**
  - Rounded grid tiles, directional arrow heads/shafts, lock badges, portal rings, and shadows rendered using **custom SDF (Signed Distance Field) 2D URP shaders** or high-resolution procedural vector meshes/sprites generated at runtime/import.
  - **Benefit:** Razor-sharp edges at any DPI/aspect ratio (from 720p Android to 1290x2796 iPhone Pro Max), tiny memory footprint, and instant theme/color-palette swapping without re-exporting hundreds of PNGs.
- **Shadows & Depth:** Subtle soft drop-shadow pass under active arrow tiles (`0.08` offset, low-alpha cool slate) to give tactile "elevated keycap" depth.

---

## 4. Data & Persistence Architecture

### 4.1 Level JSON Schema (`v1`)
```json
{
  "id": 1,
  "chapter": 1,
  "width": 5,
  "height": 5,
  "parMoves": 5,
  "difficultyScore": 18,
  "fingerprint": "a3f9c2...",
  "cells": [
    { "x": 1, "y": 2, "type": "Arrow", "dir": "Right", "colorId": 0, "tag": "" },
    { "x": 3, "y": 2, "type": "Blocker" }
  ]
}
```

### 4.2 Save Data (`progress.json`)
- Stores: `highestUnlockedLevel`, `completedLevels` (dictionary/bitmask + best moves), `hintBalance`, `settings` (`sfxEnabled`, `hapticsEnabled`, `reducedMotion`, `colorblindMode`, `themeId`), `adsRemoved` flag.
- **Atomic Write:** Write to `progress.json.tmp` -> flush -> replace `progress.json` (keeping `progress.json.bak`).

---

## 5. Platform & Build Considerations

- **Android (Local Machine Ready):** `6000.3.28f1` has `AndroidPlayer` + SDK + OpenJDK 17 installed. Target IL2CPP (ARM64 + ARMv7), Min API 24, Target API 35 (or latest Google Play requirement).
- **iOS (Cross-Platform Ready):** `iOSSupport` is not installed on this Windows host, and final `.ipa` compilation requires macOS + Xcode. All runtime code will use `#if UNITY_IOS` / platform-safe abstractions (safe area insets, iOS haptics via CoreHaptics/UIImpactFeedbackGenerator bridge, StoreKit/Ad mediation interfaces) so the project compiles cleanly for iOS when opened on macOS.
