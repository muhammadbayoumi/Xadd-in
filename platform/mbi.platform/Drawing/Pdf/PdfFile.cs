using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace mbi.platform.drawing.pdf
{
    /// <summary>
    /// A PDF 1.7 file of whole pages, written the same byte for byte for the same pages: no dates and no ids (#1106).
    /// </summary>
    public sealed class PdfFile
    {
        // ISO-8859-1: one byte for each of its 256 characters, so a text's length is its length in bytes.
        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        private readonly List<Page> pages = new List<Page>();

        /// <summary>The pages added so far.</summary>
        public int PageCount => pages.Count;

        /// <summary>
        /// Adds a page of <paramref name="widthMm"/> by <paramref name="heightMm"/> millimetres, holding what
        /// <paramref name="content"/> has written by this call. What is written to the content afterwards does not
        /// reach the page.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="widthMm"/> or <paramref name="heightMm"/> is not over 0, or not finite.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="content"/> is null.</exception>
        public void AddPage(double widthMm, double heightMm, PdfContent content)
        {
            Require.Positive(widthMm, nameof(widthMm));
            Require.Positive(heightMm, nameof(heightMm));
            if (content == null) throw new ArgumentNullException(nameof(content));
            // A point is 25.4 / 72 of a millimetre, so a page's size in points is its millimetres times 72 / 25.4.
            string size = PdfContent.Number(widthMm * 72 / 25.4) + " " + PdfContent.Number(heightMm * 72 / 25.4);
            pages.Add(new Page(size, content.Text));
        }

        /// <summary>
        /// The file's bytes, in ISO-8859-1: the header, the catalog, the page tree, each page and its content as a
        /// zlib stream that FlateDecode reads, the cross-reference table and the trailer. The same pages give the
        /// same bytes.
        /// </summary>
        /// <exception cref="InvalidOperationException">No page was added.</exception>
        public byte[] ToBytes()
        {
            if (pages.Count == 0)
                throw new InvalidOperationException("A PDF has at least one page.");

            // The catalog is object 1 and the page tree object 2. Page i owns 3 + 2i, its dictionary, and 4 + 2i,
            // its content. Each object's offset is kept for the cross-reference table.
            var offsets = new long[2 + 2 * pages.Count + 1];
            using (var file = new MemoryStream())
            {
                // The second line is a comment of four bytes over 127: it tells a reader that the file is binary.
                Write(file, "%PDF-1.7\n%\u00E2\u00E3\u00CF\u00D3\n");
                offsets[1] = file.Position;
                Write(file, "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
                string kids = string.Join(" ", Enumerable.Range(0, pages.Count).Select(i => Reference(3 + 2 * i)));
                offsets[2] = file.Position;
                Write(file, "2 0 obj\n<< /Type /Pages /Kids [" + kids + "] /Count " + pages.Count + " >>\nendobj\n");
                for (int i = 0; i < pages.Count; i++)
                {
                    Page page = pages[i];
                    int number = 3 + 2 * i;
                    byte[] zlib = Zlib(page.Content);

                    offsets[number] = file.Position;
                    Write(file, number + " 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + page.Size + "] /Resources << >> /Contents "
                        + Reference(number + 1) + " >>\nendobj\n");
                    offsets[number + 1] = file.Position;
                    Write(file, number + 1 + " 0 obj\n<< /Length " + zlib.Length + " /Filter /FlateDecode >>\nstream\n");
                    file.Write(zlib, 0, zlib.Length);
                    Write(file, "\nendstream\nendobj\n");
                }

                // The table: its count line, the one object that is free, then one line per object.
                long xref = file.Position;
                Write(file, "xref\n0 " + offsets.Length + "\n0000000000 65535 f \n");
                for (int n = 1; n < offsets.Length; n++)
                    Write(file, offsets[n].ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
                Write(file, "trailer\n<< /Size " + offsets.Length + " /Root 1 0 R >>\nstartxref\n"
                    + xref.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
                return file.ToArray();
            }
        }

        // The text as a zlib stream (RFC 1950): the header 0x78 0x9C, then what DeflateStream writes, which is the
        // deflate data alone, then the Adler-32 of the uncompressed bytes, the higher byte first.
        private static byte[] Zlib(string content)
        {
            byte[] plain = Latin1.GetBytes(content), deflated;
            using (var packed = new MemoryStream())
            {
                using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, true))
                    deflate.Write(plain, 0, plain.Length);
                deflated = packed.ToArray();
            }

            var zlib = new byte[deflated.Length + 6];
            zlib[0] = 0x78;
            zlib[1] = 0x9C;
            Buffer.BlockCopy(deflated, 0, zlib, 2, deflated.Length);
            // Adler-32 (RFC 1950 8.2): a starts at 1 and grows by each byte, b by each of a's values, both modulo
            // 65521.
            uint a = 1, b = 0;
            foreach (byte value in plain)
            {
                a = (a + value) % 65521;
                b = (b + a) % 65521;
            }
            uint adler = (b << 16) | a;
            for (int i = 0; i < 4; i++)
                zlib[zlib.Length - 1 - i] = (byte)(adler >> (8 * i));
            return zlib;
        }

        private static void Write(Stream file, string text)
        {
            byte[] bytes = Latin1.GetBytes(text);
            file.Write(bytes, 0, bytes.Length);
        }

        // A reference to an object: its number and its generation, as "2 0 R".
        private static string Reference(int number) => number + " 0 R";

        // A page: its width and height in points, and its content's text as it was when the page was added.
        private sealed class Page
        {
            public readonly string Size;
            public readonly string Content;

            public Page(string size, string content)
            {
                Size = size;
                Content = content;
            }
        }
    }
}
