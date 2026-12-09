using System;
using System.Drawing;
using System.Xml.Serialization;
using grapher.Models.Theming.IO;

namespace grapher.Models.Theming
{
    public class ColorScheme
    {
        public string Name { get; set; }

        /// <summary>
        /// Default Chart Background Color.
        /// </summary>
        [XmlElement(Type = typeof(XmlColor))]
        public Color ChartBackground { get; set; }

        /// <summary>
        /// Default Chart Foreground Color.
        /// </summary>
        [XmlElement(Type = typeof(XmlColor))]
        public Color ChartForeground { get; set; }

        /// <summary>
        /// Used on things like sliders and primary chart lines.
        /// </summary>
        [XmlElement(Type = typeof(XmlColor))]
        public Color Primary { get; set; }

        [XmlElement(Type = typeof(XmlColor))]
        // Alternative for <see cref="Primary"/>.
        public Color Secondary { get; set; }

        /// <summary>
        /// Mouse movement color which is shown on the charts.
        /// </summary>
        [XmlElement(Type = typeof(XmlColor))]
        public Color MouseMovement { get; set; }

        [XmlElement(Type = typeof(XmlColor))] public Color Field { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color OnField { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color OnFocusedField { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color EditedField { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color OnEditedField { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color ButtonFace { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color ButtonBorder { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color Control { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color ControlBorder { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color OnControl { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color DisabledControl { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color OnDisabledControl { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color Background { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color OnBackground { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color Surface { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color MenuBackground { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color MenuSelectedBorder { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color MenuSelected { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color CheckBoxBackground { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color CheckBoxBorder { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color CheckBoxHover { get; set; }
        [XmlElement(Type = typeof(XmlColor))] public Color CheckBoxChecked { get; set; }

        /// <summary>
        /// Will create gradients between <see cref="CheckBoxChecked"/> and <see cref="Secondary"/>,
        /// instead of just the solid colors for Checkbox checked states.
        /// </summary>
        public bool UseAccentGradientsForCheckboxes { get; set; }

        /// <summary>
        /// Will create gradients between <see cref="Primary"/> and <see cref="ButtonFace"/>,
        /// instead of just the solid colors for Buttons.
        /// </summary>
        public bool UseAccentGradientsForButtons { get; set; }

        public static ColorScheme LightTheme = new ColorScheme
        {
            Name = "Light Theme",
            Primary = Color.Blue,
            Secondary = Color.Orange,
            ChartBackground = Color.White,
            ChartForeground = Color.Black,
            MouseMovement = Color.FromArgb(192, 0, 0),
            Field = Color.White,
            OnFocusedField = Color.FromArgb(16, 16, 16),
            OnField = Color.FromArgb(64, 64, 64),
            EditedField = Color.AntiqueWhite,
            OnEditedField = Color.DarkGray,
            ButtonFace = Color.FromArgb(225, 225, 225),
            ButtonBorder = Color.FromArgb(173, 173, 173),
            Control = Color.FromArgb(240, 240, 240),
            ControlBorder = Color.FromArgb(122, 122, 122),
            OnControl = Color.FromArgb(64, 64, 64),
            DisabledControl = Color.FromArgb(238, 238, 238),
            OnDisabledControl = Color.Gray,
            Background = Color.White,
            OnBackground = Color.FromArgb(64, 64, 64),
            Surface = Color.FromArgb(240, 240, 240),
            MenuBackground = Color.FromArgb(227, 227, 227),
            MenuSelectedBorder = Color.FromArgb(0, 120, 215),
            MenuSelected = Color.FromArgb(179, 215, 243),
            CheckBoxChecked = Color.FromArgb(83, 100, 190),
            CheckBoxBorder = Color.FromArgb(0, 120, 215),
            CheckBoxHover = Color.FromArgb(113, 166, 207),
            CheckBoxBackground = Color.FromArgb(196, 227, 250)
        };

        public static ColorScheme LightStreamerTheme = new ColorScheme
        {
            Name = "Light Streamer Theme",
            Primary = Color.Blue,
            Secondary = Color.Orange,
            ChartBackground = Color.Green,
            ChartForeground = Color.White,
            MouseMovement = Color.FromArgb(192, 0, 0),
            Field = Color.White,
            OnFocusedField = Color.FromArgb(16, 16, 16),
            OnField = Color.FromArgb(64, 64, 64),
            EditedField = Color.AntiqueWhite,
            OnEditedField = Color.DarkGray,
            ButtonFace = Color.FromArgb(225, 225, 225),
            ButtonBorder = Color.FromArgb(173, 173, 173),
            Control = Color.FromArgb(240, 240, 240),
            ControlBorder = Color.FromArgb(122, 122, 122),
            OnControl = Color.FromArgb(64, 64, 64),
            DisabledControl = Color.FromArgb(238, 238, 238),
            OnDisabledControl = Color.Gray,
            Background = Color.White,
            OnBackground = Color.FromArgb(64, 64, 64),
            Surface = Color.FromArgb(240, 240, 240),
            MenuBackground = Color.FromArgb(227, 227, 227),
            MenuSelectedBorder = Color.FromArgb(0, 120, 215),
            MenuSelected = Color.FromArgb(179, 215, 243),
            CheckBoxChecked = Color.FromArgb(83, 100, 190),
            CheckBoxBorder = Color.FromArgb(0, 120, 215),
            CheckBoxHover = Color.FromArgb(113, 166, 207),
            CheckBoxBackground = Color.FromArgb(196, 227, 250)
        };

        public static ColorScheme DarkTheme = new ColorScheme
        {
            Name = "Dark Theme",
            Primary = Color.FromArgb(147, 110, 227),
            Secondary = Color.FromArgb(223, 185, 136),
            MouseMovement = Color.FromArgb(237, 103, 103),
            ChartBackground = Color.FromArgb(57, 57, 57),
            ChartForeground = Color.FromArgb(234, 234, 234),
            Field = Color.FromArgb(81, 81, 81),
            OnFocusedField = Color.FromArgb(240, 240, 240),
            OnField = Color.FromArgb(184, 184, 184),
            EditedField = Color.FromArgb(116, 101, 31),
            OnEditedField = Color.FromArgb(232, 227, 222),
            ButtonFace = Color.FromArgb(100, 100, 100),
            ButtonBorder = Color.Gray,
            Control = Color.FromArgb(64, 64, 64),
            ControlBorder = Color.Gray,
            OnControl = Color.FromArgb(234, 234, 234),
            DisabledControl = Color.FromArgb(126, 126, 126),
            OnDisabledControl = Color.LightGray,
            Background = Color.FromArgb(57, 57, 57),
            OnBackground = Color.FromArgb(234, 234, 234),
            Surface = Color.FromArgb(48, 48, 48),
            MenuBackground = Color.FromArgb(48, 48, 48),
            MenuSelectedBorder = Color.FromArgb(64, 64, 64),
            MenuSelected = Color.FromArgb(77, 77, 77),
            CheckBoxChecked = Color.FromArgb(184, 184, 184),
            CheckBoxBackground = Color.FromArgb(87, 87, 87),
            CheckBoxBorder = Color.FromArgb(102, 102, 102),
            CheckBoxHover = Color.FromArgb(135, 135, 135)
        };

        public static ColorScheme AccentedDarkTheme = new ColorScheme
        {
            Name = "Accented Dark Theme",
            Primary = Color.FromArgb(147, 110, 227),
            Secondary = Color.FromArgb(223, 185, 136),
            MouseMovement = Color.FromArgb(237, 103, 103),
            ChartBackground = Color.FromArgb(57, 57, 57),
            ChartForeground = Color.FromArgb(234, 234, 234),
            Field = Color.FromArgb(81, 81, 81),
            OnFocusedField = Color.FromArgb(240, 240, 240),
            OnField = Color.FromArgb(184, 184, 184),
            EditedField = Color.FromArgb(116, 101, 31),
            OnEditedField = Color.FromArgb(232, 227, 222),
            ButtonFace = Color.FromArgb(147, 110, 227),
            ButtonBorder = Color.Gray,
            Control = Color.FromArgb(64, 64, 64),
            ControlBorder = Color.FromArgb(223, 185, 136),
            OnControl = Color.FromArgb(234, 234, 234),
            DisabledControl = Color.FromArgb(126, 126, 126),
            OnDisabledControl = Color.LightGray,
            Background = Color.FromArgb(57, 57, 57),
            OnBackground = Color.FromArgb(234, 234, 234),
            Surface = Color.FromArgb(48, 48, 48),
            MenuBackground = Color.FromArgb(48, 48, 48),
            MenuSelectedBorder = Color.FromArgb(64, 64, 64),
            MenuSelected = Color.FromArgb(77, 77, 77),
            CheckBoxChecked = Color.FromArgb(184, 184, 184),
            CheckBoxBackground = Color.FromArgb(87, 87, 87),
            CheckBoxBorder = Color.FromArgb(223, 185, 136),
            CheckBoxHover = Color.FromArgb(135, 135, 135),
            UseAccentGradientsForCheckboxes = true,
            UseAccentGradientsForButtons = true
        };

        public static ColorScheme DarkStreamerTheme = new ColorScheme
        {
            Name = "Dark Streamer Theme",
            Primary = Color.FromArgb(147, 110, 227),
            Secondary = Color.FromArgb(223, 185, 136),
            MouseMovement = Color.FromArgb(237, 103, 103),
            ChartBackground = Color.Green,
            ChartForeground = Color.White,
            Field = Color.FromArgb(81, 81, 81),
            OnFocusedField = Color.FromArgb(240, 240, 240),
            OnField = Color.FromArgb(184, 184, 184),
            EditedField = Color.FromArgb(116, 101, 31),
            OnEditedField = Color.FromArgb(232, 227, 222),
            ButtonFace = Color.FromArgb(100, 100, 100),
            ButtonBorder = Color.Gray,
            Control = Color.FromArgb(64, 64, 64),
            ControlBorder = Color.Gray,
            OnControl = Color.FromArgb(234, 234, 234),
            DisabledControl = Color.FromArgb(126, 126, 126),
            OnDisabledControl = Color.LightGray,
            Background = Color.FromArgb(57, 57, 57),
            OnBackground = Color.FromArgb(234, 234, 234),
            Surface = Color.FromArgb(48, 48, 48),
            MenuBackground = Color.FromArgb(48, 48, 48),
            MenuSelectedBorder = Color.FromArgb(64, 64, 64),
            MenuSelected = Color.FromArgb(77, 77, 77),
            CheckBoxChecked = Color.FromArgb(184, 184, 184),
            CheckBoxBackground = Color.FromArgb(87, 87, 87),
            CheckBoxBorder = Color.FromArgb(102, 102, 102),
            CheckBoxHover = Color.FromArgb(135, 135, 135)
        };

        /// <summary>
        /// Builds a complete scheme from a handful of base colors, so every preset stays consistent.
        /// All in-between shades are mixed from <paramref name="background"/> toward <paramref name="text"/>.
        /// </summary>
        public static ColorScheme FromPalette(string name, Color background, Color surface, Color text,
            Color primary, Color secondary, Color movement, Color? field = null, bool accentGradients = false)
        {
            var fieldColor = field ?? Mix(background, text, 0.10);

            return new ColorScheme
            {
                Name = name,
                Primary = primary,
                Secondary = secondary,
                MouseMovement = movement,
                ChartBackground = background,
                ChartForeground = text,
                Field = fieldColor,
                OnField = Mix(text, fieldColor, 0.22),
                OnFocusedField = text,
                EditedField = Mix(fieldColor, secondary, 0.30),
                OnEditedField = text,
                ButtonFace = Mix(background, text, 0.14),
                ButtonBorder = Mix(background, text, 0.30),
                Control = Mix(background, text, 0.06),
                ControlBorder = Mix(background, text, 0.28),
                OnControl = text,
                DisabledControl = Mix(background, text, 0.07),
                OnDisabledControl = Mix(background, text, 0.48),
                Background = background,
                OnBackground = text,
                Surface = surface,
                MenuBackground = surface,
                MenuSelectedBorder = primary,
                MenuSelected = Mix(surface, primary, 0.28),
                CheckBoxChecked = primary,
                CheckBoxBackground = fieldColor,
                CheckBoxBorder = Mix(background, text, 0.38),
                CheckBoxHover = Mix(fieldColor, primary, 0.30),
                UseAccentGradientsForCheckboxes = accentGradients,
                UseAccentGradientsForButtons = accentGradients
            };
        }

        /// <summary>Blend <paramref name="a"/> toward <paramref name="b"/> by <paramref name="t"/> (0..1).</summary>
        public static Color Mix(Color a, Color b, double t)
        {
            int Lerp(int x, int y) => (int)Math.Round(x + (y - x) * t);
            return Color.FromArgb(Lerp(a.R, b.R), Lerp(a.G, b.G), Lerp(a.B, b.B));
        }

        /// <summary>True when the background is dark, judged by perceived brightness.</summary>
        public bool IsDark => ReadableTextOn(Background) == Color.White;

        /// <summary>Black or white, whichever has more contrast on <paramref name="fill"/> (WCAG luminance).</summary>
        public static Color ReadableTextOn(Color fill)
        {
            double Channel(int v) { var c = v / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
            var luminance = 0.2126 * Channel(fill.R) + 0.7152 * Channel(fill.G) + 0.0722 * Channel(fill.B);
            // Contrast with black is (L + 0.05) / 0.05, with white 1.05 / (L + 0.05); they are equal at L = 0.179.
            return luminance > 0.179 ? Color.Black : Color.White;
        }

        private static Color Hex(string hex) => ColorTranslator.FromHtml(hex);

        public static ColorScheme PaperTheme = FromPalette("Paper",
            Hex("#F7F5F0"), Hex("#EDE9E1"), Hex("#2B2A27"),
            Hex("#2F6FED"), Hex("#E07A2F"), Hex("#C8323C"), field: Color.White);

        public static ColorScheme MintTheme = FromPalette("Mint",
            Hex("#F2FAF6"), Hex("#E3F1EA"), Hex("#1F3A2E"),
            Hex("#13896F"), Hex("#D9822B"), Hex("#C8323C"), field: Color.White);

        public static ColorScheme SakuraTheme = FromPalette("Sakura",
            Hex("#FFF6F8"), Hex("#FAE6EC"), Hex("#3B2A30"),
            Hex("#D6336C"), Hex("#7048E8"), Hex("#E8590C"), field: Color.White);

        public static ColorScheme MidnightTheme = FromPalette("Midnight",
            Hex("#0F1420"), Hex("#161C2B"), Hex("#E3E8F2"),
            Hex("#6EA8FE"), Hex("#F5B971"), Hex("#FF6B81"));

        public static ColorScheme GraphiteTheme = FromPalette("Graphite",
            Hex("#1E1E1E"), Hex("#262627"), Hex("#D6D6D6"),
            Hex("#4FC1FF"), Hex("#C586C0"), Hex("#F48771"));

        public static ColorScheme ForestTheme = FromPalette("Forest",
            Hex("#14201A"), Hex("#1A2A22"), Hex("#DCEBDF"),
            Hex("#6FCF97"), Hex("#E2C275"), Hex("#FF7A70"));

        public static ColorScheme CharcoalTheme = MakeCharcoal();

        private static ColorScheme MakeCharcoal()
        {
            var scheme = FromPalette("Charcoal",
                Hex("#1E1E21"), Hex("#16171A"), Hex("#F2F2F3"),
                Hex("#FF6B2C"), Hex("#FFB347"), Hex("#4FC3F7"), accentGradients: true);
            // Pill buttons fade from Secondary to ButtonFace: amber into red, with no visible border.
            scheme.ButtonFace = Hex("#F44336");
            scheme.ButtonBorder = Hex("#F44336");
            scheme.ControlBorder = Hex("#4E4E50");
            return scheme;
        }

        public static ColorScheme SynthwaveTheme = MakeSynthwave();

        private static ColorScheme MakeSynthwave()
        {
            var scheme = FromPalette("Synthwave",
                Hex("#1A1033"), Hex("#22153F"), Hex("#EDE6FF"),
                Hex("#FF4FD8"), Hex("#3DF5FF"), Hex("#FFE066"), accentGradients: true);
            // Light text on a bright cyan gradient is hard to read, so buttons stay solid.
            scheme.UseAccentGradientsForButtons = false;
            return scheme;
        }

        public static ColorScheme OledBlackTheme = FromPalette("OLED Black",
            Hex("#000000"), Hex("#0B0B0B"), Hex("#E6E6E6"),
            Hex("#8AB4F8"), Hex("#FDD663"), Hex("#F28B82"));

        public static ColorScheme HighContrastTheme = MakeHighContrast();

        private static ColorScheme MakeHighContrast()
        {
            var scheme = FromPalette("High Contrast",
                Color.Black, Color.Black, Color.White,
                Hex("#FFFF00"), Hex("#00FFFF"), Hex("#FF5C5C"), field: Color.Black);
            scheme.ControlBorder = Color.White;
            scheme.ButtonBorder = Color.White;
            scheme.CheckBoxBorder = Color.White;
            scheme.OnField = Color.White;
            scheme.OnDisabledControl = Hex("#BFBFBF");
            return scheme;
        }

        /// <summary>Every preset shipped with the app, written to the themes folder when missing.</summary>
        public static ColorScheme[] BuiltIn => new[]
        {
            LightTheme, LightStreamerTheme, PaperTheme, MintTheme, SakuraTheme,
            DarkTheme, AccentedDarkTheme, DarkStreamerTheme, MidnightTheme, GraphiteTheme,
            CharcoalTheme, ForestTheme, SynthwaveTheme, OledBlackTheme, HighContrastTheme
        };
    }
}