# Game Design Document (GDD)

**Project:** Arrow Escape  
**Genre:** 2D Spatial Logic / Directional Unblocking Puzzle  
**Session Length:** 15 seconds – 3 minutes per puzzle  

---

## 1. Core Gameplay Loop

1. **Observe:** Player sees a compact rounded-tile grid (`4x4` up to `8x8`) populated with directional arrows and occasional special tiles.
2. **Deduce:** Player identifies which arrow currently has a clear line of sight to the board edge (or through a valid mechanic like a turn gate/portal).
3. **Act:** Player taps an arrow.
   - **Valid Exit:** Arrow accelerates smoothly along its path, clears the board, plays a harmonic chime (pitch escalates with consecutive valid exits), and opens space for previously blocked arrows.
   - **Blocked:** Arrow slides slightly toward the obstacle, bumps with a soft damped spring recoil + subtle haptic tick, and highlights the blocking tile briefly so the failure reason is immediately legible.
4. **Recover / Assist:** Player may **Undo** any number of moves, **Restart** the level cleanly, or spend/watch-for a **Hint** that pulses the next solver-verified arrow.
5. **Complete:** When the final arrow exits, the board triggers a crisp, restrained celebration (radial ripple + particle burst + level-clear card) and transitions seamlessly to the next level.

---

## 2. Rules & Edge Cases

### 2.1 Movement & Raycast Rules
- **Grid Coordinates:** Integer `(x, y)` where `(0, 0)` is bottom-left (or top-left in data, mapped consistently to world space).
- **Occupancy:** Each arrow occupies 1 cell (or 2 cells for *Long Arrows* if introduced as a variant, though 1-cell + rich tile mechanics keeps readability crisp on mobile).
- **Exit Condition:** An arrow facing direction `D` checks cells `(x + k*dx, y + k*dy)` for `k = 1, 2, ...` until it leaves the grid bounds `[0, Width-1] x [0, Height-1]`.
- **Collision:** If any cell along the ray contains another arrow or solid blocker, the move is **blocked**.
- **Deterministic Simulation:** All rules execute on discrete grid state before any animation plays. Rapid tapping is queued or safely gated during exit transitions only if it affects the tapped arrow; non-intersecting valid taps can even be queued for snappy play!

### 2.1.1 Path-Tracing & Interaction Precedence
When an arrow at `(x, y)` facing direction `D` is tapped:
1. **Lock Check:** If the arrow is a `Locked` arrow whose linked `KeyId` has not yet exited, the move is immediately **blocked** (shake + lock pulse feedback).
2. **Step-by-Step Raycast:** Maintain `(cx, cy, dir)` and a `visitedStates` set of `(cx, cy, dir)` tuples (cycle guard).
3. Advance `(nx, ny) = (cx + dx, cy + dy)`.
4. **Exit Check:** If `(nx, ny)` is outside `[0, Width-1] x [0, Height-1]`, the path is **valid**! Commit all triggered side-effects along the recorded path (e.g., collapse any traversed Fragile Bridges into Stone Blockers, unlock any arrows bound to this arrow's `KeyId` if it is a Key).
5. **Cycle Check:** If `(nx, ny, dir)` is already in `visitedStates`, the path is an infinite loop → **blocked**.
6. **Cell Occupancy & Tile Interaction:**
   - **Occupied by another Arrow or Stone Blocker:** Move is **blocked** at `(nx, ny)` (no side-effects committed; board state remains unchanged).
   - **Turn Gate (CW / CCW):** Tile is passable; `dir` rotates 90° CW or CCW for the next step.
   - **Fragile Bridge:** Tile is passable once; recorded in `traversedBridges` and collapses into a Stone Blocker *only if* the full path succeeds in exiting.
   - **Portal Pair (`A ↔ B`):** Entering `A` warps `(cx, cy)` to `B` preserving `dir` (the exit cell `B` must not be occupied by an arrow or blocker; if `B` is occupied, the move is **blocked**).
   - **Empty Cell:** Continue raycast from `(nx, ny, dir)`.

### 2.2 Special Mechanics (Original & Gradual Introduction)

| Mechanic | Introduced | Visual Language | Rule |
| :--- | :--- | :--- | :--- |
| **Standard Arrow** | Level 1 | Clean capsule/chevron arrow on rounded tile | Exits in facing direction if path is clear. |
| **Stone Blocker** | Level 41 | Recessed matte dark tile with subtle bevel | Immovable obstacle; blocks arrows. |
| **Turn Gate (90° CW / CCW)** | Level 101 | Circular arc glyph on tile | When a moving arrow enters, its travel vector rotates 90° and continues raycasting. (Cycle-checked by solver to prevent infinite loops!) |
| **Lock & Key Arrow** | Level 201 | Key badge on trigger arrow; padlock badge on locked arrow | Locked arrow cannot be tapped until its linked Key arrow has exited the board. |
| **Fragile Bridge** | Level 321 | Dashed/cracked translucent tile | Allows 1 arrow to pass over it, then shatters into an impassable Stone Blocker. |
| **Portal Pair** | Level 421 | Matching ringed glyph (A↔A, B↔B) | Entering Portal A teleports the moving arrow out of Portal B continuing in the same direction. |

---

## 3. Difficulty & Pacing Curve (520 Levels)

- **Chapter 1 (1–40): Onboarding & Flow** — `4x4` to `5x5` grids, 4–8 arrows, zero blockers. Teaches spatial dependency and chain unblocking.
- **Chapter 2–3 (41–120): Corridors & Blockers** — `5x5` to `6x6`, 8–14 arrows + Stone Blockers.
- **Chapter 4–5 (121–200): Redirection** — Introduces Turn Gates; multi-step ricochet exits.
- **Chapter 6–8 (201–320): Sequencing & Locks** — Introduces Lock & Key pairs; forces strict ordering.
- **Chapter 9–11 (321–420): Dynamic Boards** — Fragile Bridges change board topology mid-solve.
- **Chapter 12–13 (421–520): Mastery** — Portal Pairs + combined mechanics on `6x6` to `8x8` boards.

Every chapter ends with 2–3 "Signature" levels that feel clever rather than tedious, followed by a gentle breather at the start of the next chapter.

---

## 4. Game Feel ("Juice") & Feedback

- **Tap Down:** Subtle `0.94x` scale compression on the tile.
- **Valid Exit:** Ease-in acceleration (`InQuad` / `InCubic`), subtle motion trail, pitch-stepped marimba/bell note (`C5 -> D5 -> E5 -> G5...` resetting after pause).
- **Blocked Bump:** `0.15` cell nudge + spring back (`180ms`), soft muted thud, brief highlight pulse on the blocking cell.
- **Hint:** Gentle breathing glow ring around the recommended arrow until tapped.
- **Win:** Subtle camera/board pulse, clean "Level Complete" sheet with "Next Level" primary CTA.
