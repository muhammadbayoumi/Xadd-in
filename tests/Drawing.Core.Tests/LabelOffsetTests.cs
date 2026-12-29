using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using Xunit;
using DrawingLabel = mbi.platform.drawing.Label;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// A label that stands off its point by a distance in its own unit (#1969, 2.34a): the same in the drawing's SVG, the
    /// fit, the picking and a flattened sheet. What the window's painter and the CAD file do with it is tested in
    /// Platform.Tests, by LabelOffsetDrawnTests and SheetCadTests.
    /// </summary>
    public class LabelOffsetTests
    {
        private static readonly EntityRef P1 = new EntityRef("pile", "P1");
        private static readonly Point2 Origin = new Point2(0, 0);

        // 11 DIP to the em, on the screen.
        private const double ElevenDip = 11 * DrawingLabel.CapHeightPerEm;

        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        private static DrawingLabel Label(double across, double up, double size = ElevenDip, SizeUnit unit = SizeUnit.Device,
                                          LabelAlignment alignment = LabelAlignment.BottomLeft, double angle = 0)
            => new DrawingLabel(P1, new Point2(0, 1), "P1", size, unit, alignment, angle, "drawing.annotation", false, across, up);

        private static Scene SceneOf(params Primitive[] shapes)
            => new Scene(Origin, new[] { new Layer("layer", "drawing.structure", shapes, 0) }, 1, "v1");

        // The pane of SceneSvgTests: 60 x 100 mm at 1:50, where the label's point is (30, 30).
        private static XElement Svg(params Primitive[] shapes)
            => XDocument.Parse(SceneSvg.Write(SceneOf(shapes), PaperTransform.AtRatio(new Bounds(0, 0, 60, 100), 50, 1, Origin), SegoeUI, PrintPalette.Default)).Root;

        // ---------- what it is ----------

        [Fact]
        public void A_label_stands_on_its_point_unless_it_is_given_an_offset()
        {
            var eight = new DrawingLabel(P1, Origin, "P1", 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0, "r");
            var nine = new DrawingLabel(P1, Origin, "P1", 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0, "r", true);

            Assert.Equal((0.0, 0.0, 0.0, 0.0), (eight.OffsetAcross, eight.OffsetUp, nine.OffsetAcross, nine.OffsetUp));
            Assert.Equal((12.0, -3.0), (Label(12, -3).OffsetAcross, Label(12, -3).OffsetUp));
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(Scene.MostSize * 1.001)]
        [InlineData(-Scene.MostSize * 1.001)]
        public void An_offset_is_a_number_a_size_could_be(double offset)
        {
            Assert.Equal("offsetAcross", Assert.Throws<ArgumentOutOfRangeException>(() => Label(offset, 0)).ParamName);
            Assert.Equal("offsetUp", Assert.Throws<ArgumentOutOfRangeException>(() => Label(0, offset)).ParamName);
        }

        [Fact]
        public void The_boxs_corner_is_the_alignments_moved_by_the_offset()
        {
            // 100 by 20, ten of the device to the label's unit: right by 30, and up by 40.
            Assert.Equal((-50.0 + 30, -10.0 - 40), Label(3, 4, alignment: LabelAlignment.Centre).BoxCorner(100, 20, 10));
            Assert.Equal((-100.0, 0.0), Label(0, 0, alignment: LabelAlignment.TopRight).BoxCorner(100, 20, 10));
        }

        [Fact]
        public void A_label_reaches_further_by_its_offsets_length()
        {
            var view = new ViewTransform(50, 1, Origin, new Size(200, 100), 144);

            Assert.Equal(1.5 * 5, Label(3, 4).DeviceReach(view) - Label(0, 0).DeviceReach(view), 9);
            Assert.Equal(Label(0, 0).Bounds, Label(3, 4).Bounds);   // on the device it adds only its point to the drawing

            Bounds with = Label(0.5, 0.25, 0.2, SizeUnit.World).Bounds, without = Label(0, 0, 0.2, SizeUnit.World).Bounds;
            Assert.Equal(0.559, with.MaxX - without.MaxX, 3);
            Assert.Equal(0.559, without.MinY - with.MinY, 3);
        }

        // ---------- the drawing's SVG ----------

        [Theory]
        [InlineData(0, 0, 0, "30", "29.27", null)]
        [InlineData(12, 3, 0, "33.175", "28.476", null)]
        [InlineData(12, 3, 90, "28.476", "26.825", "rotate(-90 28.476 26.825)")]
        public void A_label_sized_on_the_screen_stands_off_its_point_as_it_reads_and_keeps_its_mark(
            double across, double up, double degrees, string x, string y, string turn)
        {
            XElement group = Assert.Single(Svg(Label(across, up, angle: degrees * Math.PI / 180)).Elements());
            XElement text = Assert.Single(group.Elements());

            Assert.Equal("30 30", (string)group.Attribute("data-anchor"));
            Assert.Equal((x, y, turn), ((string)text.Attribute("x"), (string)text.Attribute("y"), (string)text.Attribute("transform")));
        }

        [Fact]
        public void A_label_sized_on_paper_or_in_metres_stands_off_in_its_own_unit()
        {
            XElement paper = Assert.Single(Svg(Label(-4, -2, 3.5, SizeUnit.Paper, LabelAlignment.TopRight)).Descendants(), e => e.Name.LocalName == "text");
            Assert.Equal(("20.507", "37.394"), ((string)paper.Attribute("x"), (string)paper.Attribute("y")));

            XElement metres = Assert.Single(Svg(Label(0.5, 0.25, 0.2, SizeUnit.World)).Elements());
            Assert.Equal(("text", "40", "23.566"), (metres.Name.LocalName, (string)metres.Attribute("x"), (string)metres.Attribute("y")));
        }

        // ---------- the fit ----------

        [Theory]
        [InlineData(0, 96, 19.8, 16, 284)]
        [InlineData(12, 96, 18.6, 16, 284)]
        [InlineData(12, 144, 27.9, 24, 426)]
        public void The_fit_leaves_room_for_the_offset_too(double across, int dpi, double scale, double left, double right)
        {
            var line = new Polyline(P1, new[] { Origin, new Point2(10, 0) }, false, new StrokeStyle("drawing.rail.1", LineKind.Solid, 1, SizeUnit.Device));
            var label = new DrawingLabel(P1, new Point2(10, 0), "ABCDEFGHIJ", 14 * DrawingLabel.CapHeightPerEm, SizeUnit.Device, LabelAlignment.MiddleLeft, 0,
                                         "drawing.annotation", false, across, 0);
            Scene scene = SceneOf(line, label);

            ViewTransform fit = LabelledFit.Of(scene, new Size(300 * dpi / 96, 200 * dpi / 96), dpi, 1e9, DrawingSamples.Box);

            Assert.Equal(scale, fit.Scale, 3);
            RectangleF drawn = LabelledFit.Drawn(scene, fit, DrawingSamples.Box);
            Assert.Equal(left, drawn.Left, 2);
            Assert.Equal(right, drawn.Right, 2);
        }

        // ---------- picking ----------

        [Theory]
        [InlineData(12, 7, 96, 5)]
        [InlineData(12, 7, 144, 7.5)]
        [InlineData(12, 20, 96, 0)]
        [InlineData(0, 7, 96, 0)]
        public void A_press_finds_the_label_where_it_is_drawn(double across, double dip, int dpi, double pixels)
        {
            var label = new DrawingLabel(P1, Origin, "ABCDEFGHIJ", 14 * DrawingLabel.CapHeightPerEm, SizeUnit.Device, LabelAlignment.MiddleLeft, 0,
                                         "drawing.annotation", false, across, 0);
            var view = new ViewTransform(50, 1, Origin, new Size(600, 400), dpi);

            Assert.Equal(pixels, HitTesting.Distance(label, view, new Point2(dip * dpi / 96 / view.Scale, 0), DrawingSamples.Box), 4);
        }

        // ---------- a flattened sheet ----------

        [Theory]
        [InlineData(0, 4, 2)]
        [InlineData(90, -2, 4)]
        public void A_flattened_sheet_keeps_the_offset(double degrees, double right, double up)
        {
            Point2 Corner(double across, double above)
            {
                DrawingLabel placed = Label(across, above, 3.5, SizeUnit.Paper, angle: degrees * Math.PI / 180);
                var sheet = new Sheet(SheetSize.A4, new[] { new Viewport("model", SceneOf(placed), PaperTransform.AtRatio(new Bounds(20, 20, 120, 120), 50, 1, Origin)) }, PrintPalette.Default);
                DrawingLabel flat = Assert.Single(SheetScene.Of(sheet).Layers.SelectMany(l => l.Primitives).OfType<DrawingLabel>(), l => l.Text == "P1");
                (double left, double down) = flat.BoxCorner(0, 0, 1);
                return new Point2(flat.Anchor.X + left * Math.Cos(flat.Angle) + down * Math.Sin(flat.Angle), flat.Anchor.Y + left * Math.Sin(flat.Angle) - down * Math.Cos(flat.Angle));
            }

            Point2 with = Corner(4, 2), without = Corner(0, 0);
            Assert.Equal(right, with.X - without.X, 9);
            Assert.Equal(up, with.Y - without.Y, 9);
        }
    }
}
