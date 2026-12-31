using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace mbi.platform.drawing.pdf
{
    /// <summary>
    /// The drawing operators of one PDF page, in paper millimetres from the page's lower left corner, x right and y up
    /// (#1106). It starts by scaling the page's points to millimetres, so every number written after is in millimetres.
    /// </summary>
    public sealed class PdfContent : IPaperPage, IBoldPage, IImagePage
    {
        private readonly StringBuilder text = new StringBuilder();

        // The Save() calls still open. A Restore() past the last of them throws.
        private int saved;

        internal List<ImageData> Images { get; } = new List<ImageData>();

        void IImagePage.Picture(ImageData data, Bounds bounds)
        {
            int index = Images.FindIndex(item => item.Key == data.Key);
            if (index < 0)
            {
                index = Images.Count;
                Images.Add(data);
            }
            Save();
            Line("cm", Number(bounds.Width), "0", "0", Number(bounds.Height), Number(bounds.MinX), Number(bounds.MinY));
            Operator("/Im" + index + " Do");
            Restore();
        }

        // The fill opacities written so far, each once, in the order first written: /A0, /A1 and on.
        private readonly List<string> alphas = new List<string>();

        // The font subset ShowText writes in, or null for a content made without one.
        private readonly FontSubset font;
        internal FontSubset BoldSubset { get; private set; }

        /// <summary>Starts the page: its points scaled to millimetres, and round caps and joins.</summary>
        public PdfContent()
        {
            // 72 / 25.4 to six places, a point being 25.4 / 72 of a millimetre; then 1 J and 1 j, round caps and joins.
            text.Append("2.834646 0 0 2.834646 0 0 cm\n");
            text.Append("1 J 1 j\n");
        }

        /// <summary>
        /// Starts the page as <see cref="PdfContent()"/> does, with <paramref name="font"/> as the font that
        /// <see cref="ShowText"/> writes in: the file's resource /F1, the subset the page's file embeds.
        /// </summary>
        /// <param name="font">The sheet's font subset, made of every text the page writes.</param>
        /// <exception cref="ArgumentNullException"><paramref name="font"/> is null.</exception>
        public PdfContent(FontSubset font) : this()
        {
            this.font = font ?? throw new ArgumentNullException(nameof(font));
        }

        /// <summary>
        /// A number as the content writes it: rounded to four places, the half away from zero, with no trailing zero
        /// and no negative zero.
        /// </summary>
        /// <param name="value">A coordinate, a length in millimetres or a gray level.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is NaN or infinite.</exception>
        public static string Number(double value)
        {
            string number = Math.Round(Require.Finite(value, nameof(value)), 4, MidpointRounding.AwayFromZero)
                .ToString("0.####", CultureInfo.InvariantCulture);
            return number == "-0" ? "0" : number;
        }

        /// <summary>Starts a subpath at the point (<paramref name="x"/>, <paramref name="y"/>).</summary>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate is NaN or infinite.</exception>
        public PdfContent MoveTo(double x, double y) => Line("m", Written(x, nameof(x)), Written(y, nameof(y)));

        /// <summary>Adds a straight segment from the current point to (<paramref name="x"/>, <paramref name="y"/>).</summary>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate is NaN or infinite.</exception>
        public PdfContent LineTo(double x, double y) => Line("l", Written(x, nameof(x)), Written(y, nameof(y)));

        /// <summary>
        /// Adds a cubic Bezier segment from the current point to (<paramref name="x3"/>, <paramref name="y3"/>). It
        /// leaves towards (<paramref name="x1"/>, <paramref name="y1"/>) and arrives from (<paramref name="x2"/>,
        /// <paramref name="y2"/>).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate is NaN or infinite.</exception>
        public PdfContent CurveTo(double x1, double y1, double x2, double y2, double x3, double y3)
            => Line("c", Written(x1, nameof(x1)), Written(y1, nameof(y1)), Written(x2, nameof(x2)), Written(y2, nameof(y2)),
                Written(x3, nameof(x3)), Written(y3, nameof(y3)));

        /// <summary>Closes the current subpath with a straight segment back to where it started.</summary>
        public PdfContent ClosePath() => Operator("h");

        /// <summary>
        /// Adds a closed rectangle as a subpath: its lower left corner at (<paramref name="x"/>, <paramref name="y"/>),
        /// <paramref name="width"/> by <paramref name="height"/> millimetres.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate, the width or the height is NaN or infinite.</exception>
        public PdfContent Rectangle(double x, double y, double width, double height)
            => Line("re", Written(x, nameof(x)), Written(y, nameof(y)), Written(width, nameof(width)), Written(height, nameof(height)));

        /// <summary>Strokes the current path, then ends it.</summary>
        public PdfContent Stroke() => Operator("S");

        /// <summary>Fills the current path by the nonzero winding rule, then ends it.</summary>
        public PdfContent Fill() => Operator("f");

        /// <summary>
        /// Fills the current path by the even-odd rule, so that a loop inside another stays a hole, then ends it.
        /// </summary>
        public PdfContent FillEvenOdd() => Operator("f*");

        /// <summary>
        /// Cuts drawing to the current path's inside by the even-odd rule, until the next <see cref="Restore"/>, and
        /// ends the path without painting it.
        /// </summary>
        public PdfContent ClipEvenOdd() => Operator("W* n");

        /// <summary>
        /// Saves the graphics state, so that the line width, the dash, the line caps, the gray levels and the clip are
        /// brought back by the matching <see cref="Restore"/>.
        /// </summary>
        public PdfContent Save()
        {
            saved++;
            return Operator("q");
        }

        /// <summary>Restores the graphics state the last <see cref="Save"/> has not given back yet.</summary>
        /// <exception cref="InvalidOperationException">No <see cref="Save"/> is open.</exception>
        public PdfContent Restore()
        {
            if (saved == 0)
                throw new InvalidOperationException("There is no saved state to restore.");
            saved--;
            return Operator("Q");
        }

        /// <summary>Sets the width of the lines stroked from now on, in millimetres.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="mm"/> is below 0, NaN or infinite.</exception>
        public PdfContent LineWidth(double mm) => Line("w", Number(Require.NotNegative(mm, nameof(mm))));

        /// <summary>
        /// Sets the dash pattern of the lines stroked from now on: the lengths in <paramref name="mm"/> of its dashes
        /// and gaps, in turn, and the distance <paramref name="phase"/> into the pattern at which a line starts.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="mm"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="mm"/> is empty or holds a length that is not over 0 or not finite.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="phase"/> is NaN or infinite.</exception>
        public PdfContent Dash(IReadOnlyList<double> mm, double phase)
        {
            if (mm == null) throw new ArgumentNullException(nameof(mm));
            // "Not over 0" takes NaN. Positive infinity is over 0, so it is refused apart. A length that Number writes
            // as 0 is refused too: a written pattern of zeros is not a dash pattern (ISO 32000-1 8.4.3.6).
            if (mm.Count == 0 || mm.Any(length => !(length > 0) || double.IsInfinity(length) || Number(length) == "0"))
                throw new ArgumentException("A dash pattern is one or more lengths over 0.", nameof(mm));
            return Line("d", "[" + string.Join(" ", mm.Select(Number)) + "]", Number(Require.Finite(phase, nameof(phase))));
        }

        /// <summary>Sets a solid line from now on: no dash.</summary>
        public PdfContent SolidLine() => Operator("[] 0 d");

        /// <summary>
        /// Sets square ends, at the ends themselves, on the lines stroked from now on and on each dash of a dashed one:
        /// butt caps, <c>0 J</c> (ISO 32000-1 8.4.3.3). A dash is then as long as its pattern says at any width.
        /// </summary>
        public PdfContent ButtCaps() => Operator("0 J");

        /// <summary>Sets round ends on the lines stroked from now on, as the page starts: round caps, <c>1 J</c>.</summary>
        public PdfContent RoundCaps() => Operator("1 J");

        /// <summary>Sets the gray level of the lines stroked from now on: 0 is black and 1 white.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is below 0, above 1, NaN or infinite.</exception>
        public PdfContent StrokeGray(double level) => Line("G", Level(level));

        /// <summary>Sets the gray level of the paths filled from now on: 0 is black and 1 white.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is below 0, above 1, NaN or infinite.</exception>
        public PdfContent FillGray(double level) => Line("g", Level(level));

        /// <summary>
        /// Sets how opaque the paths and text filled from now on are, from 0, clear, to 1, opaque, until the next
        /// <see cref="Restore"/> or call. It is written as a graphics state the page's resources name /A0, /A1 and on,
        /// one for each level the content uses (<see cref="FillAlphas"/>).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="alpha"/> is below 0, above 1, NaN or infinite.</exception>
        public PdfContent FillAlpha(double alpha)
        {
            if (Require.Finite(alpha, nameof(alpha)) < 0 || alpha > 1)
                throw new ArgumentOutOfRangeException(nameof(alpha), alpha, "The opacity is from 0 to 1.");
            string level = Number(alpha);
            int index = alphas.IndexOf(level);
            if (index < 0)
            {
                index = alphas.Count;
                alphas.Add(level);
            }

            return Line("gs", "/A" + index.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>The fill opacities <see cref="FillAlpha"/> has written so far, as written: /A<i>i</i> is the <i>i</i>th.</summary>
        internal IReadOnlyList<string> FillAlphas => alphas.ToList();

        /// <summary>
        /// Writes one line of text in the font subset, <paramref name="sizeMm"/> millimetres high, its baseline starting
        /// at (<paramref name="x"/>, <paramref name="y"/>) and turned <paramref name="angle"/> radians anticlockwise.
        /// Each code point is written as its glyph's number, so a reader draws the subset's glyph and copies back the
        /// code point through the file's ToUnicode map. The glyphs are laid left to right in the order given: right-to-left or
        /// Arabic text is given in display order and shaped, as <see cref="VisualText.Of"/> gives it (#1265).
        /// </summary>
        /// <remarks>
        /// Named ShowText, after the PDF's text-showing operators (ISO 32000-1 9.4.3), since <see cref="Text"/> is the
        /// content's text written so far (#1125).
        /// </remarks>
        /// <exception cref="InvalidOperationException">The content was made without a font.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="x"/>, <paramref name="y"/> or <paramref name="angle"/> is NaN or infinite, or
        /// <paramref name="sizeMm"/> is not over 0 or not finite.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="text"/> is empty or white space, holds a line feed or a carriage return, or holds a code point
        /// the subset was made without.
        /// </exception>
        public PdfContent ShowText(double x, double y, double sizeMm, double angle, string text)
            => ShowLine(x, y, sizeMm, angle, text, font, "/F1");

        void IBoldPage.ShowBold(double x, double y, double sizeMm, double angle, double width, string line, string typed, FontSubset subset)
        {
            BoldSubset = subset ?? throw new ArgumentException("A bold PDF line needs the file's bold subset.", nameof(subset));
            ShowLine(x, y, sizeMm, angle, line, subset, "/F2");
        }

        private PdfContent ShowLine(double x, double y, double sizeMm, double angle, string text, FontSubset font, string resource)
        {
            if (font == null)
                throw new InvalidOperationException("This content has no font: make it with the sheet's font subset.");
            string written = Written(x, nameof(x)), height = Written(y, nameof(y));
            double turn = Require.Finite(angle, nameof(angle));
            string size = Number(Require.Positive(sizeMm, nameof(sizeMm)));
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException("There is no text to write.", nameof(text));
            if (text.IndexOf('\n') >= 0 || text.IndexOf('\r') >= 0)
                throw new ArgumentException("One line of text at a time: the sheet writer splits the lines.", nameof(text));

            // Each code point, a high and a low surrogate joined into one as FontSubset reads them, as its glyph in four
            // hexadecimal digits: the Identity-H encoding's two bytes.
            var glyphs = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                int codePoint = text[i];
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    codePoint = char.ConvertToUtf32(text[i], text[++i]);
                int glyph;
                if (!font.GlyphOf.TryGetValue(codePoint, out glyph))
                    throw new ArgumentException(
                        "The font subset was made without U+" + codePoint.ToString("X4", CultureInfo.InvariantCulture) + ".", nameof(text));
                glyphs.Append(glyph.ToString("X4", CultureInfo.InvariantCulture));
            }

            string cos = Number(Math.Cos(turn)), sin = Number(Math.Sin(turn));
            Operator("BT");
            Line("Tf", resource, size);
            Line("Tm", cos, sin, Number(-Math.Sin(turn)), cos, written, height);
            Line("Tj", "<" + glyphs + ">");
            return Operator("ET");
        }

        /// <summary>Everything written so far: the two first lines, then one line for each operator.</summary>
        public string Text => text.ToString();

        /// <summary>What is written so far, as <see cref="Text"/> gives it.</summary>
        public override string ToString() => Text;

        // IPaperPage (#1997): each member calls the method of the same name above. The page is gray only, so the three a PDF
        // has no operator for, the entity and the two roles, write nothing; ShowText writes the line and needs neither its
        // length nor the line as it was typed, which the walk has already put in display order.
        void IPaperPage.Save() => Save();
        void IPaperPage.Restore() => Restore();
        void IPaperPage.Rectangle(double x, double y, double width, double height) => Rectangle(x, y, width, height);
        void IPaperPage.ClipEvenOdd() => ClipEvenOdd();
        void IPaperPage.MoveTo(double x, double y) => MoveTo(x, y);
        void IPaperPage.LineTo(double x, double y) => LineTo(x, y);
        void IPaperPage.CurveTo(double x1, double y1, double x2, double y2, double x3, double y3) => CurveTo(x1, y1, x2, y2, x3, y3);
        void IPaperPage.ClosePath() => ClosePath();
        void IPaperPage.Stroke() => Stroke();
        void IPaperPage.Fill() => Fill();
        void IPaperPage.FillEvenOdd() => FillEvenOdd();
        void IPaperPage.LineWidth(double mm) => LineWidth(mm);
        void IPaperPage.Dash(IReadOnlyList<double> mm, double phase) => Dash(mm, phase);
        void IPaperPage.SolidLine() => SolidLine();
        void IPaperPage.ButtCaps() => ButtCaps();
        void IPaperPage.RoundCaps() => RoundCaps();
        void IPaperPage.StrokeGray(double level) => StrokeGray(level);
        void IPaperPage.FillGray(double level) => FillGray(level);
        void IPaperPage.FillAlpha(double alpha) => FillAlpha(alpha);
        void IPaperPage.ShowText(double x, double y, double sizeMm, double angle, double width, string line, string typed) => ShowText(x, y, sizeMm, angle, line);

        void IPaperPage.Entity(EntityRef entity) { }
        void IPaperPage.StrokeRole(string role) { }
        void IPaperPage.FillRole(string role) { }
        void IPaperPage.StartFixedSize(double x, double y) { }
        void IPaperPage.EndFixedSize() { }
        void IPaperPage.HitPriority(int priority) { }

        // A coordinate or length: finite, else refused under its parameter's name, and written as Number writes it.
        private static string Written(double value, string name) => Number(Require.Finite(value, name));

        // A gray level, from 0 to 1.
        private static string Level(double level)
        {
            if (Require.Finite(level, nameof(level)) < 0 || level > 1)
                throw new ArgumentOutOfRangeException(nameof(level), level, "The level is from 0 to 1.");
            return Number(level);
        }

        // One line: each number and a space after it, then the operator and a line feed.
        private PdfContent Line(string op, params string[] numbers)
        {
            foreach (string number in numbers)
                text.Append(number).Append(' ');
            return Operator(op);
        }

        private PdfContent Operator(string op)
        {
            text.Append(op).Append('\n');
            return this;
        }
    }
}
