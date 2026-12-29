using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using UglyToad.PdfPig;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    /// <summary>
    /// The sheet's PDF with Arabic text (#1265): each Arabic line shaped and in display order, and a Latin-only sheet
    /// written byte for byte as before the shaping pass. Nothing opens a window.
    /// </summary>
    public class SheetPdfArabicTests
    {
        private static readonly byte[] SegoeUIBytes =
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));

        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(SegoeUIBytes);

        // The SHA-256 of the Windows 11 Segoe UI the pinned bytes were measured on, as PdfTextTests pins it.
        private const string MeasuredSegoeUI = "704eada12961a27fd271f7d3b09e2066520e758390c1776744eff430fee30f6e";

        // The SHA-256 of the Latin sheet's file as the shaping pass (#1265) leaves it, with a dimension's text standing
        // beside its line and written after it, over the white box of its letters (#1328 part a1, #1344), and a size the
        // capitals' height (#1261): measured on 2026-12-27, on a machine whose Segoe UI is the measured font (MeasuredSegoeUI).
        private const string LatinSheetBefore = "2486c612835bd4e91c4803287fee9c599b34209e1572893559e9659284b5501a";

        // The SHA-256 of the same file with its streams unpacked and up to its table of offsets. .NET 8 packs the same content
        // into other bytes than .NET Framework, so this is what both write (#1956 task 11).
        private const string LatinSheetUnpacked = "7919345c1ef2b5a0195e74bd651c0778d3752cd2db9d8204e42bf4b6f01e6b84";

        private static readonly Bounds ModelPaper = new Bounds(20, 20, 120, 120);

        private const string Dimensions = "drawing.dimension";

        private static string Sha256(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        private static Label LabelOf(string text, double x, double y)
            => new Label(default(EntityRef), new Point2(x, y), text, 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, Dimensions);

        // The file as text, one character a byte: each packed stream in its unpacked form with its unpacked length, and nothing
        // from the table of offsets on, since the offsets follow the packed lengths.
        private static byte[] Unpacked(byte[] file)
        {
            Encoding bytes = Encoding.GetEncoding(28591);
            string text = bytes.GetString(file);
            var unpacked = new StringBuilder();
            int at = 0;
            foreach (Match head in Regex.Matches(text, @"<< /Length (\d+)([^>]*) /Filter /FlateDecode >>\nstream\n"))
            {
                int packed = int.Parse(head.Groups[1].Value, CultureInfo.InvariantCulture), start = head.Index + head.Length;
                using (var read = new DeflateStream(new MemoryStream(file, start + 2, packed - 2), CompressionMode.Decompress))   // past zlib's two bytes
                using (var whole = new MemoryStream())
                {
                    read.CopyTo(whole);
                    unpacked.Append(text, at, head.Index - at).Append("<< /Length ").Append(whole.Length).Append(head.Groups[2].Value)
                            .Append(" >>\nstream\n").Append(bytes.GetString(whole.ToArray()));
                }
                at = start + packed;
            }
            unpacked.Append(text, at, text.LastIndexOf("\nxref\n", StringComparison.Ordinal) - at);
            return bytes.GetBytes(unpacked.ToString());
        }

        // An A4 with its frame and one 1:50 model viewport holding the given labels.
        private static Sheet SheetOf(params string[] texts)
        {
            SheetSize size = SheetSize.A4;
            var paper = new Scene(new Point2(0, 0), new[] { SheetFrame.Build(size, SheetFrame.DefaultMarginMm) }, 1, "paper");
            var labels = texts.Select((text, i) => (Primitive)LabelOf(text, -2, 2 - 0.5 * i)).ToArray();
            var model = new Scene(new Point2(0, 0), new[]
            {
                new Layer("dims", Dimensions, new Primitive[]
                {
                    new Dimension(default(EntityRef), new Point2(-1, -1), new Point2(1, -1), -0.5, "\x2212" + "1.250", 3.5, SizeUnit.Paper, null, Dimensions),
                }.Concat(labels).ToArray(), 0),
            }, 1, "model");
            return new Sheet(size, new[]
            {
                Viewport.PaperSpace("paper", paper, size),
                new Viewport("model", model, PaperTransform.AtRatio(ModelPaper, 50, 1, new Point2(0, 0))),
            }, PrintPalette.Default);
        }

        private static Sheet LatinSheet()
            => SheetOf("P1", "12\x00D8" + "16 (A) [B] <C>", "Dimensions in metres: 1,250.5 m / 45%", "Line one\nLine two");

        [Fact]
        public void A_Latin_only_sheet_is_written_byte_for_byte_as_before()
        {
            byte[] bytes = SheetPdf.Write(LatinSheet(), SegoeUI);
            // The bytes hang on the machine's Segoe UI: pinned where it is the one they were measured on.
            if (Sha256(SegoeUIBytes) != MeasuredSegoeUI) return;
            Assert.Equal(LatinSheetUnpacked, Sha256(Unpacked(bytes)));
#if NETFRAMEWORK
            Assert.Equal(LatinSheetBefore, Sha256(bytes));
#endif
        }

        [Theory]
        [InlineData("de-DE")]   // a decimal comma
        [InlineData("ar-SA")]
        public void The_file_is_the_same_whatever_language_the_computer_speaks(string culture)
            => Assert.Equal(SheetPdf.Write(LatinSheet(), SegoeUI), Editing.Under.Culture(culture, () => SheetPdf.Write(LatinSheet(), SegoeUI)));

        [Fact]
        public void A_Latin_only_sheet_s_text_is_its_labels_as_they_are()
            => Assert.Equal("\x2212" + "1.250P112\x00D8" + "16 (A) [B] <C>Dimensions in metres: 1,250.5 m / 45%Line oneLine two",
                SheetPdf.TextOf(LatinSheet()));

        // The issue's words (#1265): a name, a word with lam-alef, and a pile mark with Latin and digits.
        private const string Name = "\u0645\u062D\u0645\u062F";
        private const string Foundations = "\u0627\u0644\u0623\u0633\u0627\u0633\u0627\u062A";
        private const string Pile = "\u062E\u0627\u0632\u0648\u0642 P1 \u00D8" + "25";

        // Each line as drawn, left to right: its presentation forms and its Latin.
        private static readonly int[] NameDrawn = { 0xFEAA, 0xFEE4, 0xFEA4, 0xFEE3 };
        private static readonly int[] FoundationsDrawn = { 0xFE95, 0xFE8E, 0xFEB3, 0xFE8E, 0xFEB3, 0xFEF7, 0xFE8D };
        private static readonly int[] PileDrawn = { 'P', '1', ' ', 0xD8, '2', '5', ' ', 0xFED5, 0xFEED, 0xFEAF, 0xFE8E, 0xFEA7 };

        private static string Hex(FontSubset subset, IEnumerable<int> codePoints)
            => string.Concat(codePoints.Select(c => subset.GlyphOf[c].ToString("X4", CultureInfo.InvariantCulture)));

        [Fact]
        public void Segoe_UI_has_a_glyph_for_every_presentation_form_drawn()
        {
            FontSubset subset = FontSubset.Of(SegoeUI, SheetPdf.TextOf(SheetOf(Name, Foundations, Pile)));
            Assert.Empty(subset.Missing);
            foreach (int c in NameDrawn.Concat(FoundationsDrawn).Concat(PileDrawn))
                Assert.NotEqual(0, subset.GlyphOf[c]);
        }

        [Fact]
        public void Each_Arabic_line_is_written_as_its_shaped_glyphs_in_display_order()
        {
            Sheet sheet = SheetOf(Name, Foundations, Pile);
            string text = SheetPdf.TextOf(sheet);
            Assert.Equal("\x2212" + "1.250" + string.Concat(NameDrawn.Concat(FoundationsDrawn).Concat(PileDrawn).Select(char.ConvertFromUtf32)), text);

            FontSubset subset = FontSubset.Of(SegoeUI, text);
            string content = SheetPdf.Content(sheet, SegoeUI, subset).Text;
            // The Tj operands in the order written: the dimension's, then the three labels'.
            List<string> shown = content.Split('\n').Where(line => line.EndsWith(" Tj")).Select(line => line.Substring(1, line.Length - 5)).ToList();
            Assert.Equal(4, shown.Count);
            Assert.Equal(Hex(subset, NameDrawn), shown[1]);
            Assert.Equal(Hex(subset, FoundationsDrawn), shown[2]);
            Assert.Equal(Hex(subset, PileDrawn), shown[3]);
        }

        [Fact]
        public void An_Arabic_texts_halo_is_the_box_of_its_shaped_letters()
        {
            // The name's letters end under the line where they stand alone, and on it where they are joined, as they are drawn:
            // the halo is measured on what is drawn.
            double em = 3.5 * 2048 / 1434, h = 2 * 25.4 / 96;
            double Lowest(IEnumerable<int> letters) => letters.Min(c => SegoeUI.VerticalExtent(SegoeUI.GlyphOf(c)).Value.Lowest) * em / SegoeUI.UnitsPerEm;
            double Highest(IEnumerable<int> letters) => letters.Max(c => SegoeUI.VerticalExtent(SegoeUI.GlyphOf(c)).Value.Highest) * em / SegoeUI.UnitsPerEm;
            Assert.True(Lowest(Name.Select(c => (int)c)) < Lowest(NameDrawn) - 1);
            var scene = new Scene(new Point2(0, 0), new[]
            {
                new Layer("dims", Dimensions, new[]
                {
                    new Label(default(EntityRef), new Point2(0, 0), Name, 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, Dimensions, true),
                }, 0),
            }, 1, "model");
            var sheet = new Sheet(SheetSize.A4, new[] { new Viewport("model", scene, PaperTransform.AtRatio(ModelPaper, 50, 1, new Point2(0, 0))) }, PrintPalette.Default);
            FontSubset subset = FontSubset.Of(SegoeUI, SheetPdf.TextOf(sheet));

            // The label's box stands on (70, 70), so its baseline is the font's descent above that.
            double width = NameDrawn.Sum(c => subset.Width(subset.GlyphOf[c])) / 1000.0 * em, baseline = 70 - SegoeUI.Descent * em / SegoeUI.UnitsPerEm;
            string left = PdfContent.Number(70 - h), right = PdfContent.Number(70 + width + h);
            string low = PdfContent.Number(baseline + Lowest(NameDrawn) - h), high = PdfContent.Number(baseline + Highest(NameDrawn) + h);
            Assert.Contains("1 g\n" + left + " " + high + " m\n" + right + " " + high + " l\n" + right + " " + low + " l\n" + left + " " + low + " l\nh\nf\n",
                            SheetPdf.Content(sheet, SegoeUI, subset).Text);
        }

        [Fact]
        public void Each_Arabic_line_reads_back_as_its_letters_left_to_right()
        {
            using (PdfDocument document = PdfDocument.Open(SheetPdf.Write(SheetOf(Name, Foundations, Pile), SegoeUI)))
            {
                string read = string.Concat(document.GetPage(1).Letters.Select(letter => letter.Value));
                // Each glyph copies back through ToUnicode as the letters it stands for: the name from its end, the
                // lam-alef as lam then alef with hamza, the pile mark with its Latin first.
                Assert.Contains("\u062F\u0645\u062D\u0645", read);
                Assert.Contains("\u062A\u0627\u0633\u0627\u0633\u0644\u0623\u0627", read);
                Assert.Contains("P1\u00D8" + "25\u0642\u0648\u0632\u0627\u062E", read.Replace(" ", ""));
                Assert.DoesNotContain(read, c => c >= 0xFB50 && c <= 0xFEFF);
            }
        }
    }
}
