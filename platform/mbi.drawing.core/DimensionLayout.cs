using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Lays a dimension out as the parts the drawing core draws (#141 phase 2, D3): extension lines, the dimension
    /// line, two ticks, an optional leader and the text with a halo, standing beside the line on the side the module
    /// chooses (<see cref="DimensionTextSide"/>). An arc dimension is laid out the same way round its arc (#1328
    /// part a2): extension lines, the arc, two ticks and its text outside the arc. Lengths on the device are in
    /// device-independent pixels, taken from the additions page the owner approved
    /// (docs/platform/pages/2026-12-10-drawing-additions/build.py); the value is the module's text, never measured
    /// from the drawing.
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
        /// The shortest dimension, in metres, that the line or the arc of a dimension may be: on either axis for a line,
        /// and in length for an arc. A line's ticks take their direction from its length on the device, squared and
        /// rooted in double, and a length that underflows when squared leaves them none: the parts then hold points
        /// that are not numbers. At the least scale a view draws (<see cref="ViewTransform.LeastScale"/>), the square
        /// root of double.Epsilon metres is the least whose square is not 0. A length is held to this bound and not to
        /// its square's underflow, which is not one answer on every build.
        /// </summary>
        internal static readonly double LeastLength = Math.Sqrt(double.Epsilon) / ViewTransform.LeastScale;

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
        /// instead, over a leader unless that is the middle itself, and <paramref name="side"/> is not used. Given a
        /// <paramref name="lineBreak"/>, the line is two pieces and the text is centred between them.
        /// </summary>
        /// <remarks>
        /// It trusts what it is given: the <c>Dimension</c> primitive that calls it makes the checks. It takes the two
        /// points to differ and the view not to be null, and computes in double throughout, since
        /// <see cref="ViewTransform.ToDevice"/> returns floats.
        /// </remarks>
        internal static IReadOnlyList<Primitive> Parts(EntityRef entity, Point2 from, Point2 to, double offset,
                                                        string text, double size, SizeUnit unit, Point2? textAt,
                                                        DimensionTextSide side, string role, ViewTransform view, bool halo = true,
                                                        double lineBreak = 0, double textGap = 0, double textShift = 0, bool witnesses = true)
        {
            (Point2 A, Point2 B) ends = Ends(from, to, offset);
            Point2 a = ends.A, b = ends.B;

            var parts = new List<Primitive>(7);
            if (witnesses && offset != 0)
            {
                Polyline extension = Extension(view, entity, role, from, a);
                if (extension != null) parts.Add(extension);
                extension = Extension(view, entity, role, to, b);
                if (extension != null) parts.Add(extension);
            }

            // A tick runs along u + v: u is the dimension line's direction on the device, and v the same turned a
            // quarter turn anticlockwise on the screen, whose y axis runs down. So it rises to the right, as on the
            // additions page.
            (double X, double Y) d = ToDevice(view, b.X - a.X, b.Y - a.Y);
            double span = Math.Sqrt(d.X * d.X + d.Y * d.Y);
            double ux = d.X / span, uy = d.Y / span;
            double vx = uy, vy = -ux;
            if (lineBreak > 0)
            {
                // The line in two pieces, each up to the break: neither where the break is as long as the line.
                double piece = (span - view.PixelsOf(lineBreak, unit)) / 2;
                if (piece > 0)
                {
                    parts.Add(Line(entity, role, a, Moved(a, ToWorld(view, ux * piece, uy * piece)), LineWidthDip));
                    parts.Add(Line(entity, role, Moved(b, ToWorld(view, -ux * piece, -uy * piece)), b, LineWidthDip));
                }
            }
            else parts.Add(Line(entity, role, a, b, LineWidthDip));
            parts.Add(Tick(view, entity, role, a, ux, uy));
            parts.Add(Tick(view, entity, role, b, ux, uy));

            var mid = new Point2((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            if (textShift != 0)
            {
                double dx = b.X - a.X, dy = b.Y - a.Y;
                double factor = textShift / Math.Sqrt(dx * dx + dy * dy);
                mid = new Point2(mid.X + factor * dx, mid.Y + factor * dy);
            }
            if (textAt.HasValue)
            {
                // The text hangs level from where it is placed, over a leader from the middle of the line.
                Point2 placed = textAt.Value;
                if (placed != mid)
                {
                    // A leader that comes down on its text ends over the capitals, not through them (#2520): text that
                    // starts level with the line's middle, or above it, has no room for one.
                    double top = placed.Y + (view.PixelsOf(size * (1 + Label.DescentPerEm / Label.CapHeightPerEm), unit) + Px(view, Label.HaloDip)) / view.ScaleUp;
                    bool above = placed.Y >= mid.Y;
                    Point2 end = above ? placed : new Point2(mid.X + (placed.X - mid.X) * (mid.Y - top) / (mid.Y - placed.Y), top);
                    if (above || mid.Y > top) parts.Add(Line(entity, role, mid, end, LeaderWidthDip));
                }
                parts.Add(new Label(entity, placed, text, size, unit, LabelAlignment.BottomCentre, 0, role, halo));
            }
            else
            {
                // Along the line, turned by π where it would read upside down: left to right, or from below when the
                // line is vertical.
                (double angle, bool turned) = Upright(b.X - a.X, b.Y - a.Y);
                if (lineBreak > 0)
                {
                    parts.Add(new Label(entity, mid, text, size, unit, LabelAlignment.Centre, angle, role, halo));
                    return new ReadOnlyCollection<Primitive>(parts);
                }

                // Beside the line, so that no line passes over the text (#1328 part a1, decision 5): its anchor is the
                // line's middle moved Label.HaloDip on the device, measured there and taken back to the world as the
                // ticks are, so the gap keeps its size under an exaggeration. Up as the text reads is v, the line's
                // direction on the device turned a quarter turn anticlockwise on the screen; text turned by π reads the
                // other way, so up is -v for it. So "above" is over a horizontal line, and on a vertical line's left,
                // whose text reads from below. The box stands on its anchor, bottom centre there for text above the
                // line and top centre for text below it.
                bool below = side == DimensionTextSide.Below;
                double lift = (below ? -1 : 1) * (turned ? -1 : 1);
                double gap = Math.Max(Px(view, Label.HaloDip), view.PixelsOf(textGap, unit));
                (double X, double Y) stand = ToWorld(view, lift * vx * gap, lift * vy * gap);
                parts.Add(new Label(entity, Moved(mid, stand), text, size, unit,
                                    below ? LabelAlignment.TopCentre : LabelAlignment.BottomCentre, angle, role, halo));
            }

            return new ReadOnlyCollection<Primitive>(parts);
        }

        /// <summary>
        /// The parts of an arc dimension (#1328 part a2), in the order they are drawn: the extension line at each end
        /// of the measured arc, the dimension arc, a tick at each of its ends, and the text. The measured arc is
        /// <paramref name="radius"/> metres round <paramref name="centre"/>, from <paramref name="startAngle"/>
        /// turning <paramref name="sweepAngle"/> radians; the dimension arc has the same centre, angles and sweep, and
        /// a radius of <paramref name="radius"/> + <paramref name="offset"/>, so a positive offset puts it outside
        /// the measured arc. Each extension line runs out from the measured arc at its end angle to past the
        /// dimension arc, by the rule a straight dimension's takes (<see cref="Extension"/>), and neither is laid out
        /// when the offset is 0. A tick follows the straight rule through the arc's end, along the arc's tangent
        /// there, pointing the way the sweep turns. The text stands outside the dimension arc at its middle, a halo's
        /// band (<see cref="Label.HaloDip"/>) off it on the device, laid along the tangent there and turned to read;
        /// as the text reads, outward is its up or its down, and its box stands on its anchor from that side.
        /// </summary>
        /// <remarks>
        /// It trusts what it is given: the <c>ArcDimension</c> primitive that calls it makes the checks. It takes the
        /// sweep not to be 0 and the view not to be null, and computes in double throughout, as <see cref="Parts"/> does.
        /// </remarks>
        internal static IReadOnlyList<Primitive> ArcParts(EntityRef entity, Point2 centre, double radius, double startAngle,
                                                          double sweepAngle, double offset, string text, double size,
                                                          SizeUnit unit, string role, ViewTransform view)
        {
            double reach = radius + offset, endAngle = startAngle + sweepAngle;
            Point2 start = Arc.PointAt(centre, radius, startAngle), end = Arc.PointAt(centre, radius, endAngle);
            Point2 a = Arc.PointAt(centre, reach, startAngle), b = Arc.PointAt(centre, reach, endAngle);

            var parts = new List<Primitive>(6);
            if (offset != 0)
            {
                Polyline extension = Extension(view, entity, role, start, a);
                if (extension != null) parts.Add(extension);
                extension = Extension(view, entity, role, end, b);
                if (extension != null) parts.Add(extension);
            }

            parts.Add(new Arc(entity, centre, reach, startAngle, sweepAngle, new StrokeStyle(role, LineKind.Solid, LineWidthDip, SizeUnit.Device)));

            // A tick follows the straight rule through each end of the arc, along u + v there: u is the arc's unit
            // tangent on the device at that end, pointing the way the sweep turns, counter-clockwise for a positive
            // sweep and clockwise for a negative one.
            double way = Math.Sign(sweepAngle);
            (double X, double Y) first = Tangent(view, way, startAngle), last = Tangent(view, way, endAngle);
            parts.Add(Tick(view, entity, role, a, first.X, first.Y));
            parts.Add(Tick(view, entity, role, b, last.X, last.Y));

            // The text stands outside the arc at its middle. Its anchor is the middle of the arc moved Label.HaloDip on
            // the device along the direction out from the centre, measured there and taken back to the world as the
            // ticks are, so the gap keeps its size under an exaggeration. Its angle is the tangent's there, that way
            // too, turned by π where it would read upside down, by the sign rule of a straight dimension's text.
            double middle = startAngle + sweepAngle / 2;
            Point2 mid = Arc.PointAt(centre, reach, middle);
            (double X, double Y) outward = ToDevice(view, Math.Cos(middle), Math.Sin(middle));
            double span = Math.Sqrt(outward.X * outward.X + outward.Y * outward.Y);
            double halo = Px(view, Label.HaloDip);
            Point2 anchor = Moved(mid, ToWorld(view, outward.X / span * halo, outward.Y / span * halo));

            double angle = Upright(-way * Math.Sin(middle), way * Math.Cos(middle)).Angle;

            // As the text reads, up is (-sin a, cos a). Across its reading the arc turns one way or the other: outward
            // is up as it reads, and the box's bottom centre stands on the anchor, or it is down, and its top centre
            // does. Either way the text lies outside the arc, which curves away from it (#1328 part a2).
            bool outwardIsUp = Math.Cos(middle) * -Math.Sin(angle) + Math.Sin(middle) * Math.Cos(angle) > 0;
            parts.Add(new Label(entity, anchor, text, size, unit,
                                outwardIsUp ? LabelAlignment.BottomCentre : LabelAlignment.TopCentre, angle, role, true));

            return new ReadOnlyCollection<Primitive>(parts);
        }

        // Differences go to the device and back in double, the device's y axis running down.
        private static double Px(ViewTransform view, double dip) => dip * view.Dpi / 96;

        private static (double X, double Y) ToDevice(ViewTransform view, double across, double up)
            => (across * view.Scale, -up * view.ScaleUp);

        private static (double X, double Y) ToWorld(ViewTransform view, double across, double up)
            => (across / view.Scale, -up / view.ScaleUp);

        private static Point2 Moved(Point2 point, (double X, double Y) by) => new Point2(point.X + by.X, point.Y + by.Y);

        private static Polyline Line(EntityRef entity, string role, Point2 start, Point2 end, double width)
            => new Polyline(entity, new[] { start, end }, false, new StrokeStyle(role, LineKind.Solid, width, SizeUnit.Device));

        // The extension line from the object at `at` to past `end` on the dimension's line or arc. Its length is
        // measured on the device and it is turned back along itself, so it stays square to the dimension in the scene
        // under an exaggeration. Null when it is no longer than its gap.
        private static Polyline Extension(ViewTransform view, EntityRef entity, string role, Point2 at, Point2 end)
        {
            (double X, double Y) e = ToDevice(view, end.X - at.X, end.Y - at.Y);
            double m = Math.Sqrt(e.X * e.X + e.Y * e.Y);
            if (m <= Px(view, GapDip)) return null;
            double ex = e.X / m, ey = e.Y / m;
            return Line(entity, role, Moved(at, ToWorld(view, ex * Px(view, GapDip), ey * Px(view, GapDip))),
                        Moved(end, ToWorld(view, ex * Px(view, OvershootDip), ey * Px(view, OvershootDip))), LineWidthDip);
        }

        // A tick through `at`, a point of the dimension's line or arc: 4 DIP each way along u + v from it, where u is
        // the line's unit direction on the device and v the same turned a quarter turn anticlockwise on the screen,
        // whose y axis runs down. So it rises to the right, as on the additions page.
        private static Polyline Tick(ViewTransform view, EntityRef entity, string role, Point2 at, double ux, double uy)
        {
            double vx = uy, vy = -ux;
            var tick = ToWorld(view, (ux + vx) * Px(view, TickDip), (uy + vy) * Px(view, TickDip));
            return Line(entity, role, Moved(at, (-tick.X, -tick.Y)), Moved(at, tick), TickWidthDip);
        }

        // The arc's unit tangent on the device at `angle`, pointing the way `way` turns, +1 or -1: in the scene that
        // is (-sin, cos) or its opposite, and on the device it is the same turned by the view, as a line's direction is.
        private static (double X, double Y) Tangent(ViewTransform view, double way, double angle)
        {
            (double X, double Y) t = ToDevice(view, -way * Math.Sin(angle), way * Math.Cos(angle));
            double span = Math.Sqrt(t.X * t.X + t.Y * t.Y);
            return (t.X / span, t.Y / span);
        }

        // The angle a text laid along a direction takes to read: left to right, or from below where the direction is
        // vertical; and whether it was turned by π, where it would read upside down. Whether to turn is read off the
        // direction's signs, which are exact, and not off the angle against π/2: a 32-bit Release build keeps atan2's
        // result for a direction straight up a hair over the double π/2, which turned its text to read from above. The
        // turned angle is the reversed direction's own atan2, not atan2 ± π: on that build the sum is taken in the wider
        // register, and a line given right to left read a hair off 0 (#1338 gate, round 2, CI's x86 leg).
        private static (double Angle, bool Turned) Upright(double run, double rise)
        {
            bool turned = run < 0 || run == 0 && rise < 0;
            return (turned ? Math.Atan2(-rise, -run) : Math.Atan2(rise, run), turned);
        }
    }
}
