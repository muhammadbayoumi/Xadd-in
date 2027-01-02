using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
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

        // The font the pages' text is written in, its subset and its name, or all three null for a file without one.
        private readonly TrueTypeFont font;
        private readonly FontSubset subset;
        private readonly string fontName;
        private readonly BoldFace bold;
        private bool usesBold;

        /// <summary>A file without a font: its pages draw lines and fills, and no text.</summary>
        public PdfFile()
        {
        }

        /// <summary>
        /// A file whose pages write their text in <paramref name="subset"/>, embedded as a Type0 font of
        /// <paramref name="font"/> that each page names /F1.
        /// </summary>
        /// <param name="font">The font the subset was cut from, which gives the descriptor's metrics.</param>
        /// <param name="subset">The subset of every text the pages write, as each page's content was made with.</param>
        /// <param name="bold">The bold face and subset shared by all pages.</param>
        /// <param name="fontName">The font's name in the file, after its subset tag: one or more of A to Z, a to z and 0 to 9.</param>
        /// <exception cref="ArgumentNullException"><paramref name="font"/> or <paramref name="subset"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="fontName"/> is null, empty, or holds another character.</exception>
        public PdfFile(TrueTypeFont font, FontSubset subset, string fontName, BoldFace bold = null)
        {
            this.font = font ?? throw new ArgumentNullException(nameof(font));
            this.subset = subset ?? throw new ArgumentNullException(nameof(subset));
            if (string.IsNullOrEmpty(fontName)
                || fontName.Any(c => !(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9')))
                throw new ArgumentException("The font's name is one or more of A to Z, a to z and 0 to 9.", nameof(fontName));
            this.fontName = fontName;
            this.bold = bold;
        }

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
            if (content.BoldSubset != null)
            {
                if (bold?.Subset != content.BoldSubset)
                    throw new ArgumentException("The page and file must share the bold subset.", nameof(content));
                usesBold = true;
            }
            pages.Add(new Page(size, content.Text, content.FillAlphas, content.Images.ToArray()));
        }

        /// <summary>
        /// The file's bytes, in ISO-8859-1: the header, the catalog, the page tree, each page and its content as a
        /// zlib stream that FlateDecode reads, the cross-reference table and the trailer. The same pages give the
        /// same bytes. A file with a font adds its five objects after the last page: the Type0 font, its CIDFontType2,
        /// its descriptor, the subset's font file and its ToUnicode map.
        /// </summary>
        /// <exception cref="InvalidOperationException">No page was added.</exception>
        public byte[] ToBytes()
        {
            if (pages.Count == 0)
                throw new InvalidOperationException("A PDF has at least one page.");

            // The catalog is object 1 and the page tree object 2. Page i owns 3 + 2i, its dictionary, and 4 + 2i,
            // its content. A font's five objects follow, from F = 3 + 2n. Each object's offset is kept for the
            // cross-reference table.
            int fontObject = 3 + 2 * pages.Count;
            int next = fontObject + (subset == null ? 0 : 5) + (usesBold ? 5 : 0);
            var images = pages.SelectMany(p => p.Images).GroupBy(i => i.Key).Select(g => g.First()).ToList();
            var numbers = new Dictionary<string, int>();
            foreach (var image in images)
            {
                numbers.Add(image.Key, next++);
                if (image.Alpha != null) next++;
            }
            var offsets = new long[next];
            string font = subset == null ? null : "/Font << /F1 " + Reference(fontObject)
                + (usesBold ? " /F2 " + Reference(fontObject + 5) : "") + " >>";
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
                    Write(file, number + " 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + page.Size + "] /Resources " + Resources(font, page, numbers) + " /Contents "
                        + Reference(number + 1) + " >>\nendobj\n");
                    offsets[number + 1] = file.Position;
                    Write(file, number + 1 + " 0 obj\n<< /Length " + zlib.Length + " /Filter /FlateDecode >>\nstream\n");
                    file.Write(zlib, 0, zlib.Length);
                    Write(file, "\nendstream\nendobj\n");
                }
                if (subset != null)
                    WriteFont(file, offsets, fontObject, this.font, subset, fontName);
                if (usesBold)
                    WriteFont(file, offsets, fontObject + 5, bold.Font, bold.Subset, fontName + "-Bold");

                foreach (var image in images)
                {
                    int number = numbers[image.Key];
                    WriteImage(file, offsets, number, image, false);
                    if (image.Alpha != null) WriteImage(file, offsets, number + 1, image, true);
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

        // The font's five objects, from F: the Type0 font, its CIDFontType2 with each kept glyph's width, its
        // descriptor in thousandths of an em, the subset's font file and the ToUnicode map.
        private static void WriteFont(Stream file, long[] offsets, int f, TrueTypeFont font, FontSubset subset, string fontName)
        {
            string name = "/" + Tag(subset.Data) + "+" + fontName;
            offsets[f] = file.Position;
            Write(file, f + " 0 obj\n<< /Type /Font /Subtype /Type0 /BaseFont " + name + " /Encoding /Identity-H /DescendantFonts ["
                + Reference(f + 1) + "] /ToUnicode " + Reference(f + 4) + " >>\nendobj\n");

            string widths = string.Join(" ", subset.Glyphs.Select(g => g + " [" + subset.Width(g) + "]"));
            offsets[f + 1] = file.Position;
            Write(file, f + 1 + " 0 obj\n<< /Type /Font /Subtype /CIDFontType2 /BaseFont " + name
                + " /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor " + Reference(f + 2)
                + " /W [" + widths + "] /CIDToGIDMap /Identity >>\nendobj\n");

            offsets[f + 2] = file.Position;
            Write(file, f + 2 + " 0 obj\n<< /Type /FontDescriptor /FontName " + name + " /Flags 32 /FontBBox [" + Em(font, font.XMin) + " "
                + Em(font, font.YMin) + " " + Em(font, font.XMax) + " " + Em(font, font.YMax) + "] /ItalicAngle 0 /Ascent " + Em(font, font.Ascent)
                + " /Descent " + Em(font, font.Descent) + " /CapHeight " + Em(font, font.CapHeight) + " /StemV 80 /FontFile2 "
                + Reference(f + 3) + " >>\nendobj\n");

            byte[] data = subset.Data, zlib = Zlib(data);
            offsets[f + 3] = file.Position;
            Write(file, f + 3 + " 0 obj\n<< /Length " + zlib.Length + " /Length1 " + data.Length + " /Filter /FlateDecode >>\nstream\n");
            file.Write(zlib, 0, zlib.Length);
            Write(file, "\nendstream\nendobj\n");

            zlib = Zlib(Latin1.GetBytes(ToUnicode(subset)));
            offsets[f + 4] = file.Position;
            Write(file, f + 4 + " 0 obj\n<< /Length " + zlib.Length + " /Filter /FlateDecode >>\nstream\n");
            file.Write(zlib, 0, zlib.Length);
            Write(file, "\nendstream\nendobj\n");
        }

        // A font unit of the font as thousandths of an em, rounded half away from zero.
        private static string Em(TrueTypeFont font, int units)
            => ((int)Math.Round(units * 1000.0 / font.UnitsPerEm, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);

        // The subset tag: six capitals, each the byte mod 26 of the first six bytes of the font file's SHA-256.
        private static string Tag(byte[] data)
        {
            using (var sha = SHA256.Create())
                return new string(sha.ComputeHash(data).Take(6).Select(b => (char)('A' + b % 26)).ToArray());
        }

        // The ToUnicode CMap: each glyph other than 0 mapped to the first of the subset's code points that has it, an Arabic
        // presentation form to the letters it stands for (VisualText.LettersFor),
        // ordered by glyph, in blocks of at most 100 lines.
        private static string ToUnicode(FontSubset subset)
        {
            var seen = new HashSet<int>();
            var lines = new List<KeyValuePair<int, string>>();
            foreach (int codePoint in subset.CodePoints)
            {
                int glyph = subset.GlyphOf[codePoint];
                if (glyph == 0 || !seen.Add(glyph)) continue;
                // An Arabic presentation form copies back as its letters, a lam-alef as the lam and the alef (#1265).
                string utf16 = string.Concat(VisualText.LettersFor(codePoint).Select(c => ((int)c).ToString("X4", CultureInfo.InvariantCulture)));
                lines.Add(new KeyValuePair<int, string>(glyph, "<" + glyph.ToString("X4", CultureInfo.InvariantCulture) + "> <" + utf16 + ">"));
            }

            var cmap = new StringBuilder();
            cmap.Append("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n")
                .Append("/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n")
                .Append("/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n")
                .Append("1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
            List<string> ordered = lines.OrderBy(line => line.Key).Select(line => line.Value).ToList();
            for (int at = 0; at < ordered.Count; at += 100)
            {
                List<string> block = ordered.Skip(at).Take(100).ToList();
                cmap.Append(block.Count).Append(" beginbfchar\n");
                foreach (string line in block)
                    cmap.Append(line).Append('\n');
                cmap.Append("endbfchar\n");
            }
            cmap.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n");
            return cmap.ToString();
        }

        // The text as a zlib stream (RFC 1950): the header 0x78 0x9C, then what DeflateStream writes, which is the
        // deflate data alone, then the Adler-32 of the uncompressed bytes, the higher byte first.
        private static byte[] Zlib(string content) => Zlib(Latin1.GetBytes(content));

        // The bytes as a zlib stream, as above.
        internal static byte[] Zlib(byte[] plain)
        {
            byte[] deflated;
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

        private static void WriteImage(Stream file, long[] offsets, int number, ImageData image, bool mask)
        {
            byte[] data = mask ? image.Alpha : image.IsJpeg ? image.Encoded : image.Samples;
            int bits = mask ? image.AlphaBits : image.Bits, colours = mask ? 1 : image.Colours;
            string space = colours == 1 ? "/DeviceGray" : "/DeviceRGB";
            if (!mask && image.Palette != null)
                space = "[/Indexed /DeviceRGB " + (image.Palette.Length / 3 - 1) + " <"
                    + BitConverter.ToString(image.Palette).Replace("-", "") + ">]";
            string filter = image.IsJpeg ? "/DCTDecode" : "/FlateDecode /DecodeParms << /Predictor 15 /Columns "
                + image.Width + " /Colors " + colours + " /BitsPerComponent " + bits + " >>";
            offsets[number] = file.Position;
            Write(file, number + " 0 obj\n<< /Type /XObject /Subtype /Image /Width " + image.Width + " /Height " + image.Height
                + " /ColorSpace " + space + " /BitsPerComponent " + bits + " /Filter " + filter
                + (!mask && image.Alpha != null ? " /SMask " + Reference(number + 1) : "")
                + " /Length " + data.Length + " >>\nstream\n");
            file.Write(data, 0, data.Length);
            Write(file, "\nendstream\nendobj\n");
        }

        private static void Write(Stream file, string text)
        {
            byte[] bytes = Latin1.GetBytes(text);
            file.Write(bytes, 0, bytes.Length);
        }

        // A page's resources: the file's font, if it has one, and a graphics state for each fill opacity the page uses,
        // /A0 for its first, which sets the opacity of what is filled (/ca).
        private static string Resources(string font, Page page, Dictionary<string, int> numbers)
        {
            var entries = new List<string>();
            if (font != null) entries.Add(font);
            if (page.Images.Length > 0)
                entries.Add("/XObject << " + string.Join(" ", page.Images.Select((image, i) => "/Im" + i + " " + Reference(numbers[image.Key]))) + " >>");
            if (page.Alphas.Count > 0)
                entries.Add("/ExtGState << " + string.Join(" ", page.Alphas.Select((alpha, i) => "/A" + i + " << /ca " + alpha + " >>")) + " >>");
            return entries.Count == 0 ? "<< >>" : "<< " + string.Join(" ", entries) + " >>";
        }

        // A reference to an object: its number and its generation, as "2 0 R".
        private static string Reference(int number) => number + " 0 R";

        // A page: its width and height in points, and its content's text and fill opacities as they were when the page
        // was added.
        private sealed class Page
        {
            public readonly string Size;
            public readonly string Content;
            public readonly IReadOnlyList<string> Alphas;

            public readonly ImageData[] Images;

            public Page(string size, string content, IReadOnlyList<string> alphas, ImageData[] images)
            {
                Size = size;
                Content = content;
                Alphas = alphas;
                Images = images;
            }
        }
    }
}
