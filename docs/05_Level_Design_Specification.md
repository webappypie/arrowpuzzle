# Level Design & Generation Specification

**Launch Target:** 520 Validated, Unique, Solvable Levels  
**Format:** Data-driven JSON (`Assets/Resources/Levels/chapter_{01..13}.json` or `levels_bundle.json`)  

---

## 1. Level Distribution (520 Levels = 13 Chapters × 40 Levels)

| Chapter | Levels | Grid Size | Arrows | Mechanics Introduced | Target Difficulty |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **1. First Steps** | 1–40 | `4x4` → `5x5` | 4–8 | Standard Arrows | Tutorial / Easy |
| **2. Quiet Lanes** | 41–80 | `5x5` | 7–11 | + Stone Blockers | Easy → Medium-Low |
| **3. Crosswinds** | 81–120 | `5x5` → `6x6` | 9–14 | Blockers + denser interlocks | Medium-Low |
| **4. Cornerstone** | 121–160 | `5x5` → `6x6` | 8–13 | + Turn Gates (90° CW/CCW) | Medium |
| **5. Ricochet** | 161–200 | `6x6` | 10–16 | Multi-gate chains | Medium |
| **6. Keyholder** | 201–240 | `5x5` → `6x6` | 9–14 | + Lock & Key Arrows (1 pair) | Medium |
| **7. Vault** | 241–280 | `6x6` | 11–17 | Multi-lock sequences | Medium-Hard |
| **8. Clockwork** | 281–320 | `6x6` → `7x7` | 12–18 | Turn Gates + Locks | Medium-Hard |
| **9. Glasswork** | 321–360 | `6x6` | 10–16 | + Fragile Bridges | Hard |
| **10. Fracture** | 361–400 | `6x6` → `7x7` | 12–20 | Bridges + Blockers + Locks | Hard |
| **11. Shifting Sands** | 401–420 | `7x7` | 14–22 | Bridges + Turn Gates | Hard |
| **12. Wormhole** | 421–470 | `6x6` → `7x7` | 12–20 | + Portal Pairs | Hard → Expert |
| **13. Grandmaster** | 471–520 | `7x7` → `8x8` | 16–26 | All mechanics combined | Expert |

---

## 2. Procedural Generation & Reverse-Constructive Pipeline

Generating random boards forward fails frequently on dense puzzles. Instead, we use **Constructive / Reverse-Peeling Generation + Forward Solver Verification**:

1. **Reverse Construction (Guaranteed Solvable Seed):**
   - Start with an empty `W x H` grid and place static mechanics (Blockers, Turn Gates, Portals, Bridges).
   - Place arrows in **reverse exit order**: pick an empty cell `(x, y)` and a direction `D` such that if all *previously placed* arrows are still on the board, the new arrow's ray to the exit is **blocked by at least one already-placed arrow** (creating a true dependency) OR is a leaf node. Actually, in reverse order: place the *last* arrow to exit first (needs clear path on empty board), then place arrows that *block* earlier arrows or are *blocked* only by later-placed arrows!
   - Even cleaner: place arrows iteratively where each newly added arrow `A_k` is positioned such that `A_k` is currently clear to exit, and *blocks* at least one existing arrow `A_j` (`j < k`) — or vice versa, build a dependency DAG and validate with the forward solver.
2. **Forward Solver Verification (BFS / Iterative-Deepening):**
   - Run exact forward BFS/A* solver from the initial state.
   - Verify:
     - `isSolvable == true`
     - `optimalMoves == arrowCount` (every arrow exits once)
     - **Dead-end / Branching Factor Analysis:** Measure `validFirstMoves`, `averageBranchingFactor`, `maxDependencyDepth` (critical path length in the dependency graph), and `falseTrapCount` (moves that lead to an unsolvable state, if any—note: in pure arrow-exit without bridges/locks, any valid exit only *frees* space, whereas with Fragile Bridges or Turn Gates, order can create true traps!).
3. **Difficulty Scoring Formula:**
   - `Score = w1 * ArrowCount + w2 * MaxDependencyDepth + w3 * (1 / AvgBranchingFactor) + w4 * MechanicWeight + w5 * TrapRatio`
   - Levels are bucketed and sorted within each chapter to ensure a smooth sawtooth difficulty curve (gentle breather after every 10th level).

---

## 3. Duplicate Pattern Detection

To guarantee **zero duplicate or trivial isomorphic levels** across all 520 levels:
- **Canonical Spatial Hash:** Compute all 8 dihedral symmetries (4 rotations × 2 reflections, transforming cell coordinates and arrow directions accordingly).
- **Minimal Representative Hash:** Take the lexicographically smallest serialized string across all 8 symmetries (plus mechanic tags).
- Reject any generated level whose canonical hash matches any existing level in the 520-level library.

---

## 4. Level Authoring Workflow

- **Custom Unity Editor Window (`ArrowPuzzle -> Level Authoring`):**
  - Interactive grid painter (click/drag to place arrows, rotate direction, place blockers/gates/locks/bridges/portals).
  - Real-time **Live Solver Panel** inside the Editor: shows "Solvable / Unsolvable", dependency depth, difficulty score, and "Step-by-Step Solution Playback".
  - One-click **Export / Validate** to JSON.
