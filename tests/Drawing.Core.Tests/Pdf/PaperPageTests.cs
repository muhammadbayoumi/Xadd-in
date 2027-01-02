using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    /// <summary>
    /// The sheet's walk on a page that is not a PDF (#1997): <see cref="SheetPdf.Draw"/> draws on <see cref="IPaperPage"/>,
    /// which is told each shape's entity, the colour role of what is stroked and filled, and each line of text as it was
    /// typed. A page that records those calls alone shows what the walk says, apart from every operator a PDF writes. Nothing
    /// opens a window.
    /// </summary>
    public class PaperPageTests
    {
        // The machine's Segoe UI, read from the fonts folder and nowhere else, as SheetPdfTests reads it (#1084).
        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        // The model viewport: 100 × 100 mm at (20, 20), 1:50 (20 mm a metre), the scene's (0, 0) at its centre (70, 70).
        private static readonly Bounds ModelPaper = new Bounds(20, 20, 120, 120);

        // The one layer's role. No shape has it, so a call that names it took the layer's role by mistake.
        private const string Structure = "drawing.structure";
        private const string Bars = "drawing.rail.1", Bars2 = "drawing.rail.2";
        private const string Concrete = "drawing.concrete", Annotation = "drawing.annotation";

        private static StrokeStyle Stroke(string role) => new StrokeStyle(role, LineKind.Solid, 1, SizeUnit.Device);

        // An A4 whose one viewport holds the primitives, on one layer.
        private static Sheet SheetOf(params Primitive[] primitives)
            => new Sheet(SheetSize.A4, new[]
            {
                new Viewport("model", new Scene(new Point2(0, 0), new[] { new Layer("layer", Structure, primitives, 0) }, 1, "model"),
                             PaperTransform.AtRatio(ModelPaper, 50, 1, new Point2(0, 0))),
            }, SamplePrint.Palette);

        private static Polyline LineOf(EntityRef entity, Point2 from, Point2 to, string role)
            => new Polyline(entity, new[] { from, to }, false, Stroke(role));

        // The unit square, (0, 0), (1, 0), (1, 1), (0, 1), filled in `fill` and outlined in the concrete's role.
        private static Polygon Square(string fill, FillPattern pattern = FillPattern.Solid)
            => new Polygon(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0), new Point2(1, 1), new Point2(0, 1) }, null, fill,
                           Stroke(Concrete), pattern);

        private static Marker MarkerOf(MarkerKind kind, string role) => new Marker(default(EntityRef), new Point2(0, 0), kind, 2, SizeUnit.Paper, role);

        [Fact]
        public void Page_without_image_support_reports_the_missing_interface()
        {
            var image = new SceneImage(new Bounds(0, 0, 1, 1), new ImageData(KindSamples.Png(2, 2)));
            Assert.Contains("IImagePage", Assert.Throws<NotSupportedException>(() => Draw(SheetOf(image))).Message);
        }

        private static Recorder Draw(Sheet sheet)
        {
            var page = new Recorder();
            SheetPdf.Draw(sheet, SegoeUI, FontSubset.Of(SegoeUI, SheetPdf.TextOf(sheet)), page);
            return page;
        }

        private static string[] StartingWith(Recorder page, string start)
            => page.Calls.Where(call => call.StartsWith(start, StringComparison.Ordinal)).ToArray();

        // A line's advance in millimetres at `em`, from the subset's widths, as the walk lays it out.
        private static double Advance(FontSubset subset, string line, double em)
            => line.Sum(c => subset.Width(subset.GlyphOf[c])) / 1000.0 * em;

        [Fact]
        public void Each_shape_names_its_entity_and_its_own_role_and_a_gray_is_written_only_when_it_changes()
        {
            Sheet sheet = SheetOf(
                LineOf(new EntityRef("bar", "P1-02"), new Point2(0, 0), new Point2(1, 0), Bars),
                LineOf(default(EntityRef), new Point2(0, 0), new Point2(1, 0), Bars2),
                LineOf(default(EntityRef), new Point2(0, 0), new Point2(1, 0), Bars2));

            // The last two lines print the first one's gray, so it is not written again; their role is given every time.
            Assert.Equal(new[]
            {
                "entity bar:P1-02", "stroke gray 0", "stroke role " + Bars, "stroke",
                "entity (none)", "stroke role " + Bars2, "stroke",
                "entity (none)", "stroke role " + Bars2, "stroke",
            }, Draw(sheet).Calls);
        }

        [Fact]
        public void An_area_names_its_fill_s_role_then_its_outline_s()
        {
            Sheet sheet = SheetOf(Square(Bars), MarkerOf(MarkerKind.Dot, Bars));

            // The dot's gray is written again: the area was drawn in a state of its own, which was restored.
            Assert.Equal(new[]
            {
                "entity (none)", "fill gray 0", "fill role " + Bars, "fill even-odd", "stroke gray 0", "stroke role " + Concrete, "stroke",
                "entity (none)", "fill gray 0", "fill role " + Bars, "fill",
            }, Draw(sheet).Calls);
        }

        [Fact]
        public void A_hatch_s_lines_are_stroked_in_its_fill_s_role()
        {
            Sheet sheet = SheetOf(Square(Bars, FillPattern.Hatch45));

            Assert.Equal(new[] { "entity (none)", "stroke gray 0", "stroke role " + Bars, "stroke", "stroke role " + Concrete, "stroke" },
                         Draw(sheet).Calls);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void An_arc_names_its_stroke_s_role(double radius)
        {
            // A metre round (0, 0) lies whole in the viewport and is drawn as curves; three metres are cut by it and drawn as chords.
            Sheet sheet = SheetOf(new Arc(default(EntityRef), new Point2(0, 0), radius, 0, Math.PI, Stroke(Bars)));

            Assert.Equal(new[] { "entity (none)", "stroke gray 0", "stroke role " + Bars, "stroke" }, Draw(sheet).Calls);
        }

        [Theory]
        [InlineData(MarkerKind.Dot, "fill")]
        [InlineData(MarkerKind.Ring, "stroke")]
        [InlineData(MarkerKind.Cross, "stroke")]
        public void A_marker_names_its_role(MarkerKind kind, string word)
        {
            Sheet sheet = SheetOf(MarkerOf(kind, Bars));

            Assert.Equal(new[] { "entity (none)", word + " gray 0", word + " role " + Bars, word }, Draw(sheet).Calls);
        }

        [Fact]
        public void A_symbol_is_drawn_in_the_symbol_s_role()
        {
            // The north arrow's head is filled, then its N written. The scale bar's line and ticks are stroked, then its length.
            const string symbol = "drawing.sheet.symbol";
            Assert.Equal(new[] { "entity (none)", "fill gray 0", "fill role " + symbol, "fill", "fill role " + symbol, "text N typed N" },
                         Draw(SheetOf(new Symbol(default(EntityRef), SymbolKind.NorthArrow, new Point2(0, 0), 40))).Calls);
            Assert.Equal(new[]
            {
                "entity (none)", "stroke gray 0", "stroke role " + symbol, "stroke", "fill gray 0", "fill role " + symbol, "text 0.529 m typed 0.529 m",
            }, Draw(SheetOf(new Symbol(default(EntityRef), SymbolKind.ScaleBar, new Point2(0, 0), 40))).Calls);
        }

        [Fact]
        public void A_halo_is_filled_in_the_paper_s_role_and_its_text_in_its_own()
        {
            Sheet sheet = SheetOf(new Label(new EntityRef("bar", "P1-02"), new Point2(0, 0), "P1", 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0,
                                           Annotation, true));

            Assert.Equal(new[]
            {
                "entity bar:P1-02", "fill gray 1", "fill role (paper)", "fill", "fill gray 0", "fill role " + Annotation, "text P1 typed P1",
            }, Draw(sheet).Calls);
        }

        [Fact]
        public void A_dimension_s_lines_and_text_take_its_role()
        {
            var entity = new EntityRef("bar", "P1-02");
            // Each strokes its five lines first, two extension lines, its line or its arc, and two ticks, then its text over its halo.
            Sheet[] sheets =
            {
                SheetOf(new Dimension(entity, new Point2(-1, 0), new Point2(1, 0), -0.5, "2000", 3.5, SizeUnit.Paper, null, Annotation)),
                SheetOf(new ArcDimension(entity, new Point2(0, 0), 1, 0, 1, 0.4, "1000", 3.5, SizeUnit.Paper, Annotation)),
            };

            foreach (Sheet sheet in sheets)
            {
                Recorder page = Draw(sheet);

                Assert.Equal(new[] { "entity bar:P1-02" }, StartingWith(page, "entity "));
                Assert.Equal(new[] { "fill role (paper)", "fill role " + Annotation }, StartingWith(page, "fill role "));
                Assert.Equal(Enumerable.Repeat("stroke role " + Annotation, 5).ToArray(), StartingWith(page, "stroke role "));
                Assert.Equal(5, page.Calls.Count(call => call == "stroke"));
                Assert.True(page.Calls.LastIndexOf("stroke") < page.Calls.IndexOf("fill role (paper)"), "A line is stroked over the text.");
            }
        }

        [Fact]
        public void Each_line_of_text_is_given_in_display_order_with_its_length_and_as_it_was_typed()
        {
            // The second line is four Arabic letters as they are typed, and as they are drawn, in display order: the letters
            // of SheetPdfArabicTests.
            const string typed = "\u0645\u062D\u0645\u062F", drawn = "\uFEAA\uFEE4\uFEA4\uFEE3";
            Sheet sheet = SheetOf(new Label(default(EntityRef), new Point2(0, 0), "P1\n" + typed, 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0,
                                           Annotation));
            FontSubset subset = FontSubset.Of(SegoeUI, "P1" + drawn);
            double em = 3.5 * 2048 / 1434;
            var page = new Recorder();

            SheetPdf.Draw(sheet, SegoeUI, subset, page);

            // Each line's length is its own, not the longest line's.
            Assert.Equal(new[] { "text P1 typed P1", "text " + drawn + " typed " + typed }, StartingWith(page, "text "));
            Assert.Collection(page.Widths,
                width => Assert.Equal(Advance(subset, "P1", em), width, 9),
                width => Assert.Equal(Advance(subset, drawn, em), width, 9));
        }

        [Fact]
        public void An_area_that_prints_white_is_left_out_and_its_outline_drawn()
        {
            Sheet sheet = SheetOf(Square(DrawingRoles.ConcreteArea));

            Assert.Equal(new[] { "entity (none)", "stroke gray 0", "stroke role " + Concrete, "stroke" }, Draw(sheet).Calls);
        }

        [Fact]
        public void What_is_missing_is_refused()
        {
            Sheet sheet = SheetOf(LineOf(default(EntityRef), new Point2(0, 0), new Point2(1, 0), Bars));
            FontSubset subset = FontSubset.Of(SegoeUI, "P1");

            Assert.Equal("sheet", Assert.Throws<ArgumentNullException>(() => SheetPdf.Draw(null, SegoeUI, subset, new Recorder())).ParamName);
            Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => SheetPdf.Draw(sheet, null, subset, new Recorder())).ParamName);
            Assert.Equal("subset", Assert.Throws<ArgumentNullException>(() => SheetPdf.Draw(sheet, SegoeUI, null, new Recorder())).ParamName);
            Assert.Equal("page", Assert.Throws<ArgumentNullException>(() => SheetPdf.Draw(sheet, SegoeUI, subset, null)).ParamName);
        }

        // A page that keeps only the calls that name an entity, a gray, a role, a painting or a line of text: every other
        // member writes nothing.
        private sealed class Recorder : IPaperPage
        {
            public List<string> Calls { get; } = new List<string>();

            public List<double> Widths { get; } = new List<double>();

            public void Entity(EntityRef entity) => Calls.Add("entity " + entity);

            public void StrokeGray(double level) => Calls.Add("stroke gray " + PdfContent.Number(level));

            public void FillGray(double level) => Calls.Add("fill gray " + PdfContent.Number(level));

            public void StrokeRole(string role) => Calls.Add("stroke role " + (role ?? "(paper)"));

            public void FillRole(string role) => Calls.Add("fill role " + (role ?? "(paper)"));

            public void Stroke() => Calls.Add("stroke");

            public void Fill() => Calls.Add("fill");

            public void FillEvenOdd() => Calls.Add("fill even-odd");

            public void ShowText(double x, double y, double sizeMm, double angle, double width, string line, string typed)
            {
                Calls.Add("text " + line + " typed " + typed);
                Widths.Add(width);
            }

            public void Save() { }

            public void Restore() { }

            public void Rectangle(double x, double y, double width, double height) { }

            public void ClipEvenOdd() { }

            public void MoveTo(double x, double y) { }

            public void LineTo(double x, double y) { }

            public void CurveTo(double x1, double y1, double x2, double y2, double x3, double y3) { }

            public void ClosePath() { }

            public void LineWidth(double mm) { }

            public void Dash(IReadOnlyList<double> mm, double phase) { }

            public void SolidLine() { }

            public void ButtCaps() { }

            public void RoundCaps() { }

            public void FillAlpha(double alpha) { }

            public void StartFixedSize(double x, double y) { }

            public void EndFixedSize() { }

            public void HitPriority(int priority) { }
        }
    }
}
