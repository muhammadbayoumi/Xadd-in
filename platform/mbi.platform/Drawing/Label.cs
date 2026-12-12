using System;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>Which point of a label's box sits on its anchor, read along the label's own direction.</summary>
    public enum LabelAlignment
    {
        /// <summary>The top left corner.</summary>
        TopLeft,

        /// <summary>The middle of the top edge.</summary>
        TopCentre,

        /// <summary>The top right corner.</summary>
        TopRight,

        /// <summary>The middle of the left edge.</summary>
        MiddleLeft,

        /// <summary>The centre.</summary>
        Centre,

        /// <summary>The middle of the right edge.</summary>
        MiddleRight,

        /// <summary>The bottom left corner.</summary>
        BottomLeft,

        /// <summary>The middle of the bottom edge.</summary>
        BottomCentre,

        /// <summary>The bottom right corner.</summary>
        BottomRight,
    }

    /// <summary>
    /// Text at an anchor (design-shell.md 8.1). Drawing labels are geometry: they run at any angle, which
    /// <c>TextRenderer</c> cannot draw, so the screen draws them with <c>Graphics.DrawString</c> (design-shell.md 8.4).
    /// Arabic text in drawings waits for phase 3 (STATIONX-DESIGN.md 3.7).
    /// </summary>
    public sealed class Label : Primitive
    {
        /// <summary>Creates a label.</summary>
        /// <param name="entity">What the label stands for; empty for drawing only.</param>
        /// <param name="anchor">The point the label is placed at.</param>
        /// <param name="text">The text; one line, or several separated by line feeds.</param>
        /// <param name="size">The text's height, over 0, in <paramref name="unit"/>.</param>
        /// <param name="unit">The unit of <paramref name="size"/>.</param>
        /// <param name="alignment">Which point of the label's box sits on the anchor.</param>
        /// <param name="angle">The direction the text runs in, in radians, counter-clockwise from the x axis.</param>
        /// <param name="role">The colour role.</param>
        /// <exception cref="ArgumentException">The text or the role is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The size is not over 0, the angle is not finite, or an enum value is undefined.</exception>
        public Label(EntityRef entity, Point2 anchor, string text, double size, SizeUnit unit, LabelAlignment alignment,
                     double angle, string role)
            : base(entity, WorldBounds(anchor, Require.Text(text, nameof(text)), Require.Positive(size, nameof(size)), Require.Defined(unit, nameof(unit))))
        {
            Anchor = anchor;
            Text = text;
            Size = size;
            Unit = unit;
            Alignment = Require.Defined(alignment, nameof(alignment));
            Angle = Require.Finite(angle, nameof(angle));
            Role = Require.Text(role, nameof(role));
        }

        /// <summary>The point the label is placed at.</summary>
        public Point2 Anchor { get; }

        /// <summary>The text.</summary>
        public string Text { get; }

        /// <summary>The text's height, in <see cref="Unit"/>.</summary>
        public double Size { get; }

        /// <summary>The unit of <see cref="Size"/>.</summary>
        public SizeUnit Unit { get; }

        /// <summary>Which point of the label's box sits on the anchor.</summary>
        public LabelAlignment Alignment { get; }

        /// <summary>The direction the text runs in, in radians, counter-clockwise from the x axis.</summary>
        public double Angle { get; }

        /// <summary>The colour role.</summary>
        public string Role { get; }

        /// <summary>
        /// How far from its anchor a label may reach, in its own unit, measured without a font: the diagonal of a box
        /// <see cref="EmsPerCharacter"/> text heights wide per character of its longest line, and
        /// <see cref="EmsPerLine"/> text heights tall per line. The anchor is a point of that box, so no glyph lies further.
        /// </summary>
        internal static double Reach(string text, double size)
        {
            string[] lines = text.Split('\n');
            double width = lines.Max(line => line.Length) * EmsPerCharacter * size;
            double height = lines.Length * EmsPerLine * size;
            return Math.Sqrt(width * width + height * height);
        }

        /// <summary>
        /// Text heights per character, an upper bound on a glyph's advance. This session's own allowance: the widest
        /// common glyphs advance about one text height, and bounds a little too large cost only a little drawing.
        /// </summary>
        internal const double EmsPerCharacter = 1.5;

        /// <summary>Text heights per line, an upper bound on line spacing. This session's own allowance, as above.</summary>
        internal const double EmsPerLine = 1.5;

        private static Bounds WorldBounds(Point2 anchor, string text, double size, SizeUnit unit)
        {
            double reach = unit == SizeUnit.World ? Reach(text, size) : 0;
            return Bounds.Of(anchor).Inflate(reach, reach);
        }
    }
}
