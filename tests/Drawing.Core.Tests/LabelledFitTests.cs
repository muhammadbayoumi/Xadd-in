using System;
using System.Drawing;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;
using DrawingLabel = mbi.platform.drawing.Label;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The fit that leaves room for the labels (#1969, 2.33): the view a drawing opens in, the same for every window. The
    /// labels' boxes are <see cref="DrawingSamples.Box"/>'s, so no test here needs a font. What the canvas does with it is
    /// tested in Platform.Tests, by DrawingCanvasTests.
    /// </summary>
    public class LabelledFitTests
    {
        private const double NoCap = 1e9;
        private static readonly EntityRef P1 = new EntityRef("pile", "P1");
        private static readonly Size Pane = new Size(400, 300);

        public static readonly TheoryData<int> Dpis = new TheoryData<int> { 96, 120, 144, 192 };

        // ---------- without labels ----------

        [Theory]
        [MemberData(nameof(Dpis))]
        public void A_scene_with_no_labels_is_fitted_by_its_extents(int dpi)
        {
            Scene scene = Of(Line(0, 0, 10, 0), Line(0, 0, 0, 5));

            ViewTransform fit = Fit(scene, Pane, dpi);

            ViewTransform extents = ByExtents(scene, Pane, dpi);
            Assert.Equal(extents.Scale, fit.Scale, 9);
            Assert.Equal(5, fit.WorldCentre.X, 4);
            Assert.Equal(2.5, fit.WorldCentre.Y, 4);
            Assert.Equal(Pane, fit.Device);
            Assert.Equal(dpi, fit.Dpi);
        }

        [Fact]
        public void A_level_line_on_its_own_is_fitted_by_its_extents()
        {
            Scene scene = Of(Line(270.125, 123.25, 277.4, 123.25));

            ViewTransform fit = Fit(scene, Pane, 96);

            Assert.Equal(ByExtents(scene, Pane, 96).Scale, fit.Scale);
            Assert.Equal(scene.Extents.Centre, fit.WorldCentre);
        }

        // ---------- with labels ----------

        [Theory]
        [MemberData(nameof(Dpis))]
        public void Labels_on_every_side_end_inside_the_margin(int dpi)
        {
            // One off the right, one off the left by its right edge, one turned to run up from the top, one under the shapes.
            Scene scene = Of(Line(0, 0, 10, 0), Line(0, 0, 0, 5),
                Text(10, 0, "RIGHT", LabelAlignment.MiddleLeft), Text(0, 2, "LEFT", LabelAlignment.MiddleRight),
                Text(5, 5, "UP LABEL", LabelAlignment.MiddleLeft, Math.PI / 2), Text(5, 0, "UNDER", LabelAlignment.TopCentre));
            var pane = new Size(400 * dpi / 96, 300 * dpi / 96);

            ViewTransform fit = Fit(scene, pane, dpi);

            float margin = (float)(LabelledFit.MarginDip * dpi / 96);
            var room = RectangleF.FromLTRB(margin - 1, margin - 1, pane.Width - margin + 1, pane.Height - margin + 1);
            Assert.All(scene.Layers.SelectMany(l => l.Primitives).OfType<DrawingLabel>().SelectMany(l => Corners(l, fit).Select(c => (l.Text, c))),
                       corner => Assert.True(room.Contains(corner.c), $"{corner.Text} reaches {corner.c}, past {room}"));
            RectangleF drawn = LabelledFit.Drawn(scene, fit, DrawingSamples.Box);
            Assert.True(drawn.Left >= margin - 1 && drawn.Top >= margin - 1, $"{drawn}");
            Assert.True(drawn.Right <= pane.Width - margin + 1 && drawn.Bottom <= pane.Height - margin + 1, $"{drawn}");
            // and it is fitted, not merely inside: one side touches the margin
            Assert.True(Math.Abs(drawn.Left - margin) < 1.5 || Math.Abs(drawn.Top - margin) < 1.5, $"{drawn}");
            Assert.True(fit.Scale < ByExtents(scene, pane, dpi).Scale, "the shapes gave the labels room");
        }

        [Fact]
        public void What_is_drawn_stands_in_the_middle_of_the_pane()
        {
            // A long label on one side only: the shapes move over for it.
            Scene scene = Of(Line(0, 0, 10, 0), Text(10, 0, "ON THE RIGHT", LabelAlignment.MiddleLeft));

            ViewTransform fit = Fit(scene, Pane, 96);

            RectangleF drawn = LabelledFit.Drawn(scene, fit, DrawingSamples.Box);
            Assert.Equal(200, drawn.Left + drawn.Width / 2, 2);
            Assert.Equal(150, drawn.Top + drawn.Height / 2, 2);
            Assert.True(fit.WorldCentre.X > 5, "the shapes stand left of the middle");
        }

        [Fact]
        public void Labels_never_shrink_the_shapes_under_the_least_share_and_run_past_both_sides_alike()
        {
            Scene scene = Of(Line(0, 0, 1, 0), Text(1, 0, new string('W', 60), LabelAlignment.MiddleLeft));
            var pane = new Size(300, 200);

            ViewTransform fit = Fit(scene, pane, 96);

            Assert.Equal(LabelledFit.LeastShare * ByExtents(scene, pane, 96).Scale, fit.Scale, 9);
            RectangleF drawn = LabelledFit.Drawn(scene, fit, DrawingSamples.Box);
            Assert.True(drawn.Left < 0 && drawn.Right > 300, $"{drawn}");
            Assert.Equal(-drawn.Left, drawn.Right - 300, 2);
        }

        [Fact]
        public void The_same_scene_opens_as_the_same_picture_at_another_scaling()
        {
            Scene scene = Of(Line(0, 0, 10, 0), Line(0, 0, 0, 5), Text(10, 0, "RIGHT", LabelAlignment.MiddleLeft), Text(0, 5, "TOP", LabelAlignment.BottomRight));

            ViewTransform at96 = Fit(scene, Pane, 96), at144 = Fit(scene, new Size(600, 450), 144);

            Assert.Equal(1.5, at144.Scale / at96.Scale, 5);
            Assert.Equal(at96.WorldCentre.X, at144.WorldCentre.X, 4);
            Assert.Equal(at96.WorldCentre.Y, at144.WorldCentre.Y, 4);
        }

        [Fact]
        public void The_scale_is_found_in_four_rounds()
        {
            // A label from the middle of the line stands out of it further as the line shrinks, so each round halves what
            // is left to shrink: to reach the scale at which half the line and the label fill the room takes many. The
            // fourth stops a sixteenth of the way off.
            DrawingLabel label = Text(5, 0, new string('W', 26), LabelAlignment.MiddleLeft);
            Scene scene = Of(Line(0, 0, 10, 0), label);
            double room = Pane.Width - 2 * LabelledFit.MarginDip, first = room / 10, whole = (room - DrawingSamples.Box(label, label.Em).Width) / 5;

            Assert.Equal(whole + (first - whole) / 16, Fit(scene, Pane, 96).Scale, 4);
        }

        [Fact]
        public void A_label_drawn_too_small_to_read_takes_no_room()
        {
            var small = new DrawingLabel(P1, new Point2(10, 0), new string('W', 100), 5, SizeUnit.Device, LabelAlignment.MiddleLeft, 0, "drawing.annotation");
            Scene scene = Of(Line(0, 0, 10, 0), Line(0, 0, 0, 5), small);

            ViewTransform fit = Fit(scene, Pane, 96);

            Assert.False(LabelSizes.Drawn(small.Em, 96));
            Assert.Equal(ByExtents(scene, Pane, 96).Scale, fit.Scale, 4);
            Assert.Equal(DeviceBox(fit, scene.Extents), LabelledFit.Drawn(scene, fit, DrawingSamples.Box));
        }

        [Fact]
        public void A_scene_drawn_higher_than_wide_keeps_its_exaggeration()
        {
            Scene scene = new Scene(new Point2(0, 0),
                new[] { new Layer("all", "drawing.bar.1", new Primitive[] { Line(0, 0, 10, 0), Line(0, 0, 0, 5), Text(10, 0, "RIGHT", LabelAlignment.MiddleLeft) }, 0) }, 3, "v1");

            ViewTransform fit = Fit(scene, Pane, 96);

            Assert.Equal(3, fit.VerticalExaggeration);
            RectangleF drawn = LabelledFit.Drawn(scene, fit, DrawingSamples.Box);
            Assert.True(drawn.Top >= LabelledFit.MarginDip - 1 && drawn.Bottom <= 300 - LabelledFit.MarginDip + 1, $"{drawn}");
        }

        // ---------- the page's own copy of the rule ----------

        // The web window's page finds the fit itself, because it never waits for this code (#2143). The same numbers stand in
        // tests/Web.Tests/js/fixed.test.js: when one of these changes, change the other, and the page's fixed.ts with it.
        [Theory]
        [InlineData(332, 300, 3.9667, 35.294)]
        [InlineData(380, 260, 4.7667, 34.406)]
        [InlineData(700, 500, 10.1, 32.079)]
        [InlineData(332, 120, 2.2, 39.545)]
        [InlineData(120, 300, 0.7333, 58.636)]
        [InlineData(332, 300, 3, 37, 3)]
        public void The_page_finds_the_same_view(int width, int height, double scale, double across, double most = 1000)
        {
            const double em = 10.5;
            DrawingLabel Words(string text, double x, double y, LabelAlignment alignment, double right, double up)
                => new DrawingLabel(P1, new Point2(x, y), text, em * DrawingLabel.CapHeightPerEm, SizeUnit.Device, alignment, 0, "drawing.annotation", false, right, up);
            SizeF Measure(DrawingLabel label, double pixels) => new SizeF(label.Text == "A" ? 40 : 6, (float)((DrawingLabel.AscentPerEm + DrawingLabel.DescentPerEm) * pixels));
            Scene scene = Of(Line(0, 0, 60, 0), Line(0, 0, 0, 40),
                Words("A", 60, 0, LabelAlignment.BottomLeft, 12, 4 - DrawingLabel.DescentPerEm * em), Words("N", 0, 40, LabelAlignment.TopRight, -4, 0));

            ViewTransform fit = LabelledFit.Of(scene, new Size(width, height), 96, most, Measure);

            Assert.Equal(scale, fit.Scale, 3);
            Assert.InRange(fit.WorldCentre.X, across - 0.01, across + 0.01);
            Assert.InRange(fit.WorldCentre.Y, 19.99, 20.01);
        }

        // ---------- the edges ----------

        [Fact]
        public void A_scene_smaller_than_the_cap_shows_is_fitted_at_the_cap_in_the_middle()
        {
            Scene scene = Of(Line(0, 0, 0.002, 0), Line(0, 0, 0, 0.001));

            ViewTransform fit = LabelledFit.Of(scene, Pane, 96, 500, DrawingSamples.Box);

            Assert.Equal(500, fit.Scale);
            Assert.Equal(0.001, fit.WorldCentre.X, 6);
            Assert.Equal(0.0005, fit.WorldCentre.Y, 6);
        }

        [Theory]
        [InlineData(32, 300)]
        [InlineData(400, 33)]
        [InlineData(0, 0)]
        public void A_pane_with_no_room_inside_its_margin_is_fitted_by_the_extents(int width, int height)
        {
            Scene scene = Of(Line(0, 0, 10, 0), Line(0, 0, 0, 5), Text(10, 0, "RIGHT", LabelAlignment.MiddleLeft));
            var pane = new Size(width, height);

            ViewTransform fit = Fit(scene, pane, 96);

            Assert.Equal(ByExtents(scene, pane, 96).Scale, fit.Scale, 12);
            Assert.Equal(new Point2(5, 2.5), fit.WorldCentre);
        }

        [Fact]
        public void An_empty_scene_is_fitted_as_the_extents_are_and_draws_nothing()
        {
            Scene scene = Of();

            ViewTransform fit = Fit(scene, Pane, 96);

            Assert.Equal(ByExtents(scene, Pane, 96).Scale, fit.Scale);
            Assert.True(LabelledFit.Drawn(scene, fit, DrawingSamples.Box).IsEmpty);
        }

        [Fact]
        public void What_it_is_given_is_checked()
        {
            Scene scene = Of(Line(0, 0, 10, 0));
            ViewTransform view = ByExtents(scene, Pane, 96);

            Assert.Equal("scene", Assert.Throws<ArgumentNullException>(() => LabelledFit.Of(null, Pane, 96, NoCap, DrawingSamples.Box)).ParamName);
            Assert.Equal("measure", Assert.Throws<ArgumentNullException>(() => LabelledFit.Of(scene, Pane, 96, NoCap, null)).ParamName);
            Assert.Equal("mostScale", Assert.Throws<ArgumentOutOfRangeException>(() => LabelledFit.Of(scene, Pane, 96, 0, DrawingSamples.Box)).ParamName);
            Assert.Equal("mostScale", Assert.Throws<ArgumentOutOfRangeException>(() => LabelledFit.Of(scene, Pane, 96, double.NaN, DrawingSamples.Box)).ParamName);
            Assert.Equal("dpi", Assert.Throws<ArgumentOutOfRangeException>(() => LabelledFit.Of(scene, Pane, 0, NoCap, DrawingSamples.Box)).ParamName);
            Assert.Equal("scene", Assert.Throws<ArgumentNullException>(() => LabelledFit.Drawn(null, view, DrawingSamples.Box)).ParamName);
            Assert.Equal("at", Assert.Throws<ArgumentNullException>(() => LabelledFit.Drawn(scene, null, DrawingSamples.Box)).ParamName);
            Assert.Equal("measure", Assert.Throws<ArgumentNullException>(() => LabelledFit.Drawn(scene, view, null)).ParamName);
        }

        // ---------- helpers ----------

        private static ViewTransform Fit(Scene scene, Size pane, double dpi) => LabelledFit.Of(scene, pane, dpi, NoCap, DrawingSamples.Box);

        private static ViewTransform ByExtents(Scene scene, Size pane, double dpi)
            => ViewTransform.Fit(scene.Extents, pane, dpi, LabelledFit.MarginDip, scene.VerticalExaggeration);

        // A label's four corners on the device, worked out apart from the fit: its box turned about its anchor.
        private static PointF[] Corners(DrawingLabel label, ViewTransform view)
        {
            SizeF box = DrawingSamples.Box(label, view.DeviceLength(label.Em, label.Unit));
            (double across, double down) = DrawingLabel.BoxOffset(label.Alignment);
            PointF at = view.ToDevice(label.Anchor);
            double turn = view.ToDeviceAngle(label.Angle);
            return new[] { (0, 0), (1, 0), (0, 1), (1, 1) }.Select(c =>
            {
                double x = (across + c.Item1) * box.Width, y = (down + c.Item2) * box.Height;
                return new PointF((float)(at.X + x * Math.Cos(turn) - y * Math.Sin(turn)), (float)(at.Y + x * Math.Sin(turn) + y * Math.Cos(turn)));
            }).ToArray();
        }

        private static RectangleF DeviceBox(ViewTransform view, Bounds of)
        {
            PointF topLeft = view.ToDevice(new Point2(of.MinX, of.MaxY)), bottomRight = view.ToDevice(new Point2(of.MaxX, of.MinY));
            return RectangleF.FromLTRB(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);
        }

        private static Scene Of(params Primitive[] shapes)
            => new Scene(new Point2(0, 0), new[] { new Layer("all", "drawing.bar.1", shapes, 0) }, 1, "v1");

        private static Polyline Line(double x1, double y1, double x2, double y2)
            => new Polyline(P1, new[] { new Point2(x1, y1), new Point2(x2, y2) }, false, new StrokeStyle("drawing.bar.1", LineKind.Solid, 2, SizeUnit.Device));

        private static DrawingLabel Text(double x, double y, string text, LabelAlignment alignment, double angle = 0)
            => new DrawingLabel(P1, new Point2(x, y), text, 14, SizeUnit.Device, alignment, angle, "drawing.annotation");
    }
}
