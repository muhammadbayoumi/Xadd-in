using System;
using System.IO;
using System.Linq;
using System.Text;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using UglyToad.PdfPig;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    public class PdfPagesTests
    {
        private static TrueTypeFont Read(string name) => new TrueTypeFont(File.ReadAllBytes(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), name)));

        private static readonly TrueTypeFont Font = Read("segoeui.ttf");

        private static Sheet Drawing(string text, bool bold = false)
        {
            var label = new Label(default, new Point2(30, 40), text, 4, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, SheetRoles.Text);
            return Paper(SheetSize.A1, bold ? label.WithBold() : label);
        }

        private static Sheet Paper(SheetSize size, params Primitive[] shapes)
        {
            var scene = new Scene(default, new[] { new Layer("lines", SheetRoles.Text, shapes, 0) }, 1, "paper");
            return new Sheet(size, new[] { Viewport.PaperSpace("paper", scene, size) }, SamplePrint.Palette);
        }

        private static PdfPage Form(string text) => new PdfPage(210, 297, text, subset =>
            new PdfContent(subset).ShowText(20, 30, 4, 0, text));

        [Fact]
        public void One_sheet_matches_the_original_file()
        {
            var sheet = Drawing("ABC");
            var subset = FontSubset.Of(Font, SheetPdf.TextOf(sheet));
            var file = new PdfFile(Font, subset, SheetPdf.FontName);
            file.AddPage(sheet.Size.Width, sheet.Size.Height, SheetPdf.Content(sheet, Font, subset));
            Assert.Equal(file.ToBytes(), SheetPdf.Write(sheet, Font));
            Assert.Equal(file.ToBytes(), PdfPages.Write(new[] { SheetPdf.PageOf(sheet, Font) }, Font));
        }

        [Fact]
        public void A1_then_portrait_A4_keep_their_size_and_text()
        {
            var pages = new[] { SheetPdf.PageOf(Drawing("AB"), Font), Form("AZ") };
            using var pdf = PdfDocument.Open(PdfPages.Write(pages, Font));
            Assert.Equal(2, pdf.NumberOfPages);
            Check(1, 841, 594, "AB");
            Check(2, 210, 297, "AZ");

            void Check(int number, double width, double height, string text)
            {
                var page = pdf.GetPage(number);
                var box = page.MediaBox.Bounds;
                Assert.Equal(width, box.Width * 25.4 / 72, 2);
                Assert.Equal(height, box.Height * 25.4 / 72, 2);
                Assert.Equal(text, page.Text);
            }
        }

        [Fact]
        public void Different_sheets_share_one_font_and_keep_their_own_letters()
        {
            var first = SheetPdf.PageOf(Drawing("ABC"), Font);
            var last = SheetPdf.PageOf(Drawing("XYZ"), Font);
            var bytes = PdfPages.Write(new[] { first, first, new PdfPage(210, 297, "", s => new PdfContent(s)), last }, Font);
            Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(Encoding.ASCII.GetString(bytes), "/FontFile2 ").Count);
            using var pdf = PdfDocument.Open(bytes);
            Assert.Equal(new[] { "ABC", "ABC", "", "XYZ" }, pdf.GetPages().Select(p => p.Text));
        }

        [Fact]
        public void Both_pages_draw_with_the_same_complete_subset()
        {
            FontSubset first = null;
            var a = new PdfPage(210, 297, "A", s =>
            {
                first = s;
                return new PdfContent(s).ShowText(20, 30, 4, 0, "A");
            });
            var b = new PdfPage(210, 297, "Z", s =>
            {
                Assert.Same(first, s);
                return new PdfContent(s).ShowText(20, 30, 4, 0, "Z");
            });
            using var pdf = PdfDocument.Open(PdfPages.Write(new[] { a, b }, Font));
            Assert.Equal(new[] { "A", "Z" }, pdf.GetPages().Select(p => p.Text));
        }

        [Fact]
        public void Bold_sheets_share_the_bold_face()
        {
            var pages = new[] { SheetPdf.PageOf(Drawing("A", true), Font), SheetPdf.PageOf(Drawing("Z", true), Font) };
            using var pdf = PdfDocument.Open(PdfPages.Write(pages, Font, new BoldFace(Read("segoeuib.ttf"))));
            Assert.Equal(new[] { "A", "Z" }, pdf.GetPages().Select(p => p.Text));
            Assert.Contains("Bold", pdf.GetPage(1).Letters.Single().FontName);
        }

        [Fact]
        public void Missing_inputs_name_the_argument()
        {
            Assert.Throws<ArgumentNullException>("pages", () => PdfPages.Write(null, Font));
            var empty = Assert.Throws<ArgumentException>("pages", () => PdfPages.Write(Array.Empty<PdfPage>(), Font));
            Assert.Contains("at least one page", empty.Message);
            Assert.Throws<ArgumentException>("pages", () => PdfPages.Write(new[] { Form("A"), null }, Font));
            Assert.Throws<ArgumentNullException>("font", () => PdfPages.Write(new[] { Form("A") }, null));
        }

        [Fact]
        public void Drawing_failure_returns_no_partial_file()
        {
            var broken = new PdfPage(210, 297, "B", s =>
            {
                new PdfContent(s).ShowText(20, 30, 4, 0, "B");
                throw new InvalidOperationException("Interrupted");
            });
            var error = Assert.Throws<InvalidOperationException>(() => PdfPages.Write(new[] { Form("A"), broken, Form("C") }, Font));
            Assert.Equal("Interrupted", error.Message);
        }

        [Theory]
        [InlineData(100)]
        [InlineData(120)]
        public void Many_sheets(int count)
        {
            var pages = Enumerable.Range(1, count).Select(i => SheetPdf.PageOf(Drawing("Sheet" + i), Font)).ToArray();
            var bytes = PdfPages.Write(pages, Font);
            using var pdf = PdfDocument.Open(bytes);
            Assert.Equal(count, pdf.NumberOfPages);
            Assert.Equal("Sheet" + count, pdf.GetPage(count).Text);
        }
    }
}
