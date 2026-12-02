# Difficulty & Progression Design — 500 Levels (v3, maze-weave composition)

_Updated 2026-12-02. Every level's measured data is in `docs/LEVEL_AUDIT.csv`. The campaign is built by
`Core/Generation/CampaignBuilder.cs` (shared by the editor menu and a command-line harness) towards the
calibrated target curve in `Core/Generation/LevelProgression.cs`._

## 0. v3: Maze-weave composition (visual redesign)

Feedback on v2 was that level 500 looked like small, scattered segments with too much blank space.
Competitor boards are dense woven mazes. The generator's packing stage was replaced
(`WovenLevelGenerator.PackMaze`, enabled by `spec.MazeWeave`).

### How a board is built
1. **Blocks.** Rasterise the silhouette into 2×2 cell blocks.
2. **Spanning tree.** Grow a random spanning tree over the blocks with a "growing tree" algorithm.
   - `Corridor` mixes depth-first growth (long corridors) with Prim-style growth (bushy).
   - `Straightness` biases corridors to run straight.
3. **Continuous path.** Trace the tree's outline on the cell grid. Every cell gets exactly two neighbours,
   so the result is **one continuous path through every cell**, winding like a maze.
4. **Cut.** Cut the path into arrows. Cuts are nudged so arrowheads land on straight approaches, not
   corners.
5. **Orient.** Choose arrow directions with the same search as before: scarce safe moves, far final
   blockers, deep chains.
   - Mutual deadlocks are repaired by splitting the longest stuck arrows.
   - In maze mode nothing is ever deleted, so there are no holes.
6. **Merge.** `MergePass` re-joins touching fragments end to end, shortest first, while the board stays
   solvable. It stops when the level's `TargetAvgLength` is reached: about 4.5 cells at L6, 7 at L200 and
   8.5 at L500.

### Rendering
- Strokes are about 1/4 of the cell pitch: half-width 0.145 early, 0.12 late.
- Corners use tight 0.2-cell radii: crisp maze geometry with a soft ink finish.
- Arrowheads are sized to stay clear of the neighbouring path.

### Silhouettes
- Every pool keeps only bold, filled shapes. Spiral, ring, star and bloom broke into voids at maze resolution.
- New shapes: **Mushroom, Tree, Arrow, Bell**.
- Any shape that cannot host 80% of the band's cell budget is swapped automatically.

### Board size
- 12 columns at L20, 20 at L100, 24–26 at L200, up to 32×46 at L500.
- Since boards are fully woven, the grid pitch itself sets visual density.

### Results (band medians)

| Levels | Arrows | Cells used | Avg length | Turns/arrow | Layers | Free ratio | Veteran errors | Score |
|---|---|---|---|---|---|---|---|---|
| 1–5 | 7 | 28 | 4.0 | 0.9 | 4 | 0.64 | 0 | 40 |
| 6–20 | 27 | 128 | 4.7 | 1.1 | 19 | 0.20 | 0 | 93 |
| 21–50 | 45 | 230 | 5.6 | 1.1 | 30 | 0.14 | 0 | 146 |
| 51–75 | 60 | 362 | 6.0 | 1.3 | 33 | 0.125 | 0.3 | 204 |
| 76–100 | 73 | 461 | 6.3 | 1.5 | 43 | 0.10 | 0.3 | 269 |
| 101–150 | 88 | 581 | 6.6 | 1.5 | 46 | 0.097 | 5.3 | 364 |
| 151–200 | 98 | 680 | 6.9 | 1.6 | 50 | 0.090 | 10.5 | 482 |
| 201–300 | 108 | 786 | 7.2 | 1.8 | 53 | 0.085 | 14.2 | 578 |
| 301–400 | 120 | 912 | 7.7 | 2.0 | 57 | 0.081 | 20.3 | 670 |
| 401–500 | 130 | 1071 | 8.2 | 2.3 | 62 | 0.076 | 20.6 | 778 |

Comparison with old level 500 (86 arrows, 410 cells, 4.8 cells per arrow, 32 layers):
- **New level 200** (Shield 26×38): 117 arrows on 820 woven cells, 7.0 cells per arrow, 55 layers.
- **New level 500** (Butterfly 32×44): 122 arrows on 1041 cells, 8.5 cells per arrow, 2.9 turns per arrow,
  59 layers.

Screenshots are in `artifacts/redesign/`.

---

## 1. Why the previous campaign felt easy

Playtest verdict: all 500 levels were too easy. Measurements confirmed it and showed why:

1. **Experienced players never erred.** The `ExpertErrors` metric simulates a player who traces 12 cells
   along every ray. It was **0 on every band, including 401–500**.
   - Packed boards make safe moves local: edge arrows first, then the neighbours of whatever was just removed.
   - A veteran follows that frontier without ever being fooled.
