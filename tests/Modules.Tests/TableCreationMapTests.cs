using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The host's map from <see cref="ExcelTableCreationResult"/> to <see cref="TableCreationResult"/> (#1220), the guard that
    /// keeps the host's creation statuses and the platform's from drifting apart.
    /// </summary>
    public class TableCreationMapTests
    {
        // A module's three tables, each (id, table name, sheet name), with the one column "Mark".
        private static readonly TableSchema A = Schema("a", "Mod_A", "Mod A");
        private static readonly TableSchema B = Schema("b", "Mod_B", "Mod B");
        private static readonly TableSchema C = Schema("c", "Mod_C", "Mod C");

        private static TableSchema Schema(string id, string name, string sheet) =>
            new TableSchema(id, name, new[] { "Mark" }, new[] { new ColumnSpec("Mark", ColumnType.Text, required: true) },
                            new TableSheetLayout(sheet));

        private static readonly WorkbookNames Empty = new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new string[0]);

        // B is present, on its own sheet.
        private static readonly WorkbookNames BPresent =
            new WorkbookNames(new[] { "Mod B" }, new[] { new WorkbookTable("Mod_B", "Mod B") }, new string[0]);

        private static Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> RowsFor(params string[] ids) =>
            ids.ToDictionary(id => id, id => (IReadOnlyList<IReadOnlyDictionary<string, CellValue>>)new[]
            {
                (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue> { { "Mark", CellValue.FromText(id + "1") } },
            });

        private static TableCreationPlan Plan(WorkbookNames workbook, params string[] rowsFor) =>
            TableCreationPlanner.Plan(new[] { A, B, C }, workbook, RowsFor(rowsFor));

        private static ExcelTableCreationResult Host(ExcelTableCreationStatus status, TableCreationPlan plan,
                                                     TableCreationBlock block = TableCreationBlock.None,
                                                     IReadOnlyList<string> created = null, Exception error = null,
                                                     IReadOnlyList<string> sheetsLeft = null, IReadOnlyList<string> listsLeftOut = null) =>
            new ExcelTableCreationResult(status, block, plan, created, error, sheetsLeft, listsLeftOut);

        [Fact]
        public void Every_host_status_maps()
        {
            TableCreationPlan plan = Plan(Empty);
            foreach (ExcelTableCreationStatus status in Enum.GetValues(typeof(ExcelTableCreationStatus)))
            {
                ExcelTableCreationResult host = status == ExcelTableCreationStatus.Blocked
                    ? Host(status, plan, TableCreationBlock.ProtectedView)
                    : Host(status, plan, error: status == ExcelTableCreationStatus.Failed ? new InvalidOperationException("x") : null);

                Assert.Equal(status.ToString(), TableCreationMap.From(host).Status.ToString());
            }
        }

        [Fact]
        public void An_unknown_host_status_is_refused()
        {
            ExcelTableCreationResult host = Host((ExcelTableCreationStatus)99, Plan(Empty));

            Assert.Throws<ArgumentOutOfRangeException>(() => TableCreationMap.From(host));
        }

        [Fact]
        public void Created_names_the_tables_created_and_present_in_the_plans_order()
        {
            TableCreationResult result = TableCreationMap.From(Host(ExcelTableCreationStatus.Created, Plan(BPresent),
                                                                    created: new[] { "Mod A", "Mod C" }));

            Assert.Equal(TableCreationStatus.Created, result.Status);
            Assert.Equal(TableCreationBlock.None, result.Block);
            Assert.Equal(new[] { "Mod_A", "Mod_C" }, result.CreatedTables);
            Assert.Equal(new[] { "Mod_B" }, result.PresentTables);
            Assert.Empty(result.RowsWritten);
            Assert.Empty(result.RowsNotWritten);
        }

        [Fact]
        public void Created_names_the_created_tables_that_got_rows()
        {
            TableCreationResult result = TableCreationMap.From(Host(ExcelTableCreationStatus.Created, Plan(Empty, "c", "a")));

            // In the order created, which is the schemas' order, not the order the rows were given in.
            Assert.Equal(new[] { "Mod_A", "Mod_C" }, result.RowsWritten);
            Assert.Equal(new[] { "Mod_A", "Mod_B", "Mod_C" }, result.CreatedTables);
        }

        [Fact]
        public void Created_with_nothing_missing_creates_nothing_and_names_every_table_present()
        {
            var all = new WorkbookNames(new[] { "Mod A", "Mod B", "Mod C" },
                                        new[] { new WorkbookTable("Mod_A", "Mod A"), new WorkbookTable("Mod_B", "Mod B"), new WorkbookTable("Mod_C", "Mod C") },
                                        new string[0]);

            TableCreationResult result = TableCreationMap.From(Host(ExcelTableCreationStatus.Created, Plan(all)));

            Assert.Empty(result.CreatedTables);
            Assert.Empty(result.RowsWritten);
            Assert.Equal(new[] { "Mod_A", "Mod_B", "Mod_C" }, result.PresentTables);
        }

        [Fact]
        public void A_present_table_given_rows_is_reported_as_rows_not_written()
        {
            TableCreationPlan plan = Plan(BPresent, "a", "b");

            TableCreationResult created = TableCreationMap.From(Host(ExcelTableCreationStatus.Created, plan));
            TableCreationResult blocked = TableCreationMap.From(Host(ExcelTableCreationStatus.Blocked, plan, TableCreationBlock.StructureProtected));
            TableCreationResult failed = TableCreationMap.From(Host(ExcelTableCreationStatus.Failed, plan, error: new InvalidOperationException("x")));

            foreach (TableCreationResult result in new[] { created, blocked, failed })
            {
                Assert.Equal(new[] { "Mod_B" }, result.RowsNotWritten);
                Assert.Equal(new[] { "Mod_B" }, result.PresentTables);
            }
            Assert.Equal(new[] { "Mod_A" }, created.RowsWritten);
        }

        [Fact]
        public void A_present_table_given_no_rows_is_present_and_not_listed_as_rows_not_written()
        {
            // B is present and given no rows: every ending that had a plan names it present, and none as rows not written.
            TableCreationPlan plan = Plan(BPresent, "a");

            TableCreationResult created = TableCreationMap.From(Host(ExcelTableCreationStatus.Created, plan));
            TableCreationResult blocked = TableCreationMap.From(Host(ExcelTableCreationStatus.Blocked, plan, TableCreationBlock.StructureProtected));
            TableCreationResult failed = TableCreationMap.From(Host(ExcelTableCreationStatus.Failed, plan, error: new InvalidOperationException("x")));

            foreach (TableCreationResult result in new[] { created, blocked, failed })
            {
                Assert.Equal(new[] { "Mod_B" }, result.PresentTables);
                Assert.Empty(result.RowsNotWritten);
            }
        }

        [Fact]
        public void Created_carries_the_choice_lists_left_out()
        {
            TableCreationResult result = TableCreationMap.From(Host(ExcelTableCreationStatus.Created, Plan(Empty),
                                                                    listsLeftOut: new[] { "Mod_A[Mark]" }));

            Assert.Equal(new[] { "Mod_A[Mark]" }, result.ChoiceListsLeftOut);
        }

        [Fact]
        public void Blocked_by_names_carries_the_sheets_and_names_taken()
        {
            var workbook = new WorkbookNames(new[] { "MOD A" }, new WorkbookTable[0], new[] { "mod_c" });
            TableCreationPlan plan = Plan(workbook);

            TableCreationResult result = TableCreationMap.From(Host(ExcelTableCreationStatus.Blocked, plan, TableCreationBlock.NamesTaken));

            Assert.Equal(TableCreationStatus.Blocked, result.Status);
            Assert.Equal(TableCreationBlock.NamesTaken, result.Block);
            Assert.Equal(new[] { "MOD A" }, result.SheetsTaken);
            Assert.Equal(new[] { "mod_c" }, result.NamesTaken);
            Assert.Empty(result.CreatedTables);
        }

        [Theory]
        [InlineData(TableCreationBlock.ProtectedView)]
        [InlineData(TableCreationBlock.SharedWorkbook)]
        [InlineData(TableCreationBlock.StructureProtected)]
        public void Blocked_by_each_other_reason_carries_no_names(TableCreationBlock block)
        {
            // The plan would also find names in the way, but only a block by names carries them.
            var workbook = new WorkbookNames(new[] { "Mod A" }, new WorkbookTable[0], new string[0]);

            TableCreationResult result = TableCreationMap.From(Host(ExcelTableCreationStatus.Blocked, Plan(workbook), block));

            Assert.Equal(block, result.Block);
            Assert.Empty(result.SheetsTaken);
            Assert.Empty(result.NamesTaken);
        }

        [Fact]
        public void Failed_carries_the_error_and_the_sheets_left()
        {
            var error = new InvalidOperationException("x");

            TableCreationResult result = TableCreationMap.From(Host(ExcelTableCreationStatus.Failed, Plan(Empty), error: error,
                                                                    sheetsLeft: new[] { "Mod B" }));

            Assert.Equal(TableCreationStatus.Failed, result.Status);
            Assert.Same(error, result.Error);
            Assert.Equal(new[] { "Mod B" }, result.SheetsLeft);
            Assert.Empty(result.CreatedTables);
        }

        // The log keeps our own InvalidOperationException's message, which names no path (ExcelTableSheet's two), and only
        // the type of any other exception, whose message may hold one.
        [Fact]
        public void The_log_text_keeps_our_own_message()
        {
            ExcelTableCreationResult host = Host(ExcelTableCreationStatus.Failed, Plan(Empty),
                                                 error: new InvalidOperationException("The sheet 'Mod A' could not be named."));

            Assert.Equal("InvalidOperationException: The sheet 'Mod A' could not be named.", host.ErrorForLog);
        }

        [Fact]
        public void The_log_text_of_any_other_exception_is_its_type_alone()
        {
            Assert.Equal("COMException",
                         Host(ExcelTableCreationStatus.Failed, Plan(Empty),
                              error: new System.Runtime.InteropServices.COMException(@"C:\Users\x\book.xlsx", -2146827284)).ErrorForLog);
            Assert.Equal("ObjectDisposedException",
                         Host(ExcelTableCreationStatus.Failed, Plan(Empty), error: new ObjectDisposedException(@"C:\x")).ErrorForLog);
            Assert.Null(Host(ExcelTableCreationStatus.Created, Plan(Empty)).ErrorForLog);
        }

        [Fact]
        public void From_refuses_null() =>
            Assert.Equal("result", Assert.Throws<ArgumentNullException>(() => TableCreationMap.From(null)).ParamName);
    }
}
