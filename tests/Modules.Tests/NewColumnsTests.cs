using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbi.rebarx.ui;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The steps by which the product's columns come into a table of the user's workbook (#2643), on a table that stands in for Excel's. What Excel makes of the
    /// calls is not seen here.
    /// </summary>
    public class NewColumnsTests
    {
        private static readonly TableSchema Settings = RebarXTables.Settings;

        /// <summary>A table that notes what is asked of it, and refuses a step on request.</summary>
        private sealed class Table : ITableColumns
        {
            public readonly List<string> Columns = new List<string> { "Own" }, Steps = new List<string>();
            public readonly Dictionary<string, ColumnDraft> Looks = new Dictionary<string, ColumnDraft>();
            public Func<string, Exception> Refuses = _ => null;

            public string SheetName => "RebarX Settings";
            public bool IsProtected { get; set; }
            public bool HasRoom { get; set; } = true;

            private void Step(string step)
            {
                Steps.Add(step);
                Exception refusal = Refuses(step);
                if (refusal != null) throw refusal;
            }

            public void Add()
            {
                Step("add");
                Columns.Add("Column1");
            }

            public void Name(string header)
            {
                Step("name");
                Columns[Columns.Count - 1] = header;
            }

            public void Look(ColumnDraft draft)
            {
                Step("look");
                Looks.Add(Columns.Last(), draft);
            }

            public void Delete()
            {
                Step("delete");
                Columns.RemoveAt(Columns.Count - 1);
            }

            public IDisposable Quiet()
            {
                Step("quiet");
                return new Loud(this);
            }

            public WriteResult Write()
            {
                Step("write");
                return WriteResult.Written;
            }

            private sealed class Loud : IDisposable
            {
                private readonly Table _table;
                public Loud(Table table) => _table = table;
                public void Dispose() => _table.Steps.Add("loud");
            }
        }

        private static ColumnSpec[] Two => new[] { Settings.Columns[3], Settings.Columns[1] };

        private static WriteResult Put(Table table) => NewColumns.Put(table, Settings, Two, table.Quiet, table.Write);

        [Fact]
        public void Each_comes_with_its_name_and_the_look_of_a_new_tables_and_then_the_values()
        {
            var table = new Table();
            Assert.Equal(WriteOutcome.Written, Put(table).Outcome);
            Assert.Equal("quiet add name look add name look write loud", string.Join(" ", table.Steps));
            Assert.Equal(new[] { "Own" }.Concat(Two.Select(c => c.Header)), table.Columns);
            foreach (ColumnDraft draft in TableSheetDraft.For(Settings).Columns.Where(d => table.Looks.ContainsKey(d.Header)))
            {
                ColumnDraft look = table.Looks[draft.Header];
                Assert.Equal((draft.Header, draft.NumberFormat, draft.Width, draft.ChoiceList), (look.Header, look.NumberFormat, look.Width, look.ChoiceList));
            }
        }

        [Fact]
        public void Nothing_is_touched_on_a_protected_sheet()
        {
            var table = new Table { IsProtected = true, HasRoom = false };
            WriteResult result = Put(table);
            Assert.Equal((WriteOutcome.Locked, 0), (result.Outcome, table.Steps.Count));
            Assert.Contains("'RebarX Settings' is protected", result.Detail);
        }

        // Excel would refuse it with the code of a busy one where another table stands there, or tear a list beside the table apart.
        [Fact]
        public void Nothing_is_touched_where_something_stands_to_the_right_and_the_user_is_told_what_helps()
        {
            var table = new Table { HasRoom = false };
            WriteResult result = Put(table);
            Assert.Equal((WriteOutcome.NoColumn, 0), (result.Outcome, table.Steps.Count));
            Assert.Equal("The column '" + Two[0].Header + "' has no room on the sheet 'RebarX Settings': something stands to the right of the table, or the sheet ends there. Make room, then try again.", result.Detail);
        }

        // "Busy" would wait, with every edit after it, for something that may never end.
        [Theory]
        [InlineData("add", "quiet add loud")]
        [InlineData("name", "quiet add name delete loud")]
        [InlineData("look", "quiet add name look delete loud")]
        public void A_column_that_Excel_refuses_goes_again_and_the_edit_does_not_wait(string step, string steps)
        {
            var table = new Table { Refuses = s => s == step ? new COMException("no", ExcelRefusals.EditMode) : null };
            WriteResult result = Put(table);
            Assert.Equal(WriteOutcome.NoColumn, result.Outcome);
            Assert.StartsWith("Excel did not add the column '" + Two[0].Header + "'", result.Detail);
            Assert.Equal((steps, "Own"), (string.Join(" ", table.Steps), string.Join(" ", table.Columns)));
        }

        // A code that does say busy, or that the workbook is closed, is the store's to tell; the values' own refusal too.
        [Theory]
        [InlineData("add", "Own", ExcelRefusals.Suspended)]
        [InlineData("look", "Own", ExcelRefusals.CallRejected)]
        [InlineData("write", null, ExcelRefusals.EditMode)]
        public void Any_other_refusal_is_the_stores_to_tell(string step, string columns, int code)
        {
            var table = new Table { Refuses = s => s == step ? new COMException("no", code) : null };
            Assert.Equal(code, Assert.Throws<COMException>(() => Put(table)).ErrorCode);
            Assert.Equal(columns ?? "Own " + string.Join(" ", Two.Select(c => c.Header)), string.Join(" ", table.Columns));
            Assert.Equal("loud", table.Steps.Last());
        }

        [Theory]
        [InlineData(1, 9, 5, 6, true)]
        [InlineData(5, 5, 4, 4, true)]
        [InlineData(8, 20, 4, 6, true)]
        [InlineData(9, 20, 4, 6, false)]
        [InlineData(1, 3, 4, 6, false)]
        [InlineData(5, 5, 1, 1, false)]
        public void A_table_stands_in_the_way_in_a_shared_row_to_the_right(int firstRow, int lastRow, int firstColumn, int lastColumn, bool isInTheWay)
        {
            Assert.Equal(isInTheWay, NewColumns.IsInTheWay(new SheetRange(4, 8, 2, 3), new SheetRange(firstRow, lastRow, firstColumn, lastColumn)));
        }
    }
}