2. **The long-press guide was an oracle.** Holding an arrow drew its ray red when blocked, so every board
   could be solved risk-free.
3. **The late game plateaued.**
   - Levels 301–400 scored below some level-200 boards.
   - Sparse silhouettes (Bloom, Clover, Star…) starved late boards of arrows.

## 2. What we changed

| Lever | Implementation | Effect |
|---|---|---|
| Bigger boards | 18×25 at L100, 23×33 at L200, up to 28×40 | More arrows, longer searches |
| Thin interior lanes (v2 only; removed in v3 for visual density) | `spec.Lanes` | Heads facing across a lane look free over open board |
| Far final blockers | The orientation search rewards rays whose **last** remaining blocker is far from the head | Once the near blockers leave, the arrow still looks free but is not. This defeats frontier tracing. |
| Scarcity all game | Layer pressure penalises peel layers wider than the free target | About 1 in 11 arrows is safe at any moment from L200 |
| Longer winding paths | Minimum length 3 → 5 after L200; straightness 0.8 → 0.3 | More bends; more rays crossed |
| Coil and cycle repair | Self-blocking coils are split; mutual deadlocks are split or lifted | Big boards generate reliably |
| Neutral guide | From L21, holding traces the path to the edge in the arrow's own ink, with no verdict | Restores real risk (L1–20 and dailies keep the red/green helper) |
| **Locks & Keys** (new mechanic) | From L201, see §4 | Backward planning and deeper chains, all fully visible |
| Shape pools | From L121, silhouettes must fill ≥56% of their box | No starved late boards |
| Target-driven generation | Each level keeps the variant closest to its target score that is not below 90% of it | Smooth, monotone curve; no plateaus |

Fairness rules we kept:
- No reduced visibility, tiny strokes or hidden information.
- Every board is solvable, verified by `LayeredSolver`, which is seal-aware.
- Hints always name a genuinely free arrow, preferring key holders and arrows that unblock the most.

## 3. Before → after (band medians, same metric)

| Levels | Tier | Arrows old→new | Layers old→new | Free ratio old→new | Careful errors old→new | **Veteran errors** old→new | Score old→new |
|---|---|---|---|---|---|---|---|
| 1–5 | Tutorial | 7 → 7 | 3 → 3 | 0.64 → 0.62 | 0 → 0 | 0 → 0 | 35 → 37 |
| 6–20 | Easy | 15 → 22 | 12 → 14 | 0.27 → 0.25 | 0 → 0 | 0 → 0 | 70 → 79 |
| 21–50 | Medium | 26 → 40 | 18 → 22 | 0.20 → 0.17 | 0 → 7 | 0 → 0 | 93 → 142 |
| 51–75 | Medium-Hard | 34 → 57 | 21 → 29 | 0.18 → 0.14 | 1 → 16 | 0 → 0 | 105 → 202 |
| 76–100 | Hard | 40 → 63 | 24 → 34 | 0.16 → 0.12 | 0 → 33 | 0 → 0.3 | 116 → 293 |
| 101–150 | Expert | 52 → 76 | 29 → 36 | 0.13 → 0.115 | 6 → 42 | 0 → 5.7 | 153 → 357 |
| 151–200 | Master | 56 → 91 | 29 → 42 | 0.14 → 0.10 | 6 → 68 | 0 → 8.7 | 160 → 494 |
| 201–300 | Extreme | 66 → 106 | 32 → 47 | 0.13 → 0.096 | 12 → 82 | 0 → 16 | 188 → 604 |
| 301–400 | Advanced Master | 78 → 113 | 36 → 51 | 0.12 → 0.091 | 16 → 100 | 0 → 20 | 223 → 741 |
| 401–500 | Ultimate | 95 → 116 | 41 → 51 | 0.11 → 0.090 | 21 → 116 | 0 → 31 | 252 → 898 |

How to read the table:
- **Glance / careful / veteran errors** are mistakes made by a simulated player who checks 3, 6 or 12 cells
  ahead before tapping.
- **Score** is ChallengeMetrics v2: scarcity, search load, errors, size, depth and tracing.

Acceptance anchors:
- **Old level 500:** 86 arrows, 32 layers, score 369.
- **New level 200 (Master milestone):** 114 arrows, 51 layers, free ratio 0.09, score 583. It beats both old
  level 500 and the old 401–500 medians on every axis. `DifficultyRedesignTests` enforces this.

Key levels:

