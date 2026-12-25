using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Bbs;

namespace Platform.Tests.Editing
{
    public class ResultSheetPlanTests
    {
        private static readonly KeyValuePair<string, string> Tolerance = new KeyValuePair<string, string>("Matching tolerance", "5 mm");

        private static (ResultSheetPlan Plan, List<string> Asked) PlanWith(ResultStamp stamp, ResultSheet sheet, ResultSheetAgreements agreed,
                                                                            ExistingSheet[] existing)
        {
            Dictionary<string, ExistingSheet> byName = existing.ToDictionary(e => e.Name, StringComparer.Ordinal);
            var asked = new List<string>();
            ResultSheetPlan plan = ResultSheetPlanner.Plan(stamp, sheet, Workbook(existing), name =>
            {
                asked.Add(name);
                return byName[name];
            }, agreed, Sha256Hasher.Instance);
            return (plan, asked);
        }

        private static (ResultSheetPlan Plan, List<string> Asked) PlanWith(ResultStamp stamp, ResultSheet sheet, params ExistingSheet[] existing)
            => PlanWith(stamp, sheet, ResultSheetAgreements.None, existing);

        private static (ResultSheetPlan Plan, List<string> Asked) PlanWith(ResultSheet sheet, params ExistingSheet[] existing)
            => PlanWith(Stamp(), sheet, existing);

        // The same once the user agreed to what <paramref name="agreed"/> names.
        private static (ResultSheetPlan Plan, List<string> Asked) PlanWith(ResultSheet sheet, ResultSheetAgreements agreed,
                                                                            params ExistingSheet[] existing)
            => PlanWith(Stamp(), sheet, agreed, existing);

        // The same once the user agreed to R-04's "Rewrite result sheets".
        private static (ResultSheetPlan Plan, List<string> Asked) Agreed(ResultSheet sheet, params ExistingSheet[] existing)
            => PlanWith(Stamp(), sheet, ResultSheetAgreements.RewriteUnreadableStamp, existing);

        private static string[] Kept(ResultSheetPlan plan) => plan.KeptTables.Select(t => t.Name).ToArray();

        // What an argument check says when the call is made; it ends with the parameter's name.
        private static string Said(string paramName, Func<object> call) =>
            Assert.Throws<ArgumentException>(paramName, call).Message;

        private static WorkbookNames Sheets(params string[] names) =>
            new WorkbookNames(names, new WorkbookTable[0], new string[0]);

        private static (string Name, string SheetName)[] TablePairs(ResultSheetRefusal refusal) =>
            refusal.Tables.Select(t => (t.Name, t.SheetName)).ToArray();

        private static string[] Places(ResultSheetLayout layout) =>
            layout.Blocks.Select(b => $"title {b.TitleRow}, lines {b.LineCount}, header {b.HeaderRow}, body {b.BodyRowCount}, total {b.TotalRow}, last {b.LastRow}")
                  .ToArray();

        // The plan refuses <paramref name="tables"/>, which the user moved: nothing is deleted, changed, kept or cleared.
        private static void RefusedMoved(ResultSheetPlan plan, params string[] tables)
        {
            Assert.NotNull(plan.Refusal);
            Assert.Equal(ResultSheetRefusalKind.TablesMoved, plan.Refusal.Kind);
            Assert.Equal("RebarX BBS", plan.Refusal.SheetName);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.Equal(tables.Select(t => (t, "RebarX BBS")).ToArray(), TablePairs(plan.Refusal));
            Assert.Empty(plan.Refusal.Names);
            Assert.Null(plan.OldStamp);
            Assert.Empty(plan.RowChanges);
            Assert.Empty(plan.TablesToDelete);
            Assert.Empty(plan.KeptTables);
            Assert.Empty(plan.ClearRanges);
            Assert.Empty(plan.DroppedTables);
            Assert.False(plan.CreatesSheet);
        }

        // The sheet as the module wrote it, with the table named <paramref name="name"/> where the user left it instead:
        // its header on row <paramref name="headerRow"/> and its last row <paramref name="lastRow"/>, from column
        // <paramref name="firstColumn"/> and with <paramref name="headers"/>.
        private static ExistingSheet Moved(ExistingSheet written, string name, int headerRow, int lastRow, int firstColumn = 1,
                                           IReadOnlyList<string> headers = null) =>
            new ExistingSheet(written.Name, written.StampValue2,
                              written.Tables.Select(t => t.Name != name ? t
                                  : new ExistingTable(t.Name, headerRow, firstColumn, headers ?? t.Headers, lastRow, t.ShowsTotalRow)).ToList(),
                              Math.Max(written.LastUsedRow, lastRow));

        // The same, with every table from the one named <paramref name="from"/> on <paramref name="rows"/> lower.
        private static ExistingSheet Shifted(ExistingSheet written, string from, int rows)
        {
            bool reached = false;
            return new ExistingSheet(written.Name, written.StampValue2, written.Tables.Select(t =>
            {
                reached |= t.Name == from;
                return reached ? new ExistingTable(t.Name, t.HeaderRow + rows, t.FirstColumn, t.Headers, t.LastRow + rows, t.ShowsTotalRow) : t;
            }).ToList(), written.LastUsedRow);
        }

        // The same sheet with the total row of the table named <paramref name="name"/> off.
        private static ExistingSheet NoTotal(ExistingSheet written, string name) =>
            new ExistingSheet(written.Name, written.StampValue2,
                              written.Tables.Select(t => t.Name != name ? t : new ExistingTable(t.Name, t.HeaderRow, t.FirstColumn, t.Headers, t.LastRow)).ToList(),
                              written.LastUsedRow);

        // The same sheet under another stamp.
        private static ExistingSheet Stamped(ExistingSheet sheet, object[,] stampValue2) =>
            new ExistingSheet(sheet.Name, stampValue2, sheet.Tables, sheet.LastUsedRow);

        [Fact]
        public void The_BBS_sheet_lays_out_as_its_page_draws_it()
        {
            ResultSheetLayout layout = ResultSheetLayout.Of(Stamp(), BbsSheet(summaryLines: 2, scheduleRows: 10, bySize: 2, byType: 3));

            Assert.Equal(8, layout.StampLastRow);
            Assert.Equal(new[]
            {
                "title 10, lines 2, header 0, body 0, total 0, last 12",
                "title 14, lines 1, header 16, body 10, total 0, last 26",
                "title 28, lines 0, header 29, body 2, total 32, last 32",
                "title 34, lines 0, header 35, body 3, total 39, last 39",
            }, Places(layout));
            Assert.Equal(39, layout.LastRow);
            Assert.Equal(3, layout.ColumnCount);
        }

        [Fact]
        public void An_empty_table_keeps_one_row_and_the_module_s_stamp_rows_push_the_blocks_down()
        {
            ResultSheetLayout layout = ResultSheetLayout.Of(Stamp(Tolerance, Tolerance), BbsSheet(summaryLines: 0, scheduleRows: 0, bySize: 0, byType: 1));

            Assert.Equal(10, layout.StampLastRow);
            Assert.Equal(new[]
            {
                "title 12, lines 0, header 0, body 0, total 0, last 12",
                "title 14, lines 1, header 16, body 1, total 0, last 17",
                "title 19, lines 0, header 20, body 1, total 22, last 22",
                "title 24, lines 0, header 25, body 1, total 27, last 27",
            }, Places(layout));
        }

        [Fact]
        public void The_widest_part_sets_the_columns()
        {
            var wide = new ResultTable("RebarX_Wide", Enumerable.Range(1, 5).Select(i => new ResultColumn("C" + i, ResultColumnKind.Number)).ToList(),
                                       new IReadOnlyList<CellValue>[0]);
            ResultSheet sheet = new ResultSheet("RebarX BBS", new[] { new ResultBlock("Wide", null, wide) });
            Assert.Equal(5, ResultSheetLayout.Of(Stamp(), sheet).ColumnCount);
        }

        [Fact]
        public void Results_that_do_not_fit_on_one_sheet_are_refused()
        {
            // The stamp's 8 rows and a blank; the lines from row 11; a blank, then the table's title, header and one empty row.
            ResultSheet Lines(int count) => new ResultSheet("RebarX BBS", new[]
            {
                new ResultBlock("Summary", Enumerable.Repeat("x", count).ToList()),
                new ResultBlock("Schedule", null, Bbs.Table("RebarX_BBS", 0)),
            });

            Assert.Equal(1048576, ResultSheetLayout.Of(Stamp(), Lines(1048562)).LastRow);
            Assert.Throws<ArgumentException>(() => ResultSheetLayout.Of(Stamp(), Lines(1048563)));
            Assert.Throws<ArgumentNullException>(() => ResultSheetLayout.Of(Stamp(), null));
            Assert.Throws<ArgumentNullException>(() => ResultSheetLayout.Of(null, BbsSheet()));
        }

        [Fact]
        public void A_free_name_is_added_without_reading_any_sheet()
        {
            var asked = new List<string>();
            ResultSheetPlan plan = ResultSheetPlanner.Plan(Stamp(), BbsSheet(), Sheets("Piles", "Settings"), name =>
            {
                asked.Add(name);
                throw new InvalidOperationException();
            });

            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.True(plan.CreatesSheet);
            Assert.False(plan.IsDiverted);
            Assert.Null(plan.OldStamp);
            Assert.Null(plan.Refusal);
            Assert.Empty(plan.RowChanges);
            Assert.Empty(plan.KeptTables);
            Assert.Empty(plan.TablesToDelete);
            Assert.Empty(plan.ChangedTables);
            Assert.Empty(plan.DroppedTables);
            Assert.Empty(plan.ClearRanges);
            Assert.Equal(39, plan.Layout.LastRow);
            Assert.Empty(asked);
        }

        [Fact]
        public void A_user_s_sheet_is_never_touched_and_the_results_go_to_the_next_free_name()
        {
            var (plan, asked) = PlanWith(BbsSheet(), Users("RebarX BBS"));

            Assert.Equal("RebarX BBS (2)", plan.SheetName);
            Assert.True(plan.CreatesSheet);
            Assert.True(plan.IsDiverted);
            Assert.Empty(plan.RowChanges);
            Assert.Equal(new[] { "RebarX BBS" }, asked);
        }

        [Fact]
        public void The_next_name_that_is_the_module_s_is_rewritten_under_Excel_s_own_spelling()
        {
            var (plan, asked) = PlanWith(BbsSheet(), Users("rebarx BBS"), Written(BbsSheet(), name: "rebarx bbs (2)"));

            Assert.Equal("rebarx bbs (2)", plan.SheetName);
            Assert.False(plan.CreatesSheet);
            Assert.True(plan.IsDiverted);
            Assert.NotNull(plan.OldStamp);
            Assert.Empty(plan.RowChanges);
            Assert.Equal(3, plan.KeptTables.Count);
            Assert.Equal(new[] { "rebarx bbs (2)" }, asked);
        }

        [Fact]
        public void Names_are_tried_in_turn_and_a_long_name_is_cut_so_its_number_fits_31_characters()
        {
            string name = "RebarX BBS " + new string('x', 20);
            Assert.Equal(31, name.Length);
            ExistingSheet[] taken = new[] { Users(name) }
                .Concat(Enumerable.Range(2, 8).Select(n => Users(name.Substring(0, 27) + " (" + n + ")")))
                .ToArray();

            var (plan, asked) = PlanWith(BbsSheet(name: name), taken);

            Assert.Equal(name.Substring(0, 26) + " (10)", plan.SheetName);
            Assert.Equal(31, plan.SheetName.Length);
            Assert.True(plan.CreatesSheet);
            Assert.Equal(taken.Select(t => t.Name), asked);
        }

        [Fact]
        public void A_surrogate_pair_is_never_cut_in_half()
        {
            string split = new string('a', 26) + "\U0001F600" + "bc";
            Assert.Equal(new string('a', 26) + " (2)", PlanWith(BbsSheet(name: split), Users(split)).Plan.SheetName);

            string whole = new string('a', 25) + "\U0001F600" + "bcd";
            Assert.Equal(new string('a', 25) + "\U0001F600" + " (2)", PlanWith(BbsSheet(name: whole), Users(whole)).Plan.SheetName);
        }

        [Fact]
        public void When_every_name_to_1000_is_another_s_the_plan_is_refused()
        {
            ExistingSheet[] taken = new[] { Users("RebarX BBS") }
                .Concat(Enumerable.Range(2, ResultSheetPlanner.LastNumber - 1).Select(n => Users("RebarX BBS (" + n + ")")))
                .ToArray();
            ResultSheetPlan refused = PlanWith(BbsSheet(), taken).Plan;
            Assert.NotNull(refused.Refusal);
            Assert.Equal(ResultSheetRefusalKind.NoFreeName, refused.Refusal.Kind);
            Assert.Null(refused.Refusal.SheetName);
            Assert.Empty(refused.Refusal.Tables);
            Assert.Empty(refused.Refusal.Names);
            Assert.Equal("RebarX BBS", refused.SheetName);
            Assert.False(refused.CreatesSheet);
            Assert.False(refused.IsDiverted);
            Assert.Null(refused.OldStamp);

            ExistingSheet[] allButLast = taken.Take(taken.Length - 1).ToArray();
            Assert.Equal("RebarX BBS (1000)", PlanWith(BbsSheet(), allButLast).Plan.SheetName);
        }

