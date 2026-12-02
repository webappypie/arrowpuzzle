# Asset Source & License Register — ArrowPuzzle

All third-party and original assets included in this project are verified for commercial mobile distribution without royalties or attribution encumbrances.

| Asset / Resource | Source | License | Usage in Project |
|---|---|---|---|
| **Fredoka** (`Assets/Resources/Fonts/Fredoka.ttf`) | Google Fonts (`fonts.google.com/specimen/Fredoka`) | SIL Open Font License 1.1 (`docs/ASSET_LICENSES/Fredoka_OFL.txt`) | Display headings, level titles, victory headers |
| **Outfit** (`Assets/Resources/Fonts/Outfit.ttf`) | Google Fonts (`fonts.google.com/specimen/Outfit`) | SIL Open Font License 1.1 (`docs/ASSET_LICENSES/Outfit_OFL.txt`) | HUD labels, body copy, buttons, badges |
| **LiberationSans** (`Assets/TextMesh Pro/Fonts/LiberationSans.ttf`) | Unity TextMeshPro / Red Hat | SIL Open Font License 1.1 (`LiberationSans - OFL.txt`) | Fallback TMP font |
| **Procedural Vector Sprites & Ribbon Meshes** (`VectorSpriteFactory.cs`, `ArrowPathMeshBuilder.cs`, `WorldEnvironmentRenderer.cs`) | Original in-house procedural code | Project Owned (100% Original) | Rounded tiles, 9-slice UI cards, arrowheads, astrolabe rings, crystal spires, foliage, sunbeams, particles |
| **Procedural Audio & 7-Theme Ambient BGM** (`ProceduralAudioService.cs`) | Original in-house DSP synthesizer | Project Owned (100% Original) | Tap SFX, ascending pentatonic combo chimes, blocked thud, switch click, completion chord, 7 theme-matched seamless ambient pads |

## Evaluated External Free Asset Packs
- **Kenney.nl Interface Sounds / UI Audio** (`kenney.nl/assets`, CC0 1.0 Universal): Evaluated; our in-house `ProceduralAudioService` provides zero-footprint, pitch-reactive pentatonic combo scaling and 7 theme-specific seamless ambient loops tailored to each world without bloating APK size.
- **Pixabay Music / Sound Effects** (`pixabay.com`): Evaluated; avoided due to potential Content-ID / third-party claim friction on mobile ad/store platforms in favor of 100% original procedural DSP audio.