| Level | Board | Arrows | Layers | Free ratio | Careful errors | Veteran errors | Score |
|---|---|---|---|---|---|---|---|
| 5 | Heart 6×5 | 8 | 3 | 0.72 | 0 | 0 | 33 |
| 50 | Heart 17×22 | 50 | 28 | 0.15 | 19 | 0 | 201 |
| 100 | Butterfly 20×27 | 78 | 41 | 0.11 | 100 | 11 | 594 |
| 150 | Spiral 23×32 | 83 | 37 | 0.11 | 87 | 20 | 635 |
| 200 | Shield 23×33 | 114 | 51 | 0.09 | 81 | 8 | 583 |
| 300 | Hexagon 27×39 | 122 | 57 | 0.08 | 135 | 1 | 670 |
| 400 | Butterfly 27×38 | 128 | 53 | 0.08 | 109 | 25 | 804 |
| 500 | Spiral 28×40 | 108 | 56 | 0.10 | 183 | 20 | 1123 |

Rhythm:
- Levels ending in 5 are breathers (×0.78 target).
- Levels ending in 0 are spikes (×1.08).
- Every 50th level is a milestone peak (×1.15).

## 4b. In-game controls and appearance

- **Bottom bar.** Three icon-only buttons share one centre line in a fixed, centred group, so spacing is the
  same on every phone shape.
  - **Restart**: starts the level again.
  - **Hint**: highlights one safe arrow.
  - **Zoom** (magnifier +): zooms into the board centre. While zoomed it shows magnifier −, which returns to
    the whole board.
  - Zoom is always available, with at least 2× even on tutorial boards. Pinch and drag still work.
- **Light and Dark.** Two standard themes, both free and never locked:
  - **Porcelain** (Light) and **Night** (Dark).
  - Switch with the Light | Dark control at the top of the Themes screen, or the Dark mode toggle in
    Settings.
  - Switching back to Light restores whichever light theme was last used.
  - Milestone themes, including the Midnight Ink reward, stay as progression rewards.

## 4. Locks & Keys — the new challenge for levels 201–500

- **What the player sees.**
  - A locked arrow carries a coloured **padlock badge** on its tail.
  - Its key is the arrow carrying a **key badge** of the same colour.
- **The rule.** A locked arrow cannot move until its key arrow has left the board. Then the padlock pops off.
- **How the player finds the key.**
  - Match the badge colours: amber padlock ↔ amber key, teal ↔ teal, and so on.
  - Tap a locked arrow. It costs no heart. Its key arrow glows in the pair colour for about 2.5 seconds, the
    board pans to it, and a toast says "Locked · first remove the highlighted arrow with the matching key".
  - Press and hold a locked arrow to draw a dotted line from the padlock to its key.
  - A coach line introduces Locks at level 201.
- **Why it is hard.**
  - The locked arrow is usually one that looks free early.
  - Its key sits deep in the dependency chain and at least 5 cells away.
  - So the player must plan backwards: what frees the key? Every pair keeps the board solvable, and hints
    prefer key holders.
- **Count.**
  - 1 pair from level 201, 2 from 251, 3 from 326, 4 from 401, 5 from 451.
  - Milestones add one pair (level 500 has 6); breathers drop one.
  - Each pair has its own colour: amber, teal, violet, rose, cobalt, leaf.

## 5. Reward ladder (unchanged, verified)

- Hearts start at 3 and rise by +1 at every 50-level milestone, to 13 at level 500.
- Hearts are a permanent high-water mark.
- Each milestone unlocks a theme: Sage, Dune, Mist, Rosewater, Dusk, Glacier, Prism, Gilded, Aurora,
  Midnight Ink.
- Porcelain (Classic) is always available. Themes are never auto-applied.
- Each milestone also gives a celebration sheet, a badge and +3 hints.

## 6. Research notes

- **Arrow Cube Escape** is praised for deceiving players with arrows that appear to block themselves.
  - Our far-final-blocker lanes create the same "looks free, isn't" moment, on a flat board.
- **Arrow Out** players value difficulty that varies level to level rather than only rising.
  - We keep the saw-tooth: breathers and spikes on top of a rising target.
- **Complaints about very dark colours on the hardest levels.**
  - We kept stroke contrast and weight floors.
  - Lanes add white space rather than clutter.
- **No competitor we found uses lock/key pairs on arrows.**
  - Seals are a differentiator that adds planning depth without hiding information.

## 7. Regenerating

- **In Unity:** use the menu `ArrowPuzzle → Generate Campaign (500 levels)`. It is deterministic, takes about
  20 minutes on 8 cores, and writes the bundle and `docs/LEVEL_AUDIT.csv`.
- **To tune quickly:** compile `Assets/Scripts/Core/**/*.cs` into a console app and call
  `CampaignBuilder.BuildLevel(LevelProgression.BuildCampaign(500)[i])`.
