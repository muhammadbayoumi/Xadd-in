using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using Xunit;

namespace Platform.Tests.Drawing.Svg
{
    /// <summary>
    /// SceneSvg (#1969, 2.32): one drawing as an SVG element, from the walk that writes a sheet's PDF. It is whole and not
    /// clipped, and each label that keeps its size on the screen is a group marked with the point it stands on. What the
    /// walk writes for a sheet is held by SheetSvgTests and SheetPdfTests, which this task did not change.
    /// </summary>
    public class SceneSvgTests
    {
        private const string Root = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 60 100\" data-most=\"1000\" data-at=\"-1.5 -2.5\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\" font-family=\"Segoe UI\">";
        private const string Annotation = "drawing.annotation";

        private static readonly EntityRef Bar = new EntityRef("bar", "P1-02");
        private static readonly Point2 Origin = new Point2(0, 0);

        // The machine's Segoe UI, read from the fonts folder and nowhere else, as SheetSvgTests reads it.
        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        // The pane: higher than wide, 60 x 100 mm, at 1:50 (20 mm a metre), the scene's (0, 0) at its centre (30, 50).
        private static readonly PaperTransform Pane = PaperTransform.AtRatio(new Bounds(0, 0, 60, 100), 50, 1, Origin);

        private static Scene SceneOf(double exaggeration, params Primitive[] primitives)
            => new Scene(Origin, new[] { new Layer("layer", "drawing.structure", primitives, 0) }, exaggeration, "model");

        private static string Svg(params Primitive[] primitives) => SceneSvg.Write(SceneOf(1, primitives), Pane, SegoeUI, PrintPalette.Default);

        private static XElement Read(params Primitive[] primitives) => XDocument.Parse(Svg(primitives)).Root;

        private static Polyline Line(double toX) => new Polyline(default(EntityRef), new[] { Origin, new Point2(toX, 0) }, false,
                                                                 new StrokeStyle("drawing.rail.1", LineKind.Solid, 1, SizeUnit.Device));

        private static Label TheLabel(string text, double size, SizeUnit unit, double angle = 0, bool halo = false)
            => new Label(Bar, new Point2(0, 1), text, size, unit, LabelAlignment.BottomLeft, angle, Annotation, halo);

        private static string At(XElement element, string name) => (string)element.Attribute(name);

        private static XElement[] Of(XContainer element, string name) => element.Descendants().Where(e => e.Name.LocalName == name).ToArray();

        // The one group the drawing holds, right inside its svg.
        private static XElement TheGroup(XElement svg) => Assert.Single(svg.Elements(), e => e.Name.LocalName == "g");

        [Fact]
        public void The_corner_is_in_metres_along_the_papers_axes()
        {
            var scene = SceneOf(2, new Polyline(Bar, new[] { new Point2(-4.000123, 3), new Point2(1, 7.000002) }, false,
                new StrokeStyle(Annotation, LineKind.Solid, 1, SizeUnit.Device)));
            Assert.Equal("-4.000123 -14.000004", At(XElement.Parse(SceneSvg.Write(scene, SceneSvg.PaperOf(scene, 10), SegoeUI, PrintPalette.Default)), "data-at"));
        }

        [Fact]
        public void A_part_of_a_sheet_says_what_stands_at_the_svgs_own_zero()
        {
            // The part is 200 mm into its sheet, and 20 mm of paper are a metre: its left edge is 0.
            var scene = SceneOf(1, new Polyline(Bar, new[] { new Point2(0, 0), new Point2(5, 5) }, false,
                new StrokeStyle(Annotation, LineKind.Solid, 1, SizeUnit.Device)));
            var paper = new PaperTransform(new Bounds(200, 0, 300, 100), 20, 1, new Point2(2.5, 2.5));
            var svg = XElement.Parse(SceneSvg.Write(scene, paper, SegoeUI, PrintPalette.Default));
            Assert.Equal("200 0 100 100", At(svg, "viewBox"));
            Assert.Equal("-10 -5", At(svg, "data-at"));
        }

        [Fact]
        public void A_scene_with_no_layer_is_an_empty_svg_of_its_rectangle()
        {
            Assert.Equal(Root + "</svg>", SceneSvg.Write(new Scene(Origin, new Layer[0], 1, "model"), Pane, SegoeUI, PrintPalette.Default));
        }

        [Fact]
        public void The_view_starts_at_the_rectangles_left_edge_and_its_top()
        {
            string svg = SceneSvg.Write(SceneOf(1, Line(1)), PaperTransform.AtRatio(new Bounds(10, 20, 70, 120), 50, 1, Origin), SegoeUI, PrintPalette.Default);

            Assert.Contains("viewBox=\"10 0 60 100\"", svg);
            Assert.Contains("d=\"M40 50L60 50\"", svg);
        }