        [Fact]
        public void The_host_s_answers_are_checked()
        {
            Assert.Throws<ArgumentNullException>(() => ResultSheetPlanner.Plan(Stamp(), null, Sheets(), n => null));
            Assert.Throws<ArgumentNullException>(() => ResultSheetPlanner.Plan(null, BbsSheet(), Sheets(), n => null));
            Assert.Throws<ArgumentNullException>(() => ResultSheetPlanner.Plan(Stamp(), BbsSheet(), null, n => null));
            Assert.Throws<ArgumentNullException>(() => ResultSheetPlanner.Plan(Stamp(), BbsSheet(), Sheets(), null));
            Assert.Throws<InvalidOperationException>(() => ResultSheetPlanner.Plan(Stamp(), BbsSheet(), Sheets("RebarX BBS"), n => null));
            Assert.Throws<InvalidOperationException>(() => ResultSheetPlanner.Plan(Stamp(), BbsSheet(), Sheets("RebarX BBS"), n => Users("Piles")));
            Assert.Throws<ArgumentException>(() => ResultSheetPlanner.Plan(Stamp(), BbsSheet(), Sheets("Piles", null), n => null));
            Assert.Equal("RebarX BBS", ResultSheetPlanner.Plan(Stamp(), BbsSheet(), Sheets("Piles", "piles"), n => null).SheetName);

            Assert.Throws<ArgumentException>(() => new ExistingSheet("RebarX BBS", null,
                new[] { new ExistingTable("RebarX_BBS", 15, 1, Headers, 25), new ExistingTable("rebarx_bbs", 30, 1, Headers, 35) }, 35));
            Assert.Throws<ArgumentException>(() => new ExistingSheet("RebarX BBS", null, new ExistingTable[] { null }, 35));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingSheet("RebarX BBS", null, new ExistingTable[0], -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingTable("RebarX_BBS", 15, 1, Headers, 14));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingTable("RebarX_BBS", 0, 1, Headers, 14));
            Assert.Throws<ArgumentOutOfRangeException>("firstColumn", () => new ExistingTable("RebarX_BBS", 15, 0, Headers, 25));
            Assert.Throws<ArgumentOutOfRangeException>("headers", () => new ExistingTable("RebarX_BBS", 15, 16384, Headers, 25));
            Assert.Throws<ArgumentOutOfRangeException>("headers", () => new ExistingTable("RebarX_BBS", 1, 1, Enumerable.Repeat("C", 16385).ToArray(), 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingTable("RebarX_BBS", 15, 1, Headers, 1048577));
            Assert.Throws<ArgumentException>(() => new ExistingTable(" ", 15, 1, Headers, 25));
            Assert.Equal(1048576, new ExistingTable("RebarX_BBS", 15, 16383, Headers, 1048576).LastRow);
            Assert.Throws<ArgumentException>(() => new ExistingSheet(" ", null, new ExistingTable[0], 35));
            Assert.Throws<ArgumentException>(() => new ExistingSheet("RebarX BBS", null, null, 35));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingSheet("RebarX BBS", null, new ExistingTable[0], 1048577));
            Assert.Equal(1048576, new ExistingSheet("RebarX BBS", null, new ExistingTable[0], 1048576).LastUsedRow);

            // A table has headers: at least one, and none missing.
            Assert.Throws<ArgumentException>("headers", () => new ExistingTable("RebarX_BBS", 15, 1, null, 25));
            Assert.Throws<ArgumentException>("headers", () => new ExistingTable("RebarX_BBS", 15, 1, new[] { "Member", null }, 25));
            Assert.StartsWith("A table has at least one header.", Said("headers", () => new ExistingTable("RebarX_BBS", 15, 1, new string[0], 25)));
            ExistingTable existing = new ExistingTable("RebarX_BBS", 15, 1, Headers, 25);
            Assert.Equal(new[] { "Member", "Mass" }, existing.Headers);
            Assert.Equal(2, existing.ColumnCount);
        }

        [Fact]
        public void Former_names_and_dropped_tables_are_checked()
        {
            Assert.Empty(Table("RebarX_T", 1).FormerNames);
            Assert.Equal(new[] { "RebarX_Schedule" }, Table("RebarX_T", 1, formerNames: new[] { "RebarX_Schedule" }).FormerNames);

            // A former name is a table name, and repeats neither the table's name nor another former name.
            Assert.Throws<ArgumentException>("formerNames", () => Table("RebarX_T", 1, formerNames: new[] { " " }));
            Assert.Throws<ArgumentException>("formerNames", () => Table("RebarX_T", 1, formerNames: new[] { "RebarX Schedule" }));
            Assert.Throws<ArgumentException>("formerNames", () => Table("RebarX_T", 1, formerNames: new string[] { null }));
            Assert.StartsWith("A former name repeats a name of the table.", Said("formerNames", () => Table("RebarX_T", 1, formerNames: new[] { "REBARX_T" })));
            Assert.StartsWith("A former name repeats a name of the table.", Said("formerNames", () => Table("RebarX_T", 1, formerNames: new[] { "RebarX_Old", "rebarx_old" })));

            Assert.Empty(BbsSheet().DroppedTables);
            Assert.Equal(new[] { "RebarX_MassBySize" }, Without(BbsSheet(), "RebarX_MassBySize").DroppedTables);

            // A dropped name is a table name, and is no name the sheet's tables have now or had.
            Assert.Throws<ArgumentException>("droppedTables", () => BbsSheet(droppedTables: new[] { " " }));
            Assert.Throws<ArgumentException>("droppedTables", () => BbsSheet(droppedTables: new string[] { null }));
            Assert.Throws<ArgumentException>("droppedTables", () => BbsSheet(droppedTables: new[] { "RebarX_Old", "REBARX_OLD" }));
            Assert.StartsWith("The dropped table 'rebarx_bbs' repeats a name of the sheet's tables.",
                              Said("droppedTables", () => BbsSheet(droppedTables: new[] { "rebarx_bbs" })));
            Assert.StartsWith("The dropped table 'RebarX_Schedule' repeats a name of the sheet's tables.",
                              Said("droppedTables", () => new ResultSheet("RebarX BBS", Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Schedule").Blocks,
                                                                         droppedTables: new[] { "RebarX_Schedule" })));

            // No two of the sheet's tables, their former names and its dropped tables share a name, ignoring case: the
            // former name is the one reported, under its own spelling.
            Assert.StartsWith("The name 'rebarx_massbysize' is used twice among the sheet's tables and their former names.",
                              Said("blocks", () => Formerly(BbsSheet(), "RebarX_BBS", "rebarx_massbysize")));
            Assert.StartsWith("The name 'RebarX_BBS' is used twice among the sheet's tables and their former names.",
                              Said("blocks", () => Formerly(BbsSheet(), "RebarX_MassByType", "RebarX_BBS")));
            Assert.StartsWith("The name 'REBARX_OLD' is used twice among the sheet's tables and their former names.",
                              Said("blocks", () => Formerly(Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Old"), "RebarX_MassBySize", "REBARX_OLD")));

            // The header to repeat is still a table's own name: a former or a dropped one does not count.
            Assert.StartsWith("The header to repeat belongs to none of the sheet's tables.",
                              Said("pageSetup", () => new ResultSheet("RebarX BBS", Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Schedule").Blocks,
                                                                      new ResultPageSetup(repeatHeaderOf: "RebarX_Schedule"))));
            Assert.StartsWith("The header to repeat belongs to none of the sheet's tables.",
                              Said("pageSetup", () => new ResultSheet("RebarX BBS", BbsSheet().Blocks, new ResultPageSetup(repeatHeaderOf: "RebarX_Old"),
                                                                      new[] { "RebarX_Old" })));
        }

        [Fact]
        public void A_sheet_range_is_its_first_and_last_rows_and_columns()
        {
            SheetRange range = new SheetRange(7, 14, 1, 3);
            Assert.Equal(7, range.FirstRow);
            Assert.Equal(14, range.LastRow);
            Assert.Equal(1, range.FirstColumn);
            Assert.Equal(3, range.LastColumn);
            Assert.Equal("rows 7-14, columns 1-3", range.ToString());
            Assert.Equal("rows 1048576-1048576, columns 16384-16384", new SheetRange(1048576, 1048576, 16384, 16384).ToString());

            Assert.Equal(new SheetRange(7, 14, 1, 3), range);
            Assert.True(range.Equals((object)new SheetRange(7, 14, 1, 3)));
            Assert.Equal(range.GetHashCode(), new SheetRange(7, 14, 1, 3).GetHashCode());
            Assert.NotEqual(new SheetRange(8, 14, 1, 3), range);
            Assert.NotEqual(new SheetRange(7, 15, 1, 3), range);
            Assert.NotEqual(new SheetRange(7, 14, 2, 3), range);
            Assert.NotEqual(new SheetRange(7, 14, 1, 4), range);
            Assert.False(range.Equals("rows 7-14, columns 1-3"));
            Assert.False(range.Equals((object)null));

            Assert.Throws<ArgumentOutOfRangeException>("firstRow", () => new SheetRange(0, 14, 1, 3));
            Assert.Throws<ArgumentOutOfRangeException>("lastRow", () => new SheetRange(7, 6, 1, 3));
            Assert.Throws<ArgumentOutOfRangeException>("lastRow", () => new SheetRange(7, 1048577, 1, 3));
            Assert.Throws<ArgumentOutOfRangeException>("firstColumn", () => new SheetRange(7, 14, 0, 3));
            Assert.Throws<ArgumentOutOfRangeException>("lastColumn", () => new SheetRange(7, 14, 3, 1));
            Assert.Throws<ArgumentOutOfRangeException>("lastColumn", () => new SheetRange(7, 14, 1, 16385));
        }

        [Fact]
        public void The_cells_no_kept_table_covers_at_its_new_place_are_cleared_after_the_row_changes()
        {
            // The same shape: the stamp's last row and each gap, across all three columns; beside the tables, two columns
            // wide, the third column.
            ResultSheetPlan same = PlanWith(BbsSheet(), Written(BbsSheet())).Plan;
            Assert.Equal(new[]
            {
                new SheetRange(8, 15, 1, 3), new SheetRange(16, 26, 3, 3), new SheetRange(27, 28, 1, 3),
                new SheetRange(29, 32, 3, 3), new SheetRange(33, 34, 1, 3), new SheetRange(35, 39, 3, 3),
            }, same.ClearRanges);

            // Fewer summary lines: "delete 2 at 9" moves the old "Line 1" row onto row 9, between the stamp and the first
            // title, which the first range clears.
            ResultSheetPlan fewer = PlanWith(BbsSheet(summaryLines: 0), Written(BbsSheet())).Plan;
            Assert.Equal(new[] { RowChange.Delete(9, 2) }, fewer.RowChanges);
            Assert.Equal(9, Follow(11, fewer.RowChanges));
            Assert.Equal(new[]
            {
                new SheetRange(8, 13, 1, 3), new SheetRange(14, 24, 3, 3), new SheetRange(25, 26, 1, 3),
                new SheetRange(27, 30, 3, 3), new SheetRange(31, 32, 1, 3), new SheetRange(33, 37, 3, 3),
            }, fewer.ClearRanges);

            // A longer stamp: "insert 1 at 8" moves old row 8 onto row 9, beside the new Summary title, which the first range clears.
            ResultSheetPlan longer = PlanWith(Stamp(Tolerance), BbsSheet(), Written(BbsSheet())).Plan;
            Assert.Equal(new[] { RowChange.Insert(8, 1) }, longer.RowChanges);
            Assert.Equal(9, Follow(8, longer.RowChanges));
            Assert.Equal(new[]
            {
                new SheetRange(8, 16, 1, 3), new SheetRange(17, 27, 3, 3), new SheetRange(28, 29, 1, 3),
                new SheetRange(30, 33, 3, 3), new SheetRange(34, 35, 1, 3), new SheetRange(36, 40, 3, 3),
            }, longer.ClearRanges);

            // A kept table as wide as the layout leaves nothing to its right.
            var three = new[]
            {
                new ResultColumn("Member", ResultColumnKind.Text), new ResultColumn("Mass", ResultColumnKind.Number, "0.0"),
                new ResultColumn("Note", ResultColumnKind.Text),
            };
            ResultSheet wide = new ResultSheet("RebarX BBS", new[] { new ResultBlock("Wide", null, new ResultTable("RebarX_Wide", three, new IReadOnlyList<CellValue>[0])) });
            ResultSheetPlan widest = PlanWith(wide, Written(wide)).Plan;
            Assert.Equal(new[] { "RebarX_Wide" }, Kept(widest));
            Assert.Equal(new[] { new SheetRange(8, 10, 1, 3) }, widest.ClearRanges);

            // Empty for a sheet added and for a refusal.
            Assert.Empty(PlanWith(BbsSheet(), Users("Piles")).Plan.ClearRanges);
            Assert.Empty(PlanWith(BbsSheet(), Written(BbsSheet(), name: "BBS rev A")).Plan.ClearRanges);
        }

        [Fact]
        public void With_the_user_s_agreement_the_module_s_sheet_whose_stamp_does_not_read_is_rewritten_in_place()
        {
            // The sheet holding the module's tables, its stamp edited.
            ExistingSheet written = Written(BbsSheet());
            ExistingSheet edited = new ExistingSheet(written.Name, With(StampValue2(Stamp()), 3, 3, "not a fingerprint"),
                                                     written.Tables, written.LastUsedRow);
            ResultSheetPlan plan = Agreed(BbsSheet(), edited).Plan;
            Assert.Null(plan.Refusal);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.False(plan.CreatesSheet);
            Assert.False(plan.IsDiverted);
            Assert.Null(plan.OldStamp);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(plan));
            Assert.Empty(plan.TablesToDelete);
            Assert.Empty(plan.RowChanges);
            // Without the agreement it is still refused.
            Assert.Equal(ResultSheetRefusalKind.StampUnreadable, PlanWith(BbsSheet(), edited).Plan.Refusal.Kind);

            // The module's own name, A1 the title, no table of the module's: with no table to show where the old results end,
            // it takes a second agreement before every row from the stamp down is written again.
            ExistingSheet owned = new ExistingSheet("RebarX BBS", With(StampValue2(Stamp()), 3, 3, "not a fingerprint"), new ExistingTable[0], 40);
            ResultSheetRefusal unknown = Agreed(BbsSheet(), owned).Plan.Refusal;
            Assert.Equal(ResultSheetRefusalKind.NoModuleTables, unknown.Kind);
            Assert.Equal("RebarX BBS", unknown.SheetName);
            Assert.Empty(unknown.Tables);
            Assert.Empty(unknown.Names);
            plan = PlanWith(BbsSheet(), ResultSheetAgreements.RewriteUnreadableStamp | ResultSheetAgreements.RewriteWithoutTables, owned).Plan;
            Assert.Null(plan.Refusal);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.False(plan.CreatesSheet);
            Assert.False(plan.IsDiverted);
            Assert.Null(plan.OldStamp);
            Assert.Empty(plan.KeptTables);
            Assert.Empty(plan.TablesToDelete);
            // Its used range ends on row 40, one row under the results' new end: one row goes.
            Assert.Equal(new[] { RowChange.Delete(9, 1) }, plan.RowChanges);
            Assert.Equal(new[] { new SheetRange(8, 39, 1, 3) }, plan.ClearRanges);

            // The next name that is the module's, its A1 the title and no table of the module's: both agreements too.
            ExistingSheet at2 = new ExistingSheet("RebarX BBS (2)", With(StampValue2(Stamp()), 3, 3, "not a fingerprint"), new ExistingTable[0], 40);
            Assert.Equal(ResultSheetRefusalKind.NoModuleTables, Agreed(BbsSheet(), Users("RebarX BBS"), at2).Plan.Refusal.Kind);
            var (next, asked) = PlanWith(BbsSheet(), ResultSheetAgreements.RewriteUnreadableStamp | ResultSheetAgreements.RewriteWithoutTables,
                                         Users("RebarX BBS"), at2);
            Assert.Equal("RebarX BBS (2)", next.SheetName);
            Assert.False(next.CreatesSheet);
            Assert.True(next.IsDiverted);
            Assert.Null(next.OldStamp);
            Assert.Equal(new[] { "RebarX BBS", "RebarX BBS (2)" }, asked);

            // A sheet whose A1 is not the title is another's, agreement or not.
            var (diverted, askedToo) = Agreed(BbsSheet(), Users("RebarX BBS"));
            Assert.Equal("RebarX BBS (2)", diverted.SheetName);
            Assert.True(diverted.CreatesSheet);
            Assert.True(diverted.IsDiverted);
            Assert.Null(diverted.OldStamp);
            Assert.Equal(new[] { "RebarX BBS" }, askedToo);
        }

        [Fact]
        public void A_rewrite_in_place_under_the_module_s_own_name_is_checked_against_the_defined_names()
        {
            // No table of the module's anywhere: the sheet is found by its name and stamp, and every table is created, once
            // the user agreed that every row from the stamp down is the module's.
            ExistingSheet stamped = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 40), new ExistingTable[0], 40);
            var workbook = new WorkbookNames(new[] { "RebarX BBS" }, new WorkbookTable[0], new[] { "rebarx_massbytype" });

            Assert.Equal(ResultSheetRefusalKind.NoModuleTables, ResultSheetPlanner.Plan(Stamp(), BbsSheet(), workbook, n => stamped).Refusal.Kind);
            ResultSheetPlan plan = ResultSheetPlanner.Plan(Stamp(), BbsSheet(), workbook, n => stamped, ResultSheetAgreements.RewriteWithoutTables);

            Assert.Equal(ResultSheetRefusalKind.NameTaken, plan.Refusal.Kind);
            Assert.Null(plan.Refusal.SheetName);
            Assert.Equal(new[] { "RebarX_MassByType" }, plan.Refusal.Names);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.False(plan.CreatesSheet);
            Assert.False(plan.IsDiverted);
            Assert.Null(plan.OldStamp);
        }

