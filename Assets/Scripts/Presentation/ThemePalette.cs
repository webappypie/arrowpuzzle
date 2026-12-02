using UnityEngine;

namespace ArrowPuzzle.Presentation
{
    public enum WorldThemeId
    {
        Porcelain = 0, // always available
        Sage = 1,      // milestone 50
        Dune = 2,      // milestone 100
        Mist = 3,      // milestone 150
        Rosewater = 4, // milestone 200
        Dusk = 5,      // milestone 250
        Glacier = 6,   // milestone 300
        Prism = 7,     // milestone 350
        Gilded = 8,    // milestone 400
        Aurora = 9,    // milestone 450
        Ink = 10,      // milestone 500, the master reward
        Night = 11,    // standard dark mode, always available
    }

    /// <summary>Signature ambient effect drawn behind the board.</summary>
    public enum AmbientEffect { Glow, Sparkle, Aurora }

    /// <summary>
    /// Art-directed theme. Each theme is a quiet background plus a *tonal* ink family:
    /// six close shades of one hue so neighbouring arrows separate without visual noise.
    /// Colour accents are reserved for interaction (hint, mistake, success).
    /// </summary>
    public sealed class ThemePalette
    {
        public const int ThemeCount = 12;

        public WorldThemeId WorldId { get; private set; }
        public string WorldName { get; private set; }
        public string WorldSubtitle { get; private set; }
        public int UnlockLevel { get; private set; }
        public bool IsDark { get; private set; }

        public Color Background { get; private set; }
        public Color BackgroundTop { get; private set; }
        public Color GridDot { get; private set; }
        public Color[] Inks { get; private set; }
        public Color Accent { get; private set; }
        public Color Hint { get; private set; }
        public Color Danger { get; private set; }
        public Color Success { get; private set; }

        public Color Text { get; private set; }
        public Color TextMuted { get; private set; }
        public Color Surface { get; private set; }
        public Color SurfaceStroke { get; private set; }
        public Color ButtonPrimary { get; private set; }
        public Color ButtonPrimaryText { get; private set; }
        public Color Scrim { get; private set; }
        public Color[] Glows { get; private set; } = new Color[0];
        public AmbientEffect Effect { get; private set; } = AmbientEffect.Glow;

        public Color InkFor(int colorId) => Inks[Mathf.Abs(colorId) % Inks.Length];

        public static ThemePalette CreateForWorld(WorldThemeId id)
        {
            switch (id)
            {
                case WorldThemeId.Sage: return Sage();
                case WorldThemeId.Dune: return Dune();
                case WorldThemeId.Mist: return Mist();
                case WorldThemeId.Rosewater: return Rosewater();
                case WorldThemeId.Dusk: return Dusk();
                case WorldThemeId.Glacier: return Glacier();
                case WorldThemeId.Prism: return Prism();
                case WorldThemeId.Gilded: return Gilded();
                case WorldThemeId.Aurora: return Aurora();
                case WorldThemeId.Ink: return Ink();
                case WorldThemeId.Night: return Night();
                default: return Porcelain();
            }
        }

        public static int UnlockLevelFor(WorldThemeId id) => CreateForWorld(id).UnlockLevel;

        /// <summary>Per-channel blend used for smooth animated theme transitions.</summary>
        public static ThemePalette Blend(ThemePalette a, ThemePalette b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            var p = new ThemePalette
            {
                WorldId = b.WorldId,
                WorldName = b.WorldName,
                WorldSubtitle = b.WorldSubtitle,
                UnlockLevel = b.UnlockLevel,
                IsDark = t < 0.5f ? a.IsDark : b.IsDark,
                Background = Color.Lerp(a.Background, b.Background, t),
                BackgroundTop = Color.Lerp(a.BackgroundTop, b.BackgroundTop, t),
                GridDot = Color.Lerp(a.GridDot, b.GridDot, t),
                Accent = Color.Lerp(a.Accent, b.Accent, t),
                Hint = Color.Lerp(a.Hint, b.Hint, t),
                Danger = Color.Lerp(a.Danger, b.Danger, t),
                Success = Color.Lerp(a.Success, b.Success, t),
                Text = Color.Lerp(a.Text, b.Text, t),
                TextMuted = Color.Lerp(a.TextMuted, b.TextMuted, t),
                Surface = Color.Lerp(a.Surface, b.Surface, t),
                SurfaceStroke = Color.Lerp(a.SurfaceStroke, b.SurfaceStroke, t),
                ButtonPrimary = Color.Lerp(a.ButtonPrimary, b.ButtonPrimary, t),
                ButtonPrimaryText = Color.Lerp(a.ButtonPrimaryText, b.ButtonPrimaryText, t),
                Scrim = Color.Lerp(a.Scrim, b.Scrim, t),
                Inks = new Color[b.Inks.Length],
                Effect = t < 0.5f ? a.Effect : b.Effect,
                Glows = new Color[Mathf.Max(a.Glows.Length, b.Glows.Length)]
            };
            for (int i = 0; i < p.Inks.Length; i++) p.Inks[i] = Color.Lerp(a.Inks[i % a.Inks.Length], b.Inks[i], t);
            for (int i = 0; i < p.Glows.Length; i++)
            {
                Color ca = i < a.Glows.Length ? a.Glows[i] : new Color(0, 0, 0, 0);
                Color cb = i < b.Glows.Length ? b.Glows[i] : new Color(0, 0, 0, 0);
                p.Glows[i] = Color.Lerp(ca, cb, t);
            }
            return p;
        }

