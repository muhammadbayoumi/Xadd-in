using System;
using System.Drawing;
using System.Linq;

namespace mbi.platform.drawing.pdf
{
    /// <summary>Optional bold face for a drawing. Pass a null font to observe fallback on a machine without it.</summary>
    public sealed class BoldFace
    {
        /// <summary>For joined PDFs supply the subset of the bold text across all pages.</summary>
        public BoldFace(TrueTypeFont font, FontSubset subset = null)
        {
            Font = font;
            Subset = subset;
        }

        internal TrueTypeFont Font { get; }

        /// <summary>The shared PDF subset, if supplied.</summary>
        public FontSubset Subset { get; }

        /// <summary>Whether a bold request has used regular text since this value was created.</summary>
        public bool UsedFallback { get; private set; }

        internal TrueTypeFont Resolve()
        {
            if (Font == null) UsedFallback = true;
            return Font;
        }

        internal static double Scale(TrueTypeFont face)
            => face == null || face.CapHeight <= 0 ? 1 : Label.CapHeightPerEm * face.UnitsPerEm / face.CapHeight;
    }

    /// <summary>Measures labels with the advances and line spacing used to print them.</summary>
    public static class FontMeasure
    {
        /// <summary>
        /// A label's enclosing rectangle in paper millimetres, including offsets and rotation, without its halo.
        /// For clearance checks on capitals alone, fromCapitals omits the space above the first line's capitals.
        /// </summary>
        public static Bounds OnPaper(Label label, PaperTransform paper, TrueTypeFont font, bool fromCapitals = false, BoldFace bold = null)
        {
            if (label == null) throw new ArgumentNullException(nameof(label));
            if (paper == null) throw new ArgumentNullException(nameof(paper));
            if (font == null) throw new ArgumentNullException(nameof(font));
            var face = label.Bold ? bold?.Resolve() : null;
            double unit = paper.PaperLength(1, label.Unit);
            var box = new Layout(Lines(label.Text, out _), face ?? font, null, paper.PaperLength(label.Em * BoldFace.Scale(face), label.Unit), label.Alignment,
                                 label.OffsetAcross * unit, label.OffsetUp * unit);
            double top = fromCapitals ? box.Top - box.Up + paper.PaperLength(label.Size, label.Unit) : box.Top;
            double foot = box.Top - box.Height, right = box.Left + box.Width;
            var local = At(paper.ToPaper(label.Anchor), paper.ToPaperAngle(label.Angle));
            return Bounds.Of(new[] { local(box.Left, top), local(right, top), local(box.Left, foot), local(right, foot) });
        }

        /// <summary>Gives the measure for fitting scenes drawn in this font.</summary>
        public static TextMeasure Of(TrueTypeFont font, BoldFace bold = null)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            return (label, em) =>
            {
                var face = label.Bold ? bold?.Resolve() : null;
                var box = new Layout(Lines(label.Text, out _), face ?? font, null, em * BoldFace.Scale(face), label.Alignment, 0, 0);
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
