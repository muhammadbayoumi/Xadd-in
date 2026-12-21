using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using mbi.platform.drawing.pdf;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    /// <summary>
    /// PDF text (#1125, a piece of #1106): <see cref="PdfContent.ShowText(double, double, double, double, string)"/> writing
    /// glyph numbers of the embedded Segoe UI subset, and the five font objects <see cref="PdfFile"/> writes after the
    /// pages, so that the levels print their minus sign and can be copied back as Unicode.
    /// </summary>
    public class PdfTextTests
    {
        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        // The machine's Segoe UI, read from the fonts folder and nowhere else: no test writes or installs a font (#1084).
        private static readonly byte[] SegoeUIBytes =
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));

        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(SegoeUIBytes);

        // The Segoe UI whose subset bytes the issue measured, as FontSubsetTests names it. CI's Windows Server has
        // another Segoe UI (#1158's gate), whose subset has other bytes, so another tag and another length.
        private const string MeasuredSegoeUI = "704eada12961a27fd271f7d3b09e2066520e758390c1776744eff430fee30f6e";

        private static bool IsMeasuredSegoeUI()
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(SegoeUIBytes).Select(b => b.ToString("x2"))) == MeasuredSegoeUI;
        }

        // The subset tag as the issue defines it: each of the first six bytes of the data's SHA-256, mod 26, after 'A'.
        private static string TagOf(byte[] data)
        {
            using (var sha = SHA256.Create())
                return new string(sha.ComputeHash(data).Take(6).Select(b => (char)('A' + b % 26)).ToArray());
        }

        private static string Text(params int[] codePoints) => string.Concat(codePoints.Select(char.ConvertFromUtf32));

        // The levels: MINUS SIGN, O WITH STROKE, then "0.5".
        private static readonly string Levels = Text(0x2212, 0xD8, 0x30, 0x2E, 0x35);

        private static FontSubset Subset() => FontSubset.Of(SegoeUI, Levels);

        // The file: one A1 page whose content writes the levels at (20, 30), 3.5 mm high.
        private static byte[] TheFile(FontSubset subset)
        {
            var file = new PdfFile(SegoeUI, subset, "SegoeUI");
            file.AddPage(841, 594, new PdfContent(subset).ShowText(20, 30, 3.5, 0, Levels));
            return file.ToBytes();
        }

        [Fact]
        public void Text_is_written_as_glyph_numbers()
        {
            string content = Latin1.GetString(Inflate(StreamOf(TheFile(Subset()), 4)));

            Assert.EndsWith("BT\n/F1 3.5 Tf\n1 0 0 1 20 30 Tm\n<00EE0092001300110018> Tj\nET\n", content);
        }

        [Fact]
        public void Turned_text_writes_its_angle()
        {
            // The cosine of a right angle is about 6e-17: written as 0, and its sine's negative as -1.
            string text = new PdfContent(Subset()).ShowText(0, 0, 2.5, Math.PI / 2, Levels).Text;

            Assert.Contains("\n0 1 -1 0 0 0 Tm\n", text);
        }

        [Fact]
        public void The_font_s_objects_follow_the_pages()
        {
            FontSubset subset = Subset();
            byte[] bytes = TheFile(subset);
            string text = Latin1.GetString(bytes);

            Assert.Contains("/Resources << /Font << /F1 5 0 R >> >>", text);
            string type0 = ObjectOf(text, 5);
            Assert.Contains("/Subtype /Type0", type0);
            Assert.Contains("/BaseFont /" + TagOf(subset.Data) + "+SegoeUI", type0);
            if (IsMeasuredSegoeUI())
                Assert.Contains("/BaseFont /UFITAX+SegoeUI", type0);
            Assert.Contains("/Encoding /Identity-H", type0);
            Assert.Contains("/DescendantFonts [6 0 R]", type0);
            Assert.Contains("/ToUnicode 9 0 R", type0);
            string cid = ObjectOf(text, 6);
            Assert.Contains("/CIDToGIDMap /Identity", cid);
            int widths = cid.IndexOf("/W [0 [", StringComparison.Ordinal);
            Assert.True(widths >= 0);
            Assert.True(cid.IndexOf("17 [217] 19 [539] 24 [539] 146 [754] 238 [684]", widths, StringComparison.Ordinal) > widths);
            Assert.Contains("trailer\n<< /Size 10 ", text);
        }

        [Fact]
        public void The_descriptor_gives_the_font_s_metrics_in_thousandths()
        {
            string descriptor = ObjectOf(Latin1.GetString(TheFile(Subset())), 7);

            Assert.Contains("/FontBBox [-573 -411 1999 1298]", descriptor);
            Assert.Contains("/Ascent 1079", descriptor);
            Assert.Contains("/Descent -251", descriptor);
            Assert.Contains("/CapHeight 700", descriptor);
            Assert.Contains("/FontFile2 8 0 R", descriptor);
        }

        [Fact]
        public void The_embedded_font_is_the_subset()
        {
            FontSubset subset = Subset();
            byte[] bytes = TheFile(subset);

            Assert.Contains("/Length1 " + subset.Data.Length + " ", ObjectOf(Latin1.GetString(bytes), 8));
            if (IsMeasuredSegoeUI())
                Assert.Equal(51736, subset.Data.Length);
            Assert.Equal(subset.Data, Inflate(StreamOf(bytes, 8)));
        }

        [Fact]
        public void The_text_can_be_copied_as_unicode()
        {
            string cmap = Latin1.GetString(Inflate(StreamOf(TheFile(Subset()), 9)));

            Assert.Equal(
                "/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n"
                + "/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n"
                + "/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n"
                + "5 beginbfchar\n<0011> <002E>\n<0013> <0030>\n<0018> <0035>\n<0092> <00D8>\n<00EE> <2212>\nendbfchar\n"
                + "endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n",
                cmap);
            int at = 0;
            foreach (string line in new[] { "5 beginbfchar", "<0011> <002E>", "<0013> <0030>", "<0018> <0035>", "<0092> <00D8>", "<00EE> <2212>" })
            {
                int next = cmap.IndexOf(line, at, StringComparison.Ordinal);
                Assert.True(next >= at, line);
                at = next + line.Length;
            }
        }

        [Fact]
        public void A_character_outside_the_subset_is_refused()
        {
            var outside = Assert.Throws<ArgumentException>(() => new PdfContent(Subset()).ShowText(0, 0, 3.5, 0, "A"));
            Assert.Equal("text", outside.ParamName);
            Assert.Contains("U+0041", outside.Message);

            Assert.Throws<InvalidOperationException>(() => new PdfContent().ShowText(0, 0, 3.5, 0, "A"));
        }

        [Fact]
        public void What_is_not_one_line_of_text_is_refused()
        {
            FontSubset subset = Subset();
            var content = new PdfContent(subset);

            Assert.Equal("text", Assert.Throws<ArgumentNullException>(() => content.ShowText(0, 0, 3.5, 0, null)).ParamName);
            Assert.Equal("text", Assert.Throws<ArgumentException>(() => content.ShowText(0, 0, 3.5, 0, "")).ParamName);
            Assert.Equal("text", Assert.Throws<ArgumentException>(() => content.ShowText(0, 0, 3.5, 0, "  ")).ParamName);
            Assert.Equal("text", Assert.Throws<ArgumentException>(() => content.ShowText(0, 0, 3.5, 0, "0" + "\n" + "5")).ParamName);
            Assert.Equal("sizeMm", Assert.Throws<ArgumentOutOfRangeException>(() => content.ShowText(0, 0, 0, 0, Levels)).ParamName);
            Assert.Equal("x", Assert.Throws<ArgumentOutOfRangeException>(() => content.ShowText(double.NaN, 0, 3.5, 0, Levels)).ParamName);
            Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => new PdfContent(null)).ParamName);
            Assert.Equal("fontName", Assert.Throws<ArgumentException>(() => new PdfFile(SegoeUI, subset, "Segoe UI")).ParamName);
        }

        [Fact]
        public void A_file_without_a_font_is_unchanged()
        {
            var file = new PdfFile();
            file.AddPage(841, 594, new PdfContent());
            string text = Latin1.GetString(file.ToBytes());

            Assert.Contains("/Resources << >>", text);
            Assert.Contains("/Size 5", text);
            Assert.DoesNotContain("/Font", text);
        }

        [Fact]
        public void A_character_outside_the_BMP_is_one_glyph_and_eight_hex_digits()
        {
            // Segoe UI draws nothing past U+FFFF, so this case reads Segoe UI Symbol, also in every Windows' fonts folder,
            // and takes the first code point past U+FFFF it draws, so the test holds on any version of it.
            var symbol = new TrueTypeFont(
                File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "seguisym.ttf")));
            int wide = Enumerable.Range(0x10000, 0x10000).FirstOrDefault(c => symbol.GlyphOf(c) != 0);
            Assert.True(wide != 0, "Segoe UI Symbol draws no code point past U+FFFF");
            string pair = char.ConvertFromUtf32(wide);
            FontSubset subset = FontSubset.Of(symbol, "0" + pair);
            int glyph = subset.GlyphOf[wide];
            Assert.NotEqual(0, subset.GlyphOf[0x30]);
            string g = glyph.ToString("X4"), zero = subset.GlyphOf[0x30].ToString("X4");

            // One glyph for the pair: four hex digits, not eight.
            string content = new PdfContent(subset).ShowText(0, 0, 3.5, 0, "0" + pair).Text;
            Assert.Contains("\n<" + zero + g + "> Tj\n", content);

            var file = new PdfFile(symbol, subset, "SegoeUISymbol");
            file.AddPage(841, 594, new PdfContent(subset).ShowText(0, 0, 3.5, 0, "0" + pair));
            string cmap = Latin1.GetString(Inflate(StreamOf(file.ToBytes(), 9)));
            string utf16 = ((int)pair[0]).ToString("X4") + ((int)pair[1]).ToString("X4");
            Assert.Equal(8, utf16.Length);
            Assert.Contains("\n<" + g + "> <" + utf16 + ">\n", cmap);
        }

        [Fact]
        public void A_carriage_return_and_an_angle_or_y_not_finite_are_refused()
        {
            var content = new PdfContent(Subset());

            var cr = Assert.Throws<ArgumentException>(() => content.ShowText(0, 0, 3.5, 0, "0" + "\r" + "5"));
            Assert.Equal("text", cr.ParamName);
            Assert.StartsWith("One line of text at a time: the sheet writer splits the lines.", cr.Message);
            Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => content.ShowText(0, double.NaN, 3.5, 0, Levels)).ParamName);
            Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => content.ShowText(0, double.PositiveInfinity, 3.5, 0, Levels)).ParamName);
            Assert.Equal("angle", Assert.Throws<ArgumentOutOfRangeException>(() => content.ShowText(0, 0, 3.5, double.NaN, Levels)).ParamName);
            Assert.Equal("angle", Assert.Throws<ArgumentOutOfRangeException>(() => content.ShowText(0, 0, 3.5, double.PositiveInfinity, Levels)).ParamName);
            Assert.Equal("angle", Assert.Throws<ArgumentOutOfRangeException>(() => content.ShowText(0, 0, 3.5, double.NegativeInfinity, Levels)).ParamName);
        }

        [Fact]
        public void A_file_of_two_pages_names_the_font_after_both()
        {
            FontSubset subset = Subset();
            var file = new PdfFile(SegoeUI, subset, "SegoeUI");
            file.AddPage(841, 594, new PdfContent(subset).ShowText(20, 30, 3.5, 0, Levels));
            file.AddPage(594, 420, new PdfContent(subset).ShowText(10, 10, 2.5, 0, Levels));
            string text = Latin1.GetString(file.ToBytes());

            Assert.Contains("/Resources << /Font << /F1 7 0 R >> >> /Contents 4 0 R >>", ObjectOf(text, 3));
            Assert.Contains("/Resources << /Font << /F1 7 0 R >> >> /Contents 6 0 R >>", ObjectOf(text, 5));
            Assert.DoesNotContain("/F1 5 0 R", text);
            string type0 = ObjectOf(text, 7);
            Assert.Contains("/Subtype /Type0", type0);
            Assert.Contains("/DescendantFonts [8 0 R] /ToUnicode 11 0 R", type0);
            Assert.Contains("/FontDescriptor 9 0 R", ObjectOf(text, 8));
            Assert.Contains("/FontFile2 10 0 R", ObjectOf(text, 9));
            Assert.Equal(subset.Data, Inflate(StreamOf(Latin1.GetBytes(text), 10)));
            Assert.Contains("beginbfchar", Latin1.GetString(Inflate(StreamOf(Latin1.GetBytes(text), 11))));
            Assert.Contains("trailer\n<< /Size 12 ", text);
            Assert.Contains("xref\n0 12\n", text);
        }

        [Fact]
        public void A_code_point_the_font_lacks_has_no_cmap_line()
        {
            // U+10FFFD is a private use code point of plane 16, which no Segoe UI draws.
            Assert.Equal(0, SegoeUI.GlyphOf(0x10FFFD));
            FontSubset subset = FontSubset.Of(SegoeUI, "0" + char.ConvertFromUtf32(0x10FFFD));
            string zero = subset.GlyphOf[0x30].ToString("X4");

            string cmap = CMapOf(subset);
            Assert.Contains("\n1 beginbfchar\n<" + zero + "> <0030>\nendbfchar\n", cmap);
            Assert.DoesNotContain("<0000>", cmap.Substring(cmap.IndexOf("endcodespacerange", StringComparison.Ordinal)));
        }

        [Fact]
        public void A_glyph_two_code_points_share_is_written_for_the_first()
        {
            // Two code points the machine's Segoe UI draws with one glyph, found rather than named, so the test holds on
            // any version of it; the later one goes first in the text, so "first" is the text's order, not the lower one.
            int[] pair = Enumerable.Range(0x20, 0x3000)
                .Where(c => c < 0xD800 || c > 0xDFFF)
                .GroupBy(c => SegoeUI.GlyphOf(c))
                .Where(group => group.Key != 0 && group.Count() > 1)
                .Select(group => group.Take(2).ToArray())
                .First();
            FontSubset subset = FontSubset.Of(SegoeUI, Text(pair[1], pair[0]));
            string g = subset.GlyphOf[pair[0]].ToString("X4");

            string cmap = CMapOf(subset);
            Assert.Contains("\n1 beginbfchar\n<" + g + "> <" + pair[1].ToString("X4") + ">\nendbfchar\n", cmap);
            Assert.DoesNotContain("<" + pair[0].ToString("X4") + ">", cmap);
        }

        [Fact]
        public void More_than_a_hundred_lines_are_split_into_blocks_of_a_hundred()
        {
            int[] codePoints = Enumerable.Range(0x21, 0x5E).Concat(Enumerable.Range(0xC0, 0x40))
                .Where(c => SegoeUI.GlyphOf(c) != 0).ToArray();
            FontSubset subset = FontSubset.Of(SegoeUI, Text(codePoints));
            var lines = subset.CodePoints
                .GroupBy(c => subset.GlyphOf[c])
                .Where(group => group.Key != 0)
                .OrderBy(group => group.Key)
                .Select(group => "<" + group.Key.ToString("X4") + "> <" + group.First().ToString("X4") + ">")
                .ToList();
            Assert.InRange(lines.Count, 101, 200);

            string cmap = CMapOf(subset);
            string blocks = "100 beginbfchar\n" + string.Concat(lines.Take(100).Select(line => line + "\n")) + "endbfchar\n"
                + (lines.Count - 100) + " beginbfchar\n" + string.Concat(lines.Skip(100).Select(line => line + "\n")) + "endbfchar\n";
            Assert.Contains("endcodespacerange\n" + blocks + "endcmap\n", cmap);
        }

        [Fact]
        public void A_subset_with_no_line_writes_no_block()
        {
            FontSubset subset = FontSubset.Of(SegoeUI, char.ConvertFromUtf32(0x10FFFD));
            Assert.Equal(0, subset.GlyphOf[0x10FFFD]);

            string cmap = CMapOf(subset);
            Assert.DoesNotContain("bfchar", cmap);
            Assert.Contains("endcodespacerange\nendcmap\n", cmap);
        }

        [Fact]
        public void A_file_s_font_and_its_name_are_checked()
        {
            FontSubset subset = Subset();

            foreach (string name in new[] { "", null, "Segoe-UI", "SegoeUI\u00E9" })
                Assert.Equal("fontName", Assert.Throws<ArgumentException>(() => new PdfFile(SegoeUI, subset, name)).ParamName);
            Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => new PdfFile(null, subset, "SegoeUI")).ParamName);
            Assert.Equal("subset", Assert.Throws<ArgumentNullException>(() => new PdfFile(SegoeUI, null, "SegoeUI")).ParamName);
            new PdfFile(SegoeUI, subset, "AZaz09");
        }

        [Fact]
        public void Each_font_object_s_dictionary_is_written_whole()
        {
            FontSubset subset = Subset();
            byte[] bytes = TheFile(subset);
            string text = Latin1.GetString(bytes), name = "/" + TagOf(subset.Data) + "+SegoeUI";
            string widths = string.Join(" ", subset.Glyphs.Select(g => g + " [" + subset.Width(g) + "]"));

            Assert.Equal("5 0 obj\n<< /Type /Font /Subtype /Type0 /BaseFont " + name
                + " /Encoding /Identity-H /DescendantFonts [6 0 R] /ToUnicode 9 0 R >>\n", ObjectOf(text, 5));
            Assert.Equal("6 0 obj\n<< /Type /Font /Subtype /CIDFontType2 /BaseFont " + name
                + " /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor 7 0 R /W ["
                + widths + "] /CIDToGIDMap /Identity >>\n", ObjectOf(text, 6));
            Assert.Equal("7 0 obj\n<< /Type /FontDescriptor /FontName " + name
                + " /Flags 32 /FontBBox [-573 -411 1999 1298] /ItalicAngle 0 /Ascent 1079 /Descent -251 /CapHeight 700"
                + " /StemV 80 /FontFile2 8 0 R >>\n", ObjectOf(text, 7));
            Assert.Contains("\n8 0 obj\n<< /Length " + StreamOf(bytes, 8).Length + " /Length1 " + subset.Data.Length
                + " /Filter /FlateDecode >>\nstream\n", text);
            Assert.Contains("\n9 0 obj\n<< /Length " + StreamOf(bytes, 9).Length + " /Filter /FlateDecode >>\nstream\n", text);
        }

        // The ToUnicode CMap of a one-page file in the subset, whose page writes no text.
        private static string CMapOf(FontSubset subset)
        {
            var file = new PdfFile(SegoeUI, subset, "SegoeUI");
            file.AddPage(841, 594, new PdfContent(subset));
            return Latin1.GetString(Inflate(StreamOf(file.ToBytes(), 9)));
        }

        // Object k's text, from its "k 0 obj" line to its "endobj". Each object starts a line, so the line feed before
        // its number keeps "15 0 obj" from being taken for "5 0 obj".
        private static string ObjectOf(string text, int k)
        {
            int at = text.IndexOf("\n" + k + " 0 obj\n", StringComparison.Ordinal);
            Assert.True(at >= 0, "object " + k);
            int end = text.IndexOf("\nendobj\n", at, StringComparison.Ordinal);
            return text.Substring(at + 1, end - at);
        }

        // Object k's zlib stream: the bytes between its "stream\n" and "\nendstream", read as #1119's tests read it.
        private static byte[] StreamOf(byte[] bytes, int k)
        {
            string text = Latin1.GetString(bytes);
            int at = text.IndexOf("\n" + k + " 0 obj\n", StringComparison.Ordinal);
            int start = text.IndexOf("stream\n", at, StringComparison.Ordinal) + "stream\n".Length;
            int end = text.IndexOf("\nendstream", start, StringComparison.Ordinal);
            return bytes.Skip(start).Take(end - start).ToArray();
        }

        // A zlib stream without its wrapper: 2 bytes of header before and an Adler-32 of 4 bytes after.
        private static byte[] Inflate(byte[] zlib)
        {
            using (var deflate = new DeflateStream(new MemoryStream(zlib, 2, zlib.Length - 6), CompressionMode.Decompress))
            using (var plain = new MemoryStream())
            {
                deflate.CopyTo(plain);
                return plain.ToArray();
            }
        }
    }
}
