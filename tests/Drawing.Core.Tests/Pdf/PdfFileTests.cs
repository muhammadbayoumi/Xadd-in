using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using mbi.platform.drawing.pdf;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    /// <summary>
    /// The PDF writer's lowest layer (#1119, #1106): <see cref="PdfContent"/>'s operators in paper millimetres, and the
    /// PDF 1.7 file <see cref="PdfFile"/> writes around them. A file's bytes are read back as ISO-8859-1 text, one byte
    /// for each character, so a text's index is its byte's offset; a stream is inflated through DeflateStream once its
    /// zlib wrapper, 2 bytes before and 4 after, is taken off.
    /// </summary>
    public class PdfFileTests
    {
        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        private const string Start = "2.834646 0 0 2.834646 0 0 cm\n1 J 1 j\n";

        [Fact]
        public void Numbers_are_written_in_millimetres_to_four_places()
        {
            // At most four places, the half away from zero (1 / 32 is 0.03125, a tie at the fifth place), and a result
            // of zero never negative.
            Assert.Equal("10", PdfContent.Number(10));
            Assert.Equal("-2.5", PdfContent.Number(-2.5));
            Assert.Equal("1.2346", PdfContent.Number(1.23456));
            Assert.Equal("0.0313", PdfContent.Number(0.03125));
            Assert.Equal("0.0001", PdfContent.Number(0.00005));
            Assert.Equal("0", PdfContent.Number(-0.00001));
            Assert.Equal("1000000", PdfContent.Number(1000000));
            Assert.Equal("value", Assert.Throws<ArgumentOutOfRangeException>(() => PdfContent.Number(double.NaN)).ParamName);
            Assert.Equal("value", Assert.Throws<ArgumentOutOfRangeException>(() => PdfContent.Number(double.PositiveInfinity)).ParamName);
        }

        [Fact]
        public void A_page_s_content_starts_in_millimetres_with_round_ends()
        {
            var content = new PdfContent();

            // 72 / 25.4 to six places turns the page's points into millimetres; 1 J and 1 j give round caps and joins.
            Assert.Equal(Start, content.Text);
            Assert.Equal(content.Text, content.ToString());
        }

        [Fact]
        public void Each_operator_writes_its_line()
        {
            var content = new PdfContent();

            // Each operator returns the content, so one page is written as one chain.
            content.LineWidth(0.25).StrokeGray(0).FillGray(1).Dash(new[] { 3.0, 1.5 }, 0)
                .MoveTo(10, 10).LineTo(831, 10).CurveTo(1, 2, 3, 4, 5, 6).ClosePath().Stroke().SolidLine().Save()
                .Rectangle(20, 20, 280, 554).ClipEvenOdd().Fill().FillEvenOdd().Restore();

            Assert.Equal(
                Start + "0.25 w\n0 G\n1 g\n[3 1.5] 0 d\n10 10 m\n831 10 l\n1 2 3 4 5 6 c\nh\nS\n[] 0 d\nq\n20 20 280 554 re\nW* n\nf\nf*\nQ\n",
                content.Text);

            // Uneven values, so a swapped or dropped argument shows (#1119 gate, tests SHOULD-2).
            var uneven = new PdfContent().MoveTo(10, 12).Rectangle(20, 25, 280, 554).Dash(new[] { 3.0 }, 0.75);
            Assert.Equal(Start + "10 12 m\n20 25 280 554 re\n[3] 0.75 d\n", uneven.Text);
        }

        [Fact]
        public void What_cannot_be_drawn_is_refused()
        {
            var content = new PdfContent();

            // Each is refused under the name of its parameter, by the exception its contract names.
            // A line width of 0 is taken: the task refuses only one below 0 (#1119 gate, tests SHOULD-1).
            Assert.EndsWith("0 w\n", new PdfContent().LineWidth(0).Text);
            Assert.Equal("x", Assert.Throws<ArgumentOutOfRangeException>(() => content.MoveTo(double.NaN, 0)).ParamName);
            Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => content.LineTo(0, double.PositiveInfinity)).ParamName);
            Assert.Equal("y1", Assert.Throws<ArgumentOutOfRangeException>(() => content.CurveTo(1, double.NegativeInfinity, 3, 4, 5, 6)).ParamName);
            Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => content.Rectangle(20, 20, double.NaN, 554)).ParamName);
            Assert.Equal("mm", Assert.Throws<ArgumentOutOfRangeException>(() => content.LineWidth(-0.1)).ParamName);
            Assert.Equal("mm", Assert.Throws<ArgumentOutOfRangeException>(() => content.LineWidth(double.NaN)).ParamName);
            Assert.Equal("mm", Assert.Throws<ArgumentNullException>(() => content.Dash(null, 0)).ParamName);
            var pattern = Assert.Throws<ArgumentException>(() => content.Dash(new double[0], 0));
            Assert.Equal("mm", pattern.ParamName);
            // An ArgumentException's message ends with its parameter's name on .NET Framework, so its start is read.
            Assert.StartsWith("A dash pattern is one or more lengths over 0.", pattern.Message);
            Assert.StartsWith("A dash pattern is one or more lengths over 0.", Assert.Throws<ArgumentException>(() => content.Dash(new[] { 3.0, 0.0 }, 0)).Message);
            Assert.Throws<ArgumentException>(() => content.Dash(new[] { double.PositiveInfinity }, 0));
            // A length over 0 that is written as 0 at four places is refused as well (#1119 gate, code quality SHOULD-1).
            Assert.Equal("mm", Assert.Throws<ArgumentException>(() => content.Dash(new[] { 3.0, 0.00001 }, 0)).ParamName);
            Assert.Equal("phase", Assert.Throws<ArgumentOutOfRangeException>(() => content.Dash(new[] { 3.0 }, double.NaN)).ParamName);
            Assert.Equal("level", Assert.Throws<ArgumentOutOfRangeException>(() => content.StrokeGray(1.1)).ParamName);
            Assert.Equal("level", Assert.Throws<ArgumentOutOfRangeException>(() => content.FillGray(-0.1)).ParamName);
            Assert.Equal("level", Assert.Throws<ArgumentOutOfRangeException>(() => content.StrokeGray(double.NaN)).ParamName);
            Assert.Equal("There is no saved state to restore.", Assert.Throws<InvalidOperationException>(() => new PdfContent().Restore()).Message);
            content.Save().Restore();
            Assert.Throws<InvalidOperationException>(() => content.Restore());
        }

        [Fact]
        public void A_fill_opacity_is_a_graphics_state_of_its_page_s_resources()
        {
            // Each level once, /A0 for the first: 0.35 twice is one state, 1 a second.
            var washed = new PdfContent().FillAlpha(0.35).FillAlpha(1).FillAlpha(0.35);
            Assert.Equal(Start + "/A0 gs\n/A1 gs\n/A0 gs\n", washed.Text);
            Assert.Equal("alpha", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContent().FillAlpha(1.1)).ParamName);
            Assert.Equal("alpha", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContent().FillAlpha(-0.1)).ParamName);
            Assert.Equal("alpha", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContent().FillAlpha(double.NaN)).ParamName);

            // A page that uses them names them; a page that does not keeps its resources empty.
            var file = new PdfFile();
            file.AddPage(210, 297, washed);
            file.AddPage(210, 297, new PdfContent());
            string text = Latin1.GetString(file.ToBytes());
            Assert.Contains("/Resources << /ExtGState << /A0 << /ca 0.35 >> /A1 << /ca 1 >> >> >> /Contents 4 0 R", text);
            Assert.Contains("/Resources << >> /Contents 6 0 R", text);
        }

        [Fact]
        public void An_A1_page_is_2383_937_by_1683_7795_points()
        {
            var file = new PdfFile();
            file.AddPage(841, 594, new PdfContent());
            string text = Latin1.GetString(file.ToBytes());

            // The header, then a comment line of four bytes over 127 that tells a reader the file holds binary data.
            Assert.StartsWith("%PDF-1.7\n%\u00E2\u00E3\u00CF\u00D3\n", text);
            Assert.EndsWith("%%EOF\n", text);
            // 841 and 594 millimetres in points, each times 72 / 25.4.
            Assert.Contains("/MediaBox [0 0 2383.937 1683.7795]", text);
            // The page's dictionary whole: its parent, its box, no resources, and its content.
            Assert.Contains("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 2383.937 1683.7795] /Resources << >> /Contents 4 0 R >>", text);
            Assert.Contains("/Kids [3 0 R]", text);
            Assert.Contains("/Count 1", text);
        }

        [Fact]
        public void Every_object_is_where_the_cross_reference_table_says()
        {
            string text = Latin1.GetString(TwoPages());

            Assert.Contains("/Kids [3 0 R 5 0 R]", text);
            Assert.Contains("/Count 2", text);
            Assert.Contains("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n", text);

            // The table begins where the trailer says: a line that counts its entries, then the free entry of object
            // 0, then one line per object.
            int xref = NumberAfter("startxref\n", text);
            Assert.Equal("xref\n", text.Substring(xref, 5));
            string[] table = text.Substring(xref + 5).Split('\n');
            Assert.Equal("0 7", table[0]);
            Assert.Equal("0000000000 65535 f ", table[1]);
            for (int k = 1; k <= 6; k++)
            {
                string entry = table[k + 1];

                // An entry is ten digits of offset, a space, five of generation, a space, n, a space: 20 bytes with
                // the line feed.
                Assert.Equal(20, entry.Length + 1);
                Assert.Equal(" 00000 n ", entry.Substring(10));
                int offset = int.Parse(entry.Substring(0, 10), CultureInfo.InvariantCulture);
                Assert.Equal(k + " 0 obj", text.Substring(offset, (k + " 0 obj").Length));
            }
            Assert.Contains("/Size 7 /Root 1 0 R", text);
        }

        [Fact]
        public void A_page_s_stream_inflates_to_its_content()
        {
            var content = new PdfContent().LineWidth(0.25).MoveTo(10, 10).LineTo(831, 10).Stroke();
            var file = new PdfFile();
            file.AddPage(841, 594, content);
            byte[] bytes = file.ToBytes();

            // Object 4 is the first page's content: its stream is the zlib wrapper of what the content wrote.
            byte[] zlib = ZlibOf(bytes, 4);
            Assert.Equal(0x78, zlib[0]);
            Assert.Equal(0x9C, zlib[1]);
            Assert.Equal(NumberAfter("/Length ", Latin1.GetString(bytes)), zlib.Length);
            Assert.Equal(content.Text, Inflate(zlib));
            Assert.Equal(Adler32(Latin1.GetBytes(content.Text)), zlib.Skip(zlib.Length - 4));
            // The helper agrees with the checksum published for "Wikipedia".
            Assert.Equal(new byte[] { 0x11, 0xE6, 0x03, 0x98 }, Adler32(Latin1.GetBytes("Wikipedia")));
        }

        [Fact]
        public void A_page_keeps_its_content_as_it_was_added()
        {
            var content = new PdfContent().MoveTo(10, 10).LineTo(831, 10).Stroke();
            var file = new PdfFile();
            file.AddPage(841, 594, content);
            string added = content.Text;
            content.LineTo(831, 594).LineTo(10, 594).ClosePath().FillEvenOdd();

            Assert.Equal(added, Inflate(ZlibOf(file.ToBytes(), 4)));
        }

        [Fact]
        public void The_same_pages_make_the_same_bytes()
        {
            Assert.Equal(TwoPages(), TwoPages());
        }

        [Fact]
        public void A_file_is_refused_without_pages_or_with_an_empty_page()
        {
            var file = new PdfFile();
            var content = new PdfContent();

            Assert.Equal("A PDF has at least one page.", Assert.Throws<InvalidOperationException>(() => file.ToBytes()).Message);
            Assert.Equal("widthMm", Assert.Throws<ArgumentOutOfRangeException>(() => file.AddPage(0, 594, content)).ParamName);
            Assert.Equal("heightMm", Assert.Throws<ArgumentOutOfRangeException>(() => file.AddPage(841, double.NaN, content)).ParamName);
            // A page 0 high is refused, as a page 0 wide is (#1119 gate, tests SHOULD-1).
            Assert.Equal("heightMm", Assert.Throws<ArgumentOutOfRangeException>(() => file.AddPage(841, 0, content)).ParamName);
            Assert.Equal("content", Assert.Throws<ArgumentNullException>(() => file.AddPage(841, 594, null)).ParamName);
            Assert.Equal(0, file.PageCount);
            file.AddPage(841, 594, content);
            Assert.Equal(1, file.PageCount);
        }

        // A file of two pages, each from a new content: an A1 sheet in landscape and an A4 one in portrait.
        private static byte[] TwoPages()
        {
            var file = new PdfFile();
            file.AddPage(841, 594, new PdfContent().LineWidth(0.25).MoveTo(10, 10).LineTo(831, 10).Stroke());
            file.AddPage(210, 297, new PdfContent().Rectangle(20, 20, 170, 257).StrokeGray(0.5).Stroke());
            return file.ToBytes();
        }

        // Object k's zlib stream: the bytes between its "stream\n" and "\nendstream". The text is one character for
        // each byte, so the indexes found in it are offsets in the bytes.
        private static byte[] ZlibOf(byte[] bytes, int k)
        {
            string text = Latin1.GetString(bytes);
            int at = text.IndexOf(k + " 0 obj\n", StringComparison.Ordinal);
            int start = text.IndexOf("stream\n", at, StringComparison.Ordinal) + "stream\n".Length;
            int end = text.IndexOf("\nendstream", start, StringComparison.Ordinal);
            return bytes.Skip(start).Take(end - start).ToArray();
        }

        // The digits that follow a marker in the text, up to the next character that is not one.
        private static int NumberAfter(string marker, string text)
        {
            int at = text.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
            int end = at;
            while (char.IsDigit(text[end]))
                end++;
            return int.Parse(text.Substring(at, end - at), CultureInfo.InvariantCulture);
        }

        // A zlib stream without its wrapper: 2 bytes of header before and an Adler-32 of 4 bytes after.
        private static string Inflate(byte[] zlib)
        {
            using (var deflate = new DeflateStream(new MemoryStream(zlib, 2, zlib.Length - 6), CompressionMode.Decompress))
            using (var plain = new MemoryStream())
            {
                deflate.CopyTo(plain);
                return Latin1.GetString(plain.ToArray());
            }
        }

        // Adler-32 (RFC 1950 8.2): a starts at 1 and grows by each byte, b by each of a's values, both modulo 65521.
        // The checksum is b then a as one 32-bit number, its highest byte first.
        private static byte[] Adler32(byte[] bytes)
        {
            uint a = 1, b = 0;
            foreach (byte value in bytes)
            {
                a = (a + value) % 65521;
                b = (b + a) % 65521;
            }
            uint sum = (b << 16) | a;
            return new[] { (byte)(sum >> 24), (byte)(sum >> 16), (byte)(sum >> 8), (byte)sum };
        }
    }
}
