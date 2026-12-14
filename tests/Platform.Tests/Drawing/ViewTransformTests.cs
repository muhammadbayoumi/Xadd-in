using System;
using System.Collections.Generic;
using System.Drawing;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The view transform (design-shell.md 8.2): in double throughout, so a view of grid coordinates near 2.7 million
    /// metres places every point within a float's rounding of the small device number it becomes (#141's first box).
    /// </summary>
    public class ViewTransformTests
    {
        private static readonly Point2 Grid = new Point2(2_700_100.125, 1_234_050.25);
        private static readonly Size Screen = new Size(800, 600);
        private const double GridStep = 4.66e-10;   // a double's step between 2^21 and 2^22 m: 2^-31 m

        private static Point2 P(double x, double y) => new Point2(x, y);

        public static TheoryData<double, double> Views => new TheoryData<double, double>
        {
            // scale in pixels per metre, vertical exaggeration
            { 1000, 1 }, { 20_000, 0.3 }, { 250, 2 }, { 1e6, 1 },
        };

        [Theory]
        [MemberData(nameof(Views))]
        public void A_point_near_grid_coordinates_falls_on_the_device_within_a_floats_rounding_and_back(double scale, double ve)
        {
            var view = new ViewTransform(scale, ve, Grid, Screen, 96);
            var random = new Random(141);
            for (int i = 0; i < 2000; i++)
            {
                // Anywhere on the device, to a hundredth of a pixel.
                double dx = (random.NextDouble() - 0.5) * Screen.Width, dy = (random.NextDouble() - 0.5) * Screen.Height;
                var world = P(Grid.X + dx / scale, Grid.Y + dy / (scale * ve));

                PointF device = view.ToDevice(world);

                double expectedX = Screen.Width / 2.0 + (world.X - Grid.X) * scale;
                double expectedY = Screen.Height / 2.0 - (world.Y - Grid.Y) * scale * ve;
                Assert.True(Math.Abs(device.X - expectedX) <= 1e-4, "x is off by " + (device.X - expectedX) + " px at " + world);
                Assert.True(Math.Abs(device.Y - expectedY) <= 1e-4, "y is off by " + (device.Y - expectedY) + " px at " + world);

                // Back within the float's rounding, and one step of a double at grid coordinates (2^-31 m).
                Point2 back = view.ToWorld(device);
                Assert.True(Math.Abs(back.X - world.X) <= 1e-4 / scale + GridStep, "back x is off by " + (back.X - world.X) + " m");
                Assert.True(Math.Abs(back.Y - world.Y) <= 1e-4 / (scale * ve) + GridStep, "back y is off by " + (back.Y - world.Y) + " m");
            }
        }

        [Fact]
        public void One_millimetre_at_grid_coordinates_is_one_pixel_at_a_thousand_pixels_a_metre()
        {
            var view = new ViewTransform(1000, 1, Grid, Screen, 96);

            PointF centre = view.ToDevice(Grid), right = view.ToDevice(P(Grid.X + 0.001, Grid.Y)), up = view.ToDevice(P(Grid.X, Grid.Y + 0.001));

            Assert.Equal(new PointF(400, 300), centre);
            Assert.Equal(new PointF(401, 300), right);
            Assert.Equal(new PointF(400, 299), up);
        }

        [Theory]
        [MemberData(nameof(Views))]
        public void Zooming_keeps_the_point_under_the_pointer_where_it_was(double scale, double ve)
        {
            var view = new ViewTransform(scale, ve, Grid, Screen, 96);
            var random = new Random(303);
            for (int i = 0; i < 200; i++)
            {
                var pointer = new PointF((float)(random.NextDouble() * Screen.Width), (float)(random.NextDouble() * Screen.Height));
                double factor = Math.Pow(2, random.NextDouble() * 8 - 4);
                Point2 before = view.ToWorld(pointer);

                ViewTransform zoomed = view.ZoomAt(pointer, factor);

                Assert.Equal(scale * factor, zoomed.Scale, 12);
                Assert.Equal(ve, zoomed.VerticalExaggeration);
                PointF after = zoomed.ToDevice(before);
                double slack = 1e-3 + zoomed.Scale * Math.Max(1, ve) * GridStep;
                Assert.True(Math.Abs(after.X - pointer.X) <= slack && Math.Abs(after.Y - pointer.Y) <= slack,
                    "The point under " + pointer + " moved to " + after + " zooming by " + factor + ".");
            }
        }

        [Theory]
        [MemberData(nameof(Views))]
        public void Panning_moves_the_drawing_with_the_pointer(double scale, double ve)
        {
            var view = new ViewTransform(scale, ve, Grid, Screen, 96);
            var world = P(Grid.X + 37 / scale, Grid.Y - 21 / (scale * ve));
            PointF before = view.ToDevice(world);

            PointF after = view.PanBy(new SizeF(12.5f, -40.25f)).ToDevice(world);

            Assert.Equal(before.X + 12.5f, after.X, 3);
            Assert.Equal(before.Y - 40.25f, after.Y, 3);
        }

        [Fact]
        public void A_size_becomes_device_pixels_by_its_unit_and_a_world_size_keeps_its_shape()
        {
            var view = new ViewTransform(40, 0.3, P(0, 0), Screen, 144);

            Assert.Equal(15, view.DeviceLength(10, SizeUnit.Device), 12);
            Assert.Equal(144 / 25.4 * 2, view.DeviceLength(2, SizeUnit.Paper), 12);
            Assert.Equal(20, view.DeviceLength(0.5, SizeUnit.World), 12);   // the scale across, not 0.3 of it
            Assert.Equal(0, view.DeviceLength(0, SizeUnit.Device));
            Assert.Equal(0.25, view.DeviceToWorldLength(10), 12);
            Assert.Throws<ArgumentOutOfRangeException>(() => view.DeviceLength(1, (SizeUnit)3));
        }

        [Theory]
        [InlineData(1, 0, 0)]
        [InlineData(1, 90, -90)]
        [InlineData(1, 180, -180)]
        [InlineData(1, -45, 45)]
        [InlineData(2, 45, -63.43494882292201)]
        [InlineData(0.3, 90, -90)]
        [InlineData(0.3, 45, -16.69924423399362)]
        public void A_direction_in_the_scene_is_steepened_by_the_exaggeration_and_turns_clockwise_on_the_device(double ve, double degrees, double expected)
        {
            var view = new ViewTransform(10, ve, P(0, 0), Screen, 96);

            Assert.Equal(expected, view.ToDeviceAngle(degrees * Math.PI / 180) * 180 / Math.PI, 9);
        }

        [Fact]
        public void The_visible_part_of_the_scene_is_the_device_grown_by_the_margin()
        {
            var view = new ViewTransform(50, 2, P(10, 20), Screen, 96);

            Bounds seen = view.VisibleWorld(0), grown = view.VisibleWorld(25);

            Assert.Equal(new Bounds(2, 17, 18, 23), seen);
            Assert.Equal(new Bounds(1.5, 16.75, 18.5, 23.25), grown);
            Assert.Equal(new PointF(0, 0), view.ToDevice(P(seen.MinX, seen.MaxY)));
            Assert.Equal(new PointF(800, 600), view.ToDevice(P(seen.MaxX, seen.MinY)));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(0.3)]
        [InlineData(2)]
        public void Fitting_shows_all_the_extents_centred_inside_the_margin(double ve)
        {
            var extents = new Bounds(Grid.X - 30, Grid.Y - 4, Grid.X + 90, Grid.Y + 11);

            ViewTransform fit = ViewTransform.Fit(extents, Screen, 120, 16, ve);

            double margin = 16 * 120 / 96.0;
            PointF topLeft = fit.ToDevice(P(extents.MinX, extents.MaxY)), bottomRight = fit.ToDevice(P(extents.MaxX, extents.MinY));
            Assert.True(topLeft.X >= margin - 1e-3 && topLeft.Y >= margin - 1e-3, "top left " + topLeft);
            Assert.True(bottomRight.X <= 800 - margin + 1e-3 && bottomRight.Y <= 600 - margin + 1e-3, "bottom right " + bottomRight);
            // One side touches the margin; the other is centred.
            Assert.True(Math.Abs(topLeft.X - margin) <= 1e-3 || Math.Abs(topLeft.Y - margin) <= 1e-3, "neither side fills " + topLeft);
            Assert.Equal(400 - topLeft.X, bottomRight.X - 400, 2);
            Assert.Equal(300 - topLeft.Y, bottomRight.Y - 300, 2);
            Assert.Equal(extents.Centre, fit.WorldCentre);
            Assert.Equal(ve, fit.VerticalExaggeration);
            Assert.Equal(120, fit.Dpi);
        }

        [Fact]
        public void Fitting_a_line_uses_its_length_and_a_point_or_nothing_shows_the_fit_span()
        {
            ViewTransform flat = ViewTransform.Fit(new Bounds(0, 5, 100, 5), new Size(220, 120), 96, 10, 1);
            ViewTransform upright = ViewTransform.Fit(new Bounds(3, 0, 3, 50), new Size(220, 120), 96, 10, 2);
            ViewTransform point = ViewTransform.Fit(Bounds.Of(P(7, 8)), new Size(220, 120), 96, 10, 1);
            ViewTransform nothing = ViewTransform.Fit(Bounds.Empty, new Size(220, 120), 96, 10, 1);
            ViewTransform minimised = ViewTransform.Fit(new Bounds(0, 0, 10, 10), new Size(0, 0), 96, 10, 1);

            Assert.Equal(2, flat.Scale, 12);
            Assert.Equal(1, upright.Scale, 12);              // 100 px up for 50 m drawn twice as tall
            Assert.Equal(100 / ViewTransform.FitSpan, point.Scale, 12);
            Assert.Equal(P(7, 8), point.WorldCentre);
            Assert.Equal(100 / ViewTransform.FitSpan, nothing.Scale, 12);
            Assert.Equal(P(0, 0), nothing.WorldCentre);
            Assert.Equal(0.1, minimised.Scale, 12);          // one pixel for the drawing, never 0
        }

        [Fact]
        public void Fitting_holds_the_scale_from_the_least_to_the_most_across_and_up()
        {
            ViewTransform tiny = ViewTransform.Fit(new Bounds(0, 0, 1e-15, 1e-15), Screen, 96, 0, 1);
            ViewTransform tall = ViewTransform.Fit(new Bounds(0, 0, 1e-15, 1e-15), Screen, 96, 0, 1e6);
            ViewTransform huge = ViewTransform.Fit(new Bounds(-1e300, -1e300, 1e300, 1e300), Screen, 96, 0, 1);
            ViewTransform flat = ViewTransform.Fit(new Bounds(-1e300, -1e300, 1e300, 1e300), Screen, 96, 0, 1e-6);

            Assert.Equal(ViewTransform.MostScale, tiny.Scale);
            Assert.Equal(ViewTransform.MostScale / 1e6, tall.Scale, 3);
            Assert.Equal(ViewTransform.LeastScale, huge.Scale);
            Assert.Equal(ViewTransform.LeastScale / 1e-6, flat.Scale, 3);
            Assert.True(ViewTransform.Fit(new Bounds(1e308, -1, 1.7e308, 1), Screen, 96, 0, 1).WorldCentre.X > 1e308);
        }

        [Fact]
        public void Zooming_stops_at_the_least_and_the_most_scale_with_the_pointer_kept()
        {
            var view = new ViewTransform(1, 2, Grid, Screen, 96);
            var pointer = new PointF(123, 456);
            Point2 under = view.ToWorld(pointer);

            ViewTransform far = view.ZoomAt(pointer, 1e300);
            ViewTransform near = view.ZoomAt(pointer, 1e-300);

            Assert.Equal(ViewTransform.MostScale / 2, far.Scale);
            Assert.Equal(ViewTransform.LeastScale, near.Scale);
            Assert.Equal(pointer.X, near.ToDevice(under).X, 2);
            Assert.Equal(pointer.Y, near.ToDevice(under).Y, 2);
        }

        [Fact]
        public void Changing_the_device_keeps_the_centre_and_the_scale()
        {
            var view = new ViewTransform(30, 0.5, Grid, Screen, 96);

            ViewTransform moved = view.WithDevice(new Size(1024, 768), 144);

            Assert.Equal(view.Scale, moved.Scale);
            Assert.Equal(view.VerticalExaggeration, moved.VerticalExaggeration);
            Assert.Equal(view.WorldCentre, moved.WorldCentre);
            Assert.Equal(new Size(1024, 768), moved.Device);
            Assert.Equal(144, moved.Dpi);
            Assert.Equal(new PointF(512, 384), moved.ToDevice(Grid));
        }

        [Fact]
        public void A_device_with_odd_sides_puts_the_centre_on_its_half_pixel()
        {
            var view = new ViewTransform(10, 1, P(0, 0), new Size(801, 601), 96);

            Assert.Equal(new PointF(400.5f, 300.5f), view.ToDevice(P(0, 0)));
            Assert.Equal(P(0, 0), view.ToWorld(new PointF(400.5f, 300.5f)));

            Bounds seen = view.VisibleWorld(0);
            Assert.Equal(-40.05, seen.MinX, 12);
            Assert.Equal(40.05, seen.MaxX, 12);
            Assert.Equal(-30.05, seen.MinY, 12);
            Assert.Equal(30.05, seen.MaxY, 12);

            var pointer = new PointF(0.5f, 0.5f);
            Point2 before = view.ToWorld(pointer);
            Point2 after = view.ZoomAt(pointer, 2).ToWorld(pointer);
            Assert.Equal(before.X, after.X, 12);
            Assert.Equal(before.Y, after.Y, 12);
        }

        public static IEnumerable<object[]> Refusals()
        {
            Point2 o = P(0, 0);
            yield return new object[] { "scale", (Action)(() => new ViewTransform(0, 1, o, Screen, 96)) };
            yield return new object[] { "scale", (Action)(() => new ViewTransform(double.NaN, 1, o, Screen, 96)) };
            yield return new object[] { "scale", (Action)(() => new ViewTransform(ViewTransform.LeastScale / 2, 1, o, Screen, 96)) };
            yield return new object[] { "scale", (Action)(() => new ViewTransform(ViewTransform.MostScale * 2, 1, o, Screen, 96)) };
            yield return new object[] { "scale", (Action)(() => new ViewTransform(ViewTransform.MostScale, 2, o, Screen, 96)) };
            yield return new object[] { "scale", (Action)(() => new ViewTransform(ViewTransform.LeastScale, 0.5, o, Screen, 96)) };
            yield return new object[] { "verticalExaggeration", (Action)(() => new ViewTransform(1, 0, o, Screen, 96)) };
            yield return new object[] { "verticalExaggeration", (Action)(() => new ViewTransform(1, 2e6, o, Screen, 96)) };
            yield return new object[] { "verticalExaggeration", (Action)(() => new ViewTransform(1, 5e-7, o, Screen, 96)) };
            yield return new object[] { "verticalExaggeration", (Action)(() => new ViewTransform(1, double.PositiveInfinity, o, Screen, 96)) };
            yield return new object[] { "device", (Action)(() => new ViewTransform(1, 1, o, new Size(-1, 10), 96)) };
            yield return new object[] { "device", (Action)(() => new ViewTransform(1, 1, o, new Size(10, -1), 96)) };
            yield return new object[] { "dpi", (Action)(() => new ViewTransform(1, 1, o, Screen, 0)) };
            yield return new object[] { "dpi", (Action)(() => new ViewTransform(1, 1, o, Screen, 2e9)) };
            var view = new ViewTransform(1, 1, o, Screen, 96);
            yield return new object[] { "marginPixels", (Action)(() => view.VisibleWorld(-1)) };
            yield return new object[] { "marginPixels", (Action)(() => view.VisibleWorld(ViewTransform.MostMargin * 2)) };
            yield return new object[] { "marginPixels", (Action)(() => view.VisibleWorld(2e9)) };
            yield return new object[] { "marginPixels", (Action)(() => view.VisibleWorld(double.NaN)) };
            yield return new object[] { "size", (Action)(() => view.DeviceLength(-1, SizeUnit.Device)) };
            yield return new object[] { "size", (Action)(() => view.DeviceLength(2e9, SizeUnit.World)) };
            yield return new object[] { "devicePixels", (Action)(() => view.DeviceToWorldLength(double.PositiveInfinity)) };
            yield return new object[] { "worldAngle", (Action)(() => view.ToDeviceAngle(2e6)) };
            yield return new object[] { "worldAngle", (Action)(() => view.ToDeviceAngle(double.NaN)) };
            yield return new object[] { "factor", (Action)(() => view.ZoomAt(new PointF(1, 1), 0)) };
            yield return new object[] { "factor", (Action)(() => view.ZoomAt(new PointF(1, 1), double.PositiveInfinity)) };
            yield return new object[] { "device", (Action)(() => view.ZoomAt(new PointF(float.NaN, 1), 2)) };
            yield return new object[] { "device", (Action)(() => view.ToWorld(new PointF(1, float.PositiveInfinity))) };
            yield return new object[] { "deviceDelta", (Action)(() => view.PanBy(new SizeF(float.NaN, 0))) };
            yield return new object[] { "dpi", (Action)(() => ViewTransform.Fit(Bounds.Empty, Screen, -1, 0, 1)) };
            yield return new object[] { "marginDip", (Action)(() => ViewTransform.Fit(Bounds.Empty, Screen, 96, -1, 1)) };
            yield return new object[] { "verticalExaggeration", (Action)(() => ViewTransform.Fit(Bounds.Empty, Screen, 96, 0, 0)) };
            yield return new object[] { "device", (Action)(() => ViewTransform.Fit(Bounds.Empty, new Size(-5, 5), 96, 0, 1)) };
        }

        [Theory]
        [MemberData(nameof(Refusals))]
        public void A_view_refuses_numbers_out_of_range_naming_them(string name, Action act)
        {
            ArgumentOutOfRangeException refused = Assert.Throws<ArgumentOutOfRangeException>(act);

            Assert.Equal(name, refused.ParamName);
        }

        [Fact]
        public void The_limits_are_the_documented_numbers()
        {
            Assert.Equal(1e-12, ViewTransform.LeastScale);
            Assert.Equal(1e12, ViewTransform.MostScale);
            Assert.Equal(4194304, ViewTransform.MostMargin);
            Assert.NotNull(new ViewTransform(ViewTransform.LeastScale, 1, P(0, 0), Screen, 96));
            Assert.NotNull(new ViewTransform(ViewTransform.MostScale, 1, P(0, 0), Screen, Scene.MostSize));
            Assert.NotNull(new ViewTransform(ViewTransform.MostScale / Scene.MostExaggeration, Scene.MostExaggeration, P(0, 0), Screen, 96));
            Assert.NotNull(new ViewTransform(ViewTransform.LeastScale / (1 / Scene.MostExaggeration), 1 / Scene.MostExaggeration, P(0, 0), Screen, 96));
            // The view's own sums stay finite at its limits: a pan by a float's largest move from the largest centre.
            var edge = new ViewTransform(ViewTransform.LeastScale, 1, P(double.MaxValue, 0), Screen, 96);
            Assert.Equal(double.MaxValue, edge.PanBy(new SizeF(-float.MaxValue, 0)).WorldCentre.X);
            Assert.Equal(new Size(0, 0), new ViewTransform(1, 1, P(0, 0), new Size(0, 0), 96).Device);
        }
    }
}
