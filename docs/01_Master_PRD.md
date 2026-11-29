# Master Product Requirements Document (PRD)

**Project:** Arrow Escape (Working Title: *Vector Drift* / *Arrow Escape*)  
**Target Platforms:** Android (API 24+ / Android 7.0+) & iOS (iOS 14.0+)  
**Engine:** Unity 6.3 LTS (`6000.3.28f1`), Universal Render Pipeline (URP)  
**Architecture:** Local-first, Offline-first  

---

## 1. Executive Summary

*Arrow Escape* is an original, tactile, minimalist directional-logic puzzle game for mobile devices. Inspired by the spatial-unblocking arrow puzzle genre, it challenges players to clear a board of interlocking directional arrows in the correct sequence. Unlike ad-heavy, visually cluttered clones, *Arrow Escape* delivers a calm, premium, tactile experience built on procedural vector-sharp 2D visuals, responsive 60/120 FPS animations, zero mandatory network dependencies, and 520 mathematically validated, duplicate-free levels.

---

## 2. Product Goals & Success Criteria

| Goal | Measurable Target |
| :--- | :--- |
| **Core Experience** | Instant launch-to-play (< 2s cold start to playable board), 60 FPS sustained on mid-tier mobile devices. |
| **Content Quality** | 520 launch levels, 100% solver-verified, 0 unsolvable levels, 0 structural duplicates, smooth difficulty curve. |
| **Offline-First** | 100% of core gameplay, hints, progression, and settings work with Airplane Mode enabled. |
| **Visual Craft** | Crisp resolution-independent procedural/vector tiles and arrows, cohesive color palette, subtle shadows, fluid exit animations. |
| **Monetization Integrity** | Fair, non-intrusive rewarded hints, optional "Remove Ads" / Hint Pack IAPs, no forced interstitials during puzzle-solving flow. |
| **Engineering Quality** | Strict separation of pure C# puzzle domain logic from Unity rendering/UI, >90% unit test coverage on core simulation & solver. |

---

## 3. Target Audience

- **Primary:** Casual and mid-core puzzle players (ages 18–55) who enjoy spatial logic games (*Unblock Me*, *Monument Valley*, *Two Dots*, *Flow Free*).
- **Secondary:** Commuters and offline players seeking zero-friction, one-handed portrait-mode brain teasers.

---

## 4. Core Product Features

### 4.1 Gameplay & Mechanics
- **Tap-to-Exit Directional Arrows:** Tapping an arrow launches it along its facing vector (`Up`, `Down`, `Left`, `Right`). If its path to the board boundary is unobstructed, it glides smoothly off the grid. If blocked, it performs a crisp tactile nudge/recoil feedback without punishing the player unfairly.
- **Multi-Segment / Linked & Special Mechanics (Gradual Rollout):**
  - *Standard Arrows* (Levels 1–40): Single-cell directional arrows.
  - *Blockers / Walls* (Levels 41–100): Immovable neutral obstacles shaping corridors.
  - *Bumper / Turn Gates* (Levels 101–200): Redirects a moving arrow 90° clockwise/counter-clockwise upon entry.
  - *Locked Arrows & Keys* (Levels 201–320): Locked arrows cannot move until a matching key-arrow exits the board.
  - *One-Way / Fragile Bridges* (Levels 321–420): Tiles that allow one arrow pass before collapsing into a wall.
  - *Portal Pairs* (Levels 421–520): Spatial warp tiles linking non-adjacent lanes.
- **Undo & Restart:** Unlimited step-by-step Undo stack and instant 1-tap Restart.
- **Smart Hint System:** Solver-backed hint that highlights the next optimal valid move (not a random guess, guaranteed to keep the board solvable from the *current* state).

### 4.2 Progression & Retention
- **520 Curated & Procedurally-Validated Levels** organized into 13 Chapters (40 levels per chapter) or 5 Difficulty Tiers.
- **Move-Efficiency Rating (Optional 1–3 Stars / Par):** Tracks par moves vs. player moves without blocking progression.
- **Daily / Streak Tracking (Local):** Local-only play streak and completion statistics.

### 4.3 Audio, Haptics & Accessibility
- **Procedural / Synthesized UI & Tactile SFX** with mute toggles (SFX / Haptics independent).
- **Colorblind-Safe Palette:** Distinct arrow silhouettes/markers + high-contrast color tokens so mechanics never rely solely on hue.
- **Reduced Motion Option:** Respects user preference for gentler exit/celebration animations.

---

## 5. Non-Functional Requirements

- **Orientation:** Portrait-locked (`9:16` baseline, tested across `9:19.5` notched phones to `3:4` tablets).
- **Storage Footprint:** Target APK/AAB < 60 MB.
- **Persistence:** Atomic local JSON/binary save with backup recovery (`Application.persistentDataPath`) so progress is never lost on crash.
- **Privacy:** Zero PII collection; optional analytics disabled by default or strictly opt-in/anonymous; offline-first.
