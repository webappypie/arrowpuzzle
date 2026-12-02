# Competitor Analysis — Arrow Escape Genre

_Research date: 2026-12-01. Source: live Google Play listings (store text, ratings, top reviews and
store screenshots) viewed in a browser. Gameplay observations come from the store screenshots; we did
not install or play the competitor apps, and nothing in this doc reuses their assets, levels or branding._

## The four direct competitors

| | Arrow Master | Arrows – Puzzle Escape | Amaze GO! | Arrow Puzzle (Easybrain) |
|---|---|---|---|---|
| Package | `com.vgames.arrows` | `com.ecffri.arrows` | `com.oakever.arrows` | `com.easybrain.arrow.puzzle.game` |
| Publisher | NewPubCo | Lessmore GmbH | Oakever Games | Easybrain |
| Installs | 1M+ | 100M+ | 100M+ | 100M+ |
| Rating | 4.6 (28.3K) | 4.4 (2.32M) | 4.6 (650K) | 4.5 (1.75M) |
| Monetisation | Ads + IAP (ad-free IAP) | Ads + IAP | Ads only | Ads + IAP |
| Positioning | "Untangle the knot", images | Minimalist logic, "thousands of handcrafted levels", daily challenges | "Calm", ASMR whoosh, 10,000+ levels | "Tap away stress", tournaments |

### Shared core mechanic (the genre contract)
* A board packed with long, multi-turn **snake arrows**. Tapping an arrow slides it out along its own
  body, in the direction of its head, **if the ray from the head to the board edge is clear**.
* A blocked tap **costs a life**. There are 3 to 4 per level, shown as hearts or drops.
* Hints highlight one safe arrow. Some games also have a **grid toggle** (`#`), a **long-press guidance
  ray** (Amaze GO) and **pinch zoom / pan** for big boards.
* Boards are **silhouettes** (heart, anchor, portraits) and get very dense: 20–30+ columns late on.

### Visual identity observed
* **Arrows – Puzzle Escape:** thin black 1-px-looking strokes, small arrowheads, sharp 90° corners,
  pure white. Clean, but clinical and hard to parse at density.
* **Amaze GO!:** cream paper and brown ink, the hint arrow outlined in blue, drops for lives. The
  warmest of the four.
* **Easybrain:** navy strokes on white, heart silhouettes, a difficulty label, a hint bulb with a count
  badge, and a grid button.
* **Arrow Master:** dense black line-art that builds pictures (portraits, mazes), a picture-reveal
  meta-game, and saturated marketing art.

## What players praise (from reviews)
* Calm, no timers, offline play. "Relaxing but challenging."
* "Every level is solvable." Players value fairness above everything else.
* A satisfying release sound and motion (Amaze GO's whoosh, "like ASMR").
* Lenient rules such as "two intersecting arrows released at once do no damage".

## What players complain about (from reviews) and how we answer it
| Complaint | Our answer |
|---|---|
| Ads after every level, unskippable, worse as you progress | No interstitials. Hints are earned (1 every 3 levels, +2 for a daily). Monetisation stays opt-in. |
| Mis-taps on dense boards ("impossible to select a single arrow") | A forgiving nearest-stroke hit test, clamped to half a cell. A drag threshold so pans never count as taps. Pinch zoom with the remaining finger swallowed. |
| Pan/zoom costing lives | The tap fires only on release, after under ~2 mm of movement. Pinch gestures never register taps. |
| Repetitive layouts by level ~300 | A seeded dense generator over 24 silhouettes. Unique fingerprints across all 300 levels, verified by a test. |
| Lag and overheating at high levels | One mesh per arrow, rebuilt only while it animates. No per-frame allocations. 60 fps cap. |
| Lost "center" button | A dedicated **Fit** button resets zoom and pan. |

## Where we differentiate
1. **Ink, not wire.** Arrows are continuous vector strokes with true circular-arc corners, round tails and
   analytic anti-aliasing, drawn in a *tonal* ink family. Neighbours separate without colour noise.
   Competitors use flat black wires with hard 90° corners.
2. **Progressive stroke weight.** Strokes are bold on early levels and get finer as the boards grow.
3. **Motion with physics.** Arrows draw themselves in like ink. Released arrows accelerate out like a
   ribbon. A blocked arrow travels to the point of contact, flashes, and springs back while the blocker
   flinches. The game shows why the tap failed.
4. **Art-directed themes** (Porcelain, Sage, Dune, Mist, Dusk, Prism, Ink), unlocked by progress, never
   forced, with a live preview.
5. **Fairness by construction.** Every board is generated in reverse removal order, so it is solvable by
   construction, and a monotone layered solver verifies it. Hints always point at a genuinely free arrow,
   chosen to unblock the most.
