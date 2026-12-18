using System.Collections.Generic;
using System.Drawing;

namespace mbi.platform.drawing
{
    /// <summary>
    /// MOCK (#149 stage 4, branch claude/canvas-149-stage4-mock, never merges). The palettes the owner chose at stage 3
    /// (#149 issuecomment-7769594435): light on Clay's background, dark following Office's theme, plus a contrast-theme
    /// palette that is only a proposal (class R: the profile keeps contrast themes native). The shipped values come from
    /// Oxygen after its pin; these are typed here only so the mock-up can be drawn.
    /// </summary>
    public static class DrawingPalettes
    {
        /// <summary>Light: Clay background #FAF9F5, ink #141413, selection brandLink #AE5630; roles of the test palette, concrete #969083.</summary>
        public static DrawingPalette Light() => Light("#969083");

        /// <summary>MOCK, stage 6 choice (#672): light with concrete darkened, hue kept, to the smallest value at 3.10:1 on #FAF9F5.</summary>
        public static DrawingPalette LightMargin() => Light("#938E81");

        private static DrawingPalette Light(string concrete)
        {
            return new DrawingPalette(Hex("#FAF9F5"), Hex("#141413"), Hex("#AE5630"), new Dictionary<string, Color>
            {
                ["drawing.alignment"] = Hex("#1f5fbf"),
                ["drawing.annotation"] = Hex("#2b2b2b"),
                ["drawing.bar"] = Hex("#b4441b"),
                ["drawing.bar.1"] = Hex("#b4441b"),
                ["drawing.bar.2"] = Hex("#1f7a4d"),
                ["drawing.bar.3"] = Hex("#6b3fa0"),
                ["drawing.bar.4"] = Hex("#8a5a00"),
                ["drawing.concrete"] = Hex(concrete),
                ["drawing.concrete.area"] = Hex(concrete),   // stage 5: 35 % of it over the paper, #D7D4CD
                ["drawing.link"] = Hex("#AE5630"),            // brandLink, as the selection
                ["drawing.lap"] = Hex("#1f5fbf"),
                ["drawing.ring"] = Hex("#0e7c86"),
                ["drawing.section-cut"] = Hex("#111820"),
                ["drawing.spiral"] = Hex("#c2185b"),
                ["drawing.structure"] = Hex("#2b2b2b"),
            });
        }

        /// <summary>
        /// Dark: background #262624, ink #FAF9F5, selection brand500 #D97757; the roles at the owner's 3.10:1 margin
        /// (#623 Q2, 2026-12-17): alignment/lap, bar.1/bar, bar.2, bar.3, bar.4, ring and spiral lightened, hue kept, to
        /// the smallest value at 3.10:1 on #262624. Concrete keeps the test palette's #a8a398.
        /// </summary>
        public static DrawingPalette Dark() => Dark("#000000");

        /// <summary>
        /// MOCK, stage 6 choice (round 2): dark with the concrete lifted instead of recessed: a fill whose 35 % over #262624
        /// is 12 % ink (#3F3F3D), the alternative to the recess.
        /// </summary>
        public static DrawingPalette DarkLifted() => Dark("#6D6D6B");

        private static DrawingPalette Dark(string area)
        {
            return new DrawingPalette(Hex("#262624"), Hex("#FAF9F5"), Hex("#D97757"), new Dictionary<string, Color>
            {
                ["drawing.alignment"] = Hex("#256EDC"),
                ["drawing.annotation"] = Hex("#FAF9F5"),
                ["drawing.bar"] = Hex("#C34A1D"),
                ["drawing.bar.1"] = Hex("#C34A1D"),
                ["drawing.bar.2"] = Hex("#218151"),
                ["drawing.bar.3"] = Hex("#885CBF"),
                ["drawing.bar.4"] = Hex("#9C6600"),
                ["drawing.concrete"] = Hex("#a8a398"),
                ["drawing.concrete.area"] = Hex(area),   // stage 5: dark recesses the area, 35 % black → #191918; a lighter tint fails every 3.10 role
                ["drawing.link"] = Hex("#D97757"),            // brand500, as the selection
                ["drawing.lap"] = Hex("#256EDC"),
                ["drawing.ring"] = Hex("#0E7D87"),
                ["drawing.section-cut"] = Hex("#FAF9F5"),
                ["drawing.spiral"] = Hex("#D91B66"),
                ["drawing.structure"] = Hex("#FAF9F5"),
            });
        }

        /// <summary>
        /// PROPOSAL only (class R): in a Windows contrast theme, Window behind, WindowText for every role, Highlight for the
        /// selection, all read from SystemColors when called.
        /// </summary>
        public static DrawingPalette ContrastProposal()
        {
            var roles = new Dictionary<string, Color>();
            foreach (string role in Roles) roles[role] = Opaque(SystemColors.WindowText);
            // stage 5 round 2, should 6: GrayText means "disabled", so no role uses it; the areas' fill (35 %) keeps them from black blocks
            roles["drawing.link"] = Opaque(SystemColors.HotTrack);   // Highlight #0078D7 measures 4.499 on Window; HotTrack is the system's link colour
            roles["drawing.concrete.area"] = Opaque(SystemColors.Window);   // no visible fill: WindowText outlines carry the area
            return new DrawingPalette(Opaque(SystemColors.Window), Opaque(SystemColors.WindowText), Opaque(SystemColors.Highlight), roles);
        }

        /// <summary>The roles the palettes name.</summary>
        public static readonly IReadOnlyList<string> Roles = new[]
        {
            "drawing.alignment", "drawing.annotation", "drawing.bar", "drawing.bar.1", "drawing.bar.2", "drawing.bar.3", "drawing.bar.4",
            "drawing.concrete", "drawing.concrete.area", "drawing.lap", "drawing.link", "drawing.ring", "drawing.section-cut", "drawing.spiral", "drawing.structure",
        };

        private static Color Opaque(Color c) => Color.FromArgb(255, c.R, c.G, c.B);

        private static Color Hex(string hex) => ColorTranslator.FromHtml(hex);
    }
}
