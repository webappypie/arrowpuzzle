# Unwind — Art Direction & Design System

> Working title **Unwind · arrow puzzles**. The puzzle is the hero. Premium means execution, not ornament.

## Principles
1. **Ink on paper.** Each arrow is one continuous pen stroke: round tail, true circular-arc corners,
   and a crisp swept arrowhead. There are no tiles, boxes or bevels.
2. **Tonal colour.** A theme is a quiet background plus six close shades of one ink hue. Neighbouring
   arrows separate without visual noise. Colour accents are reserved for meaning: the hint uses a cool
   hint colour, a mistake uses coral, and success uses the accent.
3. **Calm motion with physics.** Arrows draw themselves in from the centre like ink. A released arrow
   accelerates out like a ribbon. A blocked arrow travels to the point of contact and springs back. An
   expanding ring marks the release point and the finish.
4. **Quiet UI.** Outfit (static Light/Regular/Medium/SemiBold instances), an 8-pt grid, pill controls,
   hairline outlines, one primary action per screen, and bottom sheets for results and settings.

## Stroke system (`StrokeMeshBuilder`, `BoardView.StyleFor`)
| Level band | Half-width (cell = 1) | Head length | Feel |
|---|---|---|---|
| 1–20 | 0.135 → 0.12 | 0.36 | bold, friendly |
| 60–120 | ~0.10 | 0.33 | refined |
| 160+ | 0.082 floor | 0.31 | architectural, fine |

* The anti-alias fringe is 1.25 screen px, recomputed from the camera on zoom, so strokes stay crisp at
  any scale without MSAA.
* Tails extend 0.2 cell past the centre, and arrowhead tips stop 0.14 cell short of the cell edge, so
  packed boards read as continuous ink with even gaps.
* Vertex colours are converted to linear space (the project renders in Linear).

## Themes
| Id | Name | Background | Ink family | Accent | Unlock |
|---|---|---|---|---|---|
| 0 | Porcelain | warm paper `#F4F2ED` | navy inks | coral | always |
| 1 | Sage | `#EDF1EA` | moss greens | amber | after L10 |
| 2 | Dune | `#F3ECE1` | umber browns | terracotta | after L25 |
| 3 | Mist | `#EDF2F6` | deep sea blues | saffron | after L45 |
| 4 | Dusk | `#F0EEF5` | plum / indigo | rose | after L70 |
| 5 | Prism | `#F7F6F3` | soft spectrum | graphite | after L100 |
| 6 | Ink (dark) | slate `#16191F` | chalk tones | apricot | after L140 |

An automated test enforces at least 3:1 contrast for every ink. Unlocks never change the selected theme.
Any theme can be previewed live, with a 0.4 s palette cross-fade.

## Iconography (`UiSprites`)
The icons are rasterised from signed-distance functions with one stroke weight and round caps: back,
settings, hint bulb, restart (↻), heart / heart-outline, star / star-outline, lock, check, appearance (◐),
grid, fit, music, sound, haptics, calendar and levels. The brand emblem is a single winding arrow.

## Audio
* The release sound is a band-passed air whoosh plus a soft pentatonic mallet note that climbs with
  quick streaks.
* A mistake is a muted wooden tok. A hint is two glassy bells. A finish is a bell arpeggio with a short
  room tail.
* Music is a 32-second generative ambient loop per theme family (pad, sparse mallets, echo) with
  separate Music and Sound volume sliders.