        [Fact]
        public void A_line_past_the_rectangle_is_drawn_whole()
        {
            string svg = Svg(Line(3));

            Assert.Contains("d=\"M30 50L90 50\"", svg);
            Assert.DoesNotContain("clipPath", svg);
            Assert.DoesNotContain("<g", svg);
        }

        [Fact]
        public void A_whole_circle_is_one_closed_curve()
        {
            XElement svg = Read(new Arc(default(EntityRef), Origin, 1, 0, 2 * Math.PI, new StrokeStyle("drawing.rail.1", LineKind.Solid, 1, SizeUnit.Device)));

            string path = At(Assert.Single(Of(svg, "path")), "d");
            Assert.StartsWith("M50 50C", path);
            Assert.EndsWith("Z", path);
            Assert.DoesNotContain("L", path);
        }

        [Fact]
        public void An_area_that_prints_white_is_washed_as_the_window_washes_it()
        {
            XElement svg = Read(new Polygon(default(EntityRef), new[] { Origin, new Point2(1, 0), new Point2(1, 1) }, null,
                                            DrawingRoles.ConcreteArea, null, FillPattern.Solid));

            XElement path = Assert.Single(Of(svg, "path"));
            Assert.Equal("var(--drawing-concrete-area,var(--drawing-ink))", At(path, "fill"));
            Assert.Equal("0.35", At(path, "fill-opacity"));
        }

        // ---------- the labels ----------

        [Fact]
        public void A_label_sized_on_the_screen_is_a_group_marked_with_its_point()
        {
            XElement group = TheGroup(Read(TheLabel("P1", 11 * Label.CapHeightPerEm, SizeUnit.Device)));

            Assert.Equal("data-anchor", Assert.Single(group.Attributes()).Name.LocalName);
            Assert.Equal("30 30", At(group, "data-anchor"));
            XElement text = Assert.Single(group.Elements());
            Assert.Equal("text", text.Name.LocalName);
            Assert.Equal("30", At(text, "x"));
            Assert.Equal("2.91", At(text, "font-size"));
            Assert.Equal("bar:P1-02", At(text, "data-entity"));
        }

        [Fact]
        public void A_label_sized_on_paper_is_one_group_of_its_halo_and_all_its_lines()
        {
            XElement group = TheGroup(Read(TheLabel("P1\n20T25", 3.5, SizeUnit.Paper, 0, true)));

            Assert.Equal("30 30", At(group, "data-anchor"));
            Assert.Equal(new[] { "path", "text", "text" }, group.Elements().Select(e => e.Name.LocalName));
            Assert.Equal(new[] { "P1", "20T25" }, Of(group, "text").Select(e => e.Value));
            Assert.All(Of(group, "text"), text => Assert.Equal("4.999", At(text, "font-size")));
        }

        [Fact]
        public void A_turned_label_keeps_its_turn_inside_its_group()
        {
            XElement group = TheGroup(Read(TheLabel("P1", 3.5, SizeUnit.Paper, Math.PI / 6)));

            Assert.Null(group.Attribute("transform"));
            Assert.StartsWith("rotate(-30 ", At(Assert.Single(Of(group, "text")), "transform"));
        }

        [Fact]
        public void A_label_sized_in_metres_grows_with_the_drawing_so_it_has_no_mark()
        {
            XElement svg = Read(TheLabel("P1", 0.2, SizeUnit.World, 0, true));

            Assert.Empty(Of(svg, "g"));
            Assert.Equal("5.713", At(Assert.Single(Of(svg, "text")), "font-size"));
        }

        [Fact]
        public void A_dimensions_text_is_marked_and_its_lines_are_not()
        {
            XElement svg = Read(new Dimension(default(EntityRef), Origin, new Point2(1, 0), -0.5, "2000", 3.5, SizeUnit.Paper, null, Annotation));

            // The lines come first, so the figure's halo hides those that run behind it.
            XElement group = svg.Elements().Last();
            Assert.Equal("40 59.471", At(group, "data-anchor"));
            Assert.Equal(new[] { "path", "text" }, group.Elements().Select(e => e.Name.LocalName));
            Assert.Equal(Enumerable.Repeat("path", 5), svg.Elements().Take(5).Select(e => e.Name.LocalName));
        }

