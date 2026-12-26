using System;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public class ResultFingerprintTests
    {
        // A table's whole range as Excel gives it back: the header row, then the body.
        private static ResultTableCells Cells(string name, params object[][] rows) =>
            new ResultTableCells(name, rows.Length, rows[0].Length, rows.Length == 1 && rows[0].Length == 1 ? rows[0][0] : Sheet.Block(rows));

        private static string Of(params ResultTableCells[] tables) => ResultFingerprints.Of(tables, Sha256Hasher.Instance);

        private static ResultTableCells Schedule(object length = null) =>
            Cells("RebarX_BBS", new object[] { "Member", "Length" }, new object[] { "P1", length ?? 14725.413 }, new object[] { "P2", 9000.0 });

        [Fact]
        public void The_text_names_its_format_then_each_table_and_each_row_in_the_range_s_order()
        {
            string text = ResultFingerprints.Of(new[]
            {
                Cells("RebarX_BBS", new object[] { "Member", "Mass" }, new object[] { "P1", 1.5 }, new object[] { null, Sheet.Error(2042) }),
                Cells("RebarX_Total", new object[] { "Total" }),
            }, TextHasher.Instance);

            Assert.Equal("mbi.result-fingerprint/1\n"
                         + "table\tRebarX_BBS\n"
                         + "row\ttMember\ttMass\n"
                         + "row\ttP1\tn3ff8000000000000\n"
                         + "row\te\tx2042\n"
                         + "table\tRebarX_Total\n"
                         + "row\ttTotal\n", text);
        }

        [Fact]
        public void The_host_s_hasher_gives_fingerprints_the_stamp_takes_and_reads_back()
        {
            // The stamp takes a fingerprint only as 64 lowercase hexadecimal digits: the shape HashUtility gives the host.
            string output = Of(Schedule());
            string input = Sha256Hasher.Instance.Sha256Hex("the module's tables");
            var stamp = new ResultStamp(Bbs.Title, Bbs.Calculated, "0.1.0", 1, "Piles.xlsx", Bbs.Note);

            ResultStampRead read = ResultStampRead.TryRead(Bbs.StampValue2(stamp, input, output), Bbs.Title, out _);
            Assert.Equal(input, read.InputFingerprint);
            Assert.Equal(output, read.OutputFingerprint);
        }

        [Fact]
        public void The_same_cells_give_the_same_fingerprint_under_any_culture()
        {
            string fingerprint = Of(Schedule());
            Assert.Equal(64, fingerprint.Length);
            Assert.Equal(fingerprint, Under.Culture("tr-TR", () => Of(Schedule())));
            Assert.Equal(fingerprint, Under.Culture("de-DE", () => Of(Schedule())));
            Assert.Equal(fingerprint, Under.Culture("ar-SA", () => Of(Schedule())));
        }

        [Fact]
        public void A_changed_moved_or_retyped_value_changes_it()
        {
            string fingerprint = Of(Schedule());
            double nextUp = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(14725.413) + 1);

            Assert.NotEqual(fingerprint, Of(Schedule(nextUp)));
            Assert.NotEqual(fingerprint, Of(Schedule("14725.413")));
            Assert.NotEqual(fingerprint,
                Of(Cells("RebarX_BBS", new object[] { "Member", "Length" }, new object[] { "P2", 9000.0 }, new object[] { "P1", 14725.413 })));
            Assert.NotEqual(fingerprint,
                Of(Cells("RebarX_Masses", new object[] { "Member", "Length" }, new object[] { "P1", 14725.413 }, new object[] { "P2", 9000.0 })));
            Assert.NotEqual(fingerprint,
                Of(Cells("RebarX_BBS", new object[] { "Member", "Length" }, new object[] { "P1", 14725.413 }),
                   Cells("RebarX_More", new object[] { "Member", "Length" }, new object[] { "P2", 9000.0 })));
            Assert.NotEqual(Of(Cells("RebarX_BBS", new object[] { "A" }, new object[] { "b\tc" })),
                            Of(Cells("RebarX_BBS", new object[] { "A", "B" }, new object[] { "b", "c" })));
            Assert.NotEqual(Of(Cells("RebarX_BBS", new object[] { "A" }, new object[] { true })),
                            Of(Cells("RebarX_BBS", new object[] { "A" }, new object[] { 1.0 })));
        }

        [Fact]
        public void The_cells_take_Value2_as_Excel_gives_it_and_refuse_a_shape_it_never_gives()
        {
            Assert.Equal(1, Cells("RebarX_T", new object[] { "Total" }).RowCount);
            Assert.Equal(2, Schedule().ColumnCount);
            Assert.Equal("RebarX_BBS", Schedule().Name);

            Assert.Throws<ArgumentException>(() => new ResultTableCells("RebarX_T", 2, 2, Sheet.Block(new object[] { "A", "B" })));
            Assert.Throws<ArgumentException>(() => new ResultTableCells("RebarX_T", 1, 1, 1.5m));
            Assert.Throws<ArgumentException>(() => new ResultTableCells("RebarX_T", 1, 2, Sheet.Block(new object[] { "A", double.NaN })));
            Assert.Throws<ArgumentException>(() => new ResultTableCells("Rebar X", 1, 1, "A"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResultTableCells("RebarX_T", 0, 1, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResultTableCells("RebarX_T", 1, 0, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResultTableCells("RebarX_T", 1048577, 1, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResultTableCells("RebarX_T", 1, 16385, null));
            Assert.Throws<ArgumentException>(() => ResultFingerprints.Of(new ResultTableCells[0], Sha256Hasher.Instance));
            Assert.Throws<ArgumentException>(() => ResultFingerprints.Of(new ResultTableCells[] { null }, Sha256Hasher.Instance));
            Assert.Throws<ArgumentException>(() => ResultFingerprints.Of(null, Sha256Hasher.Instance));
            Assert.Throws<ArgumentNullException>(() => ResultFingerprints.Of(new[] { Schedule() }, null));
        }
    }
}
