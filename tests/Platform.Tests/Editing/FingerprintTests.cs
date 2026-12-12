using System;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Sheet;

namespace Platform.Tests.Editing
{
    /// <summary>Design 3.6.6 (SR-f): what the fingerprint covers, and what it must not notice.</summary>
    public class FingerprintTests
    {
        private static readonly object[] Headers = { "Mark", "Length", "Notes", "Count", "Active", "Support" };

        // A character outside the BMP, written as its surrogate pair.
        private static readonly string Smile = char.ConvertFromUtf32(0x1F600);

        private static string PrintUnder(object[] headers, params object[][] rows) =>
            TableReading.Read(Piles.Schema(), Table(headers, rows), TextHasher.Instance).Fingerprint;

        private static string Print(params object[][] rows) => PrintUnder(Headers, rows);

        [Fact]
        public void The_hashed_text_and_its_SHA_256_are_pinned()
        {
            // The expected hashes were computed outside .NET, with Python's hashlib over the same text.
            object[][] rows = { Row("P2", 12.5, "x", 3.0, true, "pier"), Row("P1", -0.0, null, null, false, "Abutment") };

            Assert.Equal("mbi.table-fingerprint/1\nid\tpiles\nheader\tMark\t1\nheader\tLength\t1\nheader\tCount\t1\n"
                         + "header\tActive\t1\nheader\tSupport\t1\nrow\ttP1\tn0000000000000000\te\tb0\ttAbutment\n"
                         + "row\ttP2\tn4029000000000000\tn4008000000000000\tb1\ttpier\n",
                         Print(rows));

            TableSnapshot table = TableReading.Read(Piles.Schema(), Table(Headers, rows), Sha256Hasher.Instance);
            Assert.Equal("ea6308e98c428aa006411d348a4261273661b566e562d78d32c1e713c239e56a", table.Fingerprint);
            Assert.Equal("6403b70be99591a288adb50c9c76477897c4befda48c8636bd5abf0e6501a5f4",
                         new WorkbookSnapshot(new[] { table }, 1, Sha256Hasher.Instance).Fingerprint);
        }

        [Fact]
        public void A_sort_changes_nothing()
        {
            Assert.Equal(Print(Row("P1", 1.0), Row("P2", 2.0), Row("P3", 3.0)),
                         Print(Row("P3", 3.0), Row("P1", 1.0), Row("P2", 2.0)));
        }

        [Fact]
        public void Rows_sort_by_the_bits_of_their_key_cells_never_by_how_a_number_is_spelled()
        {
            // A 32-bit .NET Framework process misrounds G17's last digit for some numbers: 14725.413 reads 14725.413000000001
            // there and 14725.413 in a 64-bit one, so ordering by the key's text would make 32-bit and 64-bit Excel disagree
            // (#314). The expected text was written by hand, with the bits computed outside .NET (Python's struct).
            Assert.Equal("mbi.table-fingerprint/1\nid\tpiles\nheader\tMark\t1\nheader\tLength\t1\n"
                         + "row\tn4028000000000000\tn3ff0000000000000\n"
                         + "row\tn40ccc2b4dd2f1aa0\tn4000000000000000\n"
                         + "row\tt10\tn4008000000000000\n"
                         + "row\tt14725.4130\tn4010000000000000\n",
                         PrintUnder(new object[] { "Mark", "Length" },
                                    Row("10", 3.0), Row(14725.413, 2.0), Row("14725.4130", 4.0), Row(12.0, 1.0)));
        }

        [Fact]
        public void A_sort_changes_nothing_even_among_rows_that_share_a_key()
        {
            Assert.Equal(Print(Row("P1", 1.0), Row("p1", 2.0), Row("P1", 3.0)),
                         Print(Row("P1", 3.0), Row("P1", 1.0), Row("p1", 2.0)));
        }

