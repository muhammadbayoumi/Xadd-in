using System;
using System.Collections.Generic;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The one stated range of what a scene takes (#338 item 6): coordinates and sizes up to 1e9, angles up to 1e6 rad,
    /// exaggerations within 1e6 of 1, each refused past its limit by name and taken at it.
    /// </summary>
    public class RangeTests
    {
        private const double Far = 1.000001e9;
        private static readonly StrokeStyle Line = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);

        private static Point2 P(double x, double y) => new Point2(x, y);

        [Fact]
        public void The_limits_are_the_documented_numbers()
        {
            Assert.Equal(1e9, Scene.MostCoordinate);
            Assert.Equal(1e9, Scene.MostSize);
            Assert.Equal(1e6, Scene.MostAngle);
            Assert.Equal(1e6, Scene.MostExaggeration);
        }

        public static IEnumerable<object[]> PastTheRange()
        {
            foreach (Point2 far in new[] { P(Far, 0), P(-Far, 0), P(0, Far), P(0, -Far) })
            {
                yield return new object[] { "points", (Action)(() => new Polyline(default(EntityRef), new[] { P(0, 0), far }, false, Line)) };
                yield return new object[] { "points", (Action)(() => new Polyline(default(EntityRef), new[] { far, P(0, 0) }, false, Line)) };
                yield return new object[] { "outer", (Action)(() => new Polygon(default(EntityRef), new[] { P(0, 0), P(1, 0), far }, null, "r", Line)) };
                yield return new object[] { "outer", (Action)(() => new Polygon(default(EntityRef), new[] { far, P(0, 0), P(1, 0) }, null, "r", Line)) };
                yield return new object[] { "holes[0]", (Action)(() => new Polygon(default(EntityRef), new[] { P(0, 0), P(9, 0), P(9, 9) }, new[] { new[] { P(1, 1), P(2, 1), far } }, "r", null)) };
                yield return new object[] { "holes[0]", (Action)(() => new Polygon(default(EntityRef), new[] { P(0, 0), P(9, 0), P(9, 9) }, new[] { new[] { far, P(1, 1), P(2, 1) } }, "r", null)) };
                yield return new object[] { "centre", (Action)(() => new Arc(default(EntityRef), far, 1, 0, 1, Line)) };
                yield return new object[] { "point", (Action)(() => new Marker(default(EntityRef), far, MarkerKind.Dot, 1, SizeUnit.Device, "r")) };
                yield return new object[] { "anchor", (Action)(() => new Label(default(EntityRef), far, "A", 1, SizeUnit.Device, LabelAlignment.Centre, 0, "r")) };
                yield return new object[] { "anchor", (Action)(() => new Symbol(default(EntityRef), SymbolKind.NorthArrow, far, 20)) };
                yield return new object[] { "localOrigin", (Action)(() => new Scene(far, new Layer[0], 1, "v")) };
            }

            yield return new object[] { "width", (Action)(() => new StrokeStyle("r", LineKind.Solid, Far, SizeUnit.Paper)) };
            yield return new object[] { "radius", (Action)(() => new Arc(default(EntityRef), P(0, 0), Far, 0, 1, Line)) };
            yield return new object[] { "size", (Action)(() => new Marker(default(EntityRef), P(0, 0), MarkerKind.Dot, Far, SizeUnit.World, "r")) };
            yield return new object[] { "size", (Action)(() => new Label(default(EntityRef), P(0, 0), "A", Far, SizeUnit.World, LabelAlignment.Centre, 0, "r")) };
            yield return new object[] { "size", (Action)(() => new Symbol(default(EntityRef), SymbolKind.ScaleBar, P(0, 0), Far)) };
            foreach (double angle in new[] { 1.000001e6, -1.000001e6 })
            {
                yield return new object[] { "startAngle", (Action)(() => new Arc(default(EntityRef), P(0, 0), 1, angle, 1, Line)) };
                yield return new object[] { "angle", (Action)(() => new Label(default(EntityRef), P(0, 0), "A", 1, SizeUnit.Device, LabelAlignment.Centre, angle, "r")) };
            }

            foreach (double exaggeration in new[] { 0.999999e-6, 1.000001e6 })
                yield return new object[] { "verticalExaggeration", (Action)(() => new Scene(P(0, 0), new Layer[0], exaggeration, "v")) };
        }

        [Theory]
        [MemberData(nameof(PastTheRange))]
        public void A_scene_refuses_a_number_past_its_range_naming_it(string name, Action act)
        {
            Assert.Equal(name, Assert.Throws<ArgumentOutOfRangeException>(act).ParamName);
        }

        [Fact]
        public void A_scene_takes_each_number_at_its_limit()
        {
            Point2 corner = P(-Scene.MostCoordinate, Scene.MostCoordinate);
            var shapes = new Primitive[]
            {
                new Polyline(default(EntityRef), new[] { corner, P(Scene.MostCoordinate, -Scene.MostCoordinate) }, false,
                    new StrokeStyle("r", LineKind.Solid, Scene.MostSize, SizeUnit.World)),
                new Arc(default(EntityRef), corner, Scene.MostSize, -Scene.MostAngle, 1, Line),
                new Marker(default(EntityRef), corner, MarkerKind.Ring, Scene.MostSize, SizeUnit.World, "r"),
                new Label(default(EntityRef), corner, "A", Scene.MostSize, SizeUnit.World, LabelAlignment.Centre, Scene.MostAngle, "r"),
                new Symbol(default(EntityRef), SymbolKind.NorthArrow, corner, Scene.MostSize),
            };

            var low = new Scene(corner, new[] { new Layer("all", "r", shapes, 0) }, 1 / Scene.MostExaggeration, "v");
            var high = new Scene(corner, new Layer[0], Scene.MostExaggeration, "v");

            Assert.False(low.Extents.IsEmpty);
            Assert.False(double.IsInfinity(low.Extents.Width));
            Assert.Equal(Scene.MostExaggeration, high.VerticalExaggeration);
        }

        [Fact]
        public void A_point_relative_to_an_origin_too_far_for_a_finite_difference_is_refused_naming_the_origin()
        {
            Assert.Equal("origin", Assert.Throws<ArgumentOutOfRangeException>(() => P(double.MaxValue, 0).RelativeTo(P(-double.MaxValue, 0))).ParamName);
            Assert.Equal("origin", Assert.Throws<ArgumentOutOfRangeException>(() => P(0, -double.MaxValue).RelativeTo(P(0, double.MaxValue))).ParamName);
            Assert.Equal(P(2e9, -2e9), P(1e9, -1e9).RelativeTo(P(-1e9, 1e9)));
        }

        [Fact]
        public void The_centre_of_any_rectangle_is_finite_even_where_its_edges_add_past_the_largest_double()
        {
            Point2 centre = new Bounds(1e308, -1.7e308, 1.7e308, -1e308).Centre;
            Assert.InRange(centre.X, 1.3499e308, 1.3501e308);
            Assert.InRange(centre.Y, -1.3501e308, -1.3499e308);
            Assert.True(double.IsInfinity(new Bounds(-double.MaxValue, 0, double.MaxValue, 0).Width));
            Assert.Equal(P(0, 0), new Bounds(-double.MaxValue, -double.MaxValue, double.MaxValue, double.MaxValue).Centre);
        }

        [Fact]
        public void A_scene_takes_a_point_within_the_most_coordinate_and_no_further()
        {
            Assert.True(Scene.Takes(P(0, 0)));
            Assert.True(Scene.Takes(P(Scene.MostCoordinate, -Scene.MostCoordinate)));
            Assert.False(Scene.Takes(P(Far, 0)));
            Assert.False(Scene.Takes(P(0, -Far)));
        }

        [Fact]
        public void Every_shape_refuses_exactly_the_points_the_scene_does_not_take()
        {
            double[] values = new[] { 0, Scene.MostCoordinate, -Scene.MostCoordinate, Far, -Far };
            foreach (double x in values)
            foreach (double y in values)
            {
                Point2 p = P(x, y);
                var e = default(EntityRef);
                // Every constructor that takes a point, and the scene's for its origin.
                foreach (Action build in new Action[]
                {
                    () => new Polyline(e, new[] { p, P(0, 0) }, false, Line),
                    () => new Polygon(e, new[] { p, P(1, 0), P(0, 1) }, null, "r", Line),
                    () => new Polygon(e, new[] { P(-3, -3), P(3, -3), P(3, 3) }, new[] { new[] { p, P(1, 0), P(0, 1) } }, "r", null),
                    () => new Arc(e, p, 1, 0, 1, Line),
                    () => new Marker(e, p, MarkerKind.Dot, 1, SizeUnit.Device, "r"),
                    () => new Label(e, p, "L", 1, SizeUnit.Device, LabelAlignment.BottomLeft, 0, "r"),
                    () => new Symbol(e, SymbolKind.NorthArrow, p, 24),
                    () => new Scene(p, new Layer[0], 1, "v"),
                })
                {
                    Exception thrown = Record.Exception(build);
                    Assert.Equal(Scene.Takes(p), thrown == null);
                    if (thrown != null) Assert.IsType<ArgumentOutOfRangeException>(thrown);
                }
            }
        }

        [Fact]
        public void A_point_is_checked_after_it_is_taken_from_the_origin()
        {
            Point2 origin = P(-5e8, 0), row = P(6e8, 0);

            Assert.True(Scene.Takes(origin));
            Assert.True(Scene.Takes(row));
            Point2 relative = row.RelativeTo(origin);
            Assert.False(Scene.Takes(relative));
            Assert.Equal("point", Assert.Throws<ArgumentOutOfRangeException>(
                () => new Marker(default(EntityRef), relative, MarkerKind.Dot, 1, SizeUnit.Device, "r")).ParamName);
        }

        [Fact]
        public void A_scene_takes_an_exaggeration_within_its_range_and_no_further()
        {
            double[] taken = new[] { 1e-6, 1, 2, 1e6 };
            double[] refused = new[] { 0.999999e-6, 1.000001e6, 0, -1, double.NaN, double.PositiveInfinity };

            foreach (double value in taken)
            {
                Assert.True(Scene.TakesExaggeration(value));
                Assert.Null(Record.Exception(() => new Scene(P(0, 0), new Layer[0], value, "v")));
            }
            foreach (double value in refused)
            {
                Assert.False(Scene.TakesExaggeration(value));
                Assert.Equal("verticalExaggeration", Assert.Throws<ArgumentOutOfRangeException>(
                    () => new Scene(P(0, 0), new Layer[0], value, "v")).ParamName);
            }
        }
    }
}
