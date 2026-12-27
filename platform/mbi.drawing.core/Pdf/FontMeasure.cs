using System;
using System.Drawing;
using System.Linq;

namespace mbi.platform.drawing.pdf
{
    /// <summary>Measures labels with the advances and line spacing used to print them.</summary>
    public static class FontMeasure
    {
        /// <summary>
        /// A label's enclosing rectangle in paper millimetres, including offsets and rotation, without its halo.
        /// For clearance checks on capitals alone, fromCapitals omits the space above the first line's capitals.
        /// </summary>
        public static Bounds OnPaper(Label label, PaperTransform paper, TrueTypeFont font, bool fromCapitals = false)
        {
            if (label == null) throw new ArgumentNullException(nameof(label));
            if (paper == null) throw new ArgumentNullException(nameof(paper));
            if (font == null) throw new ArgumentNullException(nameof(font));
            double unit = paper.PaperLength(1, label.Unit);
            var box = new Layout(Lines(label.Text, out _), font, null, paper.PaperLength(label.Em, label.Unit), label.Alignment,
                                 label.OffsetAcross * unit, label.OffsetUp * unit);
            double top = fromCapitals ? box.Top - box.Up + paper.PaperLength(label.Size, label.Unit) : box.Top;
            double foot = box.Top - box.Height, right = box.Left + box.Width;
            var local = At(paper.ToPaper(label.Anchor), paper.ToPaperAngle(label.Angle));
            return Bounds.Of(new[] { local(box.Left, top), local(right, top), local(box.Left, foot), local(right, foot) });
        }

        /// <summary>Gives the measure for fitting scenes drawn in this font.</summary>
        public static TextMeasure Of(TrueTypeFont font)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            return (label, em) =>
            {
                var box = new Layout(Lines(label.Text, out _), font, null, em, label.Alignment, 0, 0);
                return new SizeF((float)box.Width, (float)box.Height);
            };
        }

        internal static string[] Lines(string text, out string[] typed)
        {
            typed = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            return typed.Select(VisualText.Of).ToArray();
        }

        internal static Func<double, double, Point2> At(Point2 at, double angle)
        {
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            return (x, y) => new Point2(at.X + x * cos - y * sin, at.Y + x * sin + y * cos);
        }

        // Positions along the text, in the same units as em. A PDF reader uses the rounded widths of the subset.
        internal sealed class Layout
        {
            internal readonly double Up, Pitch, Width, Height, Left, Top;
            internal readonly double[] Widths, Starts;

            internal Layout(string[] lines, TrueTypeFont font, FontSubset subset, double em, LabelAlignment alignment,
                            double offsetAcross, double offsetUp)
            {
                Up = font.Ascent * em / font.UnitsPerEm;
                Pitch = (font.Ascent - font.Descent) * em / font.UnitsPerEm;
                Widths = lines.Select(line => Advance(line, font, subset) * em / 1000).ToArray();
                Width = Widths.Max();
                Height = Pitch * lines.Length;
                (double left, double down) = Label.BoxCorner(alignment, Width, Height, offsetAcross, offsetUp);
                Left = left;
                Top = -down;
                double across = Label.BoxOffset(alignment).Across;
                Starts = Widths.Select(width => left + (Width - width) * -across).ToArray();
            }

            private static double Advance(string line, TrueTypeFont font, FontSubset subset)
            {
                double width = 0;
                for (int i = 0; i < line.Length; i++)
                {
                    int point = char.IsSurrogatePair(line, i) ? char.ConvertToUtf32(line[i], line[++i]) : line[i];
                    if (subset == null)
                        width += Math.Round(font.Advance(font.GlyphOf(point)) * 1000.0 / font.UnitsPerEm, MidpointRounding.AwayFromZero);
                    else if (subset.GlyphOf.TryGetValue(point, out int glyph)) width += subset.Width(glyph);
                }
                return width;
            }
        }
    }
}
