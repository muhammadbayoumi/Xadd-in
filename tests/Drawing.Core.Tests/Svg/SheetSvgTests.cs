using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using Xunit;

namespace Platform.Tests.Drawing.Svg
{
    /// <summary>
    /// SheetSvg (#1998): a sheet as one SVG element, from the walk that writes its PDF. The same lines, fills and texts at the
    /// same places, y running down; colours as the names of variables; no style attribute. Every sheet is built here from
    /// shapes, and what is looked at as elements is read back with XDocument, so it is well formed too. Nothing opens a window.
    /// </summary>
    public class SheetSvgTests
    {
        private const string Root = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 297 210\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\" font-family=\"Segoe UI\">";
        private const string Clip = "<clipPath id=\"p-clip1\"><path clip-rule=\"evenodd\" d=\"M20 190H120V90H20Z\"/></clipPath><g clip-path=\"url(#p-clip1)\">";

        // The machine's Segoe UI, read from the fonts folder and nowhere else, as SheetPdfTests reads it.
        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        // The model viewport: 100 × 100 mm at (20, 20), 1:50 (20 mm a metre), the scene's (0, 0) at its centre (70, 70).
        private static readonly Bounds ModelPaper = new Bounds(20, 20, 120, 120);

        // A label of 3.5 mm on paper is set at 3.5 x 2048 / 1434 mm to the em.
        private const double Em = 3.5 * 2048 / 1434;

        // A line's length as the PDF lays it out: its glyphs' advances in thousandths of an em, times the em, over a thousand.
        private static double Length(string line)
        {
            FontSubset subset = FontSubset.Of(SegoeUI, line);
            return line.Sum(c => subset.Width(subset.GlyphOf[c])) * Em / 1000;
        }

        // A number as the SVG writes it: to three places at most, halves away from zero, and never -0.
        private static string N(double value)
        {
            string number = Math.Round(value, 3, MidpointRounding.AwayFromZero).ToString("0.###", CultureInfo.InvariantCulture);
            return number == "-0" ? "0" : number;
        }

        // An A4 with one model viewport holding one layer, of the structure's role.
        private static Sheet ModelSheet(params Primitive[] primitives)
        {
            var scene = new Scene(new Point2(0, 0), new[] { new Layer("layer", "drawing.structure", primitives, 0) }, 1, "model");
            return new Sheet(SheetSize.A4, new[] { new Viewport("model", scene, PaperTransform.AtRatio(ModelPaper, 50, 1, new Point2(0, 0))) }, SamplePrint.Palette);
        }

        // The line: from (0, 1) to (1, 2), in the first bar's role, a device pixel wide.
        private static Polyline TheLine(EntityRef entity, LineKind kind = LineKind.Solid)
            => new Polyline(entity, new[] { new Point2(0, 1), new Point2(1, 2) }, false, new StrokeStyle("drawing.rail.1", kind, 1, SizeUnit.Device));

        // The label: at (0, 0), 3.5 mm on paper, bottom left, in the annotation's role, the entity bar P1-02.
        private static Label TheLabel(string text, double angle = 0, bool halo = false)
            => new Label(new EntityRef("bar", "P1-02"), new Point2(0, 0), text, 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, angle,
                         "drawing.annotation", halo);

        private static string Svg(Sheet sheet) => SheetSvg.Write(sheet, SegoeUI, "p");

        private static XDocument Read(Sheet sheet) => XDocument.Parse(Svg(sheet));

        private static string At(XElement element, string name) => (string)element.Attribute(name);

        private static XElement[] Of(XContainer element, string name) => element.Elements().Where(e => e.Name.LocalName == name).ToArray();

        [Fact]
        public void A_sheet_is_one_svg_of_its_paper_and_each_viewport_a_clipped_group()
        {
            Assert.Equal(Root + Clip +
                         "<path data-entity=\"bar:P1-02\" stroke=\"var(--drawing-rail-1,var(--drawing-ink))\" stroke-width=\"0.5\" d=\"M70 120L90 100\"/>" +
                         "</g></svg>",
                         Svg(ModelSheet(TheLine(new EntityRef("bar", "P1-02")))));
        }

        [Fact]
        public void A_shape_that_stands_for_nothing_has_no_entity()
        {
            Assert.DoesNotContain("data-entity", Svg(ModelSheet(TheLine(default(EntityRef)))));
        }

