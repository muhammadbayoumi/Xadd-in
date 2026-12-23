using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Hit-testing (design-shell.md 8.3): how far a point lies from what a shape of any kind draws
    /// (<see cref="HitTesting.Distance"/>), in device pixels, at grid coordinates and under exaggerations of 0.3, 1
    /// and 2. A size in metres keeps its shape under an exaggeration, drawn at the scale across (#141 part 2's
    /// decision 2), and a label is never squashed. Every distance expected here was worked out by hand.
    /// </summary>
    public class HitTestingTests
    {
        internal static readonly Point2 Grid = new Point2(2_700_100.125, 1_234_050.25);
        internal static readonly Size Screen = new Size(640, 480);

        /// <summary>2 device-independent pixels wide: 2 px at 96 DPI, so half its width is 1 px.</summary>
        private static readonly StrokeStyle Pen = new StrokeStyle("drawing.structure", LineKind.Solid, 2, SizeUnit.Device);

        [Fact]
        public void ScaleUp_is_the_scale_times_the_exaggeration()
        {
            Assert.Equal(100, new ViewTransform(50, 2, Grid, Screen, 96).ScaleUp);
            Assert.Equal(25, new ViewTransform(50, 0.5, Grid, Screen, 96).ScaleUp);
        }

        [Theory]
        [InlineData(0.3)]
        [InlineData(1)]
        [InlineData(2)]
        public void A_dot_is_measured_from_its_disc(double ve)
        {
            // 16 DIPs at 144 DPI: a disc 24 px across, so r = 12, at every exaggeration.
            var view = new ViewTransform(100_000, ve, Grid, Screen, 144);
            var dot = new Marker(new EntityRef("t", "dot"), Grid, MarkerKind.Dot, 16, SizeUnit.Device, "drawing.bar");

            Assert.Equal(0, Far(dot, view, 0, 0), 3);
            Assert.Equal(8, Far(dot, view, 20, 0), 3);
            Assert.Equal(8, Far(dot, view, 0, 20), 3);
            Assert.Equal(8, Far(dot, view, 0, -20), 3);
            Assert.Equal(8, Far(dot, view, 12, 16), 3);
            Assert.Equal(0, Far(dot, view, 5, 5), 3);
        }

        [Theory]
        [InlineData(0.3)]
        [InlineData(1)]
        [InlineData(2)]
        public void A_world_dot_keeps_its_shape_under_an_exaggeration(double ve)
        {
            // 0.6 m at 50 px a metre, drawn at the scale across: a disc 30 px wide, so r = 15, at every exaggeration.
            var view = new ViewTransform(50, ve, Grid, Screen, 96);
            var dot = new Marker(new EntityRef("t", "dot"), Grid, MarkerKind.Dot, 0.6, SizeUnit.World, "drawing.bar");

            Assert.Equal(5, Far(dot, view, 0, 20), 3);
            Assert.Equal(5, Far(dot, view, 20, 0), 3);
            Assert.Equal(0, Far(dot, view, 0, 15), 3);
        }

        [Fact]
        public void A_ring_is_measured_from_its_outline()
        {
            // 16 DIPs at 96 DPI, drawn 1 px wide: r = 8 and o = 0.5.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            var ring = new Marker(new EntityRef("t", "ring"), Grid, MarkerKind.Ring, 16, SizeUnit.Device, "drawing.bar");

            Assert.Equal(7.5, Far(ring, view, 0, 0), 3);
            Assert.Equal(0, Far(ring, view, 8, 0), 3);
            Assert.Equal(0, Far(ring, view, 0, 8.4), 3);
            Assert.Equal(11.5, Far(ring, view, 20, 0), 3);
            Assert.Equal(4.5, Far(ring, view, 0, -3), 3);
        }

        [Fact]
        public void A_cross_is_measured_from_its_arms()
        {
            // The ring's sizes: arms that reach 8 px from the centre, drawn 0.5 px about themselves.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            var cross = new Marker(new EntityRef("t", "cross"), Grid, MarkerKind.Cross, 16, SizeUnit.Device, "drawing.bar");

            Assert.Equal(2.5, Far(cross, view, 5, 3), 3);
            Assert.Equal(3.5, Far(cross, view, 12, 0), 3);
            Assert.Equal(4.5, Far(cross, view, 11, 4), 3);
            Assert.Equal(0, Far(cross, view, 0, -8.3), 3);
            Assert.Equal(5.5, Far(cross, view, 6, 6), 3);
        }

        [Theory]
        [InlineData(LabelAlignment.TopLeft, 4)]
        [InlineData(LabelAlignment.TopCentre, 4)]
        [InlineData(LabelAlignment.TopRight, 5)]
        [InlineData(LabelAlignment.MiddleLeft, 0)]
        [InlineData(LabelAlignment.Centre, 0)]
        [InlineData(LabelAlignment.MiddleRight, 3)]
        [InlineData(LabelAlignment.BottomLeft, 0)]
        [InlineData(LabelAlignment.BottomCentre, 0)]
        [InlineData(LabelAlignment.BottomRight, 3)]
        public void A_label_is_measured_from_its_box_at_each_alignment(LabelAlignment alignment, double expected)
        {
            // "AB" at 16 DIPs to the em and 96 DPI, one line: the test's box is W = 16 by H = 20, beside and under its alignment point.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 16 * Label.CapHeightPerEm, SizeUnit.Device, alignment, 0, "drawing.annotation");

            Assert.Equal(expected, Far(label, view, 3, 4), 3);
        }

        [Fact]
        public void A_turned_label_is_measured_in_its_own_direction()
        {
            // "AB" at 16 DIPs to the em, turned a quarter turn anticlockwise, its bottom left on the anchor: on the device the text
            // runs up from the anchor for W = 16, and its lines fall H = 20 to the left of it.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 16 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.BottomLeft, Math.PI / 2, "drawing.annotation");

            Assert.Equal(0, Far(label, view, 0, 10), 3);
            Assert.Equal(0, Far(label, view, -5, 0), 3);
            Assert.Equal(5, Far(label, view, 5, 0), 3);
            Assert.Equal(4, Far(label, view, 0, 20), 3);
        }

        [Fact]
        public void A_turned_label_follows_its_direction_on_the_device_under_an_exaggeration()
        {
            // "AB" at 16 DIPs to the em, turned π/4 anticlockwise, its bottom left on the anchor. At an exaggeration of 2 the
            // device steepens that to atan(2), and the box stays W = 16 by H = 20: the text runs up and to the right
            // along (1, 2), 2 px up for 1 px across. The first two points lie on its line, 10 px and 26 px from the
            // anchor; the third is 4 px back from the anchor along it.
            var view = new ViewTransform(100_000, 2, Grid, Screen, 96);
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 16 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.BottomLeft, Math.PI / 4, "drawing.annotation");

            Assert.Equal(0, Far(label, view, 10 / Math.Sqrt(5), 20 / Math.Sqrt(5)), 3);
            Assert.Equal(10, Far(label, view, 26 / Math.Sqrt(5), 52 / Math.Sqrt(5)), 3);
            Assert.Equal(4, Far(label, view, -4 / Math.Sqrt(5), -8 / Math.Sqrt(5)), 3);
        }

        [Fact]
        public void A_world_label_keeps_its_shape_under_an_exaggeration()
        {
            // 0.4 m to the em at 50 px a metre, drawn at the scale across: em = 20, so W = 20 and H = 25, at every exaggeration.
            var view = new ViewTransform(50, 0.3, Grid, Screen, 96);
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 0.4 * Label.CapHeightPerEm, SizeUnit.World, LabelAlignment.BottomLeft, 0, "drawing.annotation");
            double emGiven = 0;
            TextMeasure measure = (text, em) => { emGiven = em; return Box(text, em); };

            Assert.Equal(10, HitTesting.Distance(label, view, At(view, 30, 0), measure), 3);
            Assert.Equal(6, HitTesting.Distance(label, view, At(view, 10, 31), measure), 3);
            Assert.Equal(0, HitTesting.Distance(label, view, At(view, 10, 12), measure), 3);
            Assert.Equal(20, emGiven);
        }

        [Fact]
        public void A_label_measure_that_gives_no_size_is_refused()
        {
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 16 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.TopLeft, 0, "drawing.annotation");

            Assert.Contains("AB", Assert.Throws<InvalidOperationException>(() => HitTesting.Distance(label, view, Grid, (text, em) => new SizeF(-1, 20))).Message);
            Assert.Contains("AB", Assert.Throws<InvalidOperationException>(() => HitTesting.Distance(label, view, Grid, (text, em) => new SizeF(16, float.NaN))).Message);
            Assert.Contains("AB", Assert.Throws<InvalidOperationException>(() => HitTesting.Distance(label, view, Grid, (text, em) => new SizeF(float.PositiveInfinity, 20))).Message);
            Assert.Contains("AB", Assert.Throws<InvalidOperationException>(() => HitTesting.Distance(label, view, Grid, (text, em) => new SizeF(16, float.PositiveInfinity))).Message);
        }

        [Fact]
        public void A_symbol_is_measured_from_its_square()
        {
            // 24 DIPs at 144 DPI: drawn no further than 36 px from its anchor on each axis, so s = 36.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 144);
            var north = new Symbol(new EntityRef("t", "north"), SymbolKind.NorthArrow, Grid, 24);

            Assert.Equal(4, Far(north, view, 40, 0), 3);
            Assert.Equal(5, Far(north, view, 40, 39), 3);
            Assert.Equal(0, Far(north, view, 10, -20), 3);
            Assert.Equal(0, Far(north, view, 0, -36), 3);
        }

        [Theory]
        [InlineData(0.3)]
        [InlineData(1)]
        [InlineData(2)]
        public void A_polyline_is_measured_from_its_segments_less_half_its_width(double ve)
        {
            // The corner (0, 0), (40, 0), (40, 30) px, open, drawn 2 px wide: h = 1 at every exaggeration. (20, 5) is 5 px
            // off the first segment and (45, 15) 5 px off the second; (-3, 4) is 5 px from the first point and (50, 40) is
            // 10 times the square root of 2 px from the last. (20, 0.5) is half a pixel off a segment, so inside the pen,
            // and (20, 15) is 15 px from both.
            var view = new ViewTransform(100_000, ve, Grid, Screen, 96);

            Assert.Equal(4, Far(Corner(view, false), view, 20, 5), 3);
            Assert.Equal(4, Far(Corner(view, false), view, 45, 15), 3);
            Assert.Equal(4, Far(Corner(view, false), view, -3, 4), 3);
            Assert.Equal(13.142, Far(Corner(view, false), view, 50, 40), 3);
            Assert.Equal(0, Far(Corner(view, false), view, 20, 0.5), 3);
            Assert.Equal(14, Far(Corner(view, false), view, 20, 15), 3);
        }

        [Fact]
        public void A_closed_polyline_counts_its_closing_segment()
        {
            // The corner closed, so a third segment runs from (40, 30) back to (0, 0): it passes through (20, 15), and
            // (12, 15) is (40 * 15 - 30 * 12) / 50 = 4.8 px from it. Open, (12, 15) is 15 px from the first segment.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);

            Assert.Equal(0, Far(Corner(view, true), view, 20, 15), 3);
            Assert.Equal(3.8, Far(Corner(view, true), view, 12, 15), 3);
            Assert.Equal(14, Far(Corner(view, false), view, 12, 15), 3);
        }

        [Theory]
        [InlineData(0.3)]
        [InlineData(1)]
        [InlineData(2)]
        public void A_filled_polygon_is_zero_inside_and_its_holes_are_not(double ve)
        {
            // A square from (0, 0) to (40, 40) px with a hole from (10, 10) to (30, 30), filled and drawn 2 px wide. The
            // fill holds (5, 5) and (35, 20), so both are 0. It does not hold the hole: its walls are 10 px from its
            // centre (20, 20) and half a pixel from (20, 10.5). (50, 20) is 10 px outside the square. Each loop starts
            // at its lower left corner, so its closing edge is its left wall: (-5, 5) is 5 px outside the square's and
            // (15, 20) 5 px inside the hole's, so both are 4, and (5, 20) lies in the fill between the two, so 0.
            var view = new ViewTransform(100_000, ve, Grid, Screen, 96);
            var area = Square(view, "drawing.concrete", Pen);

            Assert.Equal(0, Far(area, view, 5, 5), 3);
            Assert.Equal(9, Far(area, view, 20, 20), 3);
            Assert.Equal(9, Far(area, view, 50, 20), 3);
            Assert.Equal(0, Far(area, view, 20, 10.5), 3);
            Assert.Equal(0, Far(area, view, 35, 20), 3);
            Assert.Equal(4, Far(area, view, -5, 5), 3);
            Assert.Equal(0, Far(area, view, 5, 20), 3);
            Assert.Equal(4, Far(area, view, 15, 20), 3);
        }

        [Fact]
        public void A_polygon_without_a_stroke_or_without_a_fill()
        {
            // The same square and hole at an exaggeration of 1: with a fill and no stroke nothing is taken off the 10 px
            // to a wall; with a stroke and no fill the inside is measured from the outer loop like the outside.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);

            Assert.Equal(10, Far(Square(view, "drawing.concrete", null), view, 50, 20), 3);
            Assert.Equal(10, Far(Square(view, "drawing.concrete", null), view, 20, 20), 3);
            Assert.Equal(4, Far(Square(view, null, Pen), view, 5, 5), 3);
            Assert.Equal(9, Far(Square(view, null, Pen), view, 20, 20), 3);
        }

        [Fact]
        public void An_arc_is_measured_from_its_curve()
        {
            // A quarter turn of 30 px, from the angle 0 to a right angle, its centre on Grid and drawn 2 px wide. Its
            // centre is a radius from the curve, and so 30 - 1; (40, 0) is 10 px from its start (30, 0); (21.2132,
            // 21.2132) is 30 times the square root of a half from the centre, so on the curve; (35.3553, 35.3553) is 50
            // times that, so 20 px outside it; (-30, 0) is 30 times the square root of 2 from its end (0, 30); and
            // (3000, 0) is 2970 px from its start, far outside any window a view would give a flattening.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            Arc arc = Quarter(view);

            Assert.InRange(Far(arc, view, 0, 0), 29 - 0.02, 29 + 0.02);
            Assert.InRange(Far(arc, view, 40, 0), 9 - 0.02, 9 + 0.02);
            Assert.InRange(Far(arc, view, 21.2132, 21.2132), 0 - 0.02, 0 + 0.02);
            Assert.InRange(Far(arc, view, 35.3553, 35.3553), 19 - 0.02, 19 + 0.02);
            Assert.InRange(Far(arc, view, -30, 0), 41.426 - 0.02, 41.426 + 0.02);
            Assert.InRange(Far(arc, view, 3000, 0), 2969 - 0.02, 2969 + 0.02);
        }

        [Fact]
        public void An_arc_is_flattened_about_the_point_not_its_start()
        {
            // A half turn of 30 px under its centre, from the angle π to 2π, with the point on the centre: every point of
            // the curve is 30 px from it, the start included, so the window, reaching 1 px past the start, takes the whole
            // arc in, and the answer is 29. Hung on the start (-30, 0) instead, the window would reach only 1 px right of
            // the centre: the quarter from 7π/4 to 2π would stay one chord, 30 times the cosine of π/8 = 27.716 px from
            // the centre, and the answer 26.716.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            var arc = new Arc(new EntityRef("t", "arc"), At(view, 0, 0), 30 / view.Scale, Math.PI, Math.PI, Pen);

            Assert.InRange(Far(arc, view, 0, 0), 29 - 0.02, 29 + 0.02);
        }

        [Theory]
        [InlineData(2, 0, 0, 29)]
        [InlineData(2, 0, 70, 9)]
        [InlineData(2, 40, 0, 9)]
        [InlineData(0.5, 0, 0, 14)]
        public void An_arc_is_drawn_exaggerated(double ve, double u, double v, double expected)
        {
            // The quarter turn, 30 px across and 30 * ve px up on the device: its start stays at (30, 0), and its end is
            // (0, 60) at an exaggeration of 2 and (0, 15) at 0.5.
            var view = new ViewTransform(100_000, ve, Grid, Screen, 96);

            Assert.InRange(Far(Quarter(view), view, u, v), expected - 0.02, expected + 0.02);
        }

        [Fact]
        public void An_arc_is_flattened_as_far_up_the_device_as_across()
        {
            // The quarter turn of 30 px hung under the centre, from 225 degrees, at an exaggeration of 0.5: on the device
            // it runs from (-21.2132, -10.6066) to (21.2132, -10.6066) through its lowest point (0, -15). The point
            // (0, -115) is 100 px below that point, so 99. The start is 106.5 px from the point, so the flattening's
            // window, which reaches 1 px past the start, takes the arc in. Inflated by the scale across alone, the window
            // would reach 53.8 px up the device and stop short of the arc: left as the one chord between its ends, 104.4
            // px over the point, the arc would answer 103.393.
            var view = new ViewTransform(100_000, 0.5, Grid, Screen, 96);
            var arc = new Arc(new EntityRef("t", "arc"), At(view, 0, 0), 30 / view.Scale, 5 * Math.PI / 4, Math.PI / 2, Pen);

            Assert.InRange(Far(arc, view, 0, -115), 99 - 0.02, 99 + 0.02);
        }

        [Theory]
        [InlineData(SizeUnit.Device, 0.3)]
        [InlineData(SizeUnit.Device, 1)]
        [InlineData(SizeUnit.Device, 2)]
        [InlineData(SizeUnit.Paper, 0.3)]
        [InlineData(SizeUnit.Paper, 1)]
        [InlineData(SizeUnit.Paper, 2)]
        [InlineData(SizeUnit.World, 0.3)]
        [InlineData(SizeUnit.World, 1)]
        [InlineData(SizeUnit.World, 2)]
        public void Distance_measures_every_kind_of_shape(SizeUnit unit, double ve)
        {
            var view = new ViewTransform(50, ve, Grid, Screen, 96);
            List<Type> kinds = typeof(Primitive).Assembly.GetTypes()
                .Where(t => t.IsSubclassOf(typeof(Primitive)) && !t.IsAbstract).OrderBy(t => t.Name).ToList();
            IReadOnlyList<Primitive> samples = KindSamples.All(unit, Grid);
            var point = new Point2(Grid.X + 0.5, Grid.Y + 0.5);

            Assert.Equal(kinds, samples.Select(sample => sample.GetType()).Distinct().OrderBy(t => t.Name).ToList());
            foreach (Primitive sample in samples)
            {
                double distance = HitTesting.Distance(sample, view, point, Box);

                Assert.True(!double.IsNaN(distance) && !double.IsInfinity(distance) && distance >= 0,
                            sample.GetType().Name + " in " + unit + " at " + ve + " gives " + distance + ".");
            }
        }

        [Fact]
        public void Distance_refuses_what_it_cannot_measure()
        {
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            var dot = new Marker(new EntityRef("t", "dot"), Grid, MarkerKind.Dot, 16, SizeUnit.Device, "drawing.bar");

            Assert.Equal("shape", Assert.Throws<ArgumentNullException>(() => HitTesting.Distance(null, view, Grid, Box)).ParamName);
            Assert.Equal("view", Assert.Throws<ArgumentNullException>(() => HitTesting.Distance(dot, null, Grid, Box)).ParamName);
            Assert.Equal("measure", Assert.Throws<ArgumentNullException>(() => HitTesting.Distance(dot, view, Grid, null)).ParamName);
            Assert.Equal("point", Assert.Throws<ArgumentOutOfRangeException>(() => HitTesting.Distance(dot, view, new Point2(2e9, 0), Box)).ParamName);
        }

        /// <summary>The point <paramref name="u"/> pixels across and <paramref name="v"/> pixels up from <see cref="Grid"/> in the view.</summary>
        internal static Point2 At(ViewTransform view, double u, double v)
            => new Point2(Grid.X + u / view.Scale, Grid.Y + v / view.ScaleUp);

        /// <summary>How far that point is from the shape, with the test's box should the shape be a label.</summary>
        private static double Far(Primitive shape, ViewTransform view, double u, double v)
            => HitTesting.Distance(shape, view, At(view, u, v), Box);

        /// <summary>The polyline through (0, 0), (40, 0) and (40, 30) px, drawn with <see cref="Pen"/>, open or closed.</summary>
        private static Polyline Corner(ViewTransform view, bool closed)
            => new Polyline(new EntityRef("t", "line"), new[] { At(view, 0, 0), At(view, 40, 0), At(view, 40, 30) }, closed, Pen);

        /// <summary>
        /// The area between a square from (0, 0) to (40, 40) px and a hole from (10, 10) to (30, 30), each loop from its
        /// lower left corner, filled with <paramref name="fill"/> and drawn with <paramref name="stroke"/>; either may be
        /// null.
        /// </summary>
        private static Polygon Square(ViewTransform view, string fill, StrokeStyle? stroke)
            => new Polygon(new EntityRef("t", "area"),
                           new[] { At(view, 0, 0), At(view, 40, 0), At(view, 40, 40), At(view, 0, 40) },
                           new IReadOnlyList<Point2>[] { new[] { At(view, 10, 10), At(view, 30, 10), At(view, 30, 30), At(view, 10, 30) } },
                           fill, stroke);

        /// <summary>A quarter turn of 30 px from the angle 0, its centre on <see cref="Grid"/>, drawn with <see cref="Pen"/>.</summary>
        private static Arc Quarter(ViewTransform view)
            => new Arc(new EntityRef("t", "arc"), At(view, 0, 0), 30 / view.Scale, 0, Math.PI / 2, Pen);

        /// <summary>
        /// The test's canvas: a label's box is half an em wide for each character of its longest line, and one and a
        /// quarter em tall for each of its lines.
        /// </summary>
        internal static SizeF Box(Label label, double em)
        {
            string[] lines = label.Text.Split('\n');
            return new SizeF((float)(0.5 * em * lines.Max(line => line.Length)), (float)(1.25 * em * lines.Length));
        }
    }
}
