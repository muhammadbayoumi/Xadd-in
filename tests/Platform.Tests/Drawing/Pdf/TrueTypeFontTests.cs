using System;
using System.IO;
using System.Linq;
using mbi.platform.drawing.pdf;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    /// <summary>
    /// TrueTypeFont (#1120, the first piece of #1106): a font's metrics, the glyph of each of its characters, its
    /// advances, outline bytes and composite glyphs read from Segoe UI's bytes, and the bytes that are not one font.
    /// </summary>
    public class TrueTypeFontTests
    {
        // The machine's Segoe UI (Windows 11's is 960,076 bytes on 2026-12-20), read from the fonts folder and nowhere else: no test
        // writes or installs a font (#1084).
        private static byte[] SegoeUiBytes()
            => File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));

        private static TrueTypeFont SegoeUi() => new TrueTypeFont(SegoeUiBytes());

        [Fact]
        public void Segoe_UI_s_metrics_are_read_from_its_tables()
        {
            TrueTypeFont font = SegoeUi();

            Assert.Equal(2048, font.UnitsPerEm);
            Assert.Equal(2210, font.Ascent);
            Assert.Equal(-514, font.Descent);
            Assert.Equal(1434, font.CapHeight);
            // The glyph count and the box change from one Segoe UI to the next (Windows 11 has 5,395 glyphs, CI's Windows
            // Server 5,344), so they are read here from the raw tables: maxp's numGlyphs, and head's xMin..yMax.
            Assert.Equal(U16(font.Table("maxp"), 4), font.GlyphCount);
            Assert.Equal(S16(font.Table("head"), 36), font.XMin);
            Assert.Equal(S16(font.Table("head"), 38), font.YMin);
            Assert.Equal(S16(font.Table("head"), 40), font.XMax);
            Assert.Equal(S16(font.Table("head"), 42), font.YMax);
            Assert.True(font.GlyphCount > 5000, "Segoe UI has " + font.GlyphCount + " glyphs.");
            Assert.Equal(8, font.EmbeddingFlags);
            Assert.Equal(1, font.IndexToLocFormat);
        }

        [Fact]
        public void Each_character_maps_to_its_glyph()
        {
            TrueTypeFont font = SegoeUi();

            Assert.Equal(238, font.GlyphOf(0x2212));   // MINUS SIGN, which the standard PDF fonts lack
            Assert.Equal(146, font.GlyphOf(0x00D8));   // LATIN CAPITAL LETTER O WITH STROKE
            Assert.Equal(19, font.GlyphOf(0x0030));    // DIGIT ZERO
            Assert.Equal(17, font.GlyphOf(0x002E));    // FULL STOP
            Assert.Equal(24, font.GlyphOf(0x0035));    // DIGIT FIVE
            Assert.Equal(112, font.GlyphOf(0x00E9));   // LATIN SMALL LETTER E WITH ACUTE, a composite glyph
            Assert.Equal(14, font.GlyphOf(0x002B));    // PLUS SIGN
            Assert.Equal(3, font.GlyphOf(0x0020));     // SPACE
            Assert.Equal(36, font.GlyphOf(0x0041));    // LATIN CAPITAL LETTER A
            Assert.Equal(0, font.GlyphOf(0x1F600));    // GRINNING FACE: none, so .notdef
            Assert.Equal(0, font.GlyphOf(0xE000));     // PRIVATE USE AREA: none
        }

        [Fact]
        public void A_glyph_s_advance_is_read_from_hmtx()
        {
            TrueTypeFont font = SegoeUi();

            Assert.Equal(1401, font.Advance(238));
            Assert.Equal(1544, font.Advance(146));
            Assert.Equal(1104, font.Advance(19));
            Assert.Equal(561, font.Advance(3));
            Assert.Equal(1071, font.Advance(112));

            // A glyph at or past numberOfHMetrics (hhea's, at 34) takes the last advance in the table. Windows 11's Segoe UI
            // has fewer metrics than glyphs and CI's has as many (5,344 of 5,344), so the case is made on a copy of the font
            // whose hhea counts fewer: glyphs from there on take the advance of the last one it still counts. The cut is put
            // where the glyph after it, and the font's last glyph, have advances of their own that differ from that one, so
            // reading a glyph's own entry would show.
            byte[] bytes = SegoeUiBytes();
            int hhea = TableOffset(bytes, "hhea");
            int metrics = (bytes[hhea + 34] << 8) | bytes[hhea + 35];
            byte[] hmtx = SegoeUi().Table("hmtx");
            int lastOwn = U16(hmtx, 4 * (metrics - 1));
            int shortened = metrics - 10;
            while (U16(hmtx, 4 * (shortened - 1)) == U16(hmtx, 4 * shortened) || U16(hmtx, 4 * (shortened - 1)) == lastOwn) shortened--;
            bytes[hhea + 34] = (byte)(shortened >> 8);
            bytes[hhea + 35] = (byte)shortened;
            var fewer = new TrueTypeFont(bytes);
            int lastCounted = U16(fewer.Table("hmtx"), 4 * (shortened - 1));
            Assert.Equal(lastCounted, fewer.Advance(shortened - 1));
            Assert.Equal(lastCounted, fewer.Advance(shortened));
            Assert.Equal(lastCounted, fewer.Advance(fewer.GlyphCount - 1));
        }

        // A table's offset in the font, from the table directory: 12 bytes of header, then 16 per table (tag, checksum,
        // offset, length).
        private static int TableOffset(byte[] font, string tag)
        {
            int count = (font[4] << 8) | font[5];
            for (int i = 0; i < count; i++)
            {
                int entry = 12 + 16 * i;
                if (System.Text.Encoding.ASCII.GetString(font, entry, 4) == tag)
                    return (font[entry + 8] << 24) | (font[entry + 9] << 16) | (font[entry + 10] << 8) | font[entry + 11];
            }
            throw new InvalidOperationException("No " + tag + " table.");
        }

        [Fact]
        public void A_glyph_s_outline_bytes_are_its_glyf_range()
        {
            TrueTypeFont font = SegoeUi();

            Assert.Empty(font.GlyphData(3));                  // the space has no outline
            Assert.Equal(76, font.GlyphData(238).Length);
            Assert.Equal(1, Contours(font.GlyphData(238)));   // one contour
            Assert.Equal(46, font.GlyphData(112).Length);
            Assert.Equal(-1, Contours(font.GlyphData(112)));  // a composite glyph
            Assert.Equal(50, font.GlyphData(142).Length);

            // Each call copies the bytes again: a change to one copy reaches neither the font nor the next call.
            byte[] minus = font.GlyphData(238);
            minus[0] = 0x7F;
            Assert.Equal(1, Contours(font.GlyphData(238)));
        }

        [Fact]
        public void A_composite_glyph_names_its_components()
        {
            TrueTypeFont font = SegoeUi();

            Assert.Equal(new[] { 72, 142 }, font.Components(112));
            Assert.Empty(font.Components(238));
            Assert.Empty(font.Components(142));
            Assert.Empty(font.Components(3));
        }

        [Fact]
        public void The_tables_are_listed_and_copied()
        {
            TrueTypeFont font = SegoeUi();

            foreach (string tag in new[] { "cmap", "glyf", "head", "OS/2", "cvt " }) Assert.Contains(tag, font.Tags);
            Assert.NotNull(font.Table("glyf"));
            Assert.Null(font.Table("CFF "));
            Assert.Equal("tag", Assert.Throws<ArgumentNullException>(() => font.Table(null)).ParamName);

            // The font keeps its own copy of its bytes: a change to the caller's reaches nothing.
            byte[] bytes = SegoeUiBytes();
            var own = new TrueTypeFont(bytes);
            Array.Clear(bytes, 0, bytes.Length);
            Assert.Equal(2048, own.UnitsPerEm);
        }

        [Fact]
        public void What_is_not_one_TrueType_font_is_refused()
        {
            Assert.Equal("data", Assert.Throws<ArgumentNullException>(() => new TrueTypeFont(null)).ParamName);
            NotRead(new byte[4], "The bytes are not a TrueType font.");
            NotRead(new byte[12], "The bytes are not a TrueType font.");

            // Both signatures are told before the directory, which in 12 bytes passes the end.
            var collection = new byte[12];
            Put(collection, 0, 0x7474, 0x6366, 0x0002, 0x0000, 0x0000, 0x0002);   // "ttcf", version 2.0, two fonts
            var openType = new byte[12];
            Put(openType, 0, 0x4F54, 0x544F, 0x0001, 0x0000, 0x0000, 0x0000);     // "OTTO", one table
            Assert.Equal("A font collection is not embedded: give one font of it.",
                Assert.Throws<NotSupportedException>(() => new TrueTypeFont(collection)).Message);
            Assert.Equal("Only TrueType outlines are embedded.",
                Assert.Throws<NotSupportedException>(() => new TrueTypeFont(openType)).Message);

            // Segoe UI cut after 1,000 bytes: its directory is whole, and its first table passes the end of the rest.
            var cut = Assert.Throws<ArgumentException>(() => new TrueTypeFont(SegoeUiBytes().Take(1000).ToArray()));
            Assert.Equal("data", cut.ParamName);
            Assert.Contains("passes the end", cut.Message);
        }

        [Fact]
        public void A_glyph_outside_the_font_is_refused()
        {
            TrueTypeFont font = SegoeUi();

            foreach (int glyph in new[] { -1, 5395 })
            {
                Assert.Equal("glyph", Assert.Throws<ArgumentOutOfRangeException>(() => font.Advance(glyph)).ParamName);
                Assert.Equal("glyph", Assert.Throws<ArgumentOutOfRangeException>(() => font.GlyphData(glyph)).ParamName);
                Assert.Equal("glyph", Assert.Throws<ArgumentOutOfRangeException>(() => font.Components(glyph)).ParamName);
            }

            Assert.Equal("codePoint", Assert.Throws<ArgumentOutOfRangeException>(() => font.GlyphOf(-1)).ParamName);
            Assert.Equal("codePoint", Assert.Throws<ArgumentOutOfRangeException>(() => font.GlyphOf(0x110000)).ParamName);
        }

        [Fact]
        public void A_format_4_subtable_maps_a_character_through_its_segments()
        {
            TrueTypeFont font = new TrueTypeFont(SmallFont());   // one subtable: Windows, the BMP, format 4

            Assert.Equal(1, font.GlyphOf(0x41));      // the first segment: idDelta is added
            Assert.Equal(3, font.GlyphOf(0x43));
            Assert.Equal(0, font.GlyphOf(0x4B));      // between the segments: none
            Assert.Equal(3, font.GlyphOf(0x61));      // the second: read through idRangeOffset, then idDelta is added
            Assert.Equal(0, font.GlyphOf(0x62));      // a 0 read there stays 0
            Assert.Equal(0, font.GlyphOf(0xFFFF));    // the last segment: 0xFFFF and its idDelta of 1 wrap to 0
            Assert.Equal(0, font.GlyphOf(0x10000));   // past the BMP: no segment reaches it
        }

        [Fact]
        public void Short_offsets_a_composite_s_each_size_and_a_font_without_OS_2_are_read()
        {
            TrueTypeFont font = new TrueTypeFont(SmallFont());

            // No OS/2 table: the ascent stands in for the cap height, and the embedding flags are 0.
            Assert.Equal(0, font.IndexToLocFormat);
            Assert.Equal(800, font.Ascent);
            Assert.Equal(-200, font.Descent);
            Assert.Equal(800, font.CapHeight);
            Assert.Equal(0, font.EmbeddingFlags);

            // Two advances for four glyphs: the glyphs past them take the last one.
            Assert.Equal(500, font.Advance(0));
            Assert.Equal(600, font.Advance(1));
            Assert.Equal(600, font.Advance(2));
            Assert.Equal(600, font.Advance(3));

            // loca's offsets are halved in its table: doubled, they are glyph 1's 10 bytes and glyph 2's 44.
            Assert.Empty(font.GlyphData(0));
            Assert.Equal(10, font.GlyphData(1).Length);
            Assert.Equal(1, Contours(font.GlyphData(1)));
            Assert.Equal(44, font.GlyphData(2).Length);
            Assert.Equal(-1, Contours(font.GlyphData(2)));
            Assert.Empty(font.GlyphData(3));

            // Glyph 2's three components differ in size: words as arguments, a scale and two scales, a two by two.
            Assert.Equal(new[] { 1, 3, 0 }, font.Components(2));
            Assert.Empty(font.Components(0));
            Assert.Empty(font.Components(1));
            Assert.Empty(font.Components(3));
        }

        [Fact]
        public void The_directory_s_order_a_missing_table_and_what_passes_the_end_are_named()
        {
            byte[] whole = SmallFont();

            // The tags come in the directory's order, and a table's bytes are its own, or null when there is none.
            var small = new TrueTypeFont(whole);
            Assert.Equal(new[] { "head", "hhea", "maxp", "hmtx", "loca", "glyf", "cmap" }, small.Tags);
            Assert.Equal(new byte[] { 0, 0, 0, 0, 0, 5, 0, 27, 0, 27 }, small.Table("loca"));
            Assert.Null(small.Table("OS/2"));

            // 100 bytes hold the header and 88 of the directory's 112: the directory passes the end.
            NotRead(whole.Take(100).ToArray(), "The font's 'directory' table passes the end of its bytes.");
            // 200 hold the directory and head, and end inside hhea.
            NotRead(whole.Take(200).ToArray(), "The font's 'hhea' table passes the end of its bytes.");
            NotRead(SmallFont("head", "hhea", "maxp", "hmtx", "glyf", "cmap"), "The font has no 'loca' table.");
        }

        /// <summary>
        /// The ArgumentException the bytes are refused with: it names "data" and its message starts with the one given,
        /// which the framework ends with the parameter's name.
        /// </summary>
        private static void NotRead(byte[] bytes, string message)
        {
            ArgumentException refused = Assert.Throws<ArgumentException>(() => new TrueTypeFont(bytes));
            Assert.Equal("data", refused.ParamName);
            Assert.StartsWith(message, refused.Message);
        }

        /// <summary>The int16 at a glyph's first byte: numberOfContours, below 0 for a composite glyph.</summary>
        private static int Contours(byte[] glyph) => (short)((glyph[0] << 8) | glyph[1]);

        private static int U16(byte[] table, int at) => (table[at] << 8) | table[at + 1];

        private static int S16(byte[] table, int at) => (short)U16(table, at);

        /// <summary>
        /// A TrueType font of four glyphs and seven tables, in the shapes Segoe UI has not: signed "true", loca in short
        /// offsets, a cmap of one format 4 subtable, no OS/2 table and two advances for four glyphs. Glyph 1 is simple,
        /// glyph 2 a composite of glyph 1, glyph 3 and glyph 0, each with arguments and a transform of another size, and
        /// glyphs 0 and 3 have no outline. A tag in <paramref name="tags"/> leaves every other table out.
        /// </summary>
        private static byte[] SmallFont(params string[] tags)
        {
            var head = new byte[54];
            Put(head, 18, 1000);                     // unitsPerEm; indexToLocFormat, at 50, stays 0: short offsets
            var hhea = new byte[36];
            Put(hhea, 4, 800, -200);                 // ascender, descender
            Put(hhea, 34, 2);                        // numberOfHMetrics
            var maxp = new byte[6];
            Put(maxp, 4, 4);                         // numGlyphs
            var hmtx = new byte[12];
            Put(hmtx, 0, 500, 20, 600, 30, 40, 50);  // two advances, each with its bearing, then the bearings of glyphs 2 and 3
            var loca = new byte[10];
            Put(loca, 0, 0, 0, 5, 27, 27);           // the offsets, halved: glyph 1 is 10 bytes and glyph 2 is 44
            var glyf = new byte[54];
            Put(glyf, 0, 1);                         // glyph 1: one contour
            Put(glyf, 10, -1);                       // glyph 2: composite, its components from its byte 10
            // glyph 1, with words as arguments, and more components after it
            Put(glyf, 20, 0x0021, 1, 10, 20);
            // glyph 3, with bytes as arguments, a scale, an x and a y scale, and more components after it
            Put(glyf, 28, 0x0068, 3, 0x0102, 0x4000, 0x4000, 0x4000);
            // glyph 0, with bytes as arguments and a two by two: the last component
            Put(glyf, 40, 0x0080, 0, 0x0506, 0x4000, 0, 0, 0x4000);
            var cmap = new byte[58];
            Put(cmap, 0, 0, 1);                      // the version, then one encoding record
            Put(cmap, 4, 3, 1, 0, 12);               // Windows, the BMP: its subtable is 12 bytes in
            Put(cmap, 12, 4, 46, 0, 6, 4, 1, 2);     // format 4, its length, the language, three segments
            Put(cmap, 26, 0x0043, 0x0063, 0xFFFF);   // endCode: the segments end at C, at c, and at the last code
            Put(cmap, 34, 0x0041, 0x0061, 0xFFFF);   // startCode; the pad between the two arrays stays 0
            Put(cmap, 40, 1 - 0x41, 1, 1);           // idDelta
            Put(cmap, 46, 0, 4, 0);                  // idRangeOffset: the middle segment reads its glyphs from 4 bytes on
            Put(cmap, 52, 2, 0, 0);                  // glyphIndexArray
            string[] names = { "head", "hhea", "maxp", "hmtx", "loca", "glyf", "cmap" };
            byte[][] tables = { head, hhea, maxp, hmtx, loca, glyf, cmap };
            int[] kept = Enumerable.Range(0, names.Length).Where(i => tags.Length == 0 || tags.Contains(names[i])).ToArray();
            return Font(kept.Select(i => names[i]).ToArray(), kept.Select(i => tables[i]).ToArray());
        }

        /// <summary>A font of the tables, its directory in the order given; each record's checksum stays 0, as none is read.</summary>
        private static byte[] Font(string[] tags, byte[][] tables)
        {
            var font = new byte[12 + 16 * tags.Length + tables.Sum(table => table.Length)];
            Put(font, 0, 0x7472, 0x7565, tags.Length);   // "true", then the number of tables
            int at = 12 + 16 * tags.Length;
            for (int i = 0; i < tags.Length; i++)
            {
                for (int c = 0; c < 4; c++) font[12 + 16 * i + c] = (byte)tags[i][c];
                Put(font, 12 + 16 * i + 8, 0, at, 0, tables[i].Length);
                tables[i].CopyTo(font, at);
                at += tables[i].Length;
            }
            return font;
        }

        /// <summary>Writes each number as its two big-endian bytes, the form every number in a font takes.</summary>
        private static void Put(byte[] bytes, int at, params int[] numbers)
        {
            foreach (int number in numbers)
            {
                bytes[at++] = (byte)(number >> 8);
                bytes[at++] = (byte)number;
            }
        }
    }
}
