# Phase-Wise Development Plan

**Project:** Arrow Escape  
**Methodology:** Iterative, Test-First, Milestone-Verified  

---

## Phase Overview

| Phase | Milestone | Key Deliverables | Exit Gate |
| :--- | :--- | :--- | :--- |
| **Phase 0** | Environment & Docs *(Current)* | Environment audit, 7 design/architecture docs | User approval of documentation |
| **Phase 1** | Core Pure-C# Domain & Prototype | `ArrowPuzzle.Core` assembly, grid/raycast/mechanics, undo, solver, EditMode unit tests | 100% EditMode tests passing; playable console/minimal scene prototype |
| **Phase 2** | Vertical Slice (Visuals & UX) | URP 2D SDF/vector rendering, smooth exit/bump animations, procedural audio, haptics, Home/Gameplay/LevelSelect/Settings UI, SafeArea | 10-level playable vertical slice running smoothly in Unity Editor & Android APK |
| **Phase 3** | Level Generation & 520-Level Library | Reverse-constructive generator, difficulty scorer, canonical duplicate detector, Editor authoring tool, 520 validated JSON levels | 520/520 levels pass automated solver & uniqueness regression suite |
| **Phase 4** | Progression, Economy & Monetization | Hint economy, Move/Par tracking, IAP & Rewarded Ad service interfaces + adapters, offline-first fallback | Full progression & monetization flow tested in PlayMode |
| **Phase 5** | Mobile QA & Release Builds | Android IL2CPP AAB/APK build & `adb` device/emulator verification, iOS build settings & Xcode project readiness audit, performance profiling | Verified Android release build + full QA test report |

---

## Detailed Phase Breakdown

### Phase 1: Core Domain & Playable Prototype
- Initialize assembly definitions (`Core`, `Services`, `Presentation`, `UI`, `Editor`).
- Implement `GridState`, `ArrowEntity`, `MechanicType`, `MoveEvaluator`, `UndoStack`, `PuzzleSolver`.
- Write comprehensive NUnit EditMode tests covering all 6 mechanics, cycle detection in Turn Gates, Lock/Key gating, Bridge collapse, Portal teleportation, and Undo/Restart.
- Build a minimal playable Unity scene to verify tap-to-exit input and state updates.

### Phase 2: Premium Vertical Slice
- Build procedural vector/SDF shaders & sprite factory for rounded tiles, crisp arrows, shadows, and special mechanic badges.
- Implement `ArrowExitAnimator`, `BumpRecoilAnimator`, `BoardCelebrationFX`.
- Build responsive uGUI + TextMeshPro screens (`Home`, `Gameplay`, `LevelSelect`, `Settings`) with `SafeAreaFitter` and Light/Dark themes.
- Integrate `ProceduralAudioService` and `MobileHapticsService`.

### Phase 3: Level Pipeline & 520-Level Validation
- Implement `ProceduralLevelGenerator` and `PatternHasher` (8-way dihedral symmetry).
- Build `LevelBatchGeneratorWindow` and `LevelAuthoringWindow` in `ArrowPuzzle.Editor`.
- Generate, curate, and validate 520 unique levels across 13 chapters.
- Add automated regression test (`All520LevelsValidationTests`) that loads every shipped JSON level and asserts solvability + uniqueness.

### Phase 4: Progression & Monetization
- Implement `JsonSaveService` with atomic write + backup recovery.
- Implement `IMonetizationService` (Rewarded Hints, Remove Ads IAP, Hint Packs) with clean offline-safe stubs/adapters ready for Unity IAP / LevelPlay keys.
- Implement optional `IAnalyticsService` (off by default / privacy-safe).

### Phase 5: QA & Release Packaging
- Profile memory, draw calls, and frame time in Unity Profiler.
- Build Android APK/AAB via Unity CLI batchmode (`6000.3.28f1`), install/test via `adb` if device connected, and run full PlayMode + EditMode test suites.
- Document iOS Xcode export checklist (since iOS `.ipa` compilation requires macOS).