        [Fact]
        public void A_dashed_line_has_its_dashes_and_square_ends_and_the_solid_one_after_it_neither()
        {
            XElement[] paths = Of(Read(ModelSheet(TheLine(default(EntityRef), LineKind.Dashed), TheLine(default(EntityRef)))).Root, "g")
                .SelectMany(group => Of(group, "path")).ToArray();

            Assert.Equal(2, paths.Length);
            Assert.Equal("1.588 1.058", At(paths[0], "stroke-dasharray"));
            Assert.Equal("butt", At(paths[0], "stroke-linecap"));
            Assert.Null(paths[1].Attribute("stroke-dasharray"));
            Assert.Null(paths[1].Attribute("stroke-linecap"));
        }

        [Fact]
        public void An_area_is_washed_with_its_hole_open_and_the_dot_after_it_is_opaque()
        {
            var area = new Polygon(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0), new Point2(1, 1) },
                                   new[] { new[] { new Point2(0.5, 0.25), new Point2(0.75, 0.25), new Point2(0.75, 0.5) } },
                                   "drawing.rail.1", null, FillPattern.Solid);
            var dot = new Marker(default(EntityRef), new Point2(0, 0), MarkerKind.Dot, 2, SizeUnit.Paper, "drawing.rail.1");

            string svg = Svg(ModelSheet(area, dot));

