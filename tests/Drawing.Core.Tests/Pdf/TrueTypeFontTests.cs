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
        /// <summary>A font with only A cannot print the joiner. Layout whitespace is exempt.</summary>
        [Fact]
        public void MissingCharactersFollowTheFontAndTheFirstOccurrence()
        {
            var font = new TrueTypeFont(SmallFontWith(("cmap", Cmap((3, 1, Format4(65, 65, 1))))));
            Assert.Equal(new[] { 0x200D, 0x1F600, 66 }, font.MissingCharacters("A\r\n\t\u00A0\u200D\U0001F600B\u200D"));
        }

        // The machine's Segoe UI (Windows 11's is 960,076 bytes on 2026-12-20), read from the fonts folder and nowhere else: no test
        // writes or installs a font (#1084).
        private static byte[] SegoeUiBytes()
            => File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));

        private static TrueTypeFont SegoeUi() => new TrueTypeFont(SegoeUiBytes());

        // The SHA-256 of the Windows 11 Segoe UI #1120 measured (960,076 bytes): the request's exact numbers are asserted
        // only on that file, as #1123 does, and every other Segoe UI is checked against its own tables.
        private const string MeasuredSegoeUi = "704eada12961a27fd271f7d3b09e2066520e758390c1776744eff430fee30f6e";

        private static bool IsMeasuredSegoeUi(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2"))) == MeasuredSegoeUi;
        }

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

            // On the Segoe UI #1120 measured, the request's own numbers.
            if (IsMeasuredSegoeUi(SegoeUiBytes()))
            {
                Assert.Equal(5395, font.GlyphCount);
                Assert.Equal(-1173, font.XMin);
                Assert.Equal(-842, font.YMin);
                Assert.Equal(4094, font.XMax);
                Assert.Equal(2659, font.YMax);
            }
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

            // On the Segoe UI #1120 measured, glyph 5394 is past numberOfHMetrics (5393) and takes glyph 5392's advance.
            if (IsMeasuredSegoeUi(SegoeUiBytes())) Assert.Equal(font.Advance(5392), font.Advance(5394));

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
        public void A_glyph_s_lowest_and_highest_points_are_read_from_its_header()
        {
            // Glyph 1 is simple and glyph 2 composite; both have a header. Each number is signed: a letter goes under the baseline.
            byte[] glyf = SmallTable("glyf");
            Put(glyf, 2, 11, -222, 333, 444);          // glyph 1's xMin, yMin, xMax and yMax
            Put(glyf, 12, -55, -310, 777, 888);        // glyph 2's
            var font = new TrueTypeFont(SmallFontWith(("glyf", glyf)));

            Assert.Equal((-222, 444), font.VerticalExtent(1));
            Assert.Equal((-310, 888), font.VerticalExtent(2));
            Assert.Null(font.VerticalExtent(0));       // no bytes
            Assert.Null(font.VerticalExtent(3));

            // Glyph 1 with a header of no contours, as a font may write a space: nothing is drawn.
            Put(glyf, 0, 0);
            Assert.Null(new TrueTypeFont(SmallFontWith(("glyf", glyf))).VerticalExtent(1));

            TrueTypeFont segoe = SegoeUi();
            Assert.Null(segoe.VerticalExtent(segoe.GlyphOf(' ')));
            (int lowest, int highest) = segoe.VerticalExtent(segoe.GlyphOf('.')).Value;   // the smallest of marks is one
            Assert.True(lowest <= 0 && highest > 0 && highest < segoe.CapHeight / 4, lowest + " to " + highest);
            if (!IsMeasuredSegoeUi(SegoeUiBytes())) return;
            Assert.Equal((-22, 203), (lowest, highest));
            Assert.Equal((-25, 1458), segoe.VerticalExtent(segoe.GlyphOf('0')));
            Assert.Equal((-326, 1434), segoe.VerticalExtent(segoe.GlyphOf('(')));
            Assert.Equal((-482, 1048), segoe.VerticalExtent(segoe.GlyphOf('g')));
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

            // The font keeps its own copy of its bytes: a change to the caller's reaches nothing, not even what is read
            // from the bytes again on each call.
            byte[] bytes = SegoeUiBytes();
            var own = new TrueTypeFont(bytes);
            byte[] glyf = own.Table("glyf"), minus = own.GlyphData(238);
            Array.Clear(bytes, 0, bytes.Length);
            Assert.Equal(2048, own.UnitsPerEm);
            Assert.Equal(glyf, own.Table("glyf"));
            Assert.Equal(minus, own.GlyphData(238));
            Assert.Equal(76, minus.Length);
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

            // The last glyph is the font's, and the one at GlyphCount is not, whatever this machine's Segoe UI counts.
            Assert.True(font.Advance(font.GlyphCount - 1) > 0);
            foreach (int glyph in new[] { -1, font.GlyphCount })
            {
                Assert.Equal("glyph", Assert.Throws<ArgumentOutOfRangeException>(() => font.Advance(glyph)).ParamName);
                Assert.Equal("glyph", Assert.Throws<ArgumentOutOfRangeException>(() => font.GlyphData(glyph)).ParamName);
                Assert.Equal("glyph", Assert.Throws<ArgumentOutOfRangeException>(() => font.VerticalExtent(glyph)).ParamName);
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
        private static void NotRead(byte[] bytes, string message) => Refused(() => new TrueTypeFont(bytes), message);

        /// <summary>
        /// The read is refused with an ArgumentException, of that type and no other, that names "data" and whose message
        /// starts with the one given.
        /// </summary>
        private static void Refused(Action read, string message)
        {
            ArgumentException refused = Assert.Throws<ArgumentException>(read);
            Assert.Equal("data", refused.ParamName);
            Assert.StartsWith(message, refused.Message);
        }

        private const string GlyfTooShort = "The font's 'glyf' table is too short for what is read from it.";

        [Fact]
        public void The_cmap_subtable_is_chosen_in_the_request_s_order()
        {
            // 3/10 in format 12 comes before 3/1 in format 4, though the directory lists it last; and its groups give
            // startGlyphID moved on by the distance from startCharCode, to endCharCode itself and no further.
            var windows = new TrueTypeFont(SmallFontWith(("cmap", Cmap(
                (0, 3, Format4(0x41, 0x41, 3)),
                (3, 1, Format4(0x41, 0x41, 2)),
                (3, 10, Format12((0x41, 0x43, 1), (0x1F600, 0x1F600, 2)))))));
            Assert.Equal(1, windows.GlyphOf(0x41));      // startCharCode: startGlyphID
            Assert.Equal(2, windows.GlyphOf(0x42));      // a middle one: moved on by one
            Assert.Equal(3, windows.GlyphOf(0x43));      // endCharCode itself is the group's
            Assert.Equal(0, windows.GlyphOf(0x44));      // one past it: none
            Assert.Equal(2, windows.GlyphOf(0x1F600));   // past the BMP, in the second group
            Assert.Equal(0, windows.GlyphOf(0x1F601));

            // A 3/10 subtable in format 4 is skipped, though it comes first, for 3/1's.
            var notTwelve = new TrueTypeFont(SmallFontWith(("cmap", Cmap(
                (3, 10, Format4(0x41, 0x41, 3)),
                (3, 1, Format4(0x41, 0x41, 2))))));
            Assert.Equal(2, notTwelve.GlyphOf(0x41));

            // Only platform 0: its format 12, though it comes second, before its format 4; and the format 4 alone.
            var unicode = new TrueTypeFont(SmallFontWith(("cmap", Cmap(
                (0, 3, Format4(0x41, 0x41, 3)),
                (0, 4, Format12((0x41, 0x41, 1)))))));
            Assert.Equal(1, unicode.GlyphOf(0x41));
            var unicodeBmp = new TrueTypeFont(SmallFontWith(("cmap", Cmap((0, 3, Format4(0x41, 0x41, 2))))));
            Assert.Equal(2, unicodeBmp.GlyphOf(0x41));
        }

        [Fact]
        public void A_glyph_the_font_does_not_have_is_never_given()
        {
            // cmap's glyphs below 0 or at GlyphCount (4) and past it are .notdef.
            var font = new TrueTypeFont(SmallFontWith(("cmap", Cmap((3, 10, Format12(
                (0x41, 0x41, 0xFFFFFFFF), (0x42, 0x42, 9999), (0x43, 0x44, 3)))))));
            Assert.Equal(0, font.GlyphOf(0x41));
            Assert.Equal(0, font.GlyphOf(0x42));
            Assert.Equal(3, font.GlyphOf(0x43));
            Assert.Equal(0, font.GlyphOf(0x44));

            // A component may name the glyph itself, and is given; one at GlyphCount refuses the font.
            byte[] glyf = SmallTable("glyf");
            Put(glyf, 22, 2);   // glyph 2's first component, glyph 1, becomes glyph 2
            Assert.Equal(new[] { 2, 3, 0 }, new TrueTypeFont(SmallFontWith(("glyf", glyf))).Components(2));
            Put(glyf, 22, 4);
            var past = new TrueTypeFont(SmallFontWith(("glyf", glyf)));
            Refused(() => past.Components(2), "A composite glyph in the font's 'glyf' table names a glyph the font does not have.");
        }

        [Fact]
        public void A_table_too_short_for_what_is_read_refuses_the_font()
        {
            // hhea without numberOfHMetrics, at 34.
            NotRead(SmallFontWith(("hhea", SmallTable("hhea").Take(20).ToArray())), "The font's 'hhea' table is too short for what is read from it.");

            // hhea counts no advance; hmtx holds fewer than its two advances, four bytes each.
            byte[] none = SmallTable("hhea");
            Put(none, 34, 0);
            NotRead(SmallFontWith(("hhea", none)), "The font's 'hhea' table counts no advance widths.");
            NotRead(SmallFontWith(("hmtx", SmallTable("hmtx").Take(7).ToArray())), "The font's 'hmtx' table is too short for what is read from it.");
            Assert.Equal(600, new TrueTypeFont(SmallFontWith(("hmtx", SmallTable("hmtx").Take(8).ToArray()))).Advance(3));

            // loca holds fewer than its five entries, short ones of two bytes and long ones of four.
            const string locaTooShort = "The font's 'loca' table is too short for what is read from it.";
            NotRead(SmallFontWith(("loca", SmallTable("loca").Take(9).ToArray())), locaTooShort);
            byte[] longHead = SmallTable("head");
            Put(longHead, 50, 1);
            var longLoca = new byte[20];
            Put32(longLoca, 0, 0, 0, 10, 54, 54);
            NotRead(SmallFontWith(("head", longHead), ("loca", longLoca.Take(19).ToArray())), locaTooShort);
            var longFont = new TrueTypeFont(SmallFontWith(("head", longHead), ("loca", longLoca)));
            Assert.Equal(1, longFont.IndexToLocFormat);
            Assert.Equal(44, longFont.GlyphData(2).Length);
            Assert.Equal(new[] { 1, 3, 0 }, longFont.Components(2));

            // A long loca entry past glyf, one of 0x80000000 or more included, or a range that runs backwards.
            foreach (long[] entries in new[]
            {
                new long[] { 0xFFFFFFF0, 10 }, new long[] { 0xC0000000, 0 }, new long[] { 0x80000000, 0 },
                new long[] { 0, 55 }, new long[] { 10, 0 }, new long[] { 0, 0x80000000 },
            })
            {
                Put32(longLoca, 0, entries);
                var bad = new TrueTypeFont(SmallFontWith(("head", longHead), ("loca", longLoca)));
                Refused(() => bad.GlyphData(0), GlyfTooShort);
                Refused(() => bad.Components(0), GlyfTooShort);
            }
            Put32(longLoca, 0, 0, 54);
            Assert.Equal(54, new TrueTypeFont(SmallFontWith(("head", longHead), ("loca", longLoca))).GlyphData(0).Length);

            // A cmap subtable whose format is the table's last two bytes: what follows it passes the end, in format 4 and
            // in format 12.
            const string cmapTooShort = "The font's 'cmap' table is too short for what is read from it.";
            var segments = new TrueTypeFont(SmallFontWith(("cmap", Cmap((3, 1, new byte[] { 0, 4 })))));
            Refused(() => segments.GlyphOf(0x41), cmapTooShort);
            var groups = new TrueTypeFont(SmallFontWith(("cmap", Cmap((3, 10, new byte[] { 0, 12 })))));
            Refused(() => groups.GlyphOf(0x41), cmapTooShort);

            // Glyph 2's last component says more follow, past the glyph's end.
            byte[] glyf = SmallTable("glyf");
            Put(glyf, 40, 0x00A0);
            var runsOn = new TrueTypeFont(SmallFontWith(("glyf", glyf)));
            Refused(() => runsOn.Components(2), GlyfTooShort);
        }

        [Fact]
        public void The_cap_height_is_OS_2_s_from_version_2_on()
        {
            // An OS/2 of version 1 holds no sCapHeight, though this one has bytes at 88: the ascent stands in.
            var os2 = new byte[96];
            Put(os2, 0, 1);
            Put(os2, 8, 4);      // fsType
            Put(os2, 88, 700);   // where version 2 holds sCapHeight
            var one = new TrueTypeFont(SmallFontWith(("OS/2", os2)));
            Assert.Equal(800, one.CapHeight);
            Assert.Equal(4, one.EmbeddingFlags);

            Put(os2, 0, 2);
            Assert.Equal(700, new TrueTypeFont(SmallFontWith(("OS/2", os2))).CapHeight);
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

        /// <summary>
        /// SmallFont with each table given in the place of its own of the same tag, and a tag it has not added after its
        /// seven, so that cmap stays the last table unless another is added.
        /// </summary>
        private static byte[] SmallFontWith(params (string Tag, byte[] Table)[] changed)
        {
            var small = new TrueTypeFont(SmallFont());
            var tags = small.Tags.ToList();
            var tables = tags.Select(small.Table).ToList();
            foreach ((string tag, byte[] table) in changed)
            {
                int at = tags.IndexOf(tag);
                if (at >= 0) tables[at] = table;
                else
                {
                    tags.Add(tag);
                    tables.Add(table);
                }
            }
            return Font(tags.ToArray(), tables.ToArray());
        }

        /// <summary>A copy of one of SmallFont's tables, to change and give back to SmallFontWith.</summary>
        private static byte[] SmallTable(string tag) => new TrueTypeFont(SmallFont()).Table(tag);

        /// <summary>A cmap of the subtables, each under its platform and encoding, in the order given.</summary>
        private static byte[] Cmap(params (int Platform, int Encoding, byte[] Subtable)[] records)
        {
            var cmap = new byte[4 + 8 * records.Length + records.Sum(record => record.Subtable.Length)];
            Put(cmap, 0, 0, records.Length);
            int at = 4 + 8 * records.Length;
            for (int i = 0; i < records.Length; i++)
            {
                Put(cmap, 4 + 8 * i, records[i].Platform, records[i].Encoding);
                Put32(cmap, 8 + 8 * i, at);
                records[i].Subtable.CopyTo(cmap, at);
                at += records[i].Subtable.Length;
            }
            return cmap;
        }

        /// <summary>A format 4 subtable of one segment, startCode to endCode on the glyphs from glyph by idDelta, then 0xFFFF's.</summary>
        private static byte[] Format4(int startCode, int endCode, int glyph)
        {
            var subtable = new byte[32];
            Put(subtable, 0, 4, 32, 0, 4, 4, 1, 0);   // format, length, language, two segments, searchRange, entrySelector, rangeShift
            Put(subtable, 14, endCode, 0xFFFF);       // endCode; the pad at 18 stays 0
            Put(subtable, 20, startCode, 0xFFFF);     // startCode
            Put(subtable, 24, glyph - startCode, 1);  // idDelta; idRangeOffset, at 28, stays 0
            return subtable;
        }

        /// <summary>A format 12 subtable of the groups, each from startCharCode to endCharCode on the glyphs from startGlyphID.</summary>
        private static byte[] Format12(params (long Start, long End, long Glyph)[] groups)
        {
            var subtable = new byte[16 + 12 * groups.Length];
            Put(subtable, 0, 12, 0);                                        // format, reserved
            Put32(subtable, 4, subtable.Length, 0, groups.Length);          // length, language, numGroups
            for (int i = 0; i < groups.Length; i++) Put32(subtable, 16 + 12 * i, groups[i].Start, groups[i].End, groups[i].Glyph);
            return subtable;
        }

        /// <summary>Writes each number as its four big-endian bytes, the form of a uint32 in a font.</summary>
        private static void Put32(byte[] bytes, int at, params long[] numbers)
        {
            foreach (long number in numbers)
            {
                Put(bytes, at, (int)(number >> 16), (int)number);
                at += 4;
            }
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
