using System;
using System.Collections.Generic;
using System.Drawing;
using Oxygen.Tokens;

namespace mbi.platform.drawing
{
    /// <summary>
    /// The palettes the canvas draws in (#149, C2). The paper, the ink, the selection and the focus ring are the pack's
    /// own roles (Oxygen, oxygen.json): <c>background</c>, <c>foreground</c>, <c>brand-link</c> and <c>ring</c>. The
    /// drawing roles are a gap no design system fills (Supabase and Claude draw no engineering drawings; #149
    /// -7769047417, stage 2 row 5); their values are the owner's: the test palette of #457 in light, lightened in dark
    /// (stage 3, #149 -7769594435), every role held to 3.10:1 on the paper (#623 Q2, #149 -7799822625), light concrete
    /// #938E81 and the dark concrete area recessed to #191917 (stage 6, #149 -7834551849). A Windows contrast theme takes
    /// Windows' own colours, as the window does (<c>WindowTheme.Contrast</c>; the profile keeps contrast themes native).
    /// </summary>
    public static class DrawingPalettes
    {
        /// <summary>The role of a concrete area's fill, apart from its outline, so the dark theme can recess it.</summary>
        public const string ConcreteArea = "drawing.concrete.area";

        /// <summary>The role of a link the canvas draws, such as the failure's way to the log: the brand's link colour.</summary>
        public const string Link = "drawing.link";

        /// <summary>The roles every palette names.</summary>
        public static readonly IReadOnlyList<string> Roles = new[]
        {
            "drawing.alignment", "drawing.annotation", "drawing.bar", "drawing.bar.1", "drawing.bar.2", "drawing.bar.3",
            "drawing.bar.4", "drawing.concrete", ConcreteArea, "drawing.lap", Link, "drawing.ring", "drawing.section-cut",
            "drawing.spiral", "drawing.structure",
        };

        // Light: #457's test palette on Clay's paper; concrete at the owner's 3.10 margin (stage 6, answer 1, #672).
        private static readonly IReadOnlyDictionary<string, int> LightRoles = new Dictionary<string, int>
        {
            ["drawing.alignment"] = 0x1F5FBF,
            ["drawing.annotation"] = 0x2B2B2B,
            ["drawing.bar"] = 0xB4441B,
            ["drawing.bar.1"] = 0xB4441B,
            ["drawing.bar.2"] = 0x1F7A4D,
            ["drawing.bar.3"] = 0x6B3FA0,
            ["drawing.bar.4"] = 0x8A5A00,
            ["drawing.concrete"] = 0x938E81,
            [ConcreteArea] = 0x938E81,
            ["drawing.lap"] = 0x1F5FBF,
            ["drawing.ring"] = 0x0E7C86,
            ["drawing.section-cut"] = 0x111820,
            ["drawing.spiral"] = 0xC2185B,
            ["drawing.structure"] = 0x2B2B2B,
        };

        // Dark: each role lightened, hue kept, to the least value at 3.10:1 on #262624 (#623 Q2); the dark inks take the
        // paper's light ink (stage 3); concrete keeps #a8a398, and its area is black, which Polygon.FillOpacity lays over
        // the paper as #191917, every line on it at 3.60:1 or more (stage 6, answer 2).
        private static readonly IReadOnlyDictionary<string, int> DarkRoles = new Dictionary<string, int>
        {
            ["drawing.alignment"] = 0x256EDC,
            ["drawing.annotation"] = 0xFAF9F5,
            ["drawing.bar"] = 0xC34A1D,
            ["drawing.bar.1"] = 0xC34A1D,
            ["drawing.bar.2"] = 0x218151,
            ["drawing.bar.3"] = 0x885CBF,
            ["drawing.bar.4"] = 0x9C6600,
            ["drawing.concrete"] = 0xA8A398,
            [ConcreteArea] = 0x000000,
            ["drawing.lap"] = 0x256EDC,
            ["drawing.ring"] = 0x0E7D87,
            ["drawing.section-cut"] = 0xFAF9F5,
            ["drawing.spiral"] = 0xD91B66,
            ["drawing.structure"] = 0xFAF9F5,
        };

        /// <summary>The palette for one of Oxygen's packs: its light or dark roles by the pack's appearance.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="pack"/> is null.</exception>
        public static DrawingPalette From(Pack pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            var t = new WinFormsColors(pack.Colors);
            Color paper = t.Background;
            var roles = new Dictionary<string, Color>();
            foreach (KeyValuePair<string, int> role in pack.Appearance == "dark" ? DarkRoles : LightRoles)
                roles[role.Key] = Color.FromArgb(unchecked((int)0xFF000000) | role.Value);
            roles[Link] = Over(paper, t.BrandLink);
            return new DrawingPalette(paper, Over(paper, t.Foreground), Over(paper, t.BrandLink), Over(paper, t.Ring), roles);
        }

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

        // A translucent role laid over the paper, as GDI+ fills opaque (WindowTheme.Over).
        private static Color Over(Color under, Color over)
        {
            double a = over.A / 255.0;
            return Color.FromArgb(
                255,
                (int)Math.Round(over.R * a + under.R * (1 - a)),
                (int)Math.Round(over.G * a + under.G * (1 - a)),
                (int)Math.Round(over.B * a + under.B * (1 - a)));
        }
    }
}