        [Fact]
        public void A_column_move_a_users_column_and_a_headers_spelling_change_nothing()
        {
            string before = PrintUnder(new object[] { "Mark", "Length" }, Row("P1", 1.0), Row("P2", 2.0));
            Assert.Equal(before, PrintUnder(new object[] { "Length", "Mark" }, Row(1.0, "P1"), Row(2.0, "P2")));
            Assert.Equal(before, PrintUnder(new object[] { "Mark", "Notes", "Length" }, Row("P1", "a", 1.0), Row("P2", "b", 2.0)));
            Assert.Equal(before, PrintUnder(new object[] { "Mark", "Notes", "Length" }, Row("P1", "c", 1.0), Row("P2", 9.0, 2.0)));
            Assert.Equal(before, PrintUnder(new object[] { " MARK", "length " }, Row("P1", 1.0), Row("P2", 2.0)));
        }

        [Fact]
        public void A_blank_row_changes_nothing()
        {
            Assert.Equal(Print(Row("P1", 1.0), Row("P2", 2.0)), Print(Row("P1", 1.0), Row(), Row("P2", 2.0), Row(" ")));
        }

        [Fact]
        public void One_unit_in_the_last_place_changes_it_and_minus_zero_does_not()
        {
            double next = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(12.5) + 1);
            Assert.NotEqual(Print(Row("P1", 12.5)), Print(Row("P1", next)));
            Assert.Equal(Print(Row("P1", 0.0)), Print(Row("P1", -0.0)));
        }

        [Fact]
        public void The_kind_of_a_value_is_part_of_it()
        {
            string[] fingerprints =
            {
                Print(Row("P1", 1.0)),
                Print(Row("P1", 1.0, null, "")),
                Print(Row("P1", 1.0, null, "1")),
                Print(Row("P1", 1.0, null, 1.0)),
                Print(Row("P1", 1.0, null, true)),
                Print(Row("P1", 1.0, null, false)),
                Print(Row("P1", 1.0, null, Error(2042))),
            };
            Assert.Equal(fingerprints.Length, fingerprints.Distinct().Count());
        }

        [Fact]
        public void Text_is_escaped_so_it_cannot_pass_for_other_cells_or_rows()
        {
            const char Backslash = (char)92;
            string backslashT = Backslash + "t";
            Assert.NotEqual(Print(Row("a\tb", 1.0)), Print(Row("a" + backslashT + "b", 1.0)));
            Assert.Single(Print(Row("P1\nrow\ttP2", 1.0)).Split('\n'), line => line.StartsWith("row", StringComparison.Ordinal));

            // In: a, tab, b, a backslash, n, CR, LF, c, a lone high surrogate, then a pair. Out: each escape spelled out.
            string input = "a\tb" + Backslash + "n\r\nc" + (char)0xD800 + Smile;
            string expected = "a" + Backslash + "tb" + Backslash + Backslash + "n" + Backslash + "r" + Backslash + "nc"
                              + Backslash + "ud800" + Smile;
            Assert.Equal(expected, Escaped(input));
        }

        [Fact]
        public void Two_lone_surrogates_do_not_hash_alike()
        {
            // UTF-8 turns every lone surrogate into U+FFFD, so without the escape these two rows would hash the same.
            string Hashed(string mark) =>
                TableReading.Read(Piles.Schema(), Table(Headers, Row(mark, 1.0)), Sha256Hasher.Instance).Fingerprint;
            Assert.NotEqual(Hashed("\uD800"), Hashed("\uDBFF"));
        }

        [Fact]
        public void A_known_column_appearing_or_repeated_changes_it()
        {
            string without = PrintUnder(new object[] { "Mark", "Length" }, Row("P1", 1.0));
            Assert.NotEqual(without, PrintUnder(new object[] { "Mark", "Length", "Count" }, Row("P1", 1.0)));
            Assert.NotEqual(without, PrintUnder(new object[] { "Mark", "Length", "length " }, Row("P1", 1.0, 5.0)));
        }

        [Fact]
        public void The_table_id_is_part_of_it()
        {
            var other = new TableSchema("piles2", "RebarX_Piles", new[] { "Mark" },
                Piles.Schema().Columns.ToList(), new TableSheetLayout("Piles"));
            Assert.NotEqual(Print(Row("P1", 1.0)),
                            TableReading.Read(other, Table(Headers, Row("P1", 1.0)), TextHasher.Instance).Fingerprint);
        }

