using System;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>How a label participates in an annotation fit.</summary>
    public enum AnnotationKind
    {
        /// <summary>A figure or callout that must remain visible.</summary>
        Required,
        /// <summary>The heading that wraps to the available width.</summary>
        Title,
        /// <summary>The explanation that gives way first.</summary>
        Note,
        /// <summary>A mark that can move away from other labels.</summary>
        Mark
    }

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
    /// Arabic text in drawings waits for phase 3 (STATIONX-DESIGN.md 3.7). A label sized in metres keeps its shape under
    /// a vertical exaggeration: it is drawn at the scale across, never squashed (<see cref="ViewTransform.DeviceLength"/>).
    /// </summary>
    public sealed class Label : Primitive
    {
        private readonly double reach;

        /// <summary>The label's role when arranging annotations independently of its colour and alignment.</summary>
        public AnnotationKind Annotation { get; private set; }

        /// <summary>Whether this label requests the bold face.</summary>
        public bool Bold { get; private set; }

        /// <summary>Returns a copy with the requested weight.</summary>
        public Label WithBold(bool bold = true)
        {
            var copy = (Label)MemberwiseClone();
            copy.Bold = bold;
            return copy;
        }

        internal Point2? LeaderFrom { get; private set; }
        internal Primitive Leader { get; private set; }

        /// <summary>Returns a copy with a layout role, a point to connect when displaced and any leader to replace.</summary>
        public Label WithAnnotation(AnnotationKind kind, Point2? from = null, Primitive leader = null)
        {
            var copy = (Label)MemberwiseClone();
            copy.Annotation = kind;
            copy.LeaderFrom = from;
            copy.Leader = leader;
            return copy;
        }

        /// <summary>
        /// Where a label's box sits from its anchor, as fractions of the box's width and height along the label's own
        /// direction: 0, -0.5 or -1 across (from the left edge, the middle, or the right edge), and the same down (from the
        /// top). Decided here once, for the renderer and the hit test (the #789 review).
        /// </summary>
        /// <exception cref="InvalidOperationException"><paramref name="alignment"/> is not a defined alignment.</exception>
        public static (double Across, double Down) BoxOffset(LabelAlignment alignment)
        {
            switch (alignment)
            {
                case LabelAlignment.TopLeft: return (0, 0);
                case LabelAlignment.TopCentre: return (-0.5, 0);
                case LabelAlignment.TopRight: return (-1, 0);
                case LabelAlignment.MiddleLeft: return (0, -0.5);
                case LabelAlignment.Centre: return (-0.5, -0.5);
                case LabelAlignment.MiddleRight: return (-1, -0.5);
                case LabelAlignment.BottomLeft: return (0, -1);
                case LabelAlignment.BottomCentre: return (-0.5, -1);
                case LabelAlignment.BottomRight: return (-1, -1);
                default: throw new InvalidOperationException("No box for a label aligned " + alignment + ".");
            }
        }

        /// <summary>Creates a label with no halo: <see cref="Halo"/> is false.</summary>
        /// <param name="entity">What the label stands for; empty for drawing only.</param>
        /// <param name="anchor">The point the label is placed at.</param>
        /// <param name="text">The text; one line, or several separated by line feeds.</param>
        /// <param name="size">The height of the text's capitals, over 0 and at most <see cref="Scene.MostSize"/>, in <paramref name="unit"/>, as ISO 3098 names a text height.</param>
        /// <param name="unit">The unit of <paramref name="size"/>.</param>
        /// <param name="alignment">Which point of the label's box sits on the anchor.</param>
        /// <param name="angle">The direction the text runs in, in radians, counter-clockwise from the x axis.</param>
        /// <param name="role">The colour role.</param>
        /// <exception cref="ArgumentException">The text or the role is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the anchor passes <see cref="Scene.MostCoordinate"/>, the size is out of range, the angle is not finite or passes <see cref="Scene.MostAngle"/>, or an enum value is undefined.</exception>
        public Label(EntityRef entity, Point2 anchor, string text, double size, SizeUnit unit, LabelAlignment alignment,
                     double angle, string role)
            : this(entity, anchor, text, size, unit, alignment, angle, role, false)
        {
        }

        /// <summary>Creates a label, over a halo of the background colour when <paramref name="halo"/> is true.</summary>
        /// <param name="entity">What the label stands for; empty for drawing only.</param>
        /// <param name="anchor">The point the label is placed at.</param>
        /// <param name="text">The text; one line, or several separated by line feeds.</param>
        /// <param name="size">The height of the text's capitals, over 0 and at most <see cref="Scene.MostSize"/>, in <paramref name="unit"/>, as ISO 3098 names a text height.</param>
        /// <param name="unit">The unit of <paramref name="size"/>.</param>
        /// <param name="alignment">Which point of the label's box sits on the anchor.</param>
        /// <param name="angle">The direction the text runs in, in radians, counter-clockwise from the x axis.</param>
        /// <param name="role">The colour role.</param>
        /// <param name="halo">Whether the text is drawn over a band of the background colour, <see cref="HaloDip"/> wide, so lines under it pass behind the letters (#141 phase 2).</param>
        /// <exception cref="ArgumentException">The text or the role is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the anchor passes <see cref="Scene.MostCoordinate"/>, the size is out of range, the angle is not finite or passes <see cref="Scene.MostAngle"/>, or an enum value is undefined.</exception>
        public Label(EntityRef entity, Point2 anchor, string text, double size, SizeUnit unit, LabelAlignment alignment,
                     double angle, string role, bool halo)
            : this(entity, anchor, text, size, unit, alignment, angle, role, halo, 0, 0)
        {
        }

        /// <summary>
        /// Creates a label that stands off its anchor by a distance in its own unit, along its own direction: a name beside a
        /// pile's mark keeps its distance on the screen at every zoom, as its size does (#1969, 2.34a).
        /// </summary>
        /// <param name="entity">What the label stands for; empty for drawing only.</param>
        /// <param name="anchor">The point the label is placed at.</param>
        /// <param name="text">The text; one line, or several separated by line feeds.</param>
        /// <param name="size">The height of the text's capitals, over 0 and at most <see cref="Scene.MostSize"/>, in <paramref name="unit"/>, as ISO 3098 names a text height.</param>
        /// <param name="unit">The unit of <paramref name="size"/> and of the offset.</param>
        /// <param name="alignment">Which point of the label's box sits on the anchor, before it is moved by the offset.</param>
        /// <param name="angle">The direction the text runs in, in radians, counter-clockwise from the x axis.</param>
        /// <param name="role">The colour role.</param>
        /// <param name="halo">Whether the text is drawn over a band of the background colour, <see cref="HaloDip"/> wide.</param>
        /// <param name="offsetAcross">How far the box stands from there along the text, to the right as it reads: at most <see cref="Scene.MostSize"/> either way.</param>
        /// <param name="offsetUp">How far it stands upwards as the text reads: at most <see cref="Scene.MostSize"/> either way.</param>
        /// <exception cref="ArgumentException">The text or the role is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the anchor passes <see cref="Scene.MostCoordinate"/>, the size or an offset is out of range, the angle is not finite or passes <see cref="Scene.MostAngle"/>, or an enum value is undefined.</exception>
        public Label(EntityRef entity, Point2 anchor, string text, double size, SizeUnit unit, LabelAlignment alignment,
                     double angle, string role, bool halo, double offsetAcross, double offsetUp)
            : base(entity, WorldBounds(Require.Point(anchor, nameof(anchor)), Require.Text(text, nameof(text)), Require.Size(size, nameof(size)), Require.Defined(unit, nameof(unit)),
                                       Offset(offsetAcross, nameof(offsetAcross)), Offset(offsetUp, nameof(offsetUp))))
        {
            Anchor = anchor;
            Text = text;
            Size = size;
            Unit = unit;
            Alignment = Require.Defined(alignment, nameof(alignment));
            Angle = Require.Angle(angle, nameof(angle));
            Role = Require.Text(role, nameof(role));
            Halo = halo;
            OffsetAcross = offsetAcross;
            OffsetUp = offsetUp;
            reach = Reach(text, size) + Far(offsetAcross, offsetUp);
        }

        /// <summary>The point the label is placed at.</summary>
        public Point2 Anchor { get; }

        /// <summary>The text.</summary>
        public string Text { get; }

        /// <summary>The shorter text a crowded view may use, or null to keep the whole label.</summary>
        public string Short { get; private set; }

        /// <summary>Returns a copy that may be shortened to the given text.</summary>
        public Label WithShort(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("A short label needs text.", nameof(text));
            var copy = (Label)MemberwiseClone();
            copy.Short = text;
            return copy;
        }

        /// <summary>The height of the text's capitals, in <see cref="Unit"/>, as ISO 3098 names a text height (the owner, #1200). The font it is drawn with is <see cref="Em"/>.</summary>
        public double Size { get; }

        /// <summary>The unit of <see cref="Size"/>.</summary>
        public SizeUnit Unit { get; }

        /// <summary>The size of the font the text is drawn with, in <see cref="Unit"/>.</summary>
        public double Em => Size / CapHeightPerEm;

        /// <summary>
        /// The height of a capital per em: Segoe UI's, 1434 of its 2048 units (the OS/2 table's sCapHeight). The screen, the
        /// PDF, the CAD file and the sheet's blocks all turn a text height into a font's size with it (#1261).
        /// </summary>
        public const double CapHeightPerEm = 1434.0 / 2048;

        /// <summary>
        /// How far a line's box reaches over its baseline and under it, in ems: Segoe UI's ascent and descent, 2210 and 514 of
        /// its 2048 units (the hhea table). An alignment places this box, not the letters alone, and lines stand the two apart.
        /// </summary>
        public const double AscentPerEm = 2210.0 / 2048, DescentPerEm = 514.0 / 2048;

        /// <summary>Which point of the label's box sits on the anchor.</summary>
        public LabelAlignment Alignment { get; }

        /// <summary>The direction the text runs in, in radians, counter-clockwise from the x axis.</summary>
        public double Angle { get; }

        /// <summary>The colour role.</summary>
        public string Role { get; }

        /// <summary>Whether the text is drawn over a band of the background colour <see cref="HaloDip"/> wide on every side.</summary>
        public bool Halo { get; }

        /// <summary>How far the label's box stands from its anchor along the text, to the right as it reads, in <see cref="Unit"/>.</summary>
        public double OffsetAcross { get; }

        /// <summary>How far the label's box stands from its anchor upwards as the text reads, in <see cref="Unit"/>.</summary>
        public double OffsetUp { get; }

        /// <summary>
        /// Where the top left corner of the label's box sits from its anchor, along the text and down across it, in the units
        /// the box is given in: the alignment's share of the box, moved by the offset. Everything that draws a label, picks
        /// it or measures it asks here, so none can stand it elsewhere.
        /// </summary>
        /// <param name="width">The box's width.</param>
        /// <param name="height">The box's height.</param>
        /// <param name="unit">How long one of the label's <see cref="Unit"/> is there: pixels, or millimetres of paper.</param>
        public (double Across, double Down) BoxCorner(double width, double height, double unit)
            => BoxCorner(Alignment, width, height, OffsetAcross * unit, OffsetUp * unit);

        /// <summary><see cref="BoxCorner(double, double, double)"/> of any text, its offset in the units of the box.</summary>
        internal static (double Across, double Down) BoxCorner(LabelAlignment alignment, double width, double height, double offsetAcross, double offsetUp)
        {
            (double across, double down) = BoxOffset(alignment);
            return (across * width + offsetAcross, down * height - offsetUp);
        }

        /// <summary>
        /// How far a label's halo reaches past its glyphs on every side, in device-independent pixels: the additions page the
        /// owner approved draws it as a stroke 4 px wide (#141 issuecomment-7566356623;
        /// docs/platform/pages/2026-12-10-drawing-additions/build.py, `.halo`).
        /// </summary>
        public const double HaloDip = 2;

        // A halo is sized on the device, so it adds to the reach and not to the world bounds.
        internal override double DeviceReach(ViewTransform view) => view.PixelsOf(reach, Unit) + (Halo ? view.PixelsOf(HaloDip, SizeUnit.Device) : 0);

        /// <summary>
        /// How far from its anchor a label may reach, in its own unit, measured without a font and with no offset: the diagonal of a box
        /// <see cref="EmsPerCharacter"/> ems wide per character of its longest line, and <see cref="EmsPerLine"/> ems tall
        /// per line. The anchor is a point of that box. The allowance holds for Latin letters, digits and the usual
        /// signs: alone, each measures at most 1.36 em wide in Segoe UI, Arial and Tahoma, with the padding of GDI+'s
        /// default format. A rare wide glyph, such as U+2E3B, can reach further. For common text the box is far larger
        /// than the text, which costs fit and picking a little.
        /// </summary>
        internal static double Reach(string text, double size)
        {
            double em = size / CapHeightPerEm;
            string[] lines = text.Split('\n');
            double width = lines.Max(line => line.Length) * EmsPerCharacter * em;
            double height = lines.Length * EmsPerLine * em;
            return Math.Sqrt(width * width + height * height);
        }

        /// <summary>
        /// Ems per character, an upper bound on the width of a common glyph. This session's own allowance: alone, the widest
        /// common glyphs (W, M, the em dash, %) measure 1.13 to 1.36 em wide in Segoe UI, Arial and Tahoma, with the
        /// padding of GDI+'s default format (#331 issuecomment-7671385060).
        /// </summary>
        internal const double EmsPerCharacter = 1.5;

        /// <summary>
        /// Ems per line, an upper bound on line spacing. This session's own allowance: GDI+ spaces lines 1.330, 1.150 and
        /// 1.207 em apart in Segoe UI, Arial and Tahoma (#331 issuecomment-7667505571), and its default format lays one
        /// line of Segoe UI out 1.455 em tall, the tallest of the three.
        /// </summary>
        internal const double EmsPerLine = 1.5;

        private static Bounds WorldBounds(Point2 anchor, string text, double size, SizeUnit unit, double offsetAcross, double offsetUp)
        {
            double reach = unit == SizeUnit.World ? Reach(text, size) + Far(offsetAcross, offsetUp) : 0;
            return Bounds.Of(anchor).Inflate(reach, reach);
        }

        // An offset's length: a turn or an exaggeration can point it any way.
        private static double Far(double across, double up) => Math.Sqrt(across * across + up * up);

        // An offset, either way: Require.Length takes none under 0.
        private static double Offset(double value, string name)
        {
            if (Math.Abs(Require.Finite(value, name)) > Scene.MostSize)
                throw new ArgumentOutOfRangeException(name, value, "The offset is at most " + Scene.MostSize + " either way.");
            return value;
        }
    }
}
