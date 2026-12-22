using System;
using System.Collections.Generic;
using System.Drawing;

namespace mbi.platform.drawing
{
    /// <summary>
    /// How a drawing prints on an approval sheet (#1106 T2): black ink on white paper, every line at one of ISO 128-20
    /// line group 0.5's two weights, as the owner chose (#1106 issuecomment-7886138002, Q1). The reinforcement prints
    /// thick and the concrete outline thin, as ISO 3766 draws them (the coordinator's ruling, #1106
    /// issuecomment-7886184799). A hatch's lines, a dimension's lines and a leader print at <see cref="ThinMm"/>
    /// whatever their role. The screen's widths are not used on paper. The one exception is a line of
    /// <see cref="OwnWidthRoles"/>, the spiral (#1518, the owner's choice D). It prints at its own width wherever its
    /// drawing sizes it on paper or at scale: <see cref="PrintedMm"/>.
    /// </summary>
    public static class PrintPalette
    {
        /// <summary>The thin line's width on paper, in millimetres: ISO 128-20 line group 0.5.</summary>
        public const double ThinMm = 0.25;

        /// <summary>The thick line's width on paper, in millimetres: ISO 128-20 line group 0.5.</summary>
        public const double ThickMm = 0.5;

        /// <summary>
        /// The roles that print at <see cref="ThickMm"/>: the bars, the spiral and the rings, which are reinforcement
        /// (ISO 3766), the section-cut marks, the wide ends of a cutting plane (ISO 128-44), and the sheet's frame and a
        /// table's outer border (#1118's drawing.sheet.frame and drawing.sheet.table). Every other role prints at
        /// <see cref="ThinMm"/>: a table's rules and the text on paper among them.
        /// </summary>
        public static readonly IReadOnlyList<string> ThickRoles = new[]
        {
            "drawing.bar", "drawing.bar.1", "drawing.bar.2", "drawing.bar.3", "drawing.bar.4", "drawing.ring",
            "drawing.section-cut", "drawing.spiral", "drawing.sheet.frame", "drawing.sheet.table",
        };

        // WeightMm's look-up: ThickRoles by ordinal comparison, as DrawingPalette names its roles.
        private static readonly HashSet<string> ThickSet = new HashSet<string>(ThickRoles, StringComparer.Ordinal);

        /// <summary>
        /// The width <paramref name="role"/>'s lines print at, in paper millimetres: <see cref="ThickMm"/> for one of
        /// <see cref="ThickRoles"/>, else <see cref="ThinMm"/>, a role it does not know and null included.
        /// </summary>
        public static double WeightMm(string role) => role != null && ThickSet.Contains(role) ? ThickMm : ThinMm;

        /// <summary>
        /// The roles whose lines print at their own width wherever their drawing sizes them on paper
        /// (<see cref="SizeUnit.Paper"/>) or at scale (<see cref="SizeUnit.World"/>), not at <see cref="WeightMm"/>. There is
        /// one: the spiral, as the owner chose on #1518 (issuecomment-7963469031, choice D). RebarX's sheet 2 sizes its
        /// elevation's helix on paper, and the spiral's detail at the bar's width at the detail's scale. A line of these
        /// roles sized in device pixels for the screen, such as a section's cut spiral, still prints at <see cref="WeightMm"/>.
        /// </summary>
        public static readonly IReadOnlyList<string> OwnWidthRoles = new[] { "drawing.spiral" };

        // PrintedMm's look-up: OwnWidthRoles by ordinal comparison, as ThickSet.
        private static readonly HashSet<string> OwnWidthSet = new HashSet<string>(OwnWidthRoles, StringComparer.Ordinal);

        /// <summary>
        /// The width <paramref name="stroke"/> prints at in <paramref name="paper"/>'s viewport, in paper millimetres. Where
        /// its role is one of <see cref="OwnWidthRoles"/> and it is sized in <see cref="SizeUnit.Paper"/> or
        /// <see cref="SizeUnit.World"/>, that is its own width on paper (<see cref="PaperTransform.PaperLength"/>), a width
        /// in metres taken at the scale across. Otherwise it is <see cref="WeightMm"/> of its role, which for
        /// <c>default(StrokeStyle)</c> is thin. The PDF page, the CAD file and the sheet's scene all print a line, an arc
        /// and a fill's outline at this width.
        /// </summary>
        /// <param name="stroke">The stroke.</param>
        /// <param name="paper">The transform of the viewport the stroke is drawn in.</param>
        /// <exception cref="ArgumentNullException"><paramref name="paper"/> is null.</exception>
        public static double PrintedMm(StrokeStyle stroke, PaperTransform paper)
        {
            if (paper == null) throw new ArgumentNullException(nameof(paper));
            bool own = stroke.Role != null && OwnWidthSet.Contains(stroke.Role)
                       && (stroke.Unit == SizeUnit.Paper || stroke.Unit == SizeUnit.World);
            return own ? paper.PaperLength(stroke.Width, stroke.Unit) : WeightMm(stroke.Role);
        }

        /// <summary>
        /// The colours a drawing prints in: every role in black on white paper, the concrete's area in the paper's
        /// white, so a label's halo is white and a hatch is black, and a sheet block's label
        /// (<see cref="SheetRoles.BlockLabel"/>) in gray #777777, the agreed example's (#1263). A role the palette does
        /// not name prints in the black ink.
        /// </summary>
        public static DrawingPalette Colours()
        {
            Color white = Color.FromArgb(255, 255, 255, 255), black = Color.FromArgb(255, 0, 0, 0);
            var roles = new Dictionary<string, Color>();
            foreach (string role in DrawingPalettes.Roles) roles[role] = black;
            // A concrete area is not tinted on paper, so its outline carries it, as Contrast() does.
            roles[DrawingPalettes.ConcreteArea] = white;
            roles[SheetRoles.BlockLabel] = Color.FromArgb(255, 0x77, 0x77, 0x77);
            return new DrawingPalette(white, black, black, black, roles);
        }
    }
}