        [Theory]
        [InlineData("2000")]
        [InlineData("(100 kg)")]
        public void A_dimensions_halo_stays_on_its_side_of_its_point_so_no_zoom_takes_it_over_the_line(string text)
        {
            // The page scales the group about its point, which stands off the line: what is on the text's side of the point
            // stays there at every zoom. y runs down.
            XElement svg = Read(new Dimension(default(EntityRef), Origin, new Point2(1, 0), -0.5, text, 3.5, SizeUnit.Paper, null, Annotation));

            XElement group = TheGroup(svg);
            double point = double.Parse(At(group, "data-anchor").Split(' ')[1], CultureInfo.InvariantCulture);
            string[] corners = At(Assert.Single(Of(group, "path")), "d").TrimEnd('Z').Split('M', 'L').Skip(1).ToArray();
            Assert.Equal(4, corners.Length);
            Assert.All(corners, corner => Assert.True(double.Parse(corner.Split(' ')[1], CultureInfo.InvariantCulture) < point, corner));
        }

        [Theory]
        [InlineData(SizeUnit.Device, 8)]   // and the three markers, which keep their size on the screen only when sized on it
        [InlineData(SizeUnit.Paper, 5)]
        [InlineData(SizeUnit.World, 0)]
        public void Two_labels_and_three_dimensions_are_marked_and_a_symbols_text_is_not(SizeUnit unit, int marked)
        {
            XElement svg = Read(KindSamples.All(unit, Origin).ToArray());

            Assert.Equal(8, Of(svg, "text").Length);
            XElement[] groups = Of(svg, "g");
            Assert.Equal(marked, groups.Length);
            Assert.All(groups, group => Assert.NotNull(group.Attribute("data-anchor")));
            Assert.All(Of(svg, "text").Where(text => (At(text, "data-entity") ?? "").EndsWith(":symbol") || (At(text, "data-entity") ?? "").EndsWith(":scale-bar")),
                       text => Assert.Same(svg, text.Parent));
        }

        [Fact]
        public void An_exaggeration_moves_the_mark_and_does_not_squeeze_the_text()
        {
            string svg = SceneSvg.Write(SceneOf(0.5, TheLabel("P1", 3.5, SizeUnit.Paper)),
                                        PaperTransform.AtRatio(new Bounds(0, 0, 60, 100), 50, 0.5, Origin), SegoeUI, PrintPalette.Default);

            XElement group = TheGroup(XDocument.Parse(svg).Root);
            Assert.Equal("30 40", At(group, "data-anchor"));
            Assert.Equal("4.999", At(Assert.Single(Of(group, "text")), "font-size"));
        }

        [Fact]
        public void A_marker_sized_on_the_screen_is_a_group_marked_with_its_point_and_any_other_is_not()
        {
            Marker Ring(SizeUnit unit, double size) => new Marker(Bar, new Point2(0, 1), MarkerKind.Ring, size, unit, "drawing.rail.1");

            XElement group = TheGroup(Read(Ring(SizeUnit.Device, 18)));
            Assert.Equal("data-anchor", Assert.Single(group.Attributes()).Name.LocalName);
            Assert.Equal("30 30", At(group, "data-anchor"));
            Assert.StartsWith("M32.381 30", At(Assert.Single(group.Elements()), "d"));
            Assert.Empty(Of(Read(Ring(SizeUnit.Paper, 4)), "g"));
            Assert.Empty(Of(Read(Ring(SizeUnit.World, 0.5)), "g"));
        }

        [Theory]
        [InlineData(SizeUnit.Device)]
        [InlineData(SizeUnit.Paper)]
        public void A_sheet_has_no_mark(SizeUnit unit)
        {
            var sheet = new Sheet(SheetSize.A4, new[]
            {
                new Viewport("model", new Scene(Origin, new[] { new Layer("layer", "drawing.structure", KindSamples.All(unit, Origin).Concat(new[] { TheLabel("Long", 4, unit).WithShort("L") }).ToArray(), 3) }, 1, "model"), PaperTransform.AtRatio(new Bounds(20, 20, 120, 120), 50, 1, Origin)),
            }, PrintPalette.Default);

            string svg = SheetSvg.Write(sheet, SegoeUI, "p");
            Assert.DoesNotContain("data-anchor", svg);
            Assert.DoesNotContain("data-short", svg);
            Assert.DoesNotContain("data-most", svg);
            Assert.DoesNotContain("data-hit", svg);
        }

        [Fact]
        public void Only_the_new_label_offers_escaped_short_text()
        {
            Label whole = TheLabel("Long", 11 * Label.CapHeightPerEm, SizeUnit.Device);
            Label copy = whole.WithShort("A<&\"");
            Assert.Null(whole.Short);
            Assert.Equal(whole.Text, copy.Text);
            XElement group = TheGroup(Read(copy));
            Assert.Equal(new[] { "data-anchor", "data-short" }, group.Attributes().Select(a => a.Name.LocalName));
            Assert.Equal("A<&\"", At(group, "data-short"));
            Assert.Throws<ArgumentException>(() => whole.WithShort(""));
            Assert.Throws<ArgumentException>(() => whole.WithShort("  "));
        }

