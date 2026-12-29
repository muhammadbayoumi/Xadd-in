using System;
using System.Collections.Generic;
using System.Drawing;

namespace mbi.platform.drawing
{
    /// <summary>A sheet's CAD names and print weights in paper millimetres, ISO 128-20 line group 0.5.</summary>
    public sealed class PrintPalette
    {
        /// <summary>Hatches, dimensions and leaders always print thin, whatever their role (#1106). Width in millimetres.</summary>
        public const double ThinMm = 0.25;

        /// <summary>The thick line's width on paper, in millimetres.</summary>
        public const double ThickMm = 0.5;

        /// <summary>No prefix or product weights. Only the frame, table border and section cut print thick.</summary>
        public static readonly PrintPalette Default = new PrintPalette("");

        private readonly HashSet<string> thick = new HashSet<string>(StringComparer.Ordinal)
        {
            SheetRoles.Frame, SheetRoles.TableBorder,
            "drawing.section-cut", // ISO 128-44, the wide ends of a cutting plane.
        };
        private readonly HashSet<string> own = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Copies the product's extra thick roles and the roles sized explicitly on paper or at scale.</summary>
        public PrintPalette(string layerPrefix, IEnumerable<string> thickRoles = null, IEnumerable<string> ownWidthRoles = null)
        {
            LayerPrefix = layerPrefix ?? throw new ArgumentNullException(nameof(layerPrefix));
            foreach (char c in layerPrefix)
                if (char.IsControl(c) || "<>/\\\":;?*|,=`".IndexOf(c) >= 0)
                {
                    string refused = char.IsControl(c) ? "U+" + ((int)c).ToString("X4") : "'" + c + "'";
                    throw new ArgumentException("A CAD prefix cannot contain " + refused + ".", nameof(layerPrefix));
                }
            if (thickRoles != null) thick.UnionWith(thickRoles);
            if (ownWidthRoles != null) own.UnionWith(ownWidthRoles);
        }

        /// <summary>The prefix of the sheet's CAD layers, styles, patterns and line types.</summary>
        public string LayerPrefix { get; }

        /// <summary>A role's standard width on paper. Unknown and null roles print thin.</summary>
        public double WeightMm(string role) => role != null && thick.Contains(role) ? ThickMm : ThinMm;

        /// <summary>Uses a designated stroke's paper or scaled width. Device sizes always use the role's standard weight.</summary>
        public double PrintedMm(StrokeStyle stroke, PaperTransform paper)
        {
            if (paper == null) throw new ArgumentNullException(nameof(paper));
            if (stroke.Role != null && own.Contains(stroke.Role) && (stroke.Unit == SizeUnit.Paper || stroke.Unit == SizeUnit.World))
                return paper.PaperLength(stroke.Width, stroke.Unit);
            return WeightMm(stroke.Role);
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
            foreach (string role in DrawingRoles.All) roles[role] = black;
            // A concrete area is not tinted on paper, so its outline carries it, as Contrast() does.
            roles[DrawingRoles.ConcreteArea] = white;
            roles[SheetRoles.BlockLabel] = Color.FromArgb(255, 0x77, 0x77, 0x77);
            return new DrawingPalette(white, black, black, black, roles);
        }
    }
}