        private static Color H(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        private static ThemePalette Light(WorldThemeId id, string name, string sub, int unlock,
            string bg, string bgTop, string[] inks, string accent, string hint,
            string[] glows = null, AmbientEffect effect = AmbientEffect.Glow)
        {
            var p = new ThemePalette
            {
                WorldId = id,
                WorldName = name,
                WorldSubtitle = sub,
                UnlockLevel = unlock,
                IsDark = false,
                Background = H(bg),
                BackgroundTop = H(bgTop),
                Accent = H(accent),
                Hint = H(hint),
                Danger = H("#E0573F"),
                Success = H("#3E9C74"),
                Text = H(inks[0]),
                Inks = new Color[inks.Length]
            };
            for (int i = 0; i < inks.Length; i++) p.Inks[i] = H(inks[i]);
            Color ink = p.Inks[0];
            p.GridDot = new Color(ink.r, ink.g, ink.b, 0.10f);
            p.TextMuted = Color.Lerp(ink, p.Background, 0.48f);
            p.Surface = Color.Lerp(Color.white, p.Background, 0.25f);
            p.SurfaceStroke = new Color(ink.r, ink.g, ink.b, 0.08f);
            p.ButtonPrimary = ink;
            p.ButtonPrimaryText = Color.Lerp(Color.white, p.Background, 0.3f);
            p.Scrim = new Color(ink.r * 0.6f, ink.g * 0.6f, ink.b * 0.6f, 0.22f);
            p.Effect = effect;
            var g = glows ?? new[] { accent, hint, inks[1] };
            p.Glows = new Color[g.Length];
            for (int i = 0; i < g.Length; i++)
            {
                var c = H(g[i]);
                c.a = 0.55f;
                p.Glows[i] = c;
            }
            return p;
        }

        public static ThemePalette Porcelain() => Light(WorldThemeId.Porcelain, "Porcelain", "Light mode · always free", 0,
            "#F4F2ED", "#FAF9F6",
            new[] { "#1E2940", "#33476B", "#2A3550", "#465C86", "#1A2132", "#3A4E74" },
            "#E46F5A", "#3D8BD9", new[] { "#F2C9A8", "#BFD3EA", "#E8DCCB" });

        public static ThemePalette Sage() => Light(WorldThemeId.Sage, "Sage", "Matcha and moss", 50,
            "#EDF1EA", "#F6F8F3",
            new[] { "#20362C", "#33574A", "#2A4438", "#43695A", "#182A22", "#3A5E4E" },
            "#D98E3A", "#D98E3A", new[] { "#CFE3C4", "#F1D8A8", "#BFD8CC" });

        public static ThemePalette Dune() => Light(WorldThemeId.Dune, "Dune", "Sun-warmed sandstone", 100,
            "#F3ECE1", "#F9F5EE",
            new[] { "#3B2B20", "#5E4532", "#4A3628", "#73583F", "#2C2018", "#664C38" },
            "#C9603D", "#2F7F86", new[] { "#F4CFA0", "#EBB89A", "#D9E3DF" });

        public static ThemePalette Mist() => Light(WorldThemeId.Mist, "Mist", "Cool morning air", 150,
            "#EDF2F6", "#F6F9FB",
            new[] { "#17304A", "#24496E", "#1E3B5A", "#2F5C88", "#112538", "#285079" },
            "#F0A13E", "#F0A13E", new[] { "#C9DDF0", "#F3DDB8", "#D8E4EE" });

        public static ThemePalette Rosewater() => Light(WorldThemeId.Rosewater, "Rosewater", "Blush porcelain, garnet ink", 200,
            "#F6EEEC", "#FBF6F4",
            new[] { "#4A1F2C", "#6E3343", "#5A2737", "#874457", "#3A1621", "#7A3A4C" },
            "#C08A4A", "#C08A4A", new[] { "#F3C9CF", "#F5DDBF", "#E8D2DE" });

        public static ThemePalette Dusk() => Light(WorldThemeId.Dusk, "Dusk", "Lavender evening", 250,
            "#F0EEF5", "#F8F7FB",
            new[] { "#2C2546", "#46396C", "#382F58", "#58498A", "#211B35", "#4F4179" },
            "#E0788D", "#E0788D", new[] { "#D9CCF0", "#F3C8D3", "#C9D3F0" });

        public static ThemePalette Glacier() => Light(WorldThemeId.Glacier, "Glacier", "Ice light, deep teal", 300,
            "#ECF4F5", "#F7FBFB",
            new[] { "#0F363C", "#1B5159", "#15444B", "#256872", "#0B2A2F", "#1F5C65" },
            "#E58F6B", "#E58F6B", new[] { "#C3E6EA", "#E3F1F3", "#F4D6C8" }, AmbientEffect.Sparkle);

        public static ThemePalette Prism() => Light(WorldThemeId.Prism, "Prism", "Soft spectrum", 350,
            "#F7F6F3", "#FCFBF9",
            new[] { "#3A59A6", "#C2513A", "#24796E", "#7D4F9C", "#9A6A14", "#3F7A47" },
            "#1E2433", "#1E2433", new[] { "#F2D2C2", "#C9E4DD", "#D8CDEB" });

        public static ThemePalette Gilded() => Light(WorldThemeId.Gilded, "Gilded", "Champagne and espresso", 400,
            "#F5EFE3", "#FBF8F1",
            new[] { "#2B2418", "#4A3A22", "#3A2F1D", "#5E4A2A", "#1F1A12", "#544124" },
            "#B8893A", "#B8893A", new[] { "#F0D9A8", "#EAD0A0", "#F6E8C8" }, AmbientEffect.Sparkle);

        public static ThemePalette Aurora() => Light(WorldThemeId.Aurora, "Aurora", "Northern light on snow", 450,
            "#F0F3F7", "#F9FAFC",
            new[] { "#24366E", "#22646C", "#4F3A7C", "#1A2A50", "#355690", "#3F2A66" },
            "#2FA98C", "#2FA98C", new[] { "#A8E6D3", "#C7B8F0", "#A9CFF2" }, AmbientEffect.Aurora);

        /// <summary>
        /// Standard dark mode: free from the first launch, like Porcelain (light). Calm charcoal with
        /// soft cool-white inks; no sparkle so it stays distinct from the Midnight Ink master reward.
        /// </summary>
        public static ThemePalette Night()
        {
            var p = new ThemePalette
            {
                WorldId = WorldThemeId.Night,
                WorldName = "Night",
                WorldSubtitle = "Dark mode · always free",
                UnlockLevel = 0,
                Effect = AmbientEffect.Glow,
                Glows = new[] { new Color(0.32f, 0.42f, 0.62f, 0.22f), new Color(0.45f, 0.40f, 0.62f, 0.18f) },
                IsDark = true,
                Background = H("#121418"),
                BackgroundTop = H("#191C22"),
                Accent = H("#E9A15C"),
                Hint = H("#6FB3F2"),
                Danger = H("#F06A55"),
                Success = H("#5CC293"),
                Inks = new[] { H("#E4E7EC"), H("#B9C6DA"), H("#D3D8E0"), H("#A4B4CC"), H("#F0F2F5"), H("#C2CCDB") }
            };
            p.Text = H("#ECEEF2");
            p.TextMuted = H("#8A919E");
            p.GridDot = new Color(1f, 1f, 1f, 0.07f);
            p.Surface = H("#1F232A");
            p.SurfaceStroke = new Color(1f, 1f, 1f, 0.06f);
            p.ButtonPrimary = H("#ECEEF2");
            p.ButtonPrimaryText = H("#121418");
            p.Scrim = new Color(0f, 0f, 0f, 0.55f);
            return p;
        }

        public static ThemePalette Ink()
        {
            var p = new ThemePalette
            {
                WorldId = WorldThemeId.Ink,
                WorldName = "Midnight Ink",
                WorldSubtitle = "Chalk on slate, the master theme",
                UnlockLevel = 500,
                Effect = AmbientEffect.Sparkle,
                Glows = new[] { new Color(0.35f, 0.45f, 0.75f, 0.35f), new Color(0.94f, 0.64f, 0.37f, 0.22f), new Color(0.45f, 0.35f, 0.7f, 0.3f) },
                IsDark = true,
                Background = H("#16191F"),
                BackgroundTop = H("#1D2129"),
                Accent = H("#F0A35E"),
                Hint = H("#6FB3F2"),
                Danger = H("#F06A55"),
                Success = H("#5CC293"),
                Inks = new[] { H("#ECE8E0"), H("#C5D0E2"), H("#DCD6CB"), H("#AEBBD1"), H("#F5F2EC"), H("#BFC9DA") }
            };
            p.Text = H("#F1EEE8");
            p.TextMuted = H("#8C93A1");
            p.GridDot = new Color(1f, 1f, 1f, 0.08f);
            p.Surface = H("#22262F");
            p.SurfaceStroke = new Color(1f, 1f, 1f, 0.06f);
            p.ButtonPrimary = H("#F1EEE8");
            p.ButtonPrimaryText = H("#16191F");
            p.Scrim = new Color(0f, 0f, 0f, 0.5f);
            return p;
        }
    }
}
