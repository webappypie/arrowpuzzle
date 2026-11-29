using UnityEngine;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Centralized color tokens for Light ("Warm Alabaster") and Dark ("Obsidian Slate") themes.
    /// </summary>
    public sealed class ThemePalette
    {
        public Color Background { get; private set; }
        public Color GridWell { get; private set; }
        public Color TileSurface { get; private set; }
        public Color TileShadow { get; private set; }
        public Color BlockerTile { get; private set; }
        public Color BridgeTile { get; private set; }
        public Color TurnTile { get; private set; }
        public Color PortalTile { get; private set; }
        public Color PrimaryText { get; private set; }
        public Color SecondaryText { get; private set; }
        public Color CardSurface { get; private set; }
        public Color PrimaryButton { get; private set; }
        public Color PrimaryButtonText { get; private set; }
        public Color HintHighlight { get; private set; }
        public Color[] ArrowAccents { get; private set; }

        public static ThemePalette CreateLight() => new ThemePalette
        {
            Background = Hex("#F6F5F1"),
            GridWell = Hex("#E6E3DA"),
            TileSurface = Hex("#FFFFFF"),
            TileShadow = new Color(0.11f, 0.125f, 0.165f, 0.11f),
            BlockerTile = Hex("#3A404D"),
            BridgeTile = Hex("#D8EEF2"),
            TurnTile = Hex("#FFF4DC"),
            PortalTile = Hex("#ECE8FA"),
            PrimaryText = Hex("#1E222B"),
            SecondaryText = Hex("#6B7280"),
            CardSurface = Hex("#FFFFFF"),
            PrimaryButton = Hex("#1E222B"),
            PrimaryButtonText = Hex("#FFFFFF"),
            HintHighlight = Hex("#E59A24"),
            ArrowAccents = new[]
            {
                Hex("#E85D4A"), // Coral Red
                Hex("#1F8A8C"), // Ocean Teal
                Hex("#E59A24"), // Amber Gold
                Hex("#4A63B8"), // Indigo Slate
                Hex("#2E9E6B")  // Sage Emerald
            }
        };

        public static ThemePalette CreateDark() => new ThemePalette
        {
            Background = Hex("#14171F"),
            GridWell = Hex("#1E2330"),
            TileSurface = Hex("#282F40"),
            TileShadow = new Color(0.02f, 0.03f, 0.05f, 0.36f),
            BlockerTile = Hex("#12151C"),
            BridgeTile = Hex("#1E3D47"),
            TurnTile = Hex("#3A3120"),
            PortalTile = Hex("#2E2748"),
            PrimaryText = Hex("#F3F4F6"),
            SecondaryText = Hex("#9CA3AF"),
            CardSurface = Hex("#202634"),
            PrimaryButton = Hex("#F3F4F6"),
            PrimaryButtonText = Hex("#14171F"),
            HintHighlight = Hex("#FBBF24"),
            ArrowAccents = new[]
            {
                Hex("#F87171"), // Luminous Coral
                Hex("#2DD4BF"), // Luminous Teal
                Hex("#FBBF24"), // Luminous Amber
                Hex("#818CF8"), // Luminous Indigo
                Hex("#34D399")  // Luminous Emerald
            }
        };

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }
    }
}
