using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Lays a dimension out as the parts the drawing core draws (#141 phase 2, D3): extension lines, the dimension
    /// line, two ticks, an optional leader and the text with a halo, standing beside the line on the side the module
    /// chooses (<see cref="DimensionTextSide"/>). Lengths on the device are in device-independent pixels, taken from
    /// the additions page the owner approved (docs/platform/pages/2026-12-10-drawing-additions/build.py); the value is
    /// the module's text, never measured from the drawing.
    /// </summary>
    internal static class DimensionLayout
    {
        /// <summary>
        /// How far from the object an extension line starts: the page starts it 2 px off the pile's edge.
        /// </summary>
        internal const double GapDip = 2;

        /// <summary>How far past the dimension line an extension line runs: the page's `x + 6`.</summary>
        internal const double OvershootDip = 6;

        /// <summary>
        /// How far a tick reaches along each axis of the dimension line, both ways from its end: the page's ±4.
        /// </summary>
        internal const double TickDip = 4;

        /// <summary>The extension and dimension lines' width: the page's `.ext` and `.dim`.</summary>
        internal const double LineWidthDip = 1;

        /// <summary>A tick's width: the page's `.dtick`.</summary>
        internal const double TickWidthDip = 1.6;

        /// <summary>A leader's width: the page's `.ldr` is 0.8, and the renderer draws no line under 1 DIP.</summary>
        internal const double LeaderWidthDip = 1;

        /// <summary>
        /// The dimension line's ends: from and to moved by offset along the unit normal to the left of from → to in the scene.
        /// It takes the two points to differ and the offset to be finite, as <see cref="Parts"/> does.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">An end has a coordinate that is not finite: the length of from → to underflows to 0, so the normal is none.</exception>
        internal static (Point2 A, Point2 B) Ends(Point2 from, Point2 to, double offset)
        {
            double dx = to.X - from.X, dy = to.Y - from.Y;
            double length = Math.Sqrt(dx * dx + dy * dy);
            double left = -dy / length, leftUp = dx / length;   // the unit normal to the left of from -> to
            return (new Point2(from.X + offset * left, from.Y + offset * leftUp),
                    new Point2(to.X + offset * left, to.Y + offset * leftUp));
        }

        /// <summary>
        /// The parts of a dimension, in the order they are drawn: the extension line at <paramref name="from"/>, the
        /// one at <paramref name="to"/>, the dimension line, the tick at each of its ends, a leader and the text. The
        /// dimension line joins the two points moved by <paramref name="offset"/> metres along the normal to the left
        /// of the line from <paramref name="from"/> to <paramref name="to"/>, so a positive offset puts it on that
        /// left. An extension line no longer than <see cref="GapDip"/> on the device is left out, and neither is laid
        /// out when the offset is 0. The text stands beside the middle of the line, a halo's band
        /// (<see cref="Label.HaloDip"/>) off it on the side <paramref name="side"/> names, up or down as the text
        /// reads, laid along the line and turned to read; given <paramref name="textAt"/>, it hangs level from there
        /// instead, over a leader unless that is the middle itself, and <paramref name="side"/> is not used.
        /// </summary>
        /// <remarks>
        /// It trusts what it is given: the <c>Dimension</c> primitive that calls it makes the checks. It takes the two
        /// points to differ and the view not to be null, and computes in double throughout, since
        /// <see cref="ViewTransform.ToDevice"/> returns floats.
        /// </remarks>
        internal static IReadOnlyList<Primitive> Parts(EntityRef entity, Point2 from, Point2 to, double offset,
                                                        string text, double size, SizeUnit unit, Point2? textAt,
                                                        DimensionTextSide side, string role, ViewTransform view)
        {
            // Differences go to the device and back in double, the device's y axis running down.
            double Px(double dip) => dip * view.Dpi / 96;
            (double X, double Y) ToDevice(double across, double up) => (across * view.Scale, -up * view.ScaleUp);
            (double X, double Y) ToWorld(double across, double up) => (across / view.Scale, -up / view.ScaleUp);
            Point2 Moved(Point2 point, (double X, double Y) by) => new Point2(point.X + by.X, point.Y + by.Y);
            Polyline Line(Point2 start, Point2 end, double width)
                => new Polyline(entity, new[] { start, end }, false,
                                new StrokeStyle(role, LineKind.Solid, width, SizeUnit.Device));

            // The extension line from the object at `at` to past `end` on the dimension line. Its length is measured
            // on the device and it is turned back along itself, so it stays square to the dimension in the scene
            // under an exaggeration. Null when it is no longer than its gap.
            Polyline Extension(Point2 at, Point2 end)
            {
                (double X, double Y) e = ToDevice(end.X - at.X, end.Y - at.Y);
                double m = Math.Sqrt(e.X * e.X + e.Y * e.Y);
                if (m <= Px(GapDip)) return null;
                double ex = e.X / m, ey = e.Y / m;
                return Line(Moved(at, ToWorld(ex * Px(GapDip), ey * Px(GapDip))),
                            Moved(end, ToWorld(ex * Px(OvershootDip), ey * Px(OvershootDip))), LineWidthDip);
            }

            (Point2 A, Point2 B) ends = Ends(from, to, offset);
            Point2 a = ends.A, b = ends.B;

            var parts = new List<Primitive>(7);
            if (offset != 0)
            {
                Polyline extension = Extension(from, a);
                if (extension != null) parts.Add(extension);
                extension = Extension(to, b);
                if (extension != null) parts.Add(extension);
            }

            parts.Add(Line(a, b, LineWidthDip));

            // A tick runs along u + v: u is the dimension line's direction on the device, and v the same turned a
            // quarter turn anticlockwise on the screen, whose y axis runs down. So it rises to the right, as on the
            // additions page.
            (double X, double Y) d = ToDevice(b.X - a.X, b.Y - a.Y);
            double span = Math.Sqrt(d.X * d.X + d.Y * d.Y);
            double ux = d.X / span, uy = d.Y / span;
            double vx = uy, vy = -ux;
            var tick = ToWorld((ux + vx) * Px(TickDip), (uy + vy) * Px(TickDip));
            parts.Add(Line(Moved(a, (-tick.X, -tick.Y)), Moved(a, tick), TickWidthDip));
            parts.Add(Line(Moved(b, (-tick.X, -tick.Y)), Moved(b, tick), TickWidthDip));

            var mid = new Point2((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            if (textAt.HasValue)
            {
                // The text hangs level from where it is placed, over a leader from the middle of the line.
                Point2 placed = textAt.Value;
                if (placed != mid) parts.Add(Line(mid, placed, LeaderWidthDip));
                parts.Add(new Label(entity, placed, text, size, unit, LabelAlignment.BottomCentre, 0, role, true));
            }
            else
            {
                // Along the line, turned by π where it would read upside down: left to right, or from below when the
                // line is vertical. Whether to turn is read off the direction's signs, which are exact, and not off
                // the angle against π/2: a 32-bit Release build keeps atan2's result for a line straight up a hair
                // over the double π/2, which turned its text to read from above.
                double run = b.X - a.X, rise = b.Y - a.Y;
                double angle = Math.Atan2(rise, run);
                bool turned = run < 0 || run == 0 && rise < 0;
                if (turned) angle += angle < 0 ? Math.PI : -Math.PI;

                // Beside the line, so that no line passes over the text (#1328 part a1, decision 5): its anchor is the
                // line's middle moved Label.HaloDip on the device, measured there and taken back to the world as the
                // ticks are, so the gap keeps its size under an exaggeration. Up as the text reads is v, the line's
                // direction on the device turned a quarter turn anticlockwise on the screen; text turned by π reads the
                // other way, so up is -v for it. So "above" is over a horizontal line, and on a vertical line's left,
                // whose text reads from below. The box stands on its anchor, bottom centre there for text above the
                // line and top centre for text below it.
                bool below = side == DimensionTextSide.Below;
                double lift = (below ? -1 : 1) * (turned ? -1 : 1);
                (double X, double Y) stand = ToWorld(lift * vx * Px(Label.HaloDip), lift * vy * Px(Label.HaloDip));
                parts.Add(new Label(entity, Moved(mid, stand), text, size, unit,
                                    below ? LabelAlignment.TopCentre : LabelAlignment.BottomCentre, angle, role, true));
            }

            return new ReadOnlyCollection<Primitive>(parts);
        }
    }
}
