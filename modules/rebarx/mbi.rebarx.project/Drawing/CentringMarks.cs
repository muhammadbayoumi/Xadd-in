using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The frame's centring marks at the sheet's top and bottom (<see cref="SheetFrame"/>), which stand in its middle and reach into
    /// the drawing area: how far drawings move sideways so that no word stands on either, where a mark reads as a 1 (#1864, #1875, #2082).
    /// </summary>
    internal static class CentringMarks
    {
        /// <summary>The clear paper between a word and a mark, mm: the session's own (#1864).</summary>
        internal const double ClearMm = 1;

        /// <summary>
        /// The smallest move, mm of paper to the right, that takes every level word of the views off both marks: 0 where none is
        /// needed, and where none within the limits does it.
        /// </summary>
        /// <param name="views">The views that move together.</param>
        /// <param name="left">How far they may move left, mm.</param>
        /// <param name="right">How far they may move right, mm.</param>
        internal static double Move(IEnumerable<Viewport> views, double left, double right) => Move(views.SelectMany(Words), left, right);

        /// <summary><see cref="Move(IEnumerable{Viewport}, double, double)"/> of the words' boxes on paper.</summary>
        internal static double Move(IEnumerable<Bounds> words, double left, double right)
        {
            const double slack = 1e-9;
            double mark = RebarXSheet2.Size.Width / 2, reach = SheetFrame.CentringMarkReachMm + ClearMm;
            Bounds inside = RebarXSheet2.Inside;
            // Each word at a mark's height closes the moves that put it on the mark.
            var closed = words.Where(w => w.MinY < inside.MinY + reach || w.MaxY > inside.MaxY - reach)
                              .Select(w => (From: mark - ClearMm - w.MaxX, To: mark + ClearMm - w.MinX)).ToList();
            bool Free(double move) => move >= -left - slack && move <= right + slack
                                      && closed.All(c => move <= c.From + slack || move >= c.To - slack);
            return closed.SelectMany(c => new[] { c.From, c.To }).Concat(new[] { 0.0 }).Where(Free).OrderBy(Math.Abs).FirstOrDefault();
        }

        // A text's width at most, in ems a character: a capital is wider than the digits and small letters the sheets' estimate is
        // made for (DetailParts.Width), so that «SECTION W–W» and «Ø1100» are not taken for narrower than Segoe UI draws them.
        private const double CapitalEms = 0.75, OtherEms = 0.55;

        /// <summary>The box of each level word on paper, a dimension's included, from its first line's capitals to under its last line.</summary>
        internal static IEnumerable<Bounds> Words(Viewport view)
        {
            foreach (Primitive drawn in view.Scene.Layers.SelectMany(l => l.Primitives))
            {
                IEnumerable<Primitive> parts = drawn is Dimension line ? line.Parts(view.Transform.View)
                    : drawn is ArcDimension arc ? arc.Parts(view.Transform.View) : new[] { drawn };
                foreach (Label label in parts.OfType<Label>().Where(l => l.Angle == 0 && l.Unit == SizeUnit.Paper))
                {
                    string[] lines = label.Text.Split('\n');
                    double width = lines.Max(l => l.Sum(c => char.IsUpper(c) ? CapitalEms : OtherEms)) * label.Em;
                    double height = lines.Length * (Label.AscentPerEm + Label.DescentPerEm) * label.Em;
                    (double across, double down) = label.BoxCorner(width, height, 1);
                    Point2 at = view.Transform.ToPaper(label.Anchor);
                    double x = at.X + across, top = at.Y - down;
                    yield return new Bounds(x, top - height, x + width, top - (Label.AscentPerEm * label.Em - label.Size));
                }
            }
        }
    }
}
