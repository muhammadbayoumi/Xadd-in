using System;
using System.Collections.Generic;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>Point2 and Bounds: the scene's coordinates, in double, and its rectangles.</summary>
    public class GeometryTests
    {
        // A grid coordinate of the size design-shell.md 8.1 names: about 2.7 million metres.
        private const double GridX = 2_700_123.456;
        private const double GridY = 1_234_567.891;

        [Fact]
        public void A_point_keeps_its_coordinates_and_reads_back_from_its_text()
        {
            var point = new Point2(GridX, -0.1);

            Assert.Equal(GridX, point.X);
            Assert.Equal(-0.1, point.Y);
            Assert.Equal("(2700123.456, -0.1)", point.ToString());
        }

        [Theory]
        [InlineData(double.NaN, 0, "x")]
        [InlineData(double.PositiveInfinity, 0, "x")]
        [InlineData(0, double.NegativeInfinity, "y")]
        [InlineData(0, double.NaN, "y")]
        public void A_point_refuses_a_coordinate_that_is_not_a_finite_number(double x, double y, string parameter)
        {
            var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new Point2(x, y));

            Assert.Equal(parameter, thrown.ParamName);
        }

        [Fact]
        public void Points_are_equal_when_both_coordinates_are_and_minus_zero_equals_zero()
        {
            Assert.Equal(new Point2(1, 2), new Point2(1, 2));
            Assert.True(new Point2(1, 2) == new Point2(1, 2));
            Assert.True(new Point2(1, 2) != new Point2(2, 1));
            Assert.NotEqual(new Point2(1, 2), new Point2(0, 2));
            Assert.NotEqual(new Point2(1, 2), new Point2(1, 3));
            Assert.Equal(new Point2(0.0, 0.0), new Point2(-0.0, -0.0));
            Assert.Equal(new Point2(0.0, 0.0).GetHashCode(), new Point2(-0.0, -0.0).GetHashCode());
            Assert.False(new Point2(1, 2).Equals("(1, 2)"));
        }

        [Fact]
        public void A_point_taken_from_a_grid_origin_keeps_its_nanometres_where_a_float_is_four_centimetres_off()
        {
            var origin = new Point2(2_700_000, 1_234_000);

            Point2 local = new Point2(GridX, GridY).RelativeTo(origin);

            Assert.Equal(123.456, local.X, 1e-9);
            Assert.Equal(567.891, local.Y, 1e-9);
            // Why the scene is in double (design-shell.md 8.1): the same coordinate through a float is 0.044 m off,
            // and the float's step there is 0.25 m.
            Assert.True(Math.Abs((float)GridX - GridX) > 0.01, "A float keeps " + GridX + " as " + (float)GridX + ".");
        }

        [Fact]
        public void Two_grid_points_a_millimetre_apart_stay_a_millimetre_apart_in_the_scene()
        {
            var origin = new Point2(2_700_000, 1_234_000);
            var a = new Point2(GridX, GridY);
            var b = new Point2(GridX + 0.001, GridY - 0.001);

            Point2 la = a.RelativeTo(origin), lb = b.RelativeTo(origin);

            Assert.Equal(0.001, lb.X - la.X, 1e-9);
            Assert.Equal(-0.001, lb.Y - la.Y, 1e-9);
        }

        [Fact]
        public void The_default_rectangle_is_empty_holds_nothing_and_meets_nothing()
        {
            Bounds empty = default(Bounds);
            var unit = new Bounds(0, 0, 1, 1);

            Assert.True(empty.IsEmpty);
            Assert.Equal(Bounds.Empty, empty);
            Assert.False(empty.Contains(new Point2(0, 0)));
            Assert.False(empty.Intersects(unit));
            Assert.False(unit.Intersects(empty));
            Assert.False(empty.Contains(empty));
            Assert.False(unit.Contains(empty));
            Assert.False(empty.Contains(Bounds.Of(new Point2(0, 0))));
            Assert.Equal(unit, empty.Union(unit));
            Assert.Equal(unit, unit.Union(empty));
            Assert.Equal(empty, empty.Inflate(1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => empty.Inflate(double.NaN, 0));
            Assert.Equal("[empty]", empty.ToString());
            Assert.Throws<InvalidOperationException>(() => empty.MinX);
            Assert.Throws<InvalidOperationException>(() => empty.MaxY);
            Assert.Throws<InvalidOperationException>(() => empty.Width);
            Assert.Throws<InvalidOperationException>(() => empty.Centre);
        }

        [Fact]
        public void A_rectangle_keeps_its_edges_and_measures_itself()
        {
            var bounds = new Bounds(-1, 2, 3, 10);

            Assert.False(bounds.IsEmpty);
            Assert.Equal(-1, bounds.MinX);
            Assert.Equal(2, bounds.MinY);
            Assert.Equal(3, bounds.MaxX);
            Assert.Equal(10, bounds.MaxY);
            Assert.Equal(4, bounds.Width);
            Assert.Equal(8, bounds.Height);
            Assert.Equal(new Point2(1, 6), bounds.Centre);
            Assert.Equal("[-1, 2 .. 3, 10]", bounds.ToString());
        }

        [Theory]
        [InlineData(1, 0, 0, 1, "maxX")]
        [InlineData(0, 1, 1, 0, "maxY")]
        [InlineData(double.NaN, 0, 1, 1, "minX")]
        [InlineData(0, double.NaN, 1, 1, "minY")]
        [InlineData(0, double.NegativeInfinity, 1, 1, "minY")]
        [InlineData(0, 0, double.PositiveInfinity, 1, "maxX")]
        [InlineData(0, 0, 1, double.NaN, "maxY")]
        [InlineData(0, 0, 1, double.PositiveInfinity, "maxY")]
        public void A_rectangle_refuses_edges_out_of_order_or_not_finite(double minX, double minY, double maxX, double maxY, string parameter)
        {
            var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new Bounds(minX, minY, maxX, maxY));

            Assert.Equal(parameter, thrown.ParamName);
        }

        [Fact]
        public void The_rectangle_of_points_holds_each_of_them_and_no_more()
        {
            var points = new List<Point2> { new Point2(3, -1), new Point2(-2, 4), new Point2(0, 0) };

            Assert.Equal(new Bounds(-2, -1, 3, 4), Bounds.Of(points));
            Assert.Equal(new Bounds(5, 6, 5, 6), Bounds.Of(new Point2(5, 6)));
            Assert.True(Bounds.Of(new Point2[0]).IsEmpty);
            Assert.Throws<ArgumentNullException>(() => Bounds.Of((IEnumerable<Point2>)null));
        }

        [Fact]
        public void Rectangles_meet_when_they_touch_on_any_side_and_not_when_apart_on_any_side()
        {
            var a = new Bounds(0, 0, 1, 1);

            Assert.True(a.Intersects(new Bounds(1, 0, 2, 1)));     // touching on the right
            Assert.True(a.Intersects(new Bounds(-1, 0, 0, 1)));    // on the left
            Assert.True(a.Intersects(new Bounds(0, 1, 1, 2)));     // above
            Assert.True(a.Intersects(new Bounds(0, -1, 1, 0)));    // below
            Assert.True(a.Intersects(new Bounds(1, 1, 2, 2)));     // at a corner
            Assert.True(a.Intersects(new Bounds(0.25, 0.25, 0.5, 0.5)));
            Assert.False(a.Intersects(new Bounds(1.000001, 0, 2, 1)));     // apart on the right
            Assert.False(a.Intersects(new Bounds(-2, 0, -0.000001, 1)));   // on the left
            Assert.False(a.Intersects(new Bounds(0, 1.000001, 1, 2)));     // above
            Assert.False(a.Intersects(new Bounds(0, -2, 1, -0.000001)));   // below
        }

        [Fact]
        public void A_rectangle_contains_points_and_rectangles_on_its_edges()
        {
            var a = new Bounds(0, 0, 2, 1);

            Assert.True(a.Contains(new Point2(0, 0)));
            Assert.True(a.Contains(new Point2(2, 1)));
            Assert.False(a.Contains(new Point2(2.0000001, 1)));   // outside on the right
            Assert.False(a.Contains(new Point2(-0.1, 0.5)));      // on the left
            Assert.False(a.Contains(new Point2(1, 1.1)));         // above
            Assert.False(a.Contains(new Point2(1, -0.1)));        // below
            Assert.True(a.Contains(a));
            Assert.True(a.Contains(new Bounds(0.5, 0.5, 2, 1)));
            Assert.False(a.Contains(new Bounds(0.5, 0.5, 2.5, 1)));   // reaching out on the right
            Assert.False(a.Contains(new Bounds(-0.5, 0.5, 1, 1)));    // on the left
            Assert.False(a.Contains(new Bounds(0.5, 0.5, 1, 1.5)));   // above
            Assert.False(a.Contains(new Bounds(0.5, -0.5, 1, 1)));    // below
        }

        [Fact]
        public void A_rectangle_grows_on_every_side_and_refuses_to_shrink()
        {
            Assert.Equal(new Bounds(-1, -2, 3, 5), new Bounds(0, 0, 2, 3).Inflate(1, 2));
            Assert.Equal(new Bounds(0, 0, 2, 3), new Bounds(0, 0, 2, 3).Inflate(0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Bounds(0, 0, 2, 3).Inflate(-1, 0));
            var nan = Assert.Throws<ArgumentOutOfRangeException>(() => new Bounds(0, 0, 2, 3).Inflate(0, double.NaN));
            Assert.Equal("dy", nan.ParamName);
        }

        [Fact]
        public void Rectangles_are_equal_by_their_edges()
        {
            Assert.Equal(new Bounds(0, 0, 1, 1), new Bounds(0, 0, 1, 1));
            Assert.Equal(new Bounds(0, 0, 1, 1).GetHashCode(), new Bounds(0, 0, 1, 1).GetHashCode());
            Assert.True(new Bounds(0, 0, 1, 1) != new Bounds(0, 0, 1, 2));
            Assert.NotEqual(new Bounds(0, 0, 1, 1), new Bounds(-1, 0, 1, 1));
            Assert.NotEqual(new Bounds(0, 0, 1, 1), new Bounds(0, -1, 1, 1));
            Assert.NotEqual(new Bounds(0, 0, 1, 1), new Bounds(0, 0, 2, 1));
            Assert.True(new Bounds(0, 0, 0, 0) != Bounds.Empty);
            Assert.False(new Bounds(0, 0, 1, 1).Equals((object)null));
        }
    }
}
