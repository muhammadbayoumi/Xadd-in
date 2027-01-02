using System;
using System.Collections.Generic;
using System.Drawing;
using mbi.platform.designsystem;
using mbi.window.core;
using Oxygen.Tokens;

namespace mbi.platform.drawing
{
    /// <summary>
    /// The palettes the canvas draws in (#149, C2). The paper, the ink, the selection and the focus ring are the pack's
    /// own roles (Oxygen, oxygen.json): <c>background</c>, <c>foreground</c>, <c>brand-link</c> and <c>ring</c>. The
    /// drawing roles are a gap no design system fills (Supabase and Claude draw no engineering drawings; #149
    /// -7769047417, stage 2 row 5); their values are the owner's: grey steel (#2899), other roles from #457 in light, lightened in dark
    /// (stage 3, #149 -7769594435), every role held to 3.10:1 on the paper (#623 Q2, #149 -7799822625), light concrete
    /// #938E81 and the dark concrete area recessed to #191917 (stage 6, #149 -7834551849). A Windows contrast theme takes
    /// Windows' own colours, as the window does (<c>WindowTheme.Contrast</c>; the profile keeps contrast themes native).
    /// </summary>
    public static class DrawingPalettes
    {
        /// <summary>The role of a concrete area's fill, apart from its outline, so the dark theme can recess it.</summary>
        public const string ConcreteArea = DrawingRoles.ConcreteArea;

        /// <summary>The role of a link the canvas draws, such as the failure's way to the log: the brand's link colour.</summary>
        public const string Link = DrawingRoles.Link;

        /// <summary>The roles every palette names.</summary>
        public static readonly IReadOnlyList<string> Roles = DrawingRoles.All;

        // A lap is one grey in every look, light and dark (the owner, 2026-12-29, #2932). It is only drawn as an area, at
        // Polygon.FillOpacity under the steel; darker, it would hide the spiral.
        private const int Lap = 0x707070;

        // Light: #457's test palette on Clay's paper; concrete at the owner's 3.10 margin (stage 6, answer 1, #672).
        private static readonly IReadOnlyDictionary<string, int> LightRoles = new Dictionary<string, int>
        {
            ["drawing.alignment"] = 0x1F5FBF,
            ["drawing.annotation"] = 0x2B2B2B,
            ["drawing.concrete"] = 0x938E81,
            [ConcreteArea] = 0x938E81,
            ["drawing.lap"] = Lap,
            ["drawing.section-cut"] = 0x111820,
            ["drawing.structure"] = 0x2B2B2B,
        };

        // Dark: each role lightened, hue kept, to the least value at 3.10:1 on #262624 (#623 Q2); the dark inks take the
        // paper's light ink (stage 3); concrete keeps #a8a398, and its area is black, which Polygon.FillOpacity lays over
        // the paper as #191917, every line on it at 3.60:1 or more (stage 6, answer 2).
        private static readonly IReadOnlyDictionary<string, int> DarkRoles = new Dictionary<string, int>
        {
            ["drawing.alignment"] = 0x256EDC,
            ["drawing.concrete"] = 0xA8A398,
            [ConcreteArea] = 0x000000,
            ["drawing.lap"] = Lap,
        };

        // The colours a user can choose for the steel, light and dark. The study of #2920 holds each to
        // the paper and the concrete, and apart from every look's selection and from the others.
        private static readonly IReadOnlyDictionary<DrawingColour, (int Light, int Dark)> Choices =
            new Dictionary<DrawingColour, (int Light, int Dark)>
            {
                [DrawingColour.Ochre] = (0x80600A, 0xE0B040),
                [DrawingColour.Teal] = (0x0B6E78, 0x4CC3CF),
                [DrawingColour.Magenta] = (0xB0207F, 0xF07AC8),
            };

        private static readonly string[] BarRoles = { "drawing.bar", "drawing.bar.1", "drawing.bar.2", "drawing.bar.3", "drawing.bar.4" };

        /// <summary>The roles a user's choice of colour can change.</summary>
        internal static readonly IReadOnlyList<string> SteelRoles = new List<string>(BarRoles) { "drawing.spiral", "drawing.ring" };

        // The roles dark draws in the pack's foreground (stage 3: "#FAF9F5 for section-cut, annotation and structure").
        private static readonly string[] DarkInkRoles = { "drawing.annotation", "drawing.section-cut", "drawing.structure" };

        /// <summary>The palette for one of Oxygen's packs: its light or dark roles by the pack's appearance.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="pack"/> is null.</exception>
        public static DrawingPalette From(Pack pack) => From(pack, DrawingColours.Standard);