            Assert.Contains("<path fill=\"var(--drawing-rail-1,var(--drawing-ink))\" fill-opacity=\"0.35\" fill-rule=\"evenodd\" " +
                            "d=\"M70 140L90 140L90 120ZM80 135L85 135L85 130Z\"/>", svg);
            Assert.Contains("<path fill=\"var(--drawing-rail-1,var(--drawing-ink))\" d=\"M71 140C71 139.448 70.552 139 70 139", svg);
        }

        [Fact]
        public void An_opaque_area_has_its_role_s_full_colour()
        {
            var area = new Polygon(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0), new Point2(1, 1) }, null, "drawing.rail.1", null, FillPattern.Opaque);
            Assert.Equal((1.0, 0.35), (area.Opacity, new Polygon(default(EntityRef), area.Outer, null, "drawing.rail.1", null).Opacity));
            Assert.Contains("<path fill=\"var(--drawing-rail-1,var(--drawing-ink))\" fill-rule=\"evenodd\" d=\"M70 140L90 140L90 120Z\"/>", Svg(ModelSheet(area)));
        }

        [Fact]
        public void Two_viewports_have_a_clip_each_and_two_drawings_share_no_id()
        {
            Scene SceneOf(Primitive primitive)
                => new Scene(new Point2(0, 0), new[] { new Layer("layer", "drawing.structure", new[] { primitive }, 0) }, 1, "model");
            var sheet = new Sheet(SheetSize.A4, new[]
            {
                new Viewport("a", SceneOf(TheLine(new EntityRef("bar", "P1-02"), LineKind.Dashed)), PaperTransform.AtRatio(ModelPaper, 50, 1, new Point2(0, 0))),
                new Viewport("b", SceneOf(TheLine(default(EntityRef))), PaperTransform.AtRatio(ModelPaper, 50, 1, new Point2(0, 0))),
            }, SamplePrint.Palette);

            XElement[] children = XDocument.Parse(SheetSvg.Write(sheet, SegoeUI, "p")).Root.Elements().ToArray();

            Assert.Equal(new[] { "clipPath", "g", "clipPath", "g" }, children.Select(e => e.Name.LocalName).ToArray());
            XElement[] clips = children.Where(e => e.Name.LocalName == "clipPath").ToArray(), groups = children.Where(e => e.Name.LocalName == "g").ToArray();
            Assert.Equal(new[] { "p-clip1", "p-clip2" }, clips.Select(clip => At(clip, "id")).ToArray());
            Assert.Equal(new[] { "url(#p-clip1)", "url(#p-clip2)" }, groups.Select(group => At(group, "clip-path")).ToArray());
            // The first viewport's last line stands for a bar, and the second's clip is written while it is remembered (rule 12).
            Assert.All(clips.Elements(), path => Assert.Null(path.Attribute("data-entity")));
            // The first viewport ends with a dashed line, whose square ends its restore takes away again (rule 10).
            Assert.Null(groups[1].Elements().Single().Attribute("stroke-linecap"));

            XElement[] again = XDocument.Parse(SheetSvg.Write(sheet, SegoeUI, "Ab-1")).Root.Elements().ToArray();

            Assert.Equal(new[] { "Ab-1-clip1", "Ab-1-clip2" }, again.Where(e => e.Name.LocalName == "clipPath").Select(clip => At(clip, "id")).ToArray());
        }

        [Fact]
        public void A_line_of_text_starts_where_the_PDF_s_does_and_is_given_its_width_and_keeps_its_spaces()
        {
            const string text = "RING 04   1:10";
            XElement element = Read(ModelSheet(TheLabel(text))).Descendants().Single(e => e.Name.LocalName == "text");

            Assert.Equal("70", At(element, "x"));
            Assert.Equal("138.745", At(element, "y"));
            Assert.Equal(N(140 + SegoeUI.Descent / (double)SegoeUI.UnitsPerEm * Em), At(element, "y"));
            Assert.Equal("4.999", At(element, "font-size"));
            Assert.Equal(N(Length(text)), At(element, "textLength"));
            Assert.Equal("preserve", (string)element.Attribute(XNamespace.Xml + "space"));
            Assert.Equal("var(--drawing-annotation,var(--drawing-ink))", At(element, "fill"));
            Assert.Equal("bar:P1-02", At(element, "data-entity"));
            Assert.Null(element.Attribute("transform"));
            Assert.Null(element.Attribute("unicode-bidi"));
            Assert.Equal(text, element.Value);
        }

        [Fact]
        public void A_turned_text_is_turned_about_its_start_anticlockwise()
        {
            XElement element = Read(ModelSheet(TheLabel("A", Math.PI / 6))).Descendants().Single(e => e.Name.LocalName == "text");

            Assert.Equal("rotate(-30 " + At(element, "x") + " " + At(element, "y") + ")", At(element, "transform"));
        }

        [Fact]
        public void A_halo_is_the_paper_s_colour_under_its_text()
        {
            XElement[] drawn = Of(Read(ModelSheet(TheLabel("A", 0, true))).Root, "g").Single().Elements().ToArray();
            XElement halo = drawn[0], text = drawn[1];

            Assert.Equal("path", halo.Name.LocalName);
            Assert.Equal("bar:P1-02", At(halo, "data-entity"));
            Assert.Equal("var(--drawing-paper)", At(halo, "fill"));
            Assert.Null(halo.Attribute("fill-opacity"));
            Assert.Equal("text", text.Name.LocalName);
            Assert.Equal("var(--drawing-annotation,var(--drawing-ink))", At(text, "fill"));

            // The PDF's box: 2 DIP round the letter, which stands on its baseline, and round its advance. The font's box stands
            // on (70, 140), so the baseline is the font's descent above that.
            double h = 2 * 25.4 / 96, y = 140 + SegoeUI.Descent * Em / SegoeUI.UnitsPerEm;
            double high = SegoeUI.VerticalExtent(SegoeUI.GlyphOf('A')).Value.Highest * Em / SegoeUI.UnitsPerEm;
            Assert.Equal(0, SegoeUI.VerticalExtent(SegoeUI.GlyphOf('A')).Value.Lowest);
            Assert.Equal("M" + N(70 - h) + " " + N(y - high - h) + "L" + N(70 + Length("A") + h) + " " + N(y - high - h) +
                         "L" + N(70 + Length("A") + h) + " " + N(y + h) + "L" + N(70 - h) + " " + N(y + h) + "Z", At(halo, "d"));
        }

        [Fact]
        public void Arabic_is_written_as_it_was_typed_and_ordered_by_its_own_first_letter()
        {
            // A word whose joined letters are narrower than the letters alone, so the two lengths differ.
            const string typed = "\u062A\u0633\u0644\u064A\u062D P1";
            XElement element = Read(ModelSheet(TheLabel(typed))).Descendants().Single(e => e.Name.LocalName == "text");

            Assert.Equal(typed, element.Value);
            Assert.Equal("plaintext", At(element, "unicode-bidi"));
            Assert.Equal(N(Length(VisualText.Of(typed))), At(element, "textLength"));
            Assert.NotEqual(N(Length(typed)), At(element, "textLength"));
        }

        [Fact]
        public void Text_and_keys_are_escaped_and_a_character_XML_refuses_is_replaced()
        {
            string text = "<b>&\"" + char.ConvertFromUtf32(0x1D400) + "\u0001";
            var label = new Label(new EntityRef("bar", "A&\"<1"), new Point2(0, 0), text, 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, "drawing.annotation");
            XElement element = Read(ModelSheet(label)).Descendants().Single(e => e.Name.LocalName == "text");

            Assert.Equal("<b>&\"" + char.ConvertFromUtf32(0x1D400) + "\uFFFD", element.Value);
            Assert.Equal("bar:A&\"<1", At(element, "data-entity"));
        }

        [Fact]
        public void A_name_with_a_line_break_or_a_tab_in_it_is_read_back_whole()
        {
            const string typed = "P\n1\tA\r-02";
            XElement path = Read(ModelSheet(TheLine(new EntityRef("bar", typed)))).Descendants().Single(e => e.Attribute("stroke") != null && e.Name.LocalName == "path");

            Assert.Equal("bar:" + typed, At(path, "data-entity"));
        }

        [Fact]
        public void Numbers_have_three_places_a_point_and_no_minus_zero()
        {
            var line = new Polyline(default(EntityRef), new[] { new Point2(12.3125, 0.0004), new Point2(100.5, 209.9999) }, false,
                                    new StrokeStyle("drawing.rail.1", LineKind.Solid, 1, SizeUnit.Device));
            var label = new Label(default(EntityRef), new Point2(-0.0002, 50), "A", 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, "drawing.annotation");
            var paper = new Scene(new Point2(0, 0), new[] { new Layer("paper", "drawing.structure", new Primitive[] { line, label }, 0) }, 1, "paper");
            var sheet = new Sheet(SheetSize.A4, new[] { Viewport.PaperSpace("paper", paper, SheetSize.A4) }, SamplePrint.Palette);
            CultureInfo was = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                string svg = SheetSvg.Write(sheet, SegoeUI, "p");

                Assert.Contains(" d=\"M12.313 210L100.5 0\"", svg);
                Assert.Contains(" x=\"0\"", svg);
            }
            finally
            {
                CultureInfo.CurrentCulture = was;
            }
        }

        [Fact]
        public void Every_stroke_fill_and_text_of_the_PDF_is_one_element()
        {
            Sheet sheet = ModelSheet(KindSamples.All(SizeUnit.Paper, new Point2(0, 0)).ToArray());
            string[] lines = SheetPdf.Content(sheet, SegoeUI, FontSubset.Of(SegoeUI, SheetPdf.TextOf(sheet))).Text.Split('\n');
            XDocument svg = Read(sheet);
            XElement[] paths = svg.Descendants().Where(e => e.Name.LocalName == "path").ToArray();

            Assert.Equal(lines.Count(line => line == "S"), paths.Count(p => p.Attribute("stroke") != null));
            Assert.Equal(lines.Count(line => line == "f"), paths.Count(p => p.Attribute("fill") != null && p.Attribute("fill-rule") == null));
            Assert.Equal(lines.Count(line => line == "f*"), paths.Count(p => p.Attribute("fill-rule") != null));
            Assert.Equal(lines.Count(line => line == "BT"), svg.Descendants().Count(e => e.Name.LocalName == "text"));
        }

        [Fact]
        public void No_colour_and_no_style_is_written()
        {
            string svg = Svg(ModelSheet(KindSamples.All(SizeUnit.Paper, new Point2(0, 0)).ToArray()));
            Match[] colours = Regex.Matches(svg.Substring(Root.Length), "(fill|stroke)=\"([^\"]*)\"").Cast<Match>().ToArray();

            Assert.DoesNotContain("style=", svg);
            Assert.NotEmpty(colours);
            Assert.All(colours, colour => Assert.StartsWith("var(--drawing-", colour.Groups[2].Value));
        }

        [Theory]
        [InlineData("drawing.rail.1", "--drawing-rail-1")]
        [InlineData("drawing.section-cut", "--drawing-section-cut")]
        [InlineData(null, "--drawing-paper")]
        public void A_role_s_variable_is_its_name(string role, string variable)
        {
            Assert.Equal(variable, SheetSvg.VariableOf(role));
        }

        [Theory]
        [InlineData("")]
        [InlineData("1a")]
        [InlineData("-a")]
        [InlineData("a b")]
        [InlineData("a\"")]
        [InlineData("\u00E9")]
        [InlineData("a\u00E9")]
        public void A_prefix_that_is_no_id_is_refused(string idPrefix)
        {
            Assert.Equal("idPrefix", Assert.Throws<ArgumentException>(() => SheetSvg.Write(ModelSheet(), SegoeUI, idPrefix)).ParamName);
        }

        [Fact]
        public void What_is_missing_is_refused()
        {
            Sheet sheet = ModelSheet();

            Assert.Equal("sheet", Assert.Throws<ArgumentNullException>(() => SheetSvg.Write(null, SegoeUI, "p")).ParamName);
            Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => SheetSvg.Write(sheet, null, "p")).ParamName);
            Assert.Equal("idPrefix", Assert.Throws<ArgumentNullException>(() => SheetSvg.Write(sheet, SegoeUI, null)).ParamName);
        }
    }
}