        // ---------- what the page is told ----------

        [Fact]
        public void A_shape_and_a_label_say_their_layers_priority_when_it_is_not_0()
        {
            var line = new Polyline(Bar, new[] { Origin, new Point2(1, 0) }, false, new StrokeStyle("drawing.rail.1", LineKind.Solid, 1, SizeUnit.Device));
            Label label = TheLabel("P1", 3.5, SizeUnit.Paper);
            var scene = new Scene(Origin, new[]
            {
                new Layer("low", "drawing.structure", new Primitive[] { line, label }, 0),
                new Layer("high", "drawing.structure", new Primitive[] { line, label, Line(1) }, 2),
                new Layer("low again", "drawing.structure", new Primitive[] { line }, 0),
            }, 1, "model");

            XElement svg = XDocument.Parse(SceneSvg.Write(scene, Pane, SegoeUI, PrintPalette.Default)).Root;

            Assert.Equal(new[] { null, "2", null, null }, Of(svg, "path").Select(p => At(p, "data-hit")));   // the third stands for nothing
            Assert.Equal(new[] { null, "2" }, Of(svg, "text").Select(t => At(t, "data-hit")));
        }

        [Fact]
        public void The_paper_of_a_scene_is_its_extents_and_1_mm_at_least()
        {
            // The site plan's five piles, with the room round them: 8.16 by 4.56 m.
            Scene plan = SceneOf(1, new Polyline(Bar, new[] { new Point2(-0.48, -0.48), new Point2(7.68, 4.08) }, false, new StrokeStyle("r", LineKind.Solid, 1, SizeUnit.Device)));
            PaperTransform paper = SceneSvg.PaperOf(plan, 40);
            Assert.Equal((0.0, 0.0), (paper.Paper.MinX, paper.Paper.MinY));
            Assert.Equal(326.4, paper.Paper.Width, 9);
            Assert.Equal(182.4, paper.Paper.Height, 9);
            Assert.Equal(0, paper.ToPaper(new Point2(-0.48, -0.48)).X, 9);
            Assert.Equal(182.4, paper.ToPaper(new Point2(7.68, 4.08)).Y, 9);

            Assert.Equal(91.2, SceneSvg.PaperOf(SceneOf(0.5, plan.Layers[0].Primitives.ToArray()), 40).Paper.Height, 9);
            Assert.Equal((400.0, 1.0), (SceneSvg.PaperOf(SceneOf(1, Line(10)), 40).Paper.Width, SceneSvg.PaperOf(SceneOf(1, Line(10)), 40).Paper.Height));
            Assert.Equal((1.0, 1.0), (SceneSvg.PaperOf(new Scene(Origin, new Layer[0], 1, "model"), 40).Paper.Width, SceneSvg.PaperOf(new Scene(Origin, new Layer[0], 1, "model"), 40).Paper.Height));
            Assert.Equal("scene", Assert.Throws<ArgumentNullException>(() => SceneSvg.PaperOf(null, 40)).ParamName);
        }

        // ---------- what it is given ----------

        [Fact]
        public void The_culture_changes_nothing()
        {
            Label label = TheLabel("P1", 11 * Label.CapHeightPerEm, SizeUnit.Device);
            string expected = Svg(label);
            CultureInfo was = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal(expected, Svg(label));
            }
            finally
            {
                CultureInfo.CurrentCulture = was;
            }
        }

        [Fact]
        public void What_it_is_given_is_checked()
        {
            Scene scene = SceneOf(1, Line(1));

            Assert.Equal("scene", Assert.Throws<ArgumentNullException>(() => SceneSvg.Write(null, Pane, SegoeUI, PrintPalette.Default)).ParamName);
            Assert.Equal("paper", Assert.Throws<ArgumentNullException>(() => SceneSvg.Write(scene, null, SegoeUI, PrintPalette.Default)).ParamName);
            Assert.Equal("print", Assert.Throws<ArgumentNullException>(() => SceneSvg.Write(scene, Pane, SegoeUI, null)).ParamName);
            Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => SceneSvg.Write(scene, Pane, null, PrintPalette.Default)).ParamName);
            Assert.Equal("paper", Assert.Throws<ArgumentException>(() => SceneSvg.Write(SceneOf(0.5, Line(1)), Pane, SegoeUI, PrintPalette.Default)).ParamName);
            Assert.Equal("text", Assert.Throws<ArgumentException>(() => Svg(TheLabel("A\ud800", 11, SizeUnit.Device))).ParamName);
        }
    }
}