        /// <summary>The same palette with the user's colours for the steel; Standard keeps a part's own grey.</summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static DrawingPalette From(Pack pack, DrawingColours colours)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            if (colours == null) throw new ArgumentNullException(nameof(colours));
            var t = new WinFormsColors(pack.Colors);
            Color paper = t.Background;
            var roles = new Dictionary<string, Color>();
            bool dark = PackColours.IsDark(pack);
            foreach (KeyValuePair<string, int> role in dark ? DarkRoles : LightRoles)
                roles[role.Key] = Color.FromArgb(unchecked((int)0xFF000000) | role.Value);
            if (dark)
            {
                // the dark inks are the paper's own ink (stage 3), so they follow the pack's foreground
                Color ink = PackColours.Over(paper, t.Foreground);
                foreach (string role in DarkInkRoles) roles[role] = ink;
            }
            if (IsMbi(pack))
            {
                // mbi plays from white to black, with no hue (the owner, 2026-12-29, #2932): the alignment takes the quiet
                // text's grey, apart from the selection, and the concrete the grey nearest its own on the same paper.
                roles["drawing.alignment"] = PackColours.Over(paper, t.MutedForeground);
                roles["drawing.section-cut"] = PackColours.Over(paper, t.Foreground);
                roles["drawing.concrete"] = dark ? Color.FromArgb(0xA3, 0xA3, 0xA3) : Color.FromArgb(0x8E, 0x8E, 0x8E);
                if (!dark) roles[ConcreteArea] = roles["drawing.concrete"];
            }
            // #2899: width and label tell the bar sizes apart. Selection keeps the pack's brand link.
            Color bar = PackColours.Over(paper, t.MutedForeground);
            foreach (string role in BarRoles) roles[role] = bar;
            roles["drawing.ring"] = PackColours.Over(paper, t.TertiaryForeground);
            // No token gives the faintest grey that holds 3.10:1 on paper and band, and 3.60:1 on dark concrete.
            roles["drawing.spiral"] = Color.FromArgb(unchecked((int)0xFF000000) | Spiral(pack));
            foreach (string role in BarRoles) roles[role] = Chosen(colours.Bars, dark) ?? roles[role];
            roles["drawing.spiral"] = Chosen(colours.Spiral, dark) ?? roles["drawing.spiral"];
            roles["drawing.ring"] = Chosen(colours.Rings, dark) ?? roles["drawing.ring"];
            roles[Link] = PackColours.Over(paper, t.BrandLink);
            return new DrawingPalette(paper, PackColours.Over(paper, t.Foreground), PackColours.Over(paper, t.BrandLink), PackColours.Over(paper, t.Ring), roles);
        }

        private static bool IsMbi(Pack pack) => pack.Id == PackRegistry.MbiLight.Id || pack.Id == PackRegistry.MbiDark.Id;

        private static int Spiral(Pack pack)
        {
            if (pack.Id == PackRegistry.SupabaseLight.Id) return 0x767676;
            if (pack.Id == PackRegistry.SupabaseDark.Id) return 0x696B6A;
            if (IsMbi(pack)) return 0x777777;
            return PackColours.IsDark(pack) ? 0x737169 : 0x76756F;
        }

        /// <summary>A choice's colour in light or in dark, or null for Standard, which is each part's own.</summary>
        internal static Color? Chosen(DrawingColour colour, bool dark) => Choices.TryGetValue(colour, out var value)
            ? Color.FromArgb(unchecked((int)0xFF000000) | (dark ? value.Dark : value.Light)) : (Color?)null;

        /// <summary>
        /// Windows' own colours, for a contrast theme: every role in WindowText on Window, the selection in Highlight, the
        /// link in HotTrack (Windows' link colour), and no area fill showing, so the outlines carry the areas. Read when
        /// called, so a theme changed since is taken.
        /// </summary>
        public static DrawingPalette Contrast()
        {
            Color window = Opaque(SystemColors.Window), text = Opaque(SystemColors.WindowText);
            var roles = new Dictionary<string, Color>();
            foreach (string role in Roles) roles[role] = text;
            roles[Link] = Opaque(SystemColors.HotTrack);
            roles[ConcreteArea] = window;
            return new DrawingPalette(window, text, Opaque(SystemColors.Highlight), text, roles);
        }

        private static Color Opaque(Color c) => Color.FromArgb(255, c.R, c.G, c.B);
    }
}
