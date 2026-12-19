using System;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.rebarx.ui;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The host's map from one Excel table read to the platform's <see cref="ReadResult"/>: SH-4's read slice (#139), which a
    /// module's window reads its tables through (RebarX R4, #310).
    /// </summary>
    public class TableReadMapTests
    {
        private sealed class TextHasher : IContentHasher
        {
            public string Sha256Hex(string text) => text;
        }

        private static readonly TableSchema Caps = RebarXTables.PileCaps;

        private static object[,] Block(params object[][] rows)
        {
            var block = (object[,])Array.CreateInstance(typeof(object), new[] { rows.Length, rows[0].Length }, new[] { 1, 1 });
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < rows[r].Length; c++)
                    block[r + 1, c + 1] = rows[r][c];
            return block;
        }

        private static RawTable Raw(params object[][] body)
        {
            object[] headers = { Caps.Columns[0].Header, Caps.Columns[1].Header };
            return new RawTable(Caps.DefaultName, 4, 2, Block(headers), body.Length, body.Length == 0 ? null : Block(body),
                                body.Length == 0 ? null : (object)false);
        }

        [Fact]
        public void A_table_that_was_read_is_its_snapshot_through_the_platform_s_rules()
        {
            var read = new ExcelTableRead(ExcelTableReadStatus.Read, Raw(new object[] { "C1", 1200.0 }, new object[] { "C2", 900.0 }), "RebarX Pile caps");

            ReadResult result = TableReadMap.From(read, Caps, new TextHasher());

            Assert.Equal(WriteOutcome.Written, result.Outcome);
            Assert.True(result.Found);
            Assert.Equal(Caps.TableId, result.Snapshot.TableId);
            Assert.Equal(2, result.Snapshot.Rows.Count);
            Assert.Equal(5, result.Snapshot.Rows[0].SheetRow);
            Assert.Null(result.Detail);
        }

        [Fact]
        public void A_table_with_no_data_row_is_read_as_empty()
        {
            ReadResult result = TableReadMap.From(new ExcelTableRead(ExcelTableReadStatus.Read, Raw(), "RebarX Pile caps"), Caps, new TextHasher());

            Assert.True(result.Found);
            Assert.Empty(result.Snapshot.Rows);
        }

        [Fact]
        public void A_table_the_workbook_lacks_is_missing_and_named()
        {
            ReadResult result = TableReadMap.From(new ExcelTableRead(ExcelTableReadStatus.Missing, null, null), Caps, new TextHasher());

            Assert.Equal(WriteOutcome.Missing, result.Outcome);
            Assert.False(result.Found);
            Assert.Contains(Caps.DefaultName, result.Detail);
        }

        [Fact]
        public void A_table_whose_header_row_is_off_fails_and_names_its_sheet()
        {
            ReadResult result = TableReadMap.From(new ExcelTableRead(ExcelTableReadStatus.HeaderRowHidden, null, "RebarX Pile caps"), Caps, new TextHasher());

            Assert.Equal(WriteOutcome.Failed, result.Outcome);
            Assert.False(result.Found);
            Assert.Contains("RebarX Pile caps", result.Detail);
        }

        [Fact]
        public void A_closed_workbook_reads_as_missing()
        {
            Assert.Equal(WriteOutcome.Missing, TableReadMap.Closed.Outcome);
            Assert.False(TableReadMap.Closed.Found);
        }

        [Theory]
        [InlineData(unchecked((int)0x800A01A8))]
        [InlineData(unchecked((int)0x80010108))]
        public void A_COM_error_that_means_the_workbook_closed_reads_as_closed(int hresult)
        {
            Assert.True(AnchorRules.MeansClosed(hresult));
            Assert.Same(TableReadMap.Closed, TableReadMap.Error(hresult));
        }

        [Theory]
        [InlineData(unchecked((int)0x800A03EC), WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x80004005), WriteOutcome.Failed)]
        public void Any_other_COM_error_is_a_refused_read(int hresult, WriteOutcome expected)
        {
            ReadResult result = TableReadMap.Error(hresult);

            Assert.Equal(expected, result.Outcome);
            Assert.Contains("Excel refused the read", result.Detail);
        }

        [Theory]
        [InlineData(unchecked((int)0x800A03EC), WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x800AC472), WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x8001010A), WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x80004005), WriteOutcome.Failed)]
        public void A_refused_read_is_busy_or_failed_by_its_code(int hresult, WriteOutcome expected)
        {
            ReadResult result = TableReadMap.Refused(hresult);

            Assert.Equal(expected, result.Outcome);
            Assert.False(result.Found);
            Assert.Contains(hresult.ToString("X8"), result.Detail);
        }
    }
}
