using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    /// <summary>
    /// FontSubset (#1123, a piece of #1106): the glyphs a text uses cut from Segoe UI with their numbers kept, the font
    /// file written around them and its checksums, the widths a PDF takes, and the texts and fonts that are refused.
    /// </summary>
    public class FontSubsetTests
    {
        // The machine's Segoe UI, read from the fonts folder and nowhere else: no test writes or installs a font (#1084).
        private static byte[] SegoeUiBytes()
            => File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));

        private static TrueTypeFont SegoeUi() => new TrueTypeFont(SegoeUiBytes());

        // The SHA-256 of the Windows 11 Segoe UI (960,076 bytes) the request's numbers were measured on, 2026-12-20.
        private const string MeasuredSegoeUi = "704eada12961a27fd271f7d3b09e2066520e758390c1776744eff430fee30f6e";

        private static string Sha256(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2")));
        }

        private static string Text(params int[] codePoints) => string.Concat(codePoints.Select(char.ConvertFromUtf32));

        // The levels: MINUS SIGN, O WITH STROKE, then "0.5".
        private static readonly string Levels = Text(0x2212, 0xD8, 0x30, 0x2E, 0x35);

        private static uint U32(byte[] bytes, int at)
            => ((uint)bytes[at] << 24) | ((uint)bytes[at + 1] << 16) | ((uint)bytes[at + 2] << 8) | bytes[at + 3];

        private static int U16(byte[] bytes, int at) => (bytes[at] << 8) | bytes[at + 1];

        private static uint Checksum(byte[] bytes, int from, int length)
        {
            uint sum = 0;
            for (int i = 0; i < length; i += 4)
            {
                uint word = 0;
                for (int k = 0; k < 4; k++)
                    word = (word << 8) | (i + k < length ? bytes[from + i + k] : (byte)0);
                unchecked { sum += word; }
            }
            return sum;
        }

        private static byte[] Padded(byte[] bytes)
        {
            var padded = new byte[(bytes.Length + 3) / 4 * 4];
            Array.Copy(bytes, padded, bytes.Length);
            return padded;
        }

        [Fact]
        public void A_subset_keeps_the_glyphs_its_text_uses()
        {
            FontSubset subset = FontSubset.Of(SegoeUi(), Levels);

            Assert.Equal(new[] { 0x2212, 0xD8, 0x30, 0x2E, 0x35 }, subset.CodePoints);
            Assert.Equal(5, subset.GlyphOf.Count);
            Assert.Equal(238, subset.GlyphOf[0x2212]);
            Assert.Equal(146, subset.GlyphOf[0xD8]);
            Assert.Equal(19, subset.GlyphOf[0x30]);
            Assert.Equal(17, subset.GlyphOf[0x2E]);
            Assert.Equal(24, subset.GlyphOf[0x35]);
            Assert.Equal(new[] { 0, 17, 19, 24, 146, 238 }, subset.Glyphs);
            Assert.Empty(subset.Missing);
            Assert.Equal(2048, subset.UnitsPerEm);
        }

        [Fact]
        public void A_composite_glyph_brings_its_components()
        {
            FontSubset subset = FontSubset.Of(SegoeUi(), Text(0xE9));

            Assert.Equal(new[] { 0, 72, 112, 142 }, subset.Glyphs);
        }

        [Fact]
        public void The_subset_is_byte_for_byte_the_expected_font()
        {
            byte[] bytes = SegoeUiBytes();
            var font = new TrueTypeFont(bytes);

            if (Sha256(bytes) == MeasuredSegoeUi)
            {
                byte[] levels = FontSubset.Of(font, Levels).Data;
                Assert.Equal(51736, levels.Length);
                Assert.Equal("fe8708af68e7561bdcda9d1b0f0f762f6a2623b2274ab07965683e79b9ff38d1", Sha256(levels));

                byte[] eAcute = FontSubset.Of(font, Text(0xE9)).Data;
                Assert.Equal(51232, eAcute.Length);
                Assert.Equal("def680b5c8678007a0a80ed3af53cf3c986f09bb1b18c36a97d3889da18ea1d8", Sha256(eAcute));
            }
            else
            {
                // Another Segoe UI (CI's Windows Server has 5,344 glyphs; #1158's gate) has other bytes, so here the
                // subset is only shown to be deterministic: the same text twice gives the same font.
                Assert.Equal(FontSubset.Of(font, Levels).Data, FontSubset.Of(font, Levels).Data);
                Assert.Equal(FontSubset.Of(font, Text(0xE9)).Data, FontSubset.Of(font, Text(0xE9)).Data);
            }
        }

        [Fact]
        public void The_subset_reads_back_as_the_same_glyphs()
        {
            TrueTypeFont font = SegoeUi();
            var read = new TrueTypeFont(FontSubset.Of(font, Levels).Data);

            Assert.Equal(font.GlyphCount, read.GlyphCount);
            Assert.Equal(1, read.IndexToLocFormat);
            foreach (int glyph in new[] { 17, 19, 24, 146, 238 })
                Assert.Equal(Padded(font.GlyphData(glyph)), read.GlyphData(glyph));
            Assert.Empty(read.GlyphData(36));
            Assert.Equal(new[] { "cvt ", "fpgm", "glyf", "head", "hhea", "hmtx", "loca", "maxp", "prep" }, read.Tags);
        }

        [Fact]
        public void The_subset_s_checksums_add_up()
        {
            byte[] data = FontSubset.Of(SegoeUi(), Levels).Data;

            Assert.Equal(0xB1B0AFBAu, Checksum(data, 0, data.Length));
            int count = U16(data, 4);
            for (int i = 0; i < count; i++)
            {
                int record = 12 + 16 * i;
                string tag = new string(Enumerable.Range(0, 4).Select(k => (char)data[record + k]).ToArray());
                int offset = (int)U32(data, record + 8), length = (int)U32(data, record + 12);
                var table = new byte[length];
                Array.Copy(data, offset, table, 0, length);
                if (tag == "head") Array.Clear(table, 8, 4);
                Assert.Equal(Checksum(table, 0, length), U32(data, record + 4));
            }
        }

        [Fact]
        public void The_subset_s_header_and_directory_hold_on_any_Segoe_UI()
        {
            // Read from the source font's own tables and the subset's bytes, never from measured numbers, so that this
            // holds on CI's Segoe UI too, where case 3's exact bytes are not checked (#1240's gate).
            TrueTypeFont font = SegoeUi();
            FontSubset subset = FontSubset.Of(font, Levels);
            byte[] data = subset.Data;

            Assert.Equal(0x00010000u, U32(data, 0));
            int count = U16(data, 4), power = 1, log = 0;
            Assert.Equal(9, count);
            while (power * 2 <= count) { power *= 2; log++; }
            Assert.Equal(16 * power, U16(data, 6));
            Assert.Equal(log, U16(data, 8));
            Assert.Equal(count * 16 - 16 * power, U16(data, 10));

            int glyfLength = subset.Glyphs.Sum(glyph => Padded(font.GlyphData(glyph)).Length);
            int locaAt = -1, expectedOffset = 12 + 16 * count;
            for (int i = 0; i < count; i++)
            {
                int record = 12 + 16 * i;
                string tag = new string(Enumerable.Range(0, 4).Select(k => (char)data[record + k]).ToArray());
                int offset = (int)U32(data, record + 8), length = (int)U32(data, record + 12);
                int expected = tag == "glyf" ? glyfLength
                    : tag == "loca" ? 4 * (font.GlyphCount + 1)
                    : font.Table(tag).Length;
                Assert.Equal(expected, length);
                Assert.Equal(expectedOffset, offset);
                expectedOffset += (length + 3) / 4 * 4;
                if (tag == "loca") locaAt = offset;
            }
            Assert.Equal(data.Length, expectedOffset);
            Assert.Equal((uint)glyfLength, U32(data, locaAt + 4 * font.GlyphCount));
        }

        [Fact]
        public void Widths_are_in_thousandths_of_an_em()
        {
            FontSubset subset = FontSubset.Of(SegoeUi(), Levels);

            Assert.Equal(684, subset.Width(238));
            Assert.Equal(754, subset.Width(146));
            Assert.Equal(539, subset.Width(19));
            Assert.Equal(217, subset.Width(17));
            Assert.Equal("glyph", Assert.Throws<ArgumentOutOfRangeException>(() => subset.Width(36)).ParamName);
        }

        [Fact]
        public void A_character_the_font_lacks_is_reported()
        {
            FontSubset subset = FontSubset.Of(SegoeUi(), Text(0x30, 0x1F600, 0x30));

            Assert.Equal(new[] { 0x30, 0x1F600 }, subset.CodePoints);
            Assert.Equal(new[] { 0x1F600 }, subset.Missing);
            Assert.Equal(0, subset.GlyphOf[0x1F600]);
            Assert.Equal(new[] { 0, 19 }, subset.Glyphs);
        }

        [Fact]
        public void What_cannot_be_subset_is_refused()
        {
            TrueTypeFont font = SegoeUi();

            Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => FontSubset.Of(null, Levels)).ParamName);
            Assert.Equal("text", Assert.Throws<ArgumentNullException>(() => FontSubset.Of(font, null)).ParamName);
            ArgumentException lone = Assert.Throws<ArgumentException>(() => FontSubset.Of(font, ((char)0xD800).ToString()));
            Assert.Equal("text", lone.ParamName);
            Assert.Contains("index 0", lone.Message);
            // A lone low surrogate, past the start, is refused at its own index.
            ArgumentException low = Assert.Throws<ArgumentException>(() => FontSubset.Of(font, "a" + (char)0xDC00));
            Assert.Equal("text", low.ParamName);
            Assert.Contains("index 1", low.Message);
            Assert.Equal(new[] { 0 }, FontSubset.Of(font, string.Empty).Glyphs);

            // Data is a copy each call: writing into one leaves the next as it was.
            FontSubset subset = FontSubset.Of(font, Levels);
            byte[] first = subset.Data;
            first[0] ^= 0xFF;
            Assert.NotEqual(first, subset.Data);
        }

        [Fact]
        public void A_font_whose_licence_forbids_it_is_refused()
        {
            byte[] bytes = SegoeUiBytes();
            int fsType = -1;
            for (int i = 0; i < U16(bytes, 4); i++)
            {
                int record = 12 + 16 * i;
                if (bytes[record] == 'O' && bytes[record + 1] == 'S' && bytes[record + 2] == '/' && bytes[record + 3] == '2')
                    fsType = (int)U32(bytes, record + 8) + 8;
            }
            Assert.True(fsType > 0, "Segoe UI has an OS/2 table.");

            var empty = new Scene(new Point2(0, 0), new Layer[0], 1, "v");
            foreach (int flags in new[] { 0x0002, 0x0200, 0x0100 })
            {
                bytes[fsType] = (byte)(flags >> 8);
                bytes[fsType + 1] = (byte)flags;
                var font = new TrueTypeFont(bytes);
                string message = Assert.Throws<InvalidOperationException>(() => FontSubset.Of(font, Levels)).Message;
                Assert.Equal(flags == 0x0100
                    ? "The font's licence does not allow a subset."
                    : "The font's licence does not allow embedding its outlines.", message);
                // A scene's SVG holds no subset, and refuses the same fonts.
                Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => SceneSvg.Write(empty, SceneSvg.PaperOf(empty, 1), font, PrintPalette.Default)).Message);
            }
            foreach (int flags in new[] { 0x0004, 0x0000 })
            {
                bytes[fsType] = (byte)(flags >> 8);
                bytes[fsType + 1] = (byte)flags;
                Assert.Equal(FontSubset.Of(SegoeUi(), Levels).Glyphs, FontSubset.Of(new TrueTypeFont(bytes), Levels).Glyphs);
            }
        }
    }
}
