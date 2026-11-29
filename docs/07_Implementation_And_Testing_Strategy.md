# Implementation & Testing Strategy

**Project:** Arrow Escape  
**Test Framework:** Unity Test Framework (`com.unity.test-framework` `1.6.0`, NUnit)  

---

## 1. Coding Standards & Clean Architecture

- **Zero Gameplay in MonoBehaviours:** `MonoBehaviour` scripts in `Presentation` and `UI` are thin views/adapters. All state transitions live in `ArrowPuzzle.Core`.
- **Deterministic Simulation:** No `Time.deltaTime` or `Random.Range` inside `ArrowPuzzle.Core` move evaluation. Randomness in level generation uses explicit `System.Random(seed)` for 100% reproducibility.
- **No Allocations in Hot Paths:** Solver uses pooled arrays/bitmasks or compact struct states to solve `8x8` boards in milliseconds without GC spikes.

---

## 2. Multi-Layer Testing Pyramid

### 2.1 EditMode Unit Tests (`Assets/Tests/EditMode/`)
Fast, headless C# tests running in < 5 seconds:
- **Core Rules Tests:**
  - Clear path exit in all 4 directions (`Up`, `Down`, `Left`, `Right`).
  - Blocked path detection (arrow-by-arrow, arrow-by-blocker).
  - Turn Gate 90° CW/CCW redirection + infinite loop cycle guard.
  - Lock & Key dependency enforcement and unlock on key exit.
  - Fragile Bridge single-pass traversal and collapse into Blocker.
  - Portal Pair warp continuity and self-loop guard.
- **Session & Undo Tests:**
  - Multi-step undo restores exact board state, bridge states, and lock states.
  - Restart resets to initial snapshot.
- **Solver & Generator Tests:**
  - Known solvable/unsolvable fixtures.
  - Canonical `PatternHasher` invariance under all 8 rotations/reflections.
- **520-Level Regression Suite:**
  - Iterates over all 520 JSON levels in `Resources/Levels/`.
  - Asserts: valid schema, `id` continuity `1..520`, `Solver.Solve(level).IsSolvable == true`, zero duplicate canonical hashes.

### 2.2 PlayMode Integration Tests (`Assets/Tests/PlayMode/`)
Tests running in a live Unity scene:
- Scene boot -> Home Screen -> Start Level 1 -> Tap valid arrow -> Assert arrow exits and level completes.
- Tap Undo/Restart buttons -> Assert UI & board state synchronize.
- Persistence round-trip: Complete level -> Reload `JsonSaveService` -> Assert progress persisted.
- Screen resolution / SafeArea layout sanity checks across portrait aspect ratios (`9:16`, `9:20`, `3:4`).

### 2.3 Verification & Build Gates
Every milestone requires:
1. `unity` CLI / Unity Test Runner execution of all EditMode + PlayMode tests with **0 failures, 0 skipped**.
2. Zero compiler warnings/errors in Unity console.
3. Actual Android build verification in Phase 2 & Phase 5 (and PlayMode visual verification via `unity-pipeline` screenshot capture when Editor is connected).