        [Fact]
        public void The_culture_changes_nothing()
        {
            object[][] rows = { Row("P1", 1234.5678, "x", 7.0, true, "Pier"), Row("p2", 0.1) };
            string invariant = Print(rows);
            Assert.Equal(invariant, Under.Culture("de-DE", () => Print(rows)));
            Assert.Equal(invariant, Under.Culture("ar-EG", () => Print(rows)));
            Assert.Equal(invariant, Under.Culture("tr-TR", () => Print(rows)));
        }

        [Fact]
        public void Rows_sort_by_key_ordinally_so_no_culture_moves_them()
        {
            // en-US puts a1 before A-2 and Turkish puts I2 before i1, so a culture's order would give one table two
            // fingerprints (#314, tests N2). The expected texts were written by hand; the bits come from Python's struct.
            object[][] rows = { Row("i1", 1.0), Row("B1", 2.0), Row("I2", 3.0), Row("a1", 4.0), Row("A-2", 5.0) };
            string expected = "mbi.table-fingerprint/1\nid\tpiles\nheader\tMark\t1\nheader\tLength\t1\n"
                              + "row\ttA-2\tn4014000000000000\nrow\ttB1\tn4000000000000000\nrow\ttI2\tn4008000000000000\n"
                              + "row\tta1\tn4010000000000000\nrow\tti1\tn3ff0000000000000\n";
            foreach (string culture in new[] { "en-US", "tr-TR", "de-DE" })
                Assert.Equal(expected, Under.Culture(culture, () => PrintUnder(new object[] { "Mark", "Length" }, rows)));

            // By key, not by the line: keyed by Length, B (2.0) comes before A (3.0) although its line sorts after.
            Assert.Equal("mbi.table-fingerprint/1\nid\tpiles\nheader\tMark\t1\nheader\tLength\t1\n"
                         + "row\ttB\tn4000000000000000\nrow\ttA\tn4008000000000000\n",
                         TableReading.Read(Piles.Schema(null, "Length"), Table(new object[] { "Mark", "Length" }, Row("A", 3.0), Row("B", 2.0)),
                                           TextHasher.Instance).Fingerprint);
        }

        [Fact]
        public void The_workbook_fingerprint_follows_its_tables_in_table_id_order()
        {
            TableSnapshot a = TableReading.Read(Piles.Schema(), Table(Headers, Row("P1", 1.0)), TextHasher.Instance);
            var otherSchema = new TableSchema("caps", "RebarX_Caps", new[] { "Mark" }, Piles.Schema().Columns.ToList(),
                                              new TableSheetLayout("Caps"));
            TableSnapshot b = TableReading.Read(otherSchema, Table(Headers, Row("C1", 1.0)), TextHasher.Instance);
            TableSnapshot b2 = TableReading.Read(otherSchema, Table(Headers, Row("C1", 2.0)), TextHasher.Instance);

            var first = new WorkbookSnapshot(new[] { a, b }, 1, TextHasher.Instance);
            Assert.Equal(first.Fingerprint, new WorkbookSnapshot(new[] { b, a }, 2, TextHasher.Instance).Fingerprint);
            Assert.NotEqual(first.Fingerprint, new WorkbookSnapshot(new[] { a, b2 }, 3, TextHasher.Instance).Fingerprint);
            Assert.StartsWith("mbi.workbook-fingerprint/1\ntable\tcaps\t", first.Fingerprint);
            Assert.Same(a, first.Tables["piles"]);
            Assert.Equal(1, first.Version);
            Assert.Throws<ArgumentException>(() => new WorkbookSnapshot(new[] { a, a }, 1, TextHasher.Instance));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorkbookSnapshot(new[] { a }, -1, TextHasher.Instance));
        }

        /// <summary>The escape rule, read through a one-cell table: the text hasher shows the escaped text after "t".</summary>
        private static string Escaped(string text)
        {
            var schema = new TableSchema("t", "T", new string[0], new[] { new ColumnSpec("Text", ColumnType.Text, false) },
                                         new TableSheetLayout("T"));
            string hashed = TableReading.Read(schema, new RawTable("T", 1, 1, "Text", 1, text, false), TextHasher.Instance).Fingerprint;
            string row = hashed.Split('\n').Single(line => line.StartsWith("row\t", StringComparison.Ordinal));
            return row.Substring("row\tt".Length);
        }
    }
}
