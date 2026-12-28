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
    /// The host's map from <see cref="ExcelResultWriteResult"/> to <see cref="ResultSheetsWrite"/> (#638 PR B), the guard
    /// that keeps the writer's statuses and the platform's from drifting apart.
    /// </summary>
    public class ResultSheetsMapTests
    {
        private const string Fingerprint = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        private const string SheetName = "RebarX BBS";

        private static readonly ResultStamp Stamp = new ResultStamp(
            "RebarX results", new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero), "0.1.0", 1, "Piles.xlsx",
            "Written by RebarX.", new[] { "table layout 1" });

        private static ResultSheet BbsSheet(params string[] dropped) =>
            new ResultSheet(SheetName, new[]
            {
                new ResultBlock("Bar bending schedule", null, new ResultTable(
                    "RebarX_BBS",
                    new[] { new ResultColumn("Member", ResultColumnKind.Text), new ResultColumn("Mass", ResultColumnKind.Number, "0.0") },
                    new IReadOnlyList<CellValue>[] { new[] { CellValue.FromText("P1"), CellValue.FromNumber(10.5) } })),
            }, droppedTables: dropped);

        // The sheet as an earlier write left it, with its stamp, its table, and the tables named, under it.
        private static ExistingSheet Written(ResultSheet sheet, params string[] alsoOnIt)
        {
            ResultSheetLayout layout = ResultSheetLayout.Of(Stamp, sheet);
            var tables = new List<ExistingTable>();
            for (int i = 0; i < sheet.Blocks.Count; i++)
            {
                ResultTable table = sheet.Blocks[i].Table;
                if (table != null)
                    tables.Add(new ExistingTable(table.Name, layout.Blocks[i].HeaderRow, 1, table.Columns.Select(c => c.Header).ToList(),
                                                 layout.Blocks[i].LastRow));
            }
            int row = layout.LastRow;
            foreach (string name in alsoOnIt)
            {
                tables.Add(new ExistingTable(name, row + 2, 1, new[] { "Member", "Mass" }, row + 4));
                row += 4;
            }
            // The stamp's results end under the last of them, so the tables named are the module's too.
            string[,] cells = Stamp.Cells(Fingerprint, Fingerprint, row);
            var value2 = (object[,])Array.CreateInstance(typeof(object), new[] { ResultStampRead.Rows, 3 }, new[] { 1, 1 });
            for (int r = 0; r < ResultStampRead.Rows; r++)
                for (int c = 0; c < 3; c++) value2[r + 1, c + 1] = cells[r, c];
            return new ExistingSheet(sheet.Name, value2, tables, row);
        }

        private static ResultSheetPlan Plan(ResultSheet sheet, params ExistingSheet[] existing)
        {
            var names = new WorkbookNames(existing.Select(e => e.Name).ToList(),
                                          existing.SelectMany(e => e.Tables.Select(t => new WorkbookTable(t.Name, e.Name))).ToList(),
                                          new string[0]);
            return ResultSheetPlanner.Plan(Stamp, sheet, names, n => existing.Single(e => e.Name == n));
        }

        private static ResultSheetPlan Adding() => Plan(BbsSheet());

        private static ResultSheetPlan InPlace() => Plan(BbsSheet("RebarX_Old"), Written(BbsSheet(), "RebarX_Old"));

        private static ResultSheetPlan RefusedPlan() =>
            Plan(BbsSheet(), new ExistingSheet("Notes", null, new[] { new ExistingTable("RebarX_BBS", 1, 1, new[] { "A", "B" }, 3) }, 3));

        private static ExcelResultSheetWritten Sheet(string name, Exception pageSetupError = null, bool created = true, bool isDiverted = false) =>
            new ExcelResultSheetWritten(name, created, isDiverted, Fingerprint, new[] { "RebarX_Old" }, new[] { "RebarX_BBS" }, pageSetupError);

        private static readonly Func<string, bool> There = name => true;

        private static ExcelResultWriteResult Example(ExcelResultWriteStatus status)
        {
            switch (status)
            {
                case ExcelResultWriteStatus.Written: return new ExcelResultWriteResult(status, new[] { Sheet("A") });
                case ExcelResultWriteStatus.Refused: return new ExcelResultWriteResult(status, sheetName: SheetName, plan: RefusedPlan());
                case ExcelResultWriteStatus.HeaderRowHidden: return new ExcelResultWriteResult(status, sheetName: SheetName, tables: new[] { "RebarX_BBS" });
                case ExcelResultWriteStatus.Failed:
                    return new ExcelResultWriteResult(status, sheetName: SheetName, plan: Adding(), error: new InvalidOperationException("x"));
                default: return new ExcelResultWriteResult(status, sheetName: SheetName);
            }
        }

        [Fact]
        public void Every_writer_status_maps_to_the_platform_ending_it_names()
        {
            var expected = new Dictionary<ExcelResultWriteStatus, (ResultSheetsWriteStatus, ResultSheetsBlock)>
            {
                { ExcelResultWriteStatus.Written, (ResultSheetsWriteStatus.Written, ResultSheetsBlock.None) },
                { ExcelResultWriteStatus.Refused, (ResultSheetsWriteStatus.Refused, ResultSheetsBlock.None) },
                { ExcelResultWriteStatus.StructureProtected, (ResultSheetsWriteStatus.Blocked, ResultSheetsBlock.StructureProtected) },
                { ExcelResultWriteStatus.SheetProtected, (ResultSheetsWriteStatus.Blocked, ResultSheetsBlock.SheetProtected) },
                { ExcelResultWriteStatus.RowsDoNotFit, (ResultSheetsWriteStatus.Blocked, ResultSheetsBlock.RowsDoNotFit) },
                { ExcelResultWriteStatus.HeaderRowHidden, (ResultSheetsWriteStatus.Blocked, ResultSheetsBlock.HeaderRowHidden) },
                { ExcelResultWriteStatus.Failed, (ResultSheetsWriteStatus.Failed, ResultSheetsBlock.None) },
            };

            // A status added to the writer fails here until the map and this table say what it becomes.
            foreach (ExcelResultWriteStatus status in Enum.GetValues(typeof(ExcelResultWriteStatus)))
            {
                Assert.True(expected.ContainsKey(status), "No platform ending for " + status);
                ResultSheetsWrite mapped = ResultSheetsMap.From(Example(status), There);
                Assert.Equal(expected[status], (mapped.Status, mapped.Block));
                Assert.Equal(status == ExcelResultWriteStatus.Written ? null : SheetName, mapped.SheetName);
            }
        }

        [Fact]
        public void Written_keeps_each_sheet_and_turns_the_page_setup_error_into_whether_it_applied()
        {
            var result = new ExcelResultWriteResult(ExcelResultWriteStatus.Written,
                                                    new[] { Sheet("A"), Sheet("B", new InvalidOperationException("no printer"), created: false, isDiverted: true) });

            ResultSheetsWrite mapped = ResultSheetsMap.From(result, There);

            Assert.Equal(new[] { "A", "B" }, mapped.Sheets.Select(s => s.SheetName));
            Assert.Equal(new[] { true, false }, mapped.Sheets.Select(s => s.PageSetupApplied));
            // Each sheet's own Created and IsDiverted come through, not one value for all.
            Assert.Equal(new[] { true, false }, mapped.Sheets.Select(s => s.Created));
            Assert.Equal(new[] { false, true }, mapped.Sheets.Select(s => s.IsDiverted));
            WrittenResultSheet a = mapped.Sheets[0];
            Assert.True(a.Created);
            Assert.False(a.IsDiverted);
            Assert.Equal(Fingerprint, a.OutputFingerprint);
            Assert.Equal(new[] { "RebarX_Old" }, a.DroppedTables);
            Assert.Equal(new[] { "RebarX_BBS" }, a.ChangedTables);
        }

        [Fact]
        public void Refused_carries_the_plans_refusal()
        {
            ResultSheetPlan plan = RefusedPlan();
            Assert.NotNull(plan.Refusal);

            ResultSheetsWrite mapped = ResultSheetsMap.From(
                new ExcelResultWriteResult(ExcelResultWriteStatus.Refused, sheetName: SheetName, plan: plan), There);

            Assert.Same(plan.Refusal, mapped.Refusal);
        }

        [Fact]
        public void A_hidden_header_row_names_its_tables()
        {
            ResultSheetsWrite mapped = ResultSheetsMap.From(Example(ExcelResultWriteStatus.HeaderRowHidden), There);

            Assert.Equal(new[] { "RebarX_BBS" }, mapped.Tables);
        }

        /// <summary>Only a printed rewrite still present can be cut off.</summary>
        [Theory]
        [InlineData(false, true, "Form")]
        [InlineData(false, false, null)]
        [InlineData(true, true, null)]
        [InlineData(true, false, null)]
        public void Printed_failure_keeps_the_error_and_distinguishes_cleanup_from_rewriting(bool rewrite, bool present, string left)
        {
            var error = new InvalidOperationException("Write failed.");
            var result = new ExcelResultWriteResult(ExcelResultWriteStatus.Failed, new[] { Sheet("A") }, "Form",
                error: error, leftSheet: left, printedRewrite: rewrite);

            ResultSheetsWrite mapped = ResultSheetsMap.From(result, name =>
            {
                Assert.True(rewrite);
                Assert.Equal("Form", name);
                return present;
            });

            Assert.Equal(ResultSheetsWriteStatus.Failed, mapped.Status);
            Assert.Equal("Form", mapped.SheetName);
            Assert.Equal(rewrite && present ? "Form" : null, mapped.CutOffSheet);
            Assert.Equal(left, mapped.LeftSheet);
            Assert.Empty(mapped.PossiblyDroppedTables);
            Assert.Same(error, mapped.Error);
            Assert.Equal("A", Assert.Single(mapped.Sheets).SheetName);
        }

        [Fact]
        public void A_failure_in_place_is_cut_off_with_the_tables_it_may_have_lost()
        {
            ResultSheetPlan plan = InPlace();
            Assert.False(plan.CreatesSheet);
            Assert.Equal(new[] { "RebarX_Old" }, plan.DroppedTables);
            var error = new InvalidOperationException("Excel refused the insert.");
            var asked = new List<string>();

            ResultSheetsWrite mapped = ResultSheetsMap.From(
                new ExcelResultWriteResult(ExcelResultWriteStatus.Failed, new[] { Sheet("A") }, SheetName, plan, error: error),
                name => { asked.Add(name); return true; });

            Assert.Equal(new[] { SheetName }, asked);
            Assert.Equal(ResultSheetsWriteStatus.Failed, mapped.Status);
            Assert.Equal(SheetName, mapped.SheetName);
            Assert.Equal(SheetName, mapped.CutOffSheet);
            Assert.Equal(new[] { "RebarX_Old" }, mapped.PossiblyDroppedTables);
            Assert.Equal(new[] { "A" }, mapped.Sheets.Select(s => s.SheetName));
            Assert.Same(error, mapped.Error);
            Assert.Null(mapped.LeftSheet);
        }

        [Fact]
        public void A_failure_on_an_in_place_sheet_already_gone_names_nothing_cut_off()
        {
            // Open throws when the plan's sheet is no longer in the workbook (#642 quality S1).
            ResultSheetsWrite mapped = ResultSheetsMap.From(
                new ExcelResultWriteResult(ExcelResultWriteStatus.Failed, sheetName: SheetName, plan: InPlace(), error: new InvalidOperationException("x")),
                name => false);

            Assert.Equal(ResultSheetsWriteStatus.Failed, mapped.Status);
            Assert.Null(mapped.CutOffSheet);
            Assert.Empty(mapped.PossiblyDroppedTables);
        }

        [Fact]
        public void A_failure_on_a_sheet_added_never_asks_whether_it_is_there_and_names_the_sheet_left()
        {
            var asked = new List<string>();
            ResultSheetsWrite mapped = ResultSheetsMap.From(
                new ExcelResultWriteResult(ExcelResultWriteStatus.Failed, sheetName: SheetName, plan: Adding(), error: new InvalidOperationException("x"),
                                           leftSheet: SheetName),
                name => { asked.Add(name); return true; });

            Assert.Empty(asked);
            Assert.Null(mapped.CutOffSheet);
            Assert.Equal(SheetName, mapped.LeftSheet);
        }

        [Fact]
        public void A_status_outside_the_enum_and_missing_arguments_throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ResultSheetsMap.From(new ExcelResultWriteResult((ExcelResultWriteStatus)99), There));
            Assert.Throws<ArgumentNullException>(() => ResultSheetsMap.From(null, There));
            Assert.Throws<ArgumentNullException>(() => ResultSheetsMap.From(Example(ExcelResultWriteStatus.Written), null));
        }
    }
}
