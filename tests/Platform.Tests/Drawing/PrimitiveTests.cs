using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>The scene's primitives (design-shell.md 8.1): what each keeps, what it refuses, and its bounds.</summary>
    public class PrimitiveTests
    {
        private static readonly EntityRef Pile = new EntityRef("pile", "P-01");
        private static readonly StrokeStyle Line = new StrokeStyle("drawing.structure", LineKind.Solid, 0.35, SizeUnit.Paper);

        private static Point2 P(double x, double y) => new Point2(x, y);

        [Fact]
        public void A_module_cannot_add_a_kind_of_primitive_every_renderer_would_not_know()
        {
            ConstructorInfo[] constructors = typeof(Primitive).GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            Assert.NotEmpty(constructors);
            Assert.All(constructors, c => Assert.True(c.IsAssembly, c + " is reachable from outside mbi.platform."));
            var kinds = typeof(Primitive).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Primitive))).ToList();
            Assert.All(kinds, kind => Assert.True(kind.IsSealed, kind.Name + " is not sealed."));
        }

        [Fact]
        public void A_stroke_keeps_its_role_kind_width_and_unit()
        {
            var stroke = new StrokeStyle("drawing.alignment", LineKind.DashDot, 1.5, SizeUnit.Device);

            Assert.Equal("drawing.alignment", stroke.Role);
            Assert.Equal(LineKind.DashDot, stroke.Kind);
            Assert.Equal(1.5, stroke.Width);
            Assert.Equal(SizeUnit.Device, stroke.Unit);
            Assert.False(stroke.IsEmpty);
            Assert.True(default(StrokeStyle).IsEmpty);
        }

        [Fact]
        public void A_stroke_refuses_a_blank_role_a_width_not_over_zero_and_an_undefined_kind_or_unit()
        {
            Assert.Throws<ArgumentException>(() => new StrokeStyle(" ", LineKind.Solid, 1, SizeUnit.Device));
            Assert.Throws<ArgumentException>(() => new StrokeStyle(null, LineKind.Solid, 1, SizeUnit.Device));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StrokeStyle("r", LineKind.Solid, 0, SizeUnit.Device));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StrokeStyle("r", LineKind.Solid, -1, SizeUnit.Device));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StrokeStyle("r", LineKind.Solid, double.NaN, SizeUnit.Device));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StrokeStyle("r", (LineKind)7, 1, SizeUnit.Device));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StrokeStyle("r", LineKind.Solid, 1, (SizeUnit)(-1)));
        }

        [Fact]
        public void A_polyline_keeps_a_copy_of_its_points_and_lies_in_their_rectangle()
        {
            var points = new List<Point2> { P(0, 0), P(4, 1), P(2, -3) };

            var line = new Polyline(Pile, points, closed: true, Line);
            points[0] = P(100, 100);

            Assert.Equal(new[] { P(0, 0), P(4, 1), P(2, -3) }, line.Points);
            Assert.True(line.Closed);
            Assert.Equal(Line.Role, line.Stroke.Role);
            Assert.Equal(Pile, line.Entity);
            Assert.Equal(new Bounds(0, -3, 4, 1), line.Bounds);
            Assert.Throws<NotSupportedException>(() => ((IList<Point2>)line.Points)[0] = P(9, 9));
        }

        [Fact]
        public void A_polyline_needs_two_points_and_a_stroke()
        {
            Assert.Throws<ArgumentNullException>(() => new Polyline(Pile, null, false, Line));
            Assert.Throws<ArgumentException>(() => new Polyline(Pile, new[] { P(0, 0) }, false, Line));
            Assert.Throws<ArgumentException>(() => new Polyline(Pile, new[] { P(0, 0), P(1, 1) }, false, default(StrokeStyle)));
        }

        [Fact]
        public void A_polygon_keeps_its_loops_and_its_rectangle_holds_every_loop()
        {
            var outer = new List<Point2> { P(0, 0), P(10, 0), P(10, 6), P(0, 6) };
            var hole = new List<Point2> { P(2, 2), P(4, 2), P(4, 4) };
            var straying = new List<Point2> { P(12, 1), P(13, 1), P(13, 2) };

            var area = new Polygon(Pile, outer, new IReadOnlyList<Point2>[] { hole, straying }, "drawing.concrete", Line);
            outer.Clear();
            hole.Clear();

            Assert.Equal(4, area.Outer.Count);
            Assert.Equal(2, area.Holes.Count);
            Assert.Equal(3, area.Holes[0].Count);
            Assert.Equal("drawing.concrete", area.FillRole);
            Assert.True(area.Stroke.HasValue);
            // A loop outside the outer one still draws, by the even-odd rule, so the rectangle holds it.
            Assert.Equal(new Bounds(0, 0, 13, 6), area.Bounds);
        }

        [Fact]
        public void A_polygon_may_have_no_holes_and_a_fill_or_a_stroke_alone_but_not_neither()
        {
            IReadOnlyList<Point2> square = new[] { P(0, 0), P(1, 0), P(1, 1), P(0, 1) };

            Assert.Empty(new Polygon(Pile, square, null, "drawing.concrete", null).Holes);
            Assert.Null(new Polygon(Pile, square, new IReadOnlyList<Point2>[0], null, Line).FillRole);
            var neither = Assert.Throws<ArgumentException>(() => new Polygon(Pile, square, null, null, null));
            Assert.Equal("fillRole", neither.ParamName);
            Assert.Throws<ArgumentException>(() => new Polygon(Pile, square, null, " ", null));
            Assert.Throws<ArgumentException>(() => new Polygon(Pile, square, null, null, default(StrokeStyle)));
        }

        [Fact]
        public void A_polygon_needs_three_points_in_each_loop()
        {
            IReadOnlyList<Point2> square = new[] { P(0, 0), P(1, 0), P(1, 1), P(0, 1) };

            Assert.Throws<ArgumentException>(() => new Polygon(Pile, new[] { P(0, 0), P(1, 1) }, null, "r", null));
            Assert.Throws<ArgumentNullException>(() => new Polygon(Pile, null, null, "r", null));
            var hole = Assert.Throws<ArgumentException>(() => new Polygon(Pile, square, new IReadOnlyList<Point2>[] { square, new[] { P(0, 0), P(1, 1) } }, "r", null));
            Assert.Equal("holes[1]", hole.ParamName);
            Assert.Throws<ArgumentNullException>(() => new Polygon(Pile, square, new IReadOnlyList<Point2>[] { null }, "r", null));
        }

        // An arc's rectangle is its two ends and the quadrant points it passes: centre (10, 20), radius 2. The scene
        // picture "arcs" draws the same cases (ScenePictureTests).
        public static TheoryData<double, double, double, double, double, double> ArcCases =>
            new TheoryData<double, double, double, double, double, double>
            {
                { 0, 90, 10, 20, 12, 22 },                // the first quadrant
                { 45, 90, 8.585786437626905, 21.414213562373096, 11.414213562373096, 22 },     // over the top
                { -45, 90, 11.414213562373096, 18.585786437626905, 12, 21.414213562373096 },   // across angle 0
                { 315, 90, 11.414213562373096, 18.585786437626905, 12, 21.414213562373096 },   // the same, started past a turn
                { 90, -90, 10, 20, 12, 22 },              // the first quadrant, clockwise
                { 10, 10, 11.879385241571818, 20.34729635533386, 11.969615506024416, 20.684040286651337 },  // no quadrant point
                { 0, 360, 8, 18, 12, 22 },                // a full turn
                { 30, -360, 8, 18, 12, 22 },              // a full turn, clockwise
                { 0, 270, 8, 18, 12, 22 },                // three quarters, its ends on two quadrant points
            };

        // More cases, kept out of ArcCases so that the picture still draws its nine: a quadrant point strictly inside
        // the sweep, a start past a full turn, and a half drawn clockwise.
        public static TheoryData<double, double, double, double, double, double> MoreArcCases =>
            new TheoryData<double, double, double, double, double, double>
            {
                { 180, 180, 8, 18, 12, 20 },              // the lower half, through the bottom point
                { 405, 90, 8.585786437626905, 21.414213562373096, 11.414213562373096, 22 },    // over the top, started past a turn
                { 270, -180, 8, 18, 10, 22 },             // the left half, clockwise
            };

        [Theory]
        [MemberData(nameof(ArcCases))]
        [MemberData(nameof(MoreArcCases))]
        public void An_arc_lies_in_the_rectangle_of_its_ends_and_the_quadrant_points_it_passes(
            double startDegrees, double sweepDegrees, double minX, double minY, double maxX, double maxY)
        {
            var arc = new Arc(Pile, P(10, 20), 2, Radians(startDegrees), Radians(sweepDegrees), Line);

            AssertBounds(new Bounds(minX, minY, maxX, maxY), arc.Bounds, 1e-12);
            Assert.Equal(Radians(sweepDegrees), arc.SweepAngle);
            Assert.Equal(2, arc.Radius);
        }

        [Fact]
        public void An_arc_needs_a_radius_finite_angles_and_a_sweep_of_at_most_a_full_turn_either_way()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Arc(Pile, P(0, 0), 0, 0, 1, Line));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Arc(Pile, P(0, 0), 1, 0, 0, Line));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Arc(Pile, P(0, 0), 1, 0, 2 * Math.PI * (1 + 2e-9), Line));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Arc(Pile, P(0, 0), 1, 0, -2 * Math.PI * (1 + 2e-9), Line));
            Assert.Equal("startAngle", Assert.Throws<ArgumentOutOfRangeException>(() => new Arc(Pile, P(0, 0), 1, double.NaN, 1, Line)).ParamName);
            Assert.Equal("startAngle", Assert.Throws<ArgumentOutOfRangeException>(() => new Arc(Pile, P(0, 0), 1, double.NaN, 2 * Math.PI, Line)).ParamName);
            Assert.Equal("sweepAngle", Assert.Throws<ArgumentOutOfRangeException>(() => new Arc(Pile, P(0, 0), 1, 0, double.NaN, Line)).ParamName);
            Assert.Equal("sweepAngle", Assert.Throws<ArgumentOutOfRangeException>(() => new Arc(Pile, P(0, 0), 1, 0, double.PositiveInfinity, Line)).ParamName);
            Assert.Throws<ArgumentException>(() => new Arc(Pile, P(0, 0), 1, 0, 1, default(StrokeStyle)));
            Assert.Equal(new Bounds(-1, -1, 1, 1), new Arc(Pile, P(0, 0), 1, 0, -2 * Math.PI, Line).Bounds);
        }

        [Theory]
        [InlineData(13)]
        [InlineData(26)]
        [InlineData(47)]
        public void An_arc_keeps_a_full_turn_computed_as_a_length_over_its_radius_as_a_full_turn(double radius)
        {
            double sweep = 2 * Math.PI * radius / radius;
            Assert.True(sweep > 2 * Math.PI, "The computed turn lands past 2π, or the case tests nothing.");

            var forward = new Arc(Pile, P(0, 0), radius, 0, sweep, Line);
            var back = new Arc(Pile, P(0, 0), radius, 0, -sweep, Line);

            Assert.Equal(2 * Math.PI, forward.SweepAngle);
            Assert.Equal(-2 * Math.PI, back.SweepAngle);
            Assert.Equal(new Bounds(-radius, -radius, radius, radius), forward.Bounds);
            Assert.Equal(new Bounds(-radius, -radius, radius, radius), back.Bounds);
        }

        [Fact]
        public void An_arc_takes_a_sweep_a_relative_billionth_past_a_full_turn_as_the_full_turn()
        {
            Assert.Equal(2 * Math.PI, new Arc(Pile, P(0, 0), 1, 0, 2 * Math.PI * (1 + 1e-9), Line).SweepAngle);
            Assert.Equal(-2 * Math.PI, new Arc(Pile, P(0, 0), 1, 0, -2 * Math.PI * (1 + 1e-9), Line).SweepAngle);
            Assert.Equal(1.5, new Arc(Pile, P(0, 0), 1, 0, 1.5, Line).SweepAngle);
        }

        [Theory]
        [InlineData(SizeUnit.Device)]
        [InlineData(SizeUnit.Paper)]
        [InlineData(SizeUnit.World)]
        public void A_strokes_width_adds_nothing_to_its_shapes_bounds_in_any_unit(SizeUnit unit)
        {
            var stroke = new StrokeStyle("drawing.bar", LineKind.Solid, 0.5, unit);
            IReadOnlyList<Point2> corner = new[] { P(0, 0), P(10, 0), P(10, 4) };
            IReadOnlyList<Point2> square = new[] { P(0, 0), P(4, 0), P(4, 4), P(0, 4) };

            Assert.Equal(new Bounds(0, 0, 10, 4), new Polyline(Pile, corner, false, stroke).Bounds);
            Assert.Equal(new Bounds(0, 0, 4, 4), new Polygon(Pile, square, null, null, stroke).Bounds);
            Assert.Equal(new Bounds(0, 0, 4, 4), new Polygon(Pile, square, null, "drawing.concrete", stroke).Bounds);
            Assert.Equal(new Bounds(-1, -1, 1, 1), new Arc(Pile, P(0, 0), 1, 0, 2 * Math.PI, stroke).Bounds);
        }

        [Fact]
        public void A_marker_sized_in_the_world_lies_in_its_size_and_one_sized_on_screen_or_paper_at_its_point()
        {
            var bar = new Marker(new EntityRef("bar", "P1-02"), P(0.3, 0.2), MarkerKind.Dot, 0.025, SizeUnit.World, "drawing.bar");
            var mark = new Marker(default(EntityRef), P(5, 5), MarkerKind.Cross, 8, SizeUnit.Device, "drawing.annotation");

            AssertBounds(new Bounds(0.2875, 0.1875, 0.3125, 0.2125), bar.Bounds, 1e-15);
            Assert.Equal(Bounds.Of(P(5, 5)), mark.Bounds);
            Assert.Equal(Bounds.Of(P(5, 5)), new Marker(Pile, P(5, 5), MarkerKind.Ring, 3, SizeUnit.Paper, "r").Bounds);
            Assert.True(mark.Entity.IsEmpty);
            Assert.Equal(MarkerKind.Cross, mark.Kind);
            Assert.Equal(8, mark.Size);
            Assert.Equal(SizeUnit.Device, mark.Unit);
            Assert.Equal("drawing.annotation", mark.Role);
        }

        [Fact]
        public void A_marker_refuses_a_size_not_over_zero_a_blank_role_and_an_undefined_kind()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Marker(Pile, P(0, 0), MarkerKind.Dot, 0, SizeUnit.Device, "r"));
            Assert.Throws<ArgumentException>(() => new Marker(Pile, P(0, 0), MarkerKind.Dot, 1, SizeUnit.Device, ""));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Marker(Pile, P(0, 0), (MarkerKind)99, 1, SizeUnit.Device, "r"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Marker(Pile, P(0, 0), MarkerKind.Dot, 1, (SizeUnit)3, "r"));
        }

        [Fact]
        public void A_label_keeps_what_it_is_given()
        {
            var label = new Label(Pile, P(1, 2), "P-01", 2.5, SizeUnit.Paper, LabelAlignment.BottomCentre, Math.PI / 6, "drawing.annotation");

            Assert.Equal(P(1, 2), label.Anchor);
            Assert.Equal("P-01", label.Text);
            Assert.Equal(2.5, label.Size);
            Assert.Equal(SizeUnit.Paper, label.Unit);
            Assert.Equal(LabelAlignment.BottomCentre, label.Alignment);
            Assert.Equal(Math.PI / 6, label.Angle);
            Assert.Equal("drawing.annotation", label.Role);
            Assert.Equal(Bounds.Of(P(1, 2)), label.Bounds);
        }

        [Theory]
        [InlineData("20T25", 0.25, 1)]           // one line of 5 characters
        [InlineData("+10T25\nP1-02", 0.25, 2)]   // two lines, the longest of 6 characters
        [InlineData("P1\n+10T25", 0.25, 2)]      // two lines, the longest not the first
        public void A_label_sized_in_the_world_lies_in_a_box_no_glyph_can_leave(string text, double size, int lines)
        {
            var label = new Label(Pile, P(10, 10), text, size, SizeUnit.World, LabelAlignment.TopLeft, 1, "r");

            double longest = text.Split('\n').Max(l => l.Length);
            double em = size * 2048 / 1434;      // the size is the capitals' height (#1261)
            double reach = Math.Sqrt(Math.Pow(longest * 1.5 * em, 2) + Math.Pow(lines * 1.5 * em, 2));
            AssertBounds(Bounds.Of(P(10, 10)).Inflate(reach, reach), label.Bounds, 1e-12);
            // Wider than the text's real box at any alignment and angle: no glyph advances more than its height.
            Assert.True(label.Bounds.Width / 2 >= longest * em, "The box " + label.Bounds + " is narrower than the text.");
        }

        [Fact]
        public void A_label_refuses_blank_text_a_size_not_over_zero_and_an_angle_not_finite()
        {
            Assert.Throws<ArgumentException>(() => new Label(Pile, P(0, 0), "", 1, SizeUnit.Device, LabelAlignment.Centre, 0, "r"));
            Assert.Throws<ArgumentException>(() => new Label(Pile, P(0, 0), null, 1, SizeUnit.Device, LabelAlignment.Centre, 0, "r"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Label(Pile, P(0, 0), "a", 0, SizeUnit.Device, LabelAlignment.Centre, 0, "r"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Label(Pile, P(0, 0), "a", 1, SizeUnit.Device, LabelAlignment.Centre, double.NaN, "r"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Label(Pile, P(0, 0), "a", 1, SizeUnit.Device, (LabelAlignment)9, 0, "r"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Label(Pile, P(0, 0), "a", 1, (SizeUnit)3, LabelAlignment.Centre, 0, "r"));
            Assert.Throws<ArgumentException>(() => new Label(Pile, P(0, 0), "a", 1, SizeUnit.Device, LabelAlignment.Centre, 0, null));
        }

        [Fact]
        public void A_symbol_lies_at_its_anchor_and_keeps_its_size_in_device_independent_pixels()
        {
            var north = new Symbol(default(EntityRef), SymbolKind.NorthArrow, P(-3, 4), 24);

            Assert.Equal(SymbolKind.NorthArrow, north.Kind);
            Assert.Equal(P(-3, 4), north.Anchor);
            Assert.Equal(24, north.Size);
            Assert.Equal(Bounds.Of(P(-3, 4)), north.Bounds);
            Assert.Throws<ArgumentOutOfRangeException>(() => new Symbol(default(EntityRef), SymbolKind.ScaleBar, P(0, 0), 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Symbol(default(EntityRef), (SymbolKind)2, P(0, 0), 1));
        }

        internal static double Radians(double degrees) => degrees * Math.PI / 180;

        internal static void AssertBounds(Bounds expected, Bounds actual, double tolerance)
        {
            Assert.False(actual.IsEmpty, "The bounds are empty.");
            Assert.True(Math.Abs(expected.MinX - actual.MinX) <= tolerance
                        && Math.Abs(expected.MinY - actual.MinY) <= tolerance
                        && Math.Abs(expected.MaxX - actual.MaxX) <= tolerance
                        && Math.Abs(expected.MaxY - actual.MaxY) <= tolerance,
                        "Expected " + expected + ", got " + actual + ".");
        }
    }
}
