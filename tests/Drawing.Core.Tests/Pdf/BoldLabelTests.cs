using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using UglyToad.PdfPig;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    /// <summary>Real faces in the drawing, its pages and their text measurements.</summary>
    public class BoldLabelTests
    {
        private static TrueTypeFont Read(string name) => new TrueTypeFont(File.ReadAllBytes(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), name)));

        private static readonly TrueTypeFont Regular = Read("segoeui.ttf");
        private static readonly TrueTypeFont Heavy = Read("segoeuib.ttf");

        private static Label Line(string text, double x = 20) =>
            new Label(default, new Point2(x, 145), text, 12, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, SheetRoles.Text);

        private static Scene Drawing(params Label[] labels) => new Scene(default,
            new[] { new Layer("lines", SheetRoles.Text, labels, 0) }, 1, "paper");

        private static Sheet Page(params Label[] labels) => new Sheet(SheetSize.A3,
            new[] { Viewport.PaperSpace("paper", Drawing(labels), SheetSize.A3) }, SamplePrint.Palette);

        private static int Count(byte[] pdf, string token) =>
            Encoding.ASCII.GetString(pdf).Split(new[] { token }, StringSplitOptions.None).Length - 1;

        /// <summary>Checks that supplying an unused font leaves both files identical.</summary>
        [Fact]
        public void An_unused_face_changes_no_bytes()
        {
            var sheet = Page(Line("Regular"));
            var bold = new BoldFace(Heavy);
            var bytes = SheetPdf.Write(sheet, Regular, bold);
            Assert.Equal(SheetPdf.Write(sheet, Regular), bytes);
            Assert.Equal(1, Count(bytes, "/FontFile2 "));
            Assert.Equal(SheetSvg.Write(sheet, Regular, "a"), SheetSvg.Write(sheet, Regular, "a", bold));
            Assert.False(bold.UsedFallback);
        }

        /// <summary>Reads both Unicode maps through an independent PDF reader.</summary>
        [Fact]
        public void Both_faces_copy_back_including_Arabic()
        {
            var sheet = Page(Line("ABC"), Line("XYZ \u0628", 210).WithBold());
            var bytes = SheetPdf.Write(sheet, Regular, new BoldFace(Heavy));
            Assert.Equal(2, Count(bytes, "/FontFile2 "));
            Assert.Equal(2, Count(bytes, "/ToUnicode "));
            Assert.DoesNotContain("ABC", SheetPdf.TextOf(sheet, bold: true));
            using var pdf = PdfDocument.Open(bytes);
            var page = pdf.GetPage(1);
            Assert.Equal("ABCXYZ \u0628", page.Text);
            Assert.NotEqual(page.Letters.First().FontName, page.Letters.Last().FontName);
        }

        /// <summary>Checks that the two page entry points share the same font objects.</summary>
        [Fact]
        public void A_joined_file_shares_the_faces_across_content_and_draw()
        {
            var a = Page(Line("A"));
            var b = Page(Line("B"), Line("X", 210).WithBold());
            var regular = FontSubset.Of(Regular, SheetPdf.TextOf(a, false) + SheetPdf.TextOf(b, false));
            var bold = new BoldFace(Heavy, FontSubset.Of(Heavy, SheetPdf.TextOf(a, true) + SheetPdf.TextOf(b, true)));
            Assert.Equal(new[] { (int)'X' }, bold.Subset.CodePoints);
            var file = new PdfFile(Regular, regular, SheetPdf.FontName, bold);
            file.AddPage(420, 297, SheetPdf.Content(a, Regular, regular, bold));
            var content = new PdfContent(regular);
            SheetPdf.Draw(b, Regular, regular, content, bold);
            file.AddPage(420, 297, content);
            var bytes = file.ToBytes();
            Assert.Equal(2, Count(bytes, "/FontFile2 "));
            using var pdf = PdfDocument.Open(bytes);
            Assert.Equal("A", pdf.GetPage(1).Text);
            Assert.Equal("BX", pdf.GetPage(2).Text);
        }

        /// <summary>A sheet whose every word is bold still makes a file that reads back.</summary>
        [Fact]
        public void A_sheet_of_bold_words_alone_reads_back()
        {
            using var pdf = PdfDocument.Open(SheetPdf.Write(Page(Line("Heading").WithBold()), Regular, new BoldFace(Heavy)));
            Assert.Equal("Heading", pdf.GetPage(1).Text);
        }

        /// <summary>The white ground behind bold words is as wide as the bold letters, not the regular ones.</summary>
        [Fact]
        public void A_halo_covers_the_bold_letters()
        {
            var plain = new Label(default, new Point2(20, 145), "Heading", 12, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, SheetRoles.Text, true);
            (double Ground, double Words) Widths(Label label)
            {
                var drawn = XDocument.Parse(SheetSvg.Write(Page(label), Regular, "a", new BoldFace(Heavy))).Descendants().ToArray();
                var across = System.Text.RegularExpressions.Regex.Matches((string)drawn.Last(e => e.Name.LocalName == "path").Attribute("d"), @"[ML]\s*([-\d.]+)")
                    .Cast<System.Text.RegularExpressions.Match>().Select(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                return (across.Max() - across.Min(), (double)drawn.Single(e => e.Name.LocalName == "text").Attribute("textLength"));
            }
            var regular = Widths(plain);
            var bold = Widths(plain.WithBold());
            Assert.True(bold.Words > regular.Words + 1);
            Assert.Equal(regular.Ground - regular.Words, bold.Ground - bold.Words, 2);
        }

        /// <summary>A bold heading that wraps to its pane stays bold.</summary>
        [Fact]
        public void A_wrapped_heading_stays_bold()
        {
            var heading = Line("ONE LONG HEADING", 0).WithBold().WithAnnotation(AnnotationKind.Title);
            var note = Line("NOTE", 0).WithAnnotation(AnnotationKind.Note);
            var words = AnnotationFit.ForLayer("lines")(Drawing(heading, note), new System.Drawing.Size(60, 400), 96, 1e9, DrawingSamples.Box, null)
                .Drawing.Layers.SelectMany(l => l.Primitives).OfType<Label>();
            Assert.True(words.Single(w => w.Text.Contains("\n")).Bold);
        }

        /// <summary>Checks the fallback flag, regular advances and output.</summary>
        [Fact]
        public void No_bold_face_reports_regular_output_and_width()
        {
            var missing = new BoldFace(null);
            var line = Line("Heading");
            var sheet = Page(line.WithBold());
            Assert.False(missing.UsedFallback);
            Assert.Equal(SheetPdf.Write(Page(line), Regular), SheetPdf.Write(sheet, Regular, missing));
            Assert.True(missing.UsedFallback);
            var svg = new BoldFace(null);
            Assert.Equal(SheetSvg.Write(Page(line), Regular, "a"), SheetSvg.Write(sheet, Regular, "a", svg));
            Assert.True(svg.UsedFallback);
            Assert.Equal(FontMeasure.Of(Regular)(line, 10), FontMeasure.Of(Regular, missing)(line.WithBold(), 10));
        }

        /// <summary>Fits a bold name into the exact space its regular version needs.</summary>
        [Fact]
        public void A_name_at_the_regular_limit_shrinks_by_its_bold_advance()
        {
            var line = Line("Heading");
            var measure = FontMeasure.Of(Regular, new BoldFace(Heavy));
            double room = measure(line, 10).Width;
            double width = measure(line.WithBold(), 1).Width;
            Assert.True(width * 10 > room);
            var fit = NameFit.Of(line.Text, room, 20, 10, 5, 1, 1, _ => width);
            Assert.True(fit.Fits);
            Assert.InRange(fit.Em, room / width - 0.1, room / width + 0.0001);
        }

        /// <summary>Checks the measurement callback seen by annotation layout.</summary>
        [Fact]
        public void Short_fit_measures_identical_words_in_both_faces()
        {
            var a = Line("Heading");
            var b = Line(a.Text, 220).WithBold();
            var bold = new BoldFace(Heavy);
            int height = 200;
            ShortFit.Of(Drawing(a, b), 600, ref height, 200, FontMeasure.Of(Regular), Regular,
                (source, size, dpi, most, measure, zoom) =>
                {
                    var regular = measure(a, 10);
                    var heavy = measure(b, 10);
                    Assert.True(heavy.Width > regular.Width, "ShortFit used the regular width for a bold label.");
                    return (source, LabelledFit.Of(source, size, dpi, most, measure));
                }, bold);
        }

        /// <summary>Checks the paper copy and writes a side-by-side sample with the host colours.</summary>
        [Fact]
        public void Copies_keep_weight_and_both_svgs_apply_it_only_to_the_second_line()
        {
            var a = Line("Heading 123");
            var b = Line(a.Text, 220).WithBold().WithAnnotation(AnnotationKind.Title);
            var sheet = Page(a, b);
            Assert.False(a.Bold);
            Assert.True(SheetScene.Of(sheet).Layers.SelectMany(l => l.Primitives).OfType<Label>().Last().Bold);
            var bold = new BoldFace(Heavy);
            string picture = SheetSvg.Write(sheet, Regular, "a", bold);
            // Supply the ink and text settings normally inherited from the host page.
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "BoldLabels.svg"),
                picture.Replace("<svg ", "<svg style=\"--drawing-ink:#182536;background:white;font-kerning:none;font-variant-ligatures:none\" "));
            var scene = Drawing(a, b);
            foreach (var svg in new[] { picture, SceneSvg.Write(scene, SceneSvg.PaperOf(scene, 1), Regular, sheet.Print, bold) })
            {
                var lines = XDocument.Parse(svg).Descendants().Where(e => e.Name.LocalName == "text").ToArray();
                Assert.Null(lines[0].Attribute("font-weight"));
                // The window's page allows no style written on an element (style-src 'self').
                Assert.All(lines, line => Assert.Null(line.Attribute("style")));
                Assert.Equal("bold", (string)lines[1].Attribute("font-weight"));
                Assert.True((double)lines[1].Attribute("textLength") > (double)lines[0].Attribute("textLength"));
            }
        }
    }
}