        [Fact]
        public void A_row_change_is_its_kind_row_and_count()
        {
            Assert.Equal(RowChange.Insert(7, 2), RowChange.Insert(7, 2));
            Assert.True(RowChange.Delete(7, 2).Equals((object)RowChange.Delete(7, 2)));
            Assert.Equal(RowChange.Insert(7, 2).GetHashCode(), RowChange.Insert(7, 2).GetHashCode());
            Assert.NotEqual(RowChange.Insert(7, 2), RowChange.Delete(7, 2));
            Assert.NotEqual(RowChange.Insert(7, 2), RowChange.Insert(8, 2));
            Assert.NotEqual(RowChange.Insert(7, 2), RowChange.Insert(7, 3));
            Assert.False(RowChange.Insert(7, 2).Equals("insert 2 at 7"));
            Assert.False(RowChange.Insert(7, 2).Equals((object)RowChange.Delete(7, 2)));
            Assert.Equal(RowChangeKind.Delete, RowChange.Delete(8, 12).Kind);
            Assert.Equal("delete 12 at 8", RowChange.Delete(8, 12).ToString());
        }

        [Fact]
        public void A_rewrite_of_the_same_shape_changes_no_row_and_keeps_every_table()
        {
            ResultSheet sheet = BbsSheet();
            ResultSheetPlan plan = PlanWith(sheet, Written(sheet)).Plan;

            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.False(plan.CreatesSheet);
            Assert.False(plan.IsDiverted);
            Assert.Equal(Output, plan.OldStamp.OutputFingerprint);
            Assert.Equal(Input, plan.OldStamp.InputFingerprint);
            Assert.Empty(plan.RowChanges);
            Assert.Empty(plan.TablesToDelete);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(plan));
            Assert.Equal(Kept(plan), plan.KeptTables.Select(t => t.FoundName));
            Assert.Empty(plan.ChangedTables);
            Assert.Empty(plan.DroppedTables);
        }

        [Fact]
        public void A_kept_table_says_where_it_sits_and_whether_it_is_resized_before_the_row_changes()
        {
            // Two more summary lines, three fewer schedule rows, one more mass by bar size.
            ResultSheetPlan plan = PlanWith(BbsSheet(4, 7, 3, 3), Written(BbsSheet(2, 10, 2, 3))).Plan;

            Assert.Equal(new[]
            {
                // name, found, old header, old last, new header, new last, resized before the row changes
                ("RebarX_BBS", "RebarX_BBS", 16, 26, 18, 25, true),
                ("RebarX_MassBySize", "RebarX_MassBySize", 29, 32, 28, 32, false),
                ("RebarX_MassByType", "RebarX_MassByType", 35, 39, 35, 39, false),
            }, plan.KeptTables.Select(t => (t.Name, t.FoundName, t.OldHeaderRow, t.OldLastRow, t.NewHeaderRow, t.NewLastRow,
                                            t.ResizeBeforeRowChanges)));

            // The same shape: every table keeps its height.
            Assert.All(PlanWith(BbsSheet(), Written(BbsSheet())).Plan.KeptTables, t => Assert.False(t.ResizeBeforeRowChanges));
        }

        [Fact]
        public void A_rewrite_inserts_and_deletes_whole_rows_from_the_bottom_up_so_each_kept_table_lands_on_its_new_header()
        {
            // Two more summary lines, three fewer schedule rows, one more mass by bar size.
            ResultSheetPlan plan = PlanWith(BbsSheet(4, 7, 3, 3), Written(BbsSheet(2, 10, 2, 3))).Plan;

            Assert.Equal(new[] { RowChange.Insert(32, 1), RowChange.Delete(24, 3), RowChange.Insert(8, 2) }, plan.RowChanges);
            Assert.Equal(new[] { 18, 28, 35 }, plan.Layout.Blocks.Skip(1).Select(b => b.HeaderRow));
            Assert.Equal(new[] { 18, 28, 35 }, new[] { 16, 29, 35 }.Select(row => Follow(row, plan.RowChanges)));
            Assert.Equal("insert 1 at 32", plan.RowChanges[0].ToString());
            Assert.Equal("delete 3 at 24", plan.RowChanges[1].ToString());
        }

        [Fact]
        public void Rows_under_the_results_move_with_them_only_when_something_lies_there()
        {
            // Six more rows of mass by pile type, at the very end, with the total row off: only the rows under them move.
            ExistingSheet NoTotal(int below) => ResultSheetPlanTests.NoTotal(Written(BbsSheet(2, 10, 2, 3), below: below), "RebarX_MassByType");
            Assert.Empty(PlanWith(BbsSheet(2, 10, 2, 9), NoTotal(0)).Plan.RowChanges);
            Assert.Equal(new[] { RowChange.Insert(40, 6) }, PlanWith(BbsSheet(2, 10, 2, 9), NoTotal(5)).Plan.RowChanges);

            // With the total row on, they go right above it, whatever lies under.
            Assert.Equal(new[] { RowChange.Insert(39, 6) }, PlanWith(BbsSheet(2, 10, 2, 9), Written(BbsSheet(2, 10, 2, 3))).Plan.RowChanges);
            ResultSheetPlan moved = PlanWith(BbsSheet(2, 10, 2, 9), Written(BbsSheet(2, 10, 2, 3), below: 5)).Plan;
            Assert.Equal(new[] { RowChange.Insert(39, 6) }, moved.RowChanges);
            Assert.Equal(46, Follow(40, moved.RowChanges));

            // Two fewer: the last body rows go, and whatever lay under them moves up to right under the results.
            ResultSheetPlan shrunk = PlanWith(BbsSheet(2, 10, 2, 1), Written(BbsSheet(2, 10, 2, 3), below: 5)).Plan;
            Assert.Equal(new[] { RowChange.Delete(37, 2) }, shrunk.RowChanges);
            Assert.Equal(38, Follow(40, shrunk.RowChanges));

            // With nothing under them, the rows a shrunk last table leaves behind still go.
            Assert.Equal(new[] { RowChange.Delete(37, 2) }, PlanWith(BbsSheet(2, 10, 2, 1), Written(BbsSheet(2, 10, 2, 3))).Plan.RowChanges);
        }

        // A formula elsewhere that reads a total, and a note right under the results, follow the write (#1767).
        [Fact]
        public void Every_total_row_kept_and_the_row_under_the_results_land_on_their_new_places()
        {
            int[] sizes = { 1, 2, 5 };
            var shapes = (from lines in new[] { 1, 4 } from schedule in sizes from bySize in sizes from byType in sizes
                          select (lines, schedule, bySize, byType)).ToList();
            foreach (var a in shapes)
                foreach (var b in shapes)
                {
                    ResultSheet old = BbsSheet(a.lines, a.schedule, a.bySize, a.byType);
                    ResultSheetPlan plan = PlanWith(BbsSheet(b.lines, b.schedule, b.bySize, b.byType), Written(old, below: 1)).Plan;
                    ResultSheetLayout from = ResultSheetLayout.Of(Stamp(), old);
                    string said = a + " to " + b + ": " + string.Join(", ", plan.RowChanges);
                    Assert.Equal(new[] { false, true, true }, plan.KeptTables.Select(t => t.KeepsTotalRow));
                    Assert.All(plan.KeptTables.Skip(1), t => Assert.False(t.ResizeBeforeRowChanges));
                    for (int i = 1; i < 4; i++)
                        Assert.True(plan.Layout.Blocks[i].HeaderRow == Follow(from.Blocks[i].HeaderRow, plan.RowChanges), said);
                    for (int i = 2; i < 4; i++)
                        Assert.True(plan.Layout.Blocks[i].TotalRow == Follow(from.Blocks[i].TotalRow, plan.RowChanges), said);
                    Assert.True(plan.Layout.LastRow + 1 == Follow(from.LastRow + 1, plan.RowChanges), said);
                }
        }

        [Fact]
        public void Rows_too_many_under_a_total_row_go_from_the_gap_and_never_the_total_row()
        {
            // RebarX_MassBySize 29-32 with its total on 32, then two blank rows too many: RebarX_MassByType 37-41.
            ExistingSheet found = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 41), new[]
            {
                new ExistingTable("RebarX_BBS", 16, 1, Headers, 26),
                new ExistingTable("RebarX_MassBySize", 29, 1, Headers, 32, true),
                new ExistingTable("RebarX_MassByType", 37, 1, Headers, 41, true),
            }, 41);

            Assert.Equal(new[] { RowChange.Delete(33, 2), RowChange.Insert(32, 1) }, PlanWith(BbsSheet(2, 10, 3, 3), found).Plan.RowChanges);
            Assert.Equal(new[] { RowChange.Delete(33, 2), RowChange.Delete(31, 1) }, PlanWith(BbsSheet(2, 10, 1, 3), found).Plan.RowChanges);
        }

        [Fact]
        public void A_table_whose_total_row_the_user_turned_off_is_resized()
        {
            ResultSheetPlan plan = PlanWith(BbsSheet(2, 10, 2, 1), NoTotal(Written(BbsSheet(2, 10, 2, 3)), "RebarX_MassByType")).Plan;

            Assert.Equal(new[] { false, true, false }, plan.KeptTables.Select(t => t.KeepsTotalRow));
            Assert.True(plan.KeptTables[2].ResizeBeforeRowChanges);
        }

        [Fact]
        public void Tables_that_touch_and_a_table_right_under_the_stamp_are_kept_like_any_other()
        {
            // Adjacent: RebarX_BBS 16-26, RebarX_MassBySize 27-30, RebarX_MassByType 33-37, last used row 37.
            ExistingSheet adjacent = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 37), new[]
            {
                new ExistingTable("RebarX_BBS", 16, 1, Headers, 26),
                new ExistingTable("RebarX_MassBySize", 27, 1, Headers, 30),
                new ExistingTable("RebarX_MassByType", 33, 1, Headers, 37),
            }, 37);
            ResultSheetPlan plan = PlanWith(BbsSheet(), adjacent).Plan;
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(plan));
            Assert.Equal(new[] { RowChange.Insert(27, 2) }, plan.RowChanges);

            // On row 8: RebarX_BBS 8-18, RebarX_MassBySize 21-24, RebarX_MassByType 27-31, last used row 31.
            ExistingSheet onRow8 = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 31), new[]
            {
                new ExistingTable("RebarX_BBS", 8, 1, Headers, 18),
                new ExistingTable("RebarX_MassBySize", 21, 1, Headers, 24),
                new ExistingTable("RebarX_MassByType", 27, 1, Headers, 31),
            }, 31);
            plan = PlanWith(BbsSheet(), onRow8).Plan;
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(plan));
            Assert.Equal(new[] { RowChange.Insert(8, 8) }, plan.RowChanges);
        }

        [Fact]
        public void A_user_s_table_among_the_results_refuses_the_write_but_one_under_them_moves_with_them()
        {
            ResultSheetPlan among = PlanWith(BbsSheet(), Written(BbsSheet(), userTables: new ExistingTable("Notes", 20, 6, NoteHeaders, 22))).Plan;
            Assert.NotNull(among.Refusal);
            Assert.Equal(ResultSheetRefusalKind.UserTableAmongResults, among.Refusal.Kind);
            Assert.Equal("RebarX BBS", among.Refusal.SheetName);
            Assert.Equal(new[] { ("Notes", "RebarX BBS") }, TablePairs(among.Refusal));
            Assert.Empty(among.Refusal.Names);
            Assert.Equal("RebarX BBS", among.SheetName);
            Assert.False(among.CreatesSheet);
            Assert.False(among.IsDiverted);
            Assert.Null(among.OldStamp);
            Assert.Empty(among.KeptTables);
            Assert.Empty(among.TablesToDelete);
            Assert.Empty(among.RowChanges);
            Assert.Empty(among.DroppedTables);
            Assert.Empty(among.ClearRanges);

            // The results end on row 39, the last row of the last table kept: a header there is among them, one under it is not.
            ResultSheetPlan onRow39 = PlanWith(BbsSheet(), Written(BbsSheet(), below: 2, userTables: new ExistingTable("Notes", 39, 6, NoteHeaders, 41))).Plan;
            Assert.NotNull(onRow39.Refusal);
            Assert.Equal(ResultSheetRefusalKind.UserTableAmongResults, onRow39.Refusal.Kind);
            Assert.Equal("RebarX BBS", onRow39.Refusal.SheetName);
            Assert.Equal(new[] { ("Notes", "RebarX BBS") }, TablePairs(onRow39.Refusal));
            Assert.False(onRow39.CreatesSheet);

            ResultSheetPlan onRow40 = PlanWith(BbsSheet(), Written(BbsSheet(), below: 2, userTables: new ExistingTable("Notes", 40, 6, NoteHeaders, 41))).Plan;
            Assert.Null(onRow40.Refusal);
            Assert.False(onRow40.CreatesSheet);

            ExistingSheet found = Written(BbsSheet(2, 10, 2, 3), below: 15, userTables: new ExistingTable("Notes", 46, 1, NoteHeaders, 54));
            ResultSheetPlan under = PlanWith(BbsSheet(4, 10, 2, 3), found).Plan;
            Assert.Null(under.Refusal);
            Assert.False(under.CreatesSheet);
            Assert.Equal(new[] { RowChange.Insert(8, 2) }, under.RowChanges);
            Assert.Equal(48, Follow(46, under.RowChanges));
        }

        // Keep the earlier blocks empty to isolate row changes at the last table.
        private static ResultSheet TypesOnly(int types = 0) => new ResultSheet("RebarX BBS", new[]
        {
            new ResultBlock("Schedule", null, Table("RebarX_BBS", 0)),
            new ResultBlock("Mass by bar size", null, Table("RebarX_MassBySize", 0)),
            new ResultBlock("Mass by pile type", null, Table("RebarX_MassByType", types, total: types > 0)),
        });

        private static ExistingSheet EmptyOutput(int below = 0, params ExistingTable[] userTables)
        {
            ExistingSheet written = Written(TypesOnly(), below: below, userTables: userTables);
            var cells = TypesOnly().Tables.Select(t => new ResultTableCells(t.Name, 2, 2,
                new object[,] { { "Member", "Mass" }, { null, null } })).ToList();
            return Stamped(written, StampValue2(Stamp(), output: ResultFingerprints.Of(cells, Sha256Hasher.Instance),
                                               resultsLastRow: written.LastUsedRow - below));
        }

        [Theory]
        [InlineData(1, 0)]
        [InlineData(1, 1)]
        [InlineData(3, 1)]
        [InlineData(1, 4)]
        public void Calculate_rewrites_the_empty_last_table_Excel_extended_under_the_results(int extraRows, int types)
        {
            // #1855: entering a note just under the table extends its body without moving its header.
            ExistingSheet written = EmptyOutput();
            ExistingTable last = written.Tables.Last();
            ExistingSheet extended = Moved(written, last.Name, last.HeaderRow, last.LastRow + extraRows);
            ResultSheet next = TypesOnly(types);

            ResultSheetPlan plan = PlanWith(next, extended).Plan;

            Assert.Null(plan.Refusal);
            Assert.Equal(last.LastRow, plan.OldStamp.ResultsLastRow);
            Assert.Empty(plan.TablesToDelete);
            KeptTable kept = plan.KeptTables.Last();
            Assert.Equal(last.Name, kept.Name);
            Assert.Equal(last.LastRow + extraRows, kept.OldLastRow);
            Assert.Equal(plan.Layout.LastRow, kept.NewLastRow);
            Assert.True(kept.RestoreEmptyBody);
            Assert.False(kept.ResizeBeforeRowChanges);
            Assert.All(plan.KeptTables.Take(2), t => Assert.False(t.RestoreEmptyBody));
            Assert.Empty(plan.RowChanges);
        }

        [Fact]
        public void A_formula_under_the_empty_table_can_turn_totals_on_without_moving_the_table()
        {
            ExistingSheet written = EmptyOutput();
            ExistingTable last = written.Tables.Last();
            ExistingSheet WithTotal(int extraRows)
            {
                var extended = new ExistingTable(last.Name, last.HeaderRow, 1, last.Headers, last.LastRow + extraRows,
                                                 showsTotalRow: true);
                return new ExistingSheet(written.Name, written.StampValue2,
                                         written.Tables.Take(written.Tables.Count - 1).Append(extended).ToList(), extended.LastRow);
            }

            // Excel treats a formula immediately below the table as a total, even after it absorbed other rows.
            foreach (int extra in new[] { 1, 3 })
            {
                foreach (ResultSheet next in new[] { TypesOnly(), TypesOnly(1) })
                {
                    ResultSheetPlan plan = PlanWith(next, WithTotal(extra)).Plan;
                    Assert.Null(plan.Refusal);
                    Assert.False(plan.KeptTables.Last().KeepsTotalRow);
                    Assert.Empty(plan.RowChanges);
                }
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_populated_sheet_shifted_to_the_empty_header_position_still_refuses_the_write(bool total)
        {
            ExistingSheet shifted = Shifted(Written(BbsSheet()), "RebarX_MassBySize", 3);
            ExistingTable last = shifted.Tables.Last();
            var changed = new ExistingTable(last.Name, last.HeaderRow, 1, last.Headers, last.LastRow, showsTotalRow: total);
            var found = new ExistingSheet(shifted.Name, shifted.StampValue2, shifted.Tables.Take(2).Append(changed).ToList(), last.LastRow);
            RefusedMoved(PlanWith(BbsSheet(), found).Plan, last.Name);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void Restoring_a_type_moves_a_neighboring_table_below_the_new_results_for_the_next_press(int extraRows)
        {
            ResultSheet empty = TypesOnly();
            int end = ResultSheetLayout.Of(Stamp(), empty).LastRow;
            var notes = new ExistingTable("Notes", end + 1, 16, NoteHeaders, end + 4);
            ExistingSheet written = EmptyOutput(below: 4, userTables: notes);
            ExistingTable last = written.Tables.Single(t => t.Name == "RebarX_MassByType");
            ExistingSheet extended = Moved(written, last.Name, last.HeaderRow, end + extraRows);
            ResultSheet next = TypesOnly(1);
            ResultSheetPlan plan = PlanWith(next, extended).Plan;
            Assert.Null(plan.Refusal);
            int header = Follow(notes.HeaderRow, plan.RowChanges);
            Assert.Equal(plan.Layout.LastRow + 1, header);
            var after = new ExistingTable(notes.Name, header, 16, NoteHeaders, header + 3);
            Assert.Null(PlanWith(next, Written(next, below: 4, userTables: after)).Plan.Refusal);
        }

        [Fact]
        public void Restoring_pile_types_uses_the_extra_body_row_before_inserting_rows()
        {
            ExistingSheet written = EmptyOutput(below: 5);
            ExistingTable last = written.Tables.Last();
            ExistingSheet extended = Moved(written, last.Name, last.HeaderRow, last.LastRow + 1);

            ResultSheetPlan plan = PlanWith(TypesOnly(3), extended).Plan;

            // The two body rows already there take two types. Only the third and the total need space.
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { RowChange.Insert(last.LastRow + 2, 2) }, plan.RowChanges);
        }

        [Fact]
        public void A_shifted_or_widened_empty_last_table_is_still_refused()
        {
            ExistingSheet written = EmptyOutput();
            ExistingTable last = written.Tables.Last();
            RefusedMoved(PlanWith(BbsSheet(), Shifted(written, last.Name, 1)).Plan, last.Name);
            RefusedMoved(PlanWith(BbsSheet(), Moved(written, last.Name, last.HeaderRow, last.LastRow + 1, firstColumn: 2)).Plan, last.Name);
            ExistingSheet wider = Moved(written, last.Name, last.HeaderRow, last.LastRow + 1, headers: new[] { "Member", "Mass", "Extra" });
            RefusedMoved(PlanWith(BbsSheet(), wider).Plan, last.Name);
        }

        [Fact]
        public void Without_proof_of_an_empty_output_the_extension_is_refused()
        {
            ExistingSheet written = EmptyOutput();
            ExistingTable last = written.Tables.Last();
            ExistingSheet extended = Moved(written, last.Name, last.HeaderRow, last.LastRow + 1);
            RefusedMoved(ResultSheetPlanner.Plan(Stamp(), TypesOnly(), Workbook(extended), _ => extended), last.Name);
            RefusedMoved(PlanWith(TypesOnly(), Stamped(extended, StampValue2(Stamp(), resultsLastRow: last.LastRow))).Plan, last.Name);
        }

        [Fact]
        public void A_module_table_the_user_moved_down_column_A_is_refused_and_no_row_of_theirs_goes()
        {
            // #365's case 1: the last table dragged onto rows 100 to 104, among rows of the user's own. It was deleted and
            // created again at its place, and the rows between went as the old results' tail, the user's among them.
            ExistingSheet written = Written(BbsSheet());
            RefusedMoved(PlanWith(BbsSheet(), Moved(written, "RebarX_MassByType", 100, 104)).Plan, "RebarX_MassByType");
        }

        [Fact]
        public void A_module_table_off_column_A_a_dropped_one_moved_one_out_of_order_or_one_in_the_stamp_is_refused()
        {
            ExistingSheet written = Written(BbsSheet());

            // #365's case 2: the last table on its written rows, but off column A.
            RefusedMoved(PlanWith(BbsSheet(), Moved(written, "RebarX_MassByType", 35, 39, firstColumn: 2)).Plan, "RebarX_MassByType");

            // #365's case 3: a table of an earlier layout, far below the results, on rows the user took since the module's write.
            ResultSheet dropping = BbsSheet(droppedTables: new[] { "RebarX_Old" });
            ExistingSheet farBelow = new ExistingSheet(written.Name, written.StampValue2,
                written.Tables.Concat(new[] { new ExistingTable("RebarX_Old", 100, 1, NoteHeaders, 102) }).ToList(), 102);
            RefusedMoved(PlanWith(dropping, farBelow).Plan, "RebarX_Old");
            // The control: the same table among the results, in column A, on rows no other table has, is dropped as before.
            ExistingSheet among = new ExistingSheet(written.Name, written.StampValue2,
                written.Tables.Concat(new[] { new ExistingTable("RebarX_Old", 27, 1, NoteHeaders, 28) }).ToList(), written.LastUsedRow);
            ResultSheetPlan control = PlanWith(dropping, among).Plan;
            Assert.Null(control.Refusal);
            Assert.Equal(new[] { "RebarX_Old" }, control.DroppedTables);
            Assert.Equal(new[] { "RebarX_Old" }, control.TablesToDelete);
            Assert.Empty(control.RowChanges);

            // The control's table off column A, and in the stamp's rows: moved like a block's table, so refused too.
            ExistingSheet inColumnB = new ExistingSheet(written.Name, written.StampValue2,
                written.Tables.Concat(new[] { new ExistingTable("RebarX_Old", 27, 2, NoteHeaders, 28) }).ToList(), written.LastUsedRow);
            RefusedMoved(PlanWith(dropping, inColumnB).Plan, "RebarX_Old");
            ExistingSheet inStamp = new ExistingSheet(written.Name, written.StampValue2,
                written.Tables.Concat(new[] { new ExistingTable("RebarX_Old", 5, 1, NoteHeaders, 7) }).ToList(), written.LastUsedRow);
            RefusedMoved(PlanWith(dropping, inStamp).Plan, "RebarX_Old");

            // Out of order: the last table comes after the one by bar size in the blocks' order, but sits above it.
            ExistingSheet outOfOrder = new ExistingSheet(written.Name, StampValue2(Stamp(), resultsLastRow: 35), new[]
            {
                new ExistingTable("RebarX_BBS", 20, 1, Headers, 30),
                new ExistingTable("RebarX_MassBySize", 32, 1, Headers, 35),
                new ExistingTable("RebarX_MassByType", 14, 1, Headers, 18),
            }, 35);
            RefusedMoved(PlanWith(BbsSheet(), outOfOrder).Plan, "RebarX_MassByType");

            // In the stamp's rows: the first table on rows 6 to 9, over the stamp's own last rows.
            RefusedMoved(PlanWith(BbsSheet(), Moved(written, "RebarX_BBS", 6, 9)).Plan, "RebarX_BBS");
        }

        [Fact]
        public void A_moved_table_is_no_earlier_table_for_the_next_block()
        {
            // The schedule off column A and reaching down past the header row of the table by bar size, which stays where
            // the module wrote it, like the last table: the schedule alone moved, so the refusal names it alone.
            ExistingSheet written = Written(BbsSheet());
            RefusedMoved(PlanWith(BbsSheet(), Moved(written, "RebarX_BBS", 16, 30, firstColumn: 2)).Plan, "RebarX_BBS");
        }

        [Fact]
        public void Tables_moved_are_listed_in_the_sheet_s_order()
        {
            // The last table and the first off column A, the last one listed before the first on the sheet: the refusal
            // follows the sheet's order, not the blocks'.
            ExistingSheet offColumnA = Moved(Moved(Written(BbsSheet()), "RebarX_MassByType", 35, 39, firstColumn: 2),
                                             "RebarX_BBS", 16, 26, firstColumn: 2);
            ExistingSheet lastFirst = new ExistingSheet(offColumnA.Name, offColumnA.StampValue2,
                                                       new[] { offColumnA.Tables[2], offColumnA.Tables[0], offColumnA.Tables[1] },
                                                       offColumnA.LastUsedRow);

            RefusedMoved(PlanWith(BbsSheet(), lastFirst).Plan, "RebarX_MassByType", "RebarX_BBS");
        }

        [Fact]
        public void A_table_pushed_past_the_stamp_s_results_row_or_one_under_a_former_name_off_column_A_is_refused()
        {
            ExistingSheet written = Written(BbsSheet());

            // The user put three rows in inside the results, above the last two tables. The stamp still says 39, so the last
            // table, now ending on 42, is below where the module's write ended.
            RefusedMoved(PlanWith(BbsSheet(), Shifted(written, "RebarX_MassBySize", 3)).Plan, "RebarX_MassByType");

            // Under a former name: the schedule, in column B.
            ResultSheet formerly = Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Schedule");
            ExistingSheet inB = Renamed(Moved(written, "RebarX_BBS", 16, 26, firstColumn: 2), "RebarX_BBS", "RebarX_Schedule");
            RefusedMoved(PlanWith(formerly, inB).Plan, "RebarX_Schedule");
        }

        [Fact]
        public void No_agreement_lifts_a_moved_table_and_a_stamp_that_does_not_read_has_no_results_row_to_measure_from()
        {
            ExistingSheet written = Written(BbsSheet());

            // Moved, and with other columns too: moved comes before ColumnsDiffer, agreed or not, and the agreement to
            // recreate changed tables does not reach it.
            ExistingSheet wider = Moved(written, "RebarX_MassByType", 35, 39, firstColumn: 2, headers: new[] { "Member", "Mass", "Extra" });
            RefusedMoved(PlanWith(BbsSheet(), wider).Plan, "RebarX_MassByType");
            RefusedMoved(PlanWith(BbsSheet(), ResultSheetAgreements.RecreateChangedTables, wider).Plan, "RebarX_MassByType");

            const ResultSheetAgreements all = ResultSheetAgreements.RewriteUnreadableStamp | ResultSheetAgreements.RecreateChangedTables
                                            | ResultSheetAgreements.RewriteWithoutTables;
            RefusedMoved(PlanWith(BbsSheet(), all, Moved(written, "RebarX_MassByType", 100, 104)).Plan, "RebarX_MassByType");

            // Under a stamp the user edited, the rewrite agreed: off column A still refuses. Down column A does not, since
            // the stamp does not say where the results ended.
            object[,] edited = With(StampValue2(Stamp()), 2, 3, "2026-12-13 09:30:15");
            RefusedMoved(PlanWith(BbsSheet(), ResultSheetAgreements.RewriteUnreadableStamp,
                                  Stamped(Moved(written, "RebarX_MassByType", 35, 39, firstColumn: 2), edited)).Plan, "RebarX_MassByType");
            ResultSheetPlan down = PlanWith(BbsSheet(), ResultSheetAgreements.RewriteUnreadableStamp,
                                            Stamped(Moved(written, "RebarX_MassByType", 100, 104), edited)).Plan;
            Assert.Null(down.Refusal);
            Assert.Null(down.OldStamp);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(down));
        }

        [Fact]
        public void Under_a_stamp_that_reads_the_old_results_end_at_its_row_so_what_lies_under_them_stays_under_the_new()
        {
            // #374 item 1: the block of mass by pile type is gone from the sheet. Its rows, 33 to 39, are the module's, so they
            // go with the old results, and the notes under them land right under the new ones.
            ExistingSheet written = Written(BbsSheet(), below: 5);
            ResultSheetPlan shorter = PlanWith(Without(BbsSheet(), "RebarX_MassByType"), written).Plan;
            Assert.Null(shorter.Refusal);
            Assert.Equal(39, shorter.OldStamp.ResultsLastRow);
            Assert.Equal(shorter.Layout.LastRow + 1, Follow(40, shorter.RowChanges));

            // With none of the module's tables left on the sheet, under the agreement: the stamp's row still says where the
            // old results end. Counted down to the last used row, 59, rows 40 to 59 would go as the module's.
            ExistingSheet bare = new ExistingSheet(written.Name, written.StampValue2, new ExistingTable[0], 59);
            ResultSheetPlan plan = PlanWith(BbsSheet(summaryLines: 0), ResultSheetAgreements.RewriteWithoutTables, bare).Plan;
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { RowChange.Delete(9, 2) }, plan.RowChanges);
            Assert.Equal(47, Follow(49, plan.RowChanges));
        }

        [Fact]
        public void A_table_found_under_a_former_name_is_kept_and_renamed_in_place()
        {
            // An earlier layout called the schedule RebarX_Schedule, and the user's formulas still say so.
            ResultSheet sheet = Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Schedule");
            ResultSheetPlan plan = PlanWith(sheet, Renamed(Written(BbsSheet()), "RebarX_BBS", "RebarX_Schedule")).Plan;

            Assert.Null(plan.Refusal);
            Assert.False(plan.CreatesSheet);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(plan));
            Assert.Equal(new[] { "RebarX_Schedule", "RebarX_MassBySize", "RebarX_MassByType" }, plan.KeptTables.Select(t => t.FoundName));
            Assert.Empty(plan.TablesToDelete);
            Assert.Empty(plan.DroppedTables);
            Assert.Empty(plan.ChangedTables);
            Assert.Empty(plan.RowChanges);
        }

        [Fact]
        public void A_table_under_a_former_name_on_the_user_s_sheet_is_refused()
        {
            ResultSheet sheet = Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Schedule");
            ExistingSheet elsewhere = new ExistingSheet("BBS rev A", StampValue2(Stamp(), resultsLastRow: 25),
                                                        new[] { new ExistingTable("RebarX_Schedule", 15, 1, Headers, 25) }, 25);

            var (plan, asked) = PlanWith(sheet, elsewhere);

            Assert.Equal(ResultSheetRefusalKind.TablesElsewhere, plan.Refusal.Kind);
            Assert.Equal(new[] { ("RebarX_Schedule", "BBS rev A") }, TablePairs(plan.Refusal));
            Assert.Empty(plan.Refusal.Names);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.Empty(asked);
        }

        [Fact]
        public void The_user_renaming_the_sheet_is_refused_however_little_the_table_s_name_differs()
        {
            // Excel holds "rebarx_bbs" as the same name as "RebarX_BBS", so "RebarX_BBS" cannot be created anywhere else.
            var (plan, asked) = PlanWith(BbsSheet(), Renamed(Written(BbsSheet(), name: "BBS rev A"), "RebarX_BBS", "rebarx_bbs"));

            Assert.Equal(ResultSheetRefusalKind.TablesElsewhere, plan.Refusal.Kind);
            Assert.Equal(("rebarx_bbs", "BBS rev A"), TablePairs(plan.Refusal)[0]);
            Assert.Equal(3, plan.Refusal.Tables.Count);
            Assert.Empty(asked);
        }

        [Fact]
        public void A_table_of_an_earlier_layout_is_deleted_with_the_old_results_and_never_created_again()
        {
            // The earlier layout wrote a mass by bar size table among the results; this one has no such block.
            ResultSheetPlan among = PlanWith(Without(BbsSheet(), "RebarX_MassBySize"), Written(BbsSheet())).Plan;

            Assert.Null(among.Refusal);
            Assert.Equal(new[] { "RebarX_MassBySize" }, among.DroppedTables);
            Assert.Equal(new[] { "RebarX_MassBySize" }, among.TablesToDelete);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassByType" }, Kept(among));
            Assert.Empty(among.ChangedTables);
            // Rows 27 to 32 held it: the gap closes, and the last table moves up onto the rows the new layout gives it.
            Assert.Equal(new[] { RowChange.Delete(27, 6) }, among.RowChanges);
            Assert.Equal(33, among.Layout.LastRow);
            Assert.Equal(new[] { 29, 33 }, new[] { 35, 39 }.Select(row => Follow(row, among.RowChanges)));

            // The last one dropped: the old results still end at its last row, 39, so the notes under them follow the new end.
            ResultSheetPlan last = PlanWith(Without(BbsSheet(), "RebarX_MassByType"), Written(BbsSheet(), below: 5)).Plan;
            Assert.Null(last.Refusal);
            Assert.Equal(new[] { "RebarX_MassByType" }, last.DroppedTables);
            Assert.Equal(new[] { "RebarX_MassByType" }, last.TablesToDelete);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize" }, Kept(last));
            Assert.Equal(new[] { RowChange.Delete(33, 7) }, last.RowChanges);
            Assert.Equal(32, last.Layout.LastRow);
            Assert.Equal(last.Layout.LastRow + 1, Follow(40, last.RowChanges));
            Assert.Equal(last.Layout.LastRow + 5, Follow(44, last.RowChanges));
        }

        [Fact]
        public void A_former_name_besides_the_table_s_own_name_on_the_sheet_is_dropped()
        {
            ResultSheet sheet = Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Schedule");
            ExistingSheet written = Written(BbsSheet());

            // The table under the name the module gives now is the module's; the one under its former name goes for good,
            // and the rows it took, under the results, go with it. The stamp says the results ended at its last row, 50.
            ExistingSheet both = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 50),
                                                   new[] { new ExistingTable("RebarX_Schedule", 40, 1, Headers, 50) }.Concat(written.Tables).ToList(), 50);
            ResultSheetPlan plan = PlanWith(sheet, both).Plan;
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(plan));
            Assert.Equal(Kept(plan), plan.KeptTables.Select(t => t.FoundName));
            Assert.Equal(new[] { "RebarX_Schedule" }, plan.DroppedTables);
            Assert.Equal(new[] { "RebarX_Schedule" }, plan.TablesToDelete);
            Assert.Empty(plan.ChangedTables);
            Assert.Equal(new[] { RowChange.Delete(40, 11) }, plan.RowChanges);

            // Of two former names on the sheet, the first the module lists is the table's, and the other is dropped.
            ResultSheet two = Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Schedule", "RebarX_Legend");
            ExistingSheet bothFormers = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 50),
                                                          new[] { new ExistingTable("RebarX_Legend", 40, 1, Headers, 50) }.Concat(
                                                              Renamed(written, "RebarX_BBS", "RebarX_Schedule").Tables).ToList(), 50);
            plan = PlanWith(two, bothFormers).Plan;
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(plan));
            Assert.Equal(new[] { "RebarX_Schedule", "RebarX_MassBySize", "RebarX_MassByType" }, plan.KeptTables.Select(t => t.FoundName));
            Assert.Equal(new[] { "RebarX_Legend" }, plan.DroppedTables);
            Assert.Equal(new[] { "RebarX_Legend" }, plan.TablesToDelete);

            // A dropped name among the user's tables: the module's, so it is deleted and never refuses the write.
            ResultSheet dropped = BbsSheet(droppedTables: new[] { "RebarX_Old" });
            ExistingSheet withOld = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 45),
                                                      written.Tables.Concat(new[] { new ExistingTable("RebarX_Old", 40, 1, NoteHeaders, 45) }).ToList(), 45);
            plan = PlanWith(dropped, withOld).Plan;
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { "RebarX_Old" }, plan.DroppedTables);
            Assert.Equal(new[] { "RebarX_Old" }, plan.TablesToDelete);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(plan));
            Assert.Equal(new[] { RowChange.Delete(40, 6) }, plan.RowChanges);

            // Among the results, in column A: the module's too, so it is not a user's table in the way.
            ExistingSheet among = new ExistingSheet("RebarX BBS", written.StampValue2,
                                                    written.Tables.Concat(new[] { new ExistingTable("RebarX_Old", 27, 1, NoteHeaders, 28) }).ToList(), 39);
            plan = PlanWith(dropped, among).Plan;
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(plan));
            Assert.Equal(new[] { "RebarX_Old" }, plan.DroppedTables);
            Assert.Empty(plan.RowChanges);
        }

        [Fact]
        public void A_table_whose_columns_changed_is_deleted_and_created_again()
        {
            const ResultSheetAgreements recreate = ResultSheetAgreements.RecreateChangedTables;

            // One more column. A table with other columns than the module writes is the user's edit or a newer layout's, so
            // the write stops until the user agrees to its being created again.
            ExistingSheet widerFound = WithHeaders(Written(BbsSheet()), "RebarX_MassByType", "Member", "Mass", "Note");
            ResultSheetPlan stopped = PlanWith(BbsSheet(), widerFound).Plan;
            Assert.Equal(ResultSheetRefusalKind.ColumnsDiffer, stopped.Refusal.Kind);
            Assert.Equal("RebarX BBS", stopped.Refusal.SheetName);
            Assert.Equal(new[] { ("RebarX_MassByType", "RebarX BBS") }, TablePairs(stopped.Refusal));
            Assert.Empty(stopped.Refusal.Names);
            Assert.Equal("RebarX BBS", stopped.SheetName);
            Assert.False(stopped.CreatesSheet);
            Assert.False(stopped.IsDiverted);
            Assert.Null(stopped.OldStamp);
            Assert.Empty(stopped.KeptTables);
            Assert.Empty(stopped.TablesToDelete);
            Assert.Empty(stopped.RowChanges);
            Assert.Empty(stopped.ClearRanges);
            ResultSheetPlan wider = PlanWith(BbsSheet(), recreate, widerFound).Plan;
            Assert.Null(wider.Refusal);
            Assert.Equal(new[] { "RebarX_MassByType" }, wider.ChangedTables);
            Assert.Equal(new[] { "RebarX_MassByType" }, wider.TablesToDelete);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize" }, Kept(wider));
            Assert.Empty(wider.DroppedTables);
            Assert.Empty(wider.RowChanges);

            // A header renamed at the same position.
            ExistingSheet renamedFound = WithHeaders(Written(BbsSheet()), "RebarX_MassByType", "Member", "Weight");
            Assert.Equal(ResultSheetRefusalKind.ColumnsDiffer, PlanWith(BbsSheet(), renamedFound).Plan.Refusal.Kind);
            ResultSheetPlan renamed = PlanWith(BbsSheet(), recreate, renamedFound).Plan;
            Assert.Equal(new[] { "RebarX_MassByType" }, renamed.ChangedTables);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize" }, Kept(renamed));
            Assert.Empty(renamed.RowChanges);

            // One in the middle, under a longer block: the gap grows as if it were kept, and its old cells are cleared with
            // the rest of the gap.
            ExistingSheet middleFound = WithHeaders(Written(BbsSheet()), "RebarX_MassBySize", "Mass", "Member");
            Assert.Equal(ResultSheetRefusalKind.ColumnsDiffer, PlanWith(BbsSheet(2, 10, 5, 3), middleFound).Plan.Refusal.Kind);
            ResultSheetPlan middle = PlanWith(BbsSheet(2, 10, 5, 3), recreate, middleFound).Plan;
            Assert.Equal(new[] { "RebarX_MassBySize" }, middle.ChangedTables);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassByType" }, Kept(middle));
            Assert.Equal(new[] { RowChange.Insert(27, 3) }, middle.RowChanges);
            Assert.Equal(new[]
            {
                new SheetRange(8, 15, 1, 3), new SheetRange(16, 26, 3, 3), new SheetRange(27, 37, 1, 3), new SheetRange(38, 42, 3, 3),
            }, middle.ClearRanges);

            // Every table's: none is kept, and the old results still end at the last row of the lowest of the module's
            // tables, so the notes under them stay right under the results instead of being drawn into them.
            ExistingSheet written = Written(BbsSheet(), below: 12);
            ExistingSheet allFound = new ExistingSheet(written.Name, written.StampValue2,
                written.Tables.Select(t => new ExistingTable(t.Name, t.HeaderRow, t.FirstColumn, new[] { "Member", "Weight" }, t.LastRow)).ToList(),
                written.LastUsedRow);
            ResultSheetRefusal all = PlanWith(BbsSheet(), allFound).Plan.Refusal;
            Assert.Equal(ResultSheetRefusalKind.ColumnsDiffer, all.Kind);
            Assert.Equal(new[]
            {
                ("RebarX_BBS", "RebarX BBS"), ("RebarX_MassBySize", "RebarX BBS"), ("RebarX_MassByType", "RebarX BBS"),
            }, TablePairs(all));
            ResultSheetPlan every = PlanWith(BbsSheet(), recreate, allFound).Plan;
            Assert.Null(every.Refusal);
            Assert.Empty(every.KeptTables);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, every.TablesToDelete);
            Assert.Equal(every.TablesToDelete, every.ChangedTables);
            Assert.Empty(every.RowChanges);
            Assert.Equal(new[] { new SheetRange(8, 39, 1, 3) }, every.ClearRanges);
            // The note on row 46 stays on row 46, seven rows under the results.
            Assert.Equal(every.Layout.LastRow + 7, Follow(46, every.RowChanges));

            // Two fewer rows of mass by pile type: "delete 2 at 9" takes the note on row 46 to row 44, right under the results.
            ResultSheetPlan shorter = PlanWith(BbsSheet(2, 10, 2, 1), recreate, allFound).Plan;
            Assert.Equal(new[] { RowChange.Delete(9, 2) }, shorter.RowChanges);
            Assert.Equal(shorter.Layout.LastRow + 7, Follow(46, shorter.RowChanges));

            // A header that differs only in case, or only by a space, is the module's.
            foreach (ExistingSheet same in new[]
            {
                WithHeaders(Written(BbsSheet()), "RebarX_MassByType", "member", "MASS"),
                WithHeaders(Written(BbsSheet()), "RebarX_MassByType", " Member", "Mass "),
            })
            {
                ResultSheetPlan cased = PlanWith(BbsSheet(), same).Plan;
                Assert.Null(cased.Refusal);
                Assert.Empty(cased.ChangedTables);
                Assert.Empty(cased.TablesToDelete);
                Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, Kept(cased));
            }

            // Under a former name: deleted under the name it has on the sheet, and created again under the module's.
            ResultSheet sheet = Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Schedule");
            ExistingSheet found = WithHeaders(Renamed(Written(BbsSheet()), "RebarX_BBS", "RebarX_Schedule"), "RebarX_Schedule", "Member", "Weight");
            Assert.Equal(new[] { ("RebarX_Schedule", "RebarX BBS") }, TablePairs(PlanWith(sheet, found).Plan.Refusal));
            ResultSheetPlan former = PlanWith(sheet, recreate, found).Plan;
            Assert.Null(former.Refusal);
            Assert.Equal(new[] { "RebarX_BBS" }, former.ChangedTables);
            Assert.Equal(new[] { "RebarX_Schedule" }, former.TablesToDelete);
            Assert.Equal(new[] { "RebarX_MassBySize", "RebarX_MassByType" }, Kept(former));
            Assert.Empty(former.DroppedTables);
        }

        [Fact]
        public void A_sheet_with_the_stamp_but_none_of_the_tables_is_rewritten_down_to_its_last_used_row()
        {
            object[,] stamp = StampValue2(Stamp());
            const ResultSheetAgreements withoutTables = ResultSheetAgreements.RewriteWithoutTables;
            // With no table of the module's to show where its results end, that is unknown until the user agrees that every
            // row from the stamp down is the module's.
            ExistingSheet bare = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 50), new ExistingTable[0], 50);
            ResultSheetRefusal unknown = PlanWith(BbsSheet(), bare).Plan.Refusal;
            Assert.Equal(ResultSheetRefusalKind.NoModuleTables, unknown.Kind);
            Assert.Equal("RebarX BBS", unknown.SheetName);
            Assert.Empty(unknown.Tables);
            Assert.Empty(unknown.Names);
            ResultSheetPlan plan = PlanWith(BbsSheet(), withoutTables, bare).Plan;
            Assert.Null(plan.Refusal);
            Assert.False(plan.CreatesSheet);
            Assert.Equal(new[] { RowChange.Delete(9, 11) }, plan.RowChanges);
            // Every row from under the stamp to the results' end is cleared and written again.
            Assert.Equal(new[] { new SheetRange(8, 39, 1, 3) }, plan.ClearRanges);

            Assert.Empty(PlanWith(BbsSheet(), withoutTables, new ExistingSheet("RebarX BBS", stamp, new ExistingTable[0], 6)).Plan.RowChanges);
            Assert.Empty(PlanWith(BbsSheet(), withoutTables, new ExistingSheet("RebarX BBS", stamp, new ExistingTable[0], 0)).Plan.RowChanges);

            // Agreed, a table of the user's anywhere sits among them.
            ExistingSheet notes = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 70),
                                                    new[] { new ExistingTable("Notes", 60, 1, NoteHeaders, 70) }, 70);
            ResultSheetPlan refused = PlanWith(BbsSheet(), withoutTables, notes).Plan;
            Assert.NotNull(refused.Refusal);
            Assert.Equal(ResultSheetRefusalKind.UserTableAmongResults, refused.Refusal.Kind);
            Assert.Equal("RebarX BBS", refused.Refusal.SheetName);
            Assert.Equal(new[] { ("Notes", "RebarX BBS") }, TablePairs(refused.Refusal));
            Assert.Equal("RebarX BBS", refused.SheetName);
            Assert.False(refused.CreatesSheet);

            // A sheet holding only a table of an earlier layout: the module's, so the old results end at its last row, and
            // the notes under them move with the results instead of being drawn into them. Fourteen rows go in under the
            // stamp, so the note on row 33 lands on row 47: the results end on row 39, and it stays eight rows under them.
            ExistingSheet onlyDropped = new ExistingSheet("RebarX BBS", StampValue2(Stamp(), resultsLastRow: 25),
                                                          new[] { new ExistingTable("RebarX_Old", 20, 1, NoteHeaders, 25) }, 33);
            ResultSheetPlan dropped = PlanWith(BbsSheet(droppedTables: new[] { "RebarX_Old" }), onlyDropped).Plan;
            Assert.Null(dropped.Refusal);
            Assert.Equal(new[] { "RebarX_Old" }, dropped.TablesToDelete);
            Assert.Equal(new[] { "RebarX_Old" }, dropped.DroppedTables);
            Assert.Empty(dropped.KeptTables);
            Assert.Equal(new[] { RowChange.Insert(8, 14) }, dropped.RowChanges);
            Assert.Equal(dropped.Layout.LastRow + 8, Follow(33, dropped.RowChanges));
            Assert.Equal(new[] { new SheetRange(8, 39, 1, 3) }, dropped.ClearRanges);
        }

        [Fact]
        public void The_module_s_sheet_at_2_is_rewritten_even_when_its_own_name_is_free()
        {
            var (plan, asked) = PlanWith(BbsSheet(), Users("Piles"), Written(BbsSheet(), name: "RebarX BBS (2)"));

            Assert.Equal("RebarX BBS (2)", plan.SheetName);
            Assert.False(plan.CreatesSheet);
            Assert.True(plan.IsDiverted);
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { "RebarX BBS (2)" }, asked);
        }

        [Fact]
        public void A_renamed_result_sheet_is_refused_without_inspecting_any_sheet()
        {
            var (plan, asked) = PlanWith(BbsSheet(), Written(BbsSheet(), name: "BBS rev A"));

            Assert.NotNull(plan.Refusal);
            Assert.Equal(ResultSheetRefusalKind.TablesElsewhere, plan.Refusal.Kind);
            Assert.Null(plan.Refusal.SheetName);
            Assert.Equal(new[]
            {
                ("RebarX_BBS", "BBS rev A"),
                ("RebarX_MassBySize", "BBS rev A"),
                ("RebarX_MassByType", "BBS rev A"),
            }, TablePairs(plan.Refusal));
            Assert.Empty(plan.Refusal.Names);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.False(plan.CreatesSheet);
            Assert.False(plan.IsDiverted);
            Assert.Null(plan.OldStamp);
            Assert.Empty(asked);
        }

        [Fact]
        public void A_result_table_on_another_sheet_is_refused_without_inspecting_any_sheet()
        {
            ExistingSheet written = Written(BbsSheet());
            ExistingSheet withoutType = new ExistingSheet(written.Name, written.StampValue2,
                                                          written.Tables.Where(t => t.Name != "RebarX_MassByType").ToList(),
                                                          written.LastUsedRow);
            ExistingSheet notes = Users("Notes", 20, new ExistingTable("RebarX_MassByType", 2, 1, Headers, 6));

            var (plan, asked) = PlanWith(BbsSheet(), withoutType, notes);

            Assert.NotNull(plan.Refusal);
            Assert.Equal(ResultSheetRefusalKind.TablesElsewhere, plan.Refusal.Kind);
            Assert.Null(plan.Refusal.SheetName);
            Assert.Equal(new[] { ("RebarX_MassByType", "Notes") }, TablePairs(plan.Refusal));
            Assert.Empty(asked);
        }

        [Fact]
        public void Result_tables_split_across_two_module_sheets_are_refused_without_inspecting_any_sheet()
        {
            ExistingSheet written = Written(BbsSheet());
            ExistingSheet first = new ExistingSheet("RebarX BBS", written.StampValue2,
                                                    written.Tables.Where(t => t.Name == "RebarX_BBS").ToList(),
                                                    written.LastUsedRow);
            ExistingSheet second = new ExistingSheet("RebarX BBS (2)", written.StampValue2,
                                                     written.Tables.Where(t => t.Name != "RebarX_BBS").ToList(),
                                                     written.LastUsedRow);

            var (plan, asked) = PlanWith(BbsSheet(), first, second);

            Assert.NotNull(plan.Refusal);
            Assert.Equal(ResultSheetRefusalKind.TablesElsewhere, plan.Refusal.Kind);
            Assert.Null(plan.Refusal.SheetName);
            Assert.Equal(new[]
            {
                ("RebarX_BBS", "RebarX BBS"),
                ("RebarX_MassBySize", "RebarX BBS (2)"),
                ("RebarX_MassByType", "RebarX BBS (2)"),
            }, TablePairs(plan.Refusal));
            Assert.Empty(asked);
        }

        [Fact]
        public void An_edited_stamp_on_the_sheet_holding_the_tables_is_refused()
        {
            ExistingSheet written = Written(BbsSheet());
            ExistingSheet edited = new ExistingSheet(written.Name, With(StampValue2(Stamp()), 3, 3, "not a fingerprint"),
                                                     written.Tables, written.LastUsedRow);

            ResultSheetPlan plan = PlanWith(BbsSheet(), edited).Plan;

            Assert.NotNull(plan.Refusal);
            Assert.Equal(ResultSheetRefusalKind.StampUnreadable, plan.Refusal.Kind);
            Assert.Equal("RebarX BBS", plan.Refusal.SheetName);
            Assert.Empty(plan.Refusal.Tables);
            Assert.Empty(plan.Refusal.Names);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.False(plan.CreatesSheet);
        }

        [Fact]
        public void A_cleared_A1_on_the_sheet_holding_the_tables_is_still_refused_as_an_unreadable_stamp()
        {
            ExistingSheet written = Written(BbsSheet());
            ExistingSheet cleared = new ExistingSheet(written.Name, With(StampValue2(Stamp()), 1, 1, null),
                                                      written.Tables, written.LastUsedRow);

            ResultSheetPlan plan = PlanWith(BbsSheet(), cleared).Plan;

            Assert.NotNull(plan.Refusal);
            Assert.Equal(ResultSheetRefusalKind.StampUnreadable, plan.Refusal.Kind);
            Assert.Equal("RebarX BBS", plan.Refusal.SheetName);
            Assert.False(plan.CreatesSheet);
        }

        [Fact]
        public void A_sheet_whose_A1_is_the_title_with_an_unreadable_stamp_and_no_module_tables_is_refused()
        {
            ExistingSheet found = new ExistingSheet("RebarX BBS", With(StampValue2(Stamp()), 3, 3, "not a fingerprint"),
                                                    new ExistingTable[0], 40);

            ResultSheetPlan plan = PlanWith(BbsSheet(), found).Plan;

            Assert.NotNull(plan.Refusal);
            Assert.Equal(ResultSheetRefusalKind.StampUnreadable, plan.Refusal.Kind);
            Assert.Equal("RebarX BBS", plan.Refusal.SheetName);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.False(plan.CreatesSheet);
        }

        [Fact]
        public void A_defined_name_holding_a_table_name_refuses_the_write()
        {
            var workbook = new WorkbookNames(new string[0], new WorkbookTable[0], new[] { "rebarx_bbs" });

            ResultSheetPlan plan = ResultSheetPlanner.Plan(Stamp(), BbsSheet(), workbook, n => throw new InvalidOperationException());

            Assert.NotNull(plan.Refusal);
            Assert.Equal(ResultSheetRefusalKind.NameTaken, plan.Refusal.Kind);
            Assert.Null(plan.Refusal.SheetName);
            Assert.Empty(plan.Refusal.Tables);
            Assert.Equal(new[] { "RebarX_BBS" }, plan.Refusal.Names);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.False(plan.CreatesSheet);
            Assert.False(plan.IsDiverted);

            // On a rewrite, only tables the plan would create are checked; kept tables already exist.
            ExistingSheet written = Written(BbsSheet());
            ExistingSheet withoutType = new ExistingSheet(written.Name, written.StampValue2,
                                                          written.Tables.Where(t => t.Name != "RebarX_MassByType").ToList(),
                                                          written.LastUsedRow);
            WorkbookTable[] tablesOnSheet = withoutType.Tables.Select(t => new WorkbookTable(t.Name, withoutType.Name)).ToArray();

            var keptOnly = new WorkbookNames(new[] { withoutType.Name }, tablesOnSheet, new[] { "rebarx_bbs" });
            Assert.Null(ResultSheetPlanner.Plan(Stamp(), BbsSheet(), keptOnly, n => withoutType).Refusal);

            var createdTaken = new WorkbookNames(new[] { withoutType.Name }, tablesOnSheet, new[] { "rebarx_bbs", "rebarx_massbytype" });
            ResultSheetPlan rewriteRefused = ResultSheetPlanner.Plan(Stamp(), BbsSheet(), createdTaken, n => withoutType);
            Assert.NotNull(rewriteRefused.Refusal);
            Assert.Equal(ResultSheetRefusalKind.NameTaken, rewriteRefused.Refusal.Kind);
            Assert.Equal(new[] { "RebarX_MassByType" }, rewriteRefused.Refusal.Names);
        }

        [Fact]
        public void A_kept_table_to_be_renamed_is_checked_against_the_defined_names()
        {
            // The schedule is found under its former name, so the plan renames it, and Excel refuses a rename to a name a
            // defined name holds.
            ExistingSheet renamed = Renamed(Written(BbsSheet()), "RebarX_BBS", "RebarX_Schedule");
            var workbook = new WorkbookNames(new[] { renamed.Name }, renamed.Tables.Select(t => new WorkbookTable(t.Name, renamed.Name)).ToArray(),
                                             new[] { "rebarx_bbs" });

            ResultSheetPlan plan = ResultSheetPlanner.Plan(Stamp(), Formerly(BbsSheet(), "RebarX_BBS", "RebarX_Schedule"), workbook, n => renamed);

            Assert.NotNull(plan.Refusal);
            Assert.Equal(ResultSheetRefusalKind.NameTaken, plan.Refusal.Kind);
            Assert.Null(plan.Refusal.SheetName);
            Assert.Equal(new[] { "RebarX_BBS" }, plan.Refusal.Names);
            Assert.Equal("RebarX BBS", plan.SheetName);
            Assert.False(plan.CreatesSheet);
            Assert.False(plan.IsDiverted);
            Assert.Null(plan.OldStamp);
        }

        [Fact]
        public void A_set_refuses_a_name_two_sheets_claim_however_each_claims_it()
        {
            // One sheet's table is another's dropped name.
            ResultSheet bbs = BbsSheet();
            ResultSheet masses = new ResultSheet("RebarX Masses", new[] { new ResultBlock("Masses", null, Bbs.Table("RebarX_Masses", 1)) });
            ResultSheet drops = new ResultSheet("RebarX Masses", masses.Blocks, droppedTables: new[] { "rebarx_bbs" });
            ArgumentException dropped = Assert.Throws<ArgumentException>(() => new ResultSheetSet(Stamp(), new[] { bbs, drops }));
            Assert.StartsWith("Two sheets claim the table name 'rebarx_bbs'.", dropped.Message);
            Assert.Equal("sheets", dropped.ParamName);

            // The same as another's former name.
            ArgumentException had = Assert.Throws<ArgumentException>(() => new ResultSheetSet(Stamp(), new[] { bbs, Formerly(masses, "RebarX_Masses", "REBARX_BBS") }));
            Assert.StartsWith("Two sheets claim the table name 'REBARX_BBS'.", had.Message);
            Assert.Equal("sheets", had.ParamName);

            // One name both sheets drop.
            ResultSheet details = new ResultSheet("RebarX Details", new[] { new ResultBlock("Details", null, Bbs.Table("RebarX_Details", 1)) },
                                                  droppedTables: new[] { "RebarX_Old" });
            ResultSheet bothDrop = new ResultSheet("RebarX Masses", masses.Blocks, droppedTables: new[] { "RebarX_Old" });
            ArgumentException both = Assert.Throws<ArgumentException>(() => new ResultSheetSet(Stamp(), new[] { bothDrop, details }));
            Assert.StartsWith("Two sheets claim the table name 'RebarX_Old'.", both.Message);
            Assert.Equal("sheets", both.ParamName);

            // Two tables' own names are still reported as held, and names no other sheet claims pass, former and dropped alike.
            ResultSheet clash = new ResultSheet("RebarX Details", new[] { new ResultBlock("Details", null, Bbs.Table("REBARX_BBS", 1)) });
            Assert.StartsWith("Two sheets hold a table named 'REBARX_BBS'.", Assert.Throws<ArgumentException>(() => new ResultSheetSet(Stamp(), new[] { bbs, clash })).Message);
            Assert.Equal(2, new ResultSheetSet(Stamp(), new[]
            {
                bbs, Formerly(new ResultSheet("RebarX Masses", masses.Blocks, droppedTables: new[] { "RebarX_Old" }), "RebarX_Masses", "RebarX_MassesOld"),
            }).Sheets.Count);
        }

        [Fact]
        public void WorkbookTable_and_WorkbookNames_check_their_arguments()
        {
            Assert.Throws<ArgumentException>("name", () => new WorkbookTable(null, "RebarX BBS"));
            Assert.Throws<ArgumentException>("name", () => new WorkbookTable(" ", "RebarX BBS"));
            Assert.Throws<ArgumentException>("sheetName", () => new WorkbookTable("RebarX_BBS", null));
            Assert.Throws<ArgumentException>("sheetName", () => new WorkbookTable("RebarX_BBS", " "));

            Assert.Throws<ArgumentNullException>("sheetNames", () => new WorkbookNames(null, new WorkbookTable[0], new string[0]));
            Assert.Throws<ArgumentNullException>("tables", () => new WorkbookNames(new string[0], null, new string[0]));
            Assert.Throws<ArgumentNullException>("definedNames", () => new WorkbookNames(new string[0], new WorkbookTable[0], null));

            Assert.Throws<ArgumentException>("sheetNames", () => new WorkbookNames(new[] { "Piles", null }, new WorkbookTable[0], new string[0]));
            Assert.Throws<ArgumentException>("tables", () => new WorkbookNames(new[] { "Piles" }, new WorkbookTable[] { null }, new string[0]));
            Assert.Throws<ArgumentException>("definedNames", () => new WorkbookNames(new[] { "Piles" }, new WorkbookTable[0], new string[] { null }));
            Assert.Throws<ArgumentException>("tables", () => new WorkbookNames(
                new[] { "RebarX BBS" },
                new[] { new WorkbookTable("RebarX_BBS", "RebarX BBS"), new WorkbookTable("rebarx_bbs", "RebarX BBS") },
                new string[0]));
            Assert.Throws<ArgumentException>("tables", () => new WorkbookNames(
                new[] { "Piles" },
                new[] { new WorkbookTable("RebarX_BBS", "RebarX BBS") },
                new string[0]));
        }

        [Fact]
        public void The_host_s_tables_must_match_the_workbook_s()
        {
            var workbook = new WorkbookNames(
                new[] { "RebarX BBS" },
                new[] { new WorkbookTable("RebarX_BBS", "RebarX BBS") },
                new string[0]);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(
                () => ResultSheetPlanner.Plan(Stamp(), BbsSheet(), workbook, n => Written(BbsSheet())));

            Assert.Equal("The host's tables on 'RebarX BBS' differ from the workbook's.", thrown.Message);
        }

        [Fact]
        public void Every_kept_table_lands_on_its_new_header_and_what_lies_under_the_results_stays_right_under_them()
        {
            var random = new Random(20261213);
            int moves = 0, onRow8 = 0, touching = 0;
            for (int run = 0; run < 400; run++)
            {
                (ResultStamp stamp, ResultSheet after) = RandomSheet(random);
                (ResultStamp oldStamp, ResultSheet old) = RandomSheet(random);
                ExistingSheet found = Disturbed(Written(oldStamp, old), random);
                // With no table of the module's on the sheet, the user agreed that every row from the stamp down is the module's.
                ResultSheetPlan plan = PlanWith(stamp, after, found.Tables.Count == 0 ? ResultSheetAgreements.RewriteWithoutTables : ResultSheetAgreements.None,
                                                new[] { found }).Plan;
                string context = "run " + run;

                if (found.Tables.Count > 0 && found.Tables[0].HeaderRow == ResultStampRead.Rows + 1) onRow8++;
                if (found.Tables.Zip(found.Tables.Skip(1), (a, b) => a.LastRow + 1 == b.HeaderRow).Any(x => x)) touching++;

                Assert.False(plan.CreatesSheet, context);
                Assert.True(plan.Refusal == null, context + ": " + plan.Refusal?.Kind);
                Assert.All(plan.RowChanges, change => Assert.True(change.Row >= 8 && change.Count > 0, context + ": " + change));
                for (int row = 1; row <= 7; row++)
                    Assert.Equal(row, Follow(row, plan.RowChanges));

                List<ExistingTable> kept = plan.KeptTables.Select(k => found.Tables.Single(t => t.Name == k.FoundName)).ToList();
                var places = after.Blocks.Select((b, i) => (b.Table, Place: plan.Layout.Blocks[i]))
                    .Where(x => x.Table != null).ToDictionary(x => x.Table.Name, x => x.Place);
                Dictionary<string, int> headers = places.ToDictionary(p => p.Key, p => p.Value.HeaderRow);

                // Each kept table lands on its new header, and says where it was and where it lands.
                foreach (KeptTable k in plan.KeptTables)
                {
                    ExistingTable table = kept.Single(t => t.Name == k.FoundName);
                    ResultBlockLayout place = places[k.Name];
                    Assert.True(place.HeaderRow == Follow(table.HeaderRow, plan.RowChanges), context + ": " + k.Name);
                    Assert.Equal((table.HeaderRow, table.LastRow), (k.OldHeaderRow, k.OldLastRow));
                    Assert.Equal((place.HeaderRow, place.LastRow), (k.NewHeaderRow, k.NewLastRow));
                    Assert.Equal(place.LastRow - place.HeaderRow < table.LastRow - table.HeaderRow, k.ResizeBeforeRowChanges);
                }

                // Rule 3: rows change in the gaps, never through a table. While they change, a kept table spans its
                // header and the shorter of its two heights, since one that shrinks is resized first and one that grows last.
                var spans = plan.KeptTables.Select(k => (k.Name, Header: k.OldHeaderRow,
                        Last: k.OldHeaderRow + Math.Min(k.OldLastRow - k.OldHeaderRow, k.NewLastRow - k.NewHeaderRow) - 1))
                    .Concat(found.Tables.Where(t => !headers.ContainsKey(t.Name)).Select(t => (t.Name, Header: t.HeaderRow, Last: t.LastRow)))
                    .ToList();
                foreach (RowChange change in plan.RowChanges)
                {
                    foreach (var span in spans)
                    {
                        bool cuts = change.Kind == RowChangeKind.Insert
                            ? span.Header < change.Row && change.Row <= span.Last
                            : change.Row <= span.Last && span.Header < change.Row + change.Count;
                        Assert.False(cuts, context + ": " + change + " cuts " + span.Name + " on rows " + span.Header + " to " + span.Last);
                    }
                    RowChange[] one = { change };
                    spans = spans.Select(s => (s.Name, Header: Follow(s.Header, one), Last: Follow(s.Last, one))).ToList();
                }

                string[] keptNames = plan.KeptTables.Select(k => k.Name).ToArray();
                Assert.Equal(after.Tables.Select(t => t.Name).Where(n => keptNames.Contains(n)), keptNames);
                Assert.Empty(keptNames.Intersect(plan.TablesToDelete));
                Assert.All(found.Tables.Where(t => headers.ContainsKey(t.Name)),
                           t => Assert.True(keptNames.Contains(t.Name) ^ plan.TablesToDelete.Contains(t.Name), context));
                Assert.Empty(plan.ChangedTables);
                Assert.Empty(plan.DroppedTables);

                // Cleared: every cell from row 8 to the results' end and as wide as the layout, but none of a kept
                // table's at its new place, and no cell twice.
                var cleared = new HashSet<(int Row, int Column)>();
                foreach (SheetRange range in plan.ClearRanges)
                {
                    Assert.True(range.FirstRow >= 8 && range.LastRow <= plan.Layout.LastRow, context + ": " + range);
                    Assert.True(range.FirstColumn >= 1 && range.LastColumn <= plan.Layout.ColumnCount, context + ": " + range);
                    for (int r = range.FirstRow; r <= range.LastRow; r++)
                        for (int c = range.FirstColumn; c <= range.LastColumn; c++)
                            Assert.True(cleared.Add((r, c)), context + ": " + range + " clears a cell twice");
                }
                int keptCells = 0;
                foreach (KeptTable k in plan.KeptTables)
                {
                    for (int r = k.NewHeaderRow; r <= k.NewLastRow; r++)
                        for (int c = 1; c <= after.Tables.Single(t => t.Name == k.Name).Columns.Count; c++)
                            Assert.False(cleared.Contains((r, c)), context + ": " + k.Name + " is cleared on its own cells");
                    keptCells += (k.NewLastRow - k.NewHeaderRow + 1) * after.Tables.Single(t => t.Name == k.Name).Columns.Count;
                }
                Assert.Equal((plan.Layout.LastRow - ResultStampRead.Rows) * plan.Layout.ColumnCount, cleared.Count + keptCells);

                // Where the old results end, as the stamp's results row says (Disturbed): under the lowest of the module's
                // tables on the sheet, kept or not, "Notes" being the user's; with none on the sheet, at the last row used.
                int oldEnd = found.Tables.Where(t => t.Name != "Notes").Select(t => t.LastRow).DefaultIfEmpty(found.LastUsedRow).Max();
                Assert.True(oldEnd == plan.OldStamp.ResultsLastRow, context);
                // Nothing of the old results is left under the new ones.
                Assert.True(Follow(oldEnd, plan.RowChanges) <= plan.Layout.LastRow, context);
                if (found.LastUsedRow > oldEnd)
                {
                    Assert.True(plan.Layout.LastRow + 1 == Follow(oldEnd + 1, plan.RowChanges), context);
                    Assert.True(plan.Layout.LastRow + found.LastUsedRow - oldEnd == Follow(found.LastUsedRow, plan.RowChanges), context);
                }
                if (plan.RowChanges.Count > 0) moves++;
            }
            Assert.True(moves > 300, "only " + moves + " runs moved rows");
            // The sheet is left with its first table right under the stamp, and with two tables touching.
            Assert.True(onRow8 > 0 && touching > 0, "first table on row 8 in " + onRow8 + " runs, tables touching in " + touching);
        }

        private static (ResultStamp Stamp, ResultSheet Sheet) RandomSheet(Random random)
        {
            ResultSheet sheet = BbsSheet(random.Next(0, 6), random.Next(0, 40), random.Next(0, 8), random.Next(0, 8));
            return (Stamp(Enumerable.Repeat(Tolerance, random.Next(0, 4)).ToArray()), sheet);
        }

        // The sheet as a user may have left it without moving a table, which refuses the write (tested apart): rows
        // inserted or deleted above the first table, never above row 8, and between the tables, which may be left
        // touching; a table deleted; and sometimes notes and a table of their own under the results. The stamp's results
        // row is where an earlier layout's write leaves it: under the lowest of the module's tables on the sheet, and at
        // the last row used with none.
        private static ExistingSheet Disturbed(ExistingSheet written, Random random)
        {
            var tables = new List<ExistingTable>();
            int shift = random.Next(ResultStampRead.Rows + 1 - written.Tables[0].HeaderRow, 4);
            int placedLast = 0;
            foreach (ExistingTable table in written.Tables)
            {
                if (random.Next(10) == 0) continue;
                // Rows taken out between two tables, down to none left, or put in.
                if (placedLast > 0) shift += random.Next(placedLast + 1 - table.HeaderRow - shift, 4);
                tables.Add(new ExistingTable(table.Name, table.HeaderRow + shift, 1, table.Headers, table.LastRow + shift));
                placedLast = table.LastRow + shift;
            }

            // A table of the user's goes under the results only when one of the module's is on the sheet to show where
            // they end; with none, every row from the stamp down counts as the module's, and a table among them refuses
            // the write (tested apart).
            int last = tables.Count == 0 ? written.LastUsedRow + shift : tables.Max(t => t.LastRow);
            int below = random.Next(3) == 0 ? random.Next(1, 12) : 0;
            if (below > 3 && tables.Count > 0) tables.Add(new ExistingTable("Notes", last + 2, 1, NoteHeaders, last + below));
            int resultsLastRow = tables.Count == 0 ? last + below : last;
            object[,] stamp = With((object[,])written.StampValue2, 7, 3, resultsLastRow.ToString(CultureInfo.InvariantCulture));
            return new ExistingSheet(written.Name, stamp, tables, last + below);
        }
    }
}
