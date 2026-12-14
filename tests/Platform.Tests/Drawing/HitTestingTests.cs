using System;
using System.Drawing;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Hit-testing (design-shell.md 8.3): how far a point lies from what a marker, a label or a symbol draws
    /// (<see cref="HitTesting.Distance"/>), in device pixels, at grid coordinates and under exaggerations of 0.3, 1
    /// and 2. A size in metres keeps its shape under an exaggeration, drawn at the scale across (#141 part 2's
    /// decision 2), and a label is never squashed. Every distance expected here was worked out by hand.
    /// </summary>
    public class HitTestingTests
    {
        private static readonly Point2 Grid = new Point2(2_700_100.125, 1_234_050.25);
        private static readonly Size Screen = new Size(640, 480);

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
            // "AB" at 16 DIPs and 96 DPI, one line: the test's box is W = 16 by H = 20, beside and under its alignment point.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 16, SizeUnit.Device, alignment, 0, "drawing.annotation");

            Assert.Equal(expected, Far(label, view, 3, 4), 3);
        }

        [Fact]
        public void A_turned_label_is_measured_in_its_own_direction()
        {
            // "AB" at 16 DIPs, turned a quarter turn anticlockwise, its bottom left on the anchor: on the device the text
            // runs up from the anchor for W = 16, and its lines fall H = 20 to the left of it.
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 16, SizeUnit.Device, LabelAlignment.BottomLeft, Math.PI / 2, "drawing.annotation");

            Assert.Equal(0, Far(label, view, 0, 10), 3);
            Assert.Equal(0, Far(label, view, -5, 0), 3);
            Assert.Equal(5, Far(label, view, 5, 0), 3);
            Assert.Equal(4, Far(label, view, 0, 20), 3);
        }

        [Fact]
        public void A_turned_label_follows_its_direction_on_the_device_under_an_exaggeration()
        {
            // "AB" at 16 DIPs, turned π/4 anticlockwise, its bottom left on the anchor. At an exaggeration of 2 the
            // device steepens that to atan(2), and the box stays W = 16 by H = 20: the text runs up and to the right
            // along (1, 2), 2 px up for 1 px across. The first two points lie on its line, 10 px and 26 px from the
            // anchor; the third is 4 px back from the anchor along it.
            var view = new ViewTransform(100_000, 2, Grid, Screen, 96);
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 16, SizeUnit.Device, LabelAlignment.BottomLeft, Math.PI / 4, "drawing.annotation");

            Assert.Equal(0, Far(label, view, 10 / Math.Sqrt(5), 20 / Math.Sqrt(5)), 3);
            Assert.Equal(10, Far(label, view, 26 / Math.Sqrt(5), 52 / Math.Sqrt(5)), 3);
            Assert.Equal(4, Far(label, view, -4 / Math.Sqrt(5), -8 / Math.Sqrt(5)), 3);
        }

        [Fact]
        public void A_world_label_keeps_its_shape_under_an_exaggeration()
        {
            // 0.4 m at 50 px a metre, drawn at the scale across: em = 20, so W = 20 and H = 25, at every exaggeration.
            var view = new ViewTransform(50, 0.3, Grid, Screen, 96);
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 0.4, SizeUnit.World, LabelAlignment.BottomLeft, 0, "drawing.annotation");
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
            var label = new Label(new EntityRef("t", "label"), Grid, "AB", 16, SizeUnit.Device, LabelAlignment.TopLeft, 0, "drawing.annotation");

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
        private static Point2 At(ViewTransform view, double u, double v)
            => new Point2(Grid.X + u / view.Scale, Grid.Y + v / view.ScaleUp);

        /// <summary>How far that point is from the shape, with the test's box should the shape be a label.</summary>
        private static double Far(Primitive shape, ViewTransform view, double u, double v)
            => HitTesting.Distance(shape, view, At(view, u, v), Box);

        /// <summary>
        /// The test's canvas: a label's box is half an em wide for each character of its longest line, and one and a
        /// quarter em tall for each of its lines.
        /// </summary>
        private static SizeF Box(Label label, double em)
        {
            string[] lines = label.Text.Split('\n');
            return new SizeF((float)(0.5 * em * lines.Max(line => line.Length)), (float)(1.25 * em * lines.Length));
        }
    }
}
