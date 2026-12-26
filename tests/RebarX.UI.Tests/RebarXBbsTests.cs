using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The "RebarX BBS" sheet and its stamp (plan #310, part R3, task 5), as the BBS page the owner answered draws them.
    /// Each set is planned and laid out through the platform on an empty workbook, so no Excel is needed. Each test's input
    /// stands beside it.
    /// </summary>
    public class RebarXBbsTests
    {
        private static readonly DateTimeOffset Pressed = new DateTimeOffset(2026, 12, 16, 11, 5, 30, TimeSpan.FromHours(2));

        [Fact]
        public void The_stamp_carries_the_title_the_versions_the_workbook_and_the_note()
        {
            ResultStamp stamp = Set().Stamp;

            Assert.Equal("RebarX results", stamp.Title);
            Assert.Equal(Pressed, stamp.Calculated);
            Assert.Equal(new RebarXModule().Identity.Version.ToString(), stamp.ModuleVersion);
            Assert.Equal(1, stamp.CalculationVersion);
            Assert.Equal(new[] { "table layout 1" }, stamp.OtherVersions);
            Assert.Equal("Piles.xlsx", stamp.WorkbookName);
            Assert.Equal("Written by RebarX and rewritten whole at each press. Edits here are lost.", stamp.Note);
            Assert.Empty(stamp.ModuleRows);
        }

        [Fact]
        public void The_one_sheet_holds_the_four_blocks_in_the_pages_order()
        {
            PileInput input = PileInput.Read(Example.Workbook());
            BbsSchedule bbs = BbsSchedule.Of(input);

            ResultSheet sheet = Assert.Single(RebarXBbs.Of(bbs, Pressed, "Piles.xlsx").Sheets);

            Assert.Equal("RebarX BBS", sheet.Name);
            Assert.True(sheet.ClearBlockingArrays);
            Assert.False(new ResultSheet("Other", sheet.Blocks).ClearBlockingArrays);
            Assert.Equal(new[] { "Summary", "Bar bending schedule", "Mass by bar size", "Mass by pile type" }, sheet.Blocks.Select(b => b.Title));
            Assert.Equal(BbsSummary.Lines(bbs), sheet.Blocks[0].Lines);
            Assert.Null(sheet.Blocks[0].Table);
            Assert.Equal(new[] { "Lengths and dimensions in mm; masses in kg. For shape 77, A is the outside diameter, B the pitch and C the turns." },
                         sheet.Blocks[1].Lines);
            Assert.Same(bbs.Table, sheet.Blocks[1].Table);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, sheet.Tables.Select(t => t.Name));
            Assert.Empty(sheet.Blocks[2].Lines);
            Assert.Empty(sheet.Blocks[3].Lines);
            Assert.Empty(sheet.DroppedTables);
            Assert.Equal(new object[] { ResultOrientation.Portrait, true, null },
                         new object[] { sheet.PageSetup.Orientation, sheet.PageSetup.FitToPageWidth, sheet.PageSetup.RepeatHeaderOf });
        }

        [Fact]
        public void The_mass_tables_are_those_of_the_same_bbs()
        {
            // Two piles share the mark A1: an Error of the platform's only, which the BBS of this input alone knows of, so
            // its totals read "Total written".
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.575));
            BbsSchedule bbs = BbsSchedule.Of(PileInput.Read(Example.Workbook(piles)));
            BbsMasses masses = BbsMasses.Of(bbs);

            ResultSheet sheet = RebarXBbs.Of(bbs, Pressed, "Piles.xlsx").Sheets[0];

            Assert.Equal(Show(masses.BySize), Show(sheet.Blocks[2].Table));
            Assert.Equal(Show(masses.ByType), Show(sheet.Blocks[3].Table));
            Assert.Equal("Total written", sheet.Blocks[2].Table.TotalRow[0].Text);
        }

        [Fact]
        public void A_type_left_out_still_writes_every_block_and_column()
        {
            // P1's diameter is 0 (V-01): the type is left out, and every table keeps its columns, the schedule with no rows.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 0, 75, 18000, 24));
            ResultSheet complete = Set().Sheets[0];

            ResultSheet sheet = Set(types).Sheets[0];

            Assert.Equal(complete.Blocks.Select(b => b.Title), sheet.Blocks.Select(b => b.Title));
            Assert.Equal(complete.Tables.Select(Headers), sheet.Tables.Select(Headers));
            Assert.Empty(sheet.Blocks[1].Table.Rows);
            Assert.Contains("P1 is not written: V-01.", sheet.Blocks[0].Lines);
            Assert.Equal("Total written", sheet.Blocks[3].Table.TotalRow[0].Text);
        }

        [Fact]
        public void The_set_plans_and_lays_out_on_a_workbook_without_it()
        {
            ResultSheetSet set = Set();
            ResultSheet sheet = set.Sheets[0];
            var empty = new WorkbookNames(new[] { "Sheet1" }, Array.Empty<WorkbookTable>(), Array.Empty<string>());

            ResultSheetPlan plan = ResultSheetPlanner.Plan(set.Stamp, sheet, empty, name => throw new InvalidOperationException(name));
            ResultSheetWrite write = ResultSheetWrite.Of(set.Stamp, sheet, plan);

            Assert.True(plan.CreatesSheet);
            Assert.False(plan.IsDiverted);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, write.Tables.Select(t => t.Name));
        }

        [Fact]
        public void A_bbs_of_a_schedule_alone_is_refused_and_a_null_too()
        {
            BbsSchedule alone = BbsSchedule.Of(BbsSchedule.Of(PileInput.Read(Example.Workbook())).Schedule);

            Assert.Equal("bbs", Assert.Throws<ArgumentException>(() => RebarXBbs.Of(alone, Pressed, "Piles.xlsx")).ParamName);
            Assert.Equal("bbs", Assert.Throws<ArgumentNullException>(() => RebarXBbs.Of(null, Pressed, "Piles.xlsx")).ParamName);
        }

        [Fact]
        public void A_blank_workbook_name_is_refused()
        {
            BbsSchedule bbs = BbsSchedule.Of(PileInput.Read(Example.Workbook()));

            Assert.Equal("workbookName", Assert.Throws<ArgumentException>(() => RebarXBbs.Of(bbs, Pressed, " ")).ParamName);
        }

        /// <summary>The set of the example workbook with the tables given in place of its own, pressed at <see cref="Pressed"/>.</summary>
        private static ResultSheetSet Set(params TableSnapshot[] instead) =>
            RebarXBbs.Of(BbsSchedule.Of(PileInput.Read(Example.Workbook(instead))), Pressed, "Piles.xlsx");

        private static string Headers(ResultTable table) => string.Join("|", table.Columns.Select(c => c.Header + ":" + c.Kind + ":" + c.NumberFormat));

        /// <summary>A table's name, headers, rows and total row as text, to compare two tables by value. Linear in its cells.</summary>
        private static string Show(ResultTable table)
        {
            IEnumerable<IReadOnlyList<CellValue>> rows = table.Rows.Concat(table.TotalRow == null ? Enumerable.Empty<IReadOnlyList<CellValue>>() : new[] { table.TotalRow });
            return table.Name + "\n" + Headers(table) + "\n" + string.Join("\n", rows.Select(r => string.Join("|", r.Select(c => c.ToString()))));
        }
    }
}
