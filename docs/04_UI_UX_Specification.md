# UI/UX Specification

**Project:** Arrow Escape  
**Design Philosophy:** Minimalist, Tactile, High-Contrast, Zero-Clutter  

---

## 1. Visual Identity & Color System

### 1.1 Default Light Theme ("Warm Alabaster")
- **Background Canvas:** Soft Warm Stone (`#F6F5F1`) with subtle radial vignette (`#ECEAE2`).
- **Grid Well:** Recessed Warm Taupe (`#E6E3DA`) with rounded corners (`16dp`).
- **Tile Surface:** Crisp Ivory (`#FFFFFF`) with `1px` top highlight and soft drop shadow (`rgba(28, 32, 42, 0.10)`).
- **Primary Text:** Deep Charcoal (`#1E222B`).
- **Secondary Text:** Muted Slate (`#6B7280`).
- **Arrow Accent Palette (4–6 Harmonious, Colorblind-Distinguishable Hues):**
  - Coral Red (`#E85D4A`)
  - Ocean Teal (`#1F8A8C`)
  - Amber Gold (`#E59A24`)
  - Indigo Slate (`#4A63B8`)
  - Sage Emerald (`#2E9E6B`)
- **Dark Mode Theme ("Obsidian Slate"):** Deep Charcoal (`#14171F`) background, `#1E2330` grid well, `#282F40` tiles, luminous pastel arrow accents.

### 1.2 Tile & Arrow Geometry Tokens
- **Grid Cell Gap:** `8%` of cell size (`tileSize = 0.92 * cellPitch`).
- **Tile Corner Radius:** `22%` of `tileSize` (soft, tactile keycap silhouette).
- **Grid Well Padding & Radius:** `1.5 * cellGap` padding; outer corner radius `tileCornerRadius + padding`.
- **Arrow Glyph Proportions:** Centered within `54%` of `tileSize`, rounded line caps (`capRadius = 0.5 * strokeWidth`), stroke weight `11%` of `tileSize`, chevron angle `90°`.
- **Tile Elevation Shadow:** Vertical offset `-6%` of `tileSize`, soft SDF falloff `12%` of `tileSize`, `10%` opacity cool slate (`#1C202A`) in Light Mode (`32%` `#05070B` in Dark Mode).

---

## 2. Typography & Spacing

- **Font Pairing:** Clean geometric sans-serif (e.g., *Plus Jakarta Sans* / *Inter* / *Outfit* SDF TextMeshPro assets with crisp kerning).
- **Scale:**
  - Screen Title / Level Number: `28–34 pt` SemiBold
  - Primary CTA Button: `18 pt` SemiBold
  - HUD Counters / Labels: `14–16 pt` Medium (tabular numerals for move counters)
- **8pt Grid System:** All margins, paddings, and button gaps adhere to multiples of `8dp` (`16dp` outer horizontal safe margin, `12dp` card gap).

---

## 3. Screen Architecture & Flows

```text
[Splash / Boot (<1s)] ──► [Home Screen]
                              ├──► [Gameplay Screen] ◄──► [Level Complete Sheet]
                              ├──► [Level Select Screen] ──► [Gameplay Screen]
                              └──► [Settings Modal / Screen]
```

### 3.1 Home Screen
- **Top Bar:** Settings gear icon (top-right), Hint balance pill (top-left).
- **Centerpiece:** Minimalist animated logo + subtle decorative 3x3 interactive/ambient arrow motif.
- **Primary CTA:** Large tactile pill button: **"Continue — Level {N}"** (`56dp` height, full width minus `48dp` margin).
- **Secondary Row:** **"Levels"** (chapter browser) and **"Daily / Stats"** (optional compact pill).

### 3.2 Gameplay Screen
- **Top HUD (Safe-Area Aware):**
  - Left: Back to Home/Levels icon.
  - Center: `Level {N}` + Chapter subtitle + subtle move counter (`Moves: 3`).
  - Right: Settings icon.
- **Center Stage (65–70% of vertical viewport):**
  - Auto-centered, auto-scaled puzzle board with generous breathing room (`24dp` minimum side padding).
  - Board scales dynamically for `4x4` up to `8x8` so every tile meets or exceeds `44x44pt` minimum touch target on phones.
- **Bottom Action Dock:**
  - **Undo** (with step badge or disabled state when stack empty)
  - **Restart** (instant reset)
  - **Hint** (shows remaining count or "+ Ad" badge when 0)

### 3.3 Level Select Screen
- **Chapter Tabs / Horizontal Snapper:** Chapters 1–13 (40 levels each), showing chapter name, mechanic icon, and completion progress (`24 / 40`).
- **5-Column Level Grid:** Rounded square cells showing Level #, checkmark/star state, current level highlight, and subtle lock icon for future levels.

### 3.4 Settings Screen
- **Toggles:** Sound Effects, Haptic Feedback, Dark/Light Theme, Colorblind Symbols, Reduced Motion.
- **Actions:** Restore Purchases (iOS/Android), Privacy/Analytics Opt-In, Version & Credits.

---

## 4. Responsive Layout Rules

- **Safe Area:** `SafeAreaFitter` applied to all HUDs and docks so notches, Dynamic Island, and Android gesture bars never clip controls.
- **Aspect Ratios:**
  - `9:20` / `9:19.5` (Modern tall phones): Extra vertical breathing room above/below board.
  - `9:16` (Classic): Balanced compact HUD + dock.
  - `3:4` (Tablets): Max board width capped (`600dp` equivalent) so tiles don't become oversized.

---

## 5. Motion & Timing Tokens

| Interaction | Duration | Easing Curve | Visual / Tactile Detail |
| :--- | :--- | :--- | :--- |
| **Tap Press** | `60 ms` | `OutQuad` | Tile scales to `0.94x`, shadow compresses `50%`. |
| **Valid Exit** | `240–360 ms` (distance-scaled) | `InCubic` | Arrow accelerates off-board; fades out smoothly over final `25%` beyond grid edge. |
| **Blocked Bump** | `180 ms` | `OutBack` / damped spring | Nudges `15%` of `cellPitch` toward obstacle, recoils to origin; blocker pulses `140 ms`. |
| **Bridge Collapse** | `200 ms` | `InOutQuad` | Translucent tile cracks and settles into matte Stone Blocker after arrow passes. |
| **Hint Pulse** | `1200 ms` loop | `InOutSine` | Soft outer ring breathes `1.0x → 1.12x` around optimal arrow. |
| **Level Complete Sheet** | `280 ms` | `OutCubic` | Backdrop scrim fades to `35%`, card slides up `24dp` with subtle scale `0.96 → 1.0`. |
