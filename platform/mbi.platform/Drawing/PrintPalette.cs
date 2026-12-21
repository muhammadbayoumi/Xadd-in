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
    /// whatever their role. The screen's widths are not used on paper.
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
