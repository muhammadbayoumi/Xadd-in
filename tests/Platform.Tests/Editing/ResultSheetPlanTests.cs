using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Bbs;

namespace Platform.Tests.Editing
{
    public class ResultSheetPlanTests
    {
        private static readonly KeyValuePair<string, string> Tolerance = new KeyValuePair<string, string>("Matching tolerance", "5 mm");

        private static (ResultSheetPlan Plan, List<string> Asked) PlanWith(ResultStamp stamp, ResultSheet sheet, params ExistingSheet[] existing)
        {
            Dictionary<string, ExistingSheet> byName = existing.ToDictionary(e => e.Name, StringComparer.Ordinal);
            var asked = new List<string>();
            ResultSheetPlan plan = ResultSheetPlanner.Plan(stamp, sheet, Workbook(existing), name =>
            {
                asked.Add(name);
                return byName[name];
            });
            return (plan, asked);
        }

        private static (ResultSheetPlan Plan, List<string> Asked) PlanWith(ResultSheet sheet, params ExistingSheet[] existing)
            => PlanWith(Stamp(), sheet, existing);

        private static WorkbookNames Sheets(params string[] names) =>
            new WorkbookNames(names, new WorkbookTable[0], new string[0]);

        private static (string Name, string SheetName)[] TablePairs(ResultSheetRefusal refusal) =>
            refusal.Tables.Select(t => (t.Name, t.SheetName)).ToArray();

        private static string[] Places(ResultSheetLayout layout) =>
            layout.Blocks.Select(b => $"title {b.TitleRow}, lines {b.LineCount}, header {b.HeaderRow}, body {b.BodyRowCount}, total {b.TotalRow}, last {b.LastRow}")
                  .ToArray();

        [Fact]
        public void The_BBS_sheet_lays_out_as_its_page_draws_it()
        {
            ResultSheetLayout layout = ResultSheetLayout.Of(Stamp(), BbsSheet(summaryLines: 2, scheduleRows: 10, bySize: 2, byType: 3));

            Assert.Equal(7, layout.StampLastRow);
            Assert.Equal(new[]
            {
                "title 9, lines 2, header 0, body 0, total 0, last 11",
                "title 13, lines 1, header 15, body 10, total 0, last 25",
                "title 27, lines 0, header 28, body 2, total 31, last 31",
                "title 33, lines 0, header 34, body 3, total 38, last 38",
            }, Places(layout));
            Assert.Equal(38, layout.LastRow);
            Assert.Equal(3, layout.ColumnCount);
        }

        [Fact]
        public void An_empty_table_keeps_one_row_and_the_module_s_stamp_rows_push_the_blocks_down()
        {
            ResultSheetLayout layout = ResultSheetLayout.Of(Stamp(Tolerance, Tolerance), BbsSheet(summaryLines: 0, scheduleRows: 0, bySize: 0, byType: 1));

            Assert.Equal(9, layout.StampLastRow);
            Assert.Equal(new[]
            {
                "title 11, lines 0, header 0, body 0, total 0, last 11",
                "title 13, lines 1, header 15, body 1, total 0, last 16",
                "title 18, lines 0, header 19, body 1, total 21, last 21",
                "title 23, lines 0, header 24, body 1, total 26, last 26",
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
            // The stamp's 7 rows and a blank; the lines from row 10; a blank, then the table's title, header and one empty row.
            ResultSheet Lines(int count) => new ResultSheet("RebarX BBS", new[]
            {
                new ResultBlock("Summary", Enumerable.Repeat("x", count).ToList()),
                new ResultBlock("Schedule", null, Bbs.Table("RebarX_BBS", 0)),
            });

            Assert.Equal(1048576, ResultSheetLayout.Of(Stamp(), Lines(1048563)).LastRow);
            Assert.Throws<ArgumentException>(() => ResultSheetLayout.Of(Stamp(), Lines(1048564)));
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
            Assert.Equal(38, plan.Layout.LastRow);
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
                new[] { new ExistingTable("RebarX_BBS", 15, 1, 2, 25), new ExistingTable("rebarx_bbs", 30, 1, 2, 35) }, 35));
            Assert.Throws<ArgumentException>(() => new ExistingSheet("RebarX BBS", null, new ExistingTable[] { null }, 35));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingSheet("RebarX BBS", null, new ExistingTable[0], -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingTable("RebarX_BBS", 15, 1, 2, 14));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingTable("RebarX_BBS", 0, 1, 2, 14));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingTable("RebarX_BBS", 15, 0, 2, 25));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingTable("RebarX_BBS", 15, 16384, 2, 25));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingTable("RebarX_BBS", 15, 1, 0, 25));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingTable("RebarX_BBS", 15, 1, 2, 1048577));
            Assert.Throws<ArgumentException>(() => new ExistingTable(" ", 15, 1, 2, 25));
            Assert.Equal(1048576, new ExistingTable("RebarX_BBS", 15, 16383, 2, 1048576).LastRow);
            Assert.Throws<ArgumentException>(() => new ExistingSheet(" ", null, new ExistingTable[0], 35));
            Assert.Throws<ArgumentException>(() => new ExistingSheet("RebarX BBS", null, null, 35));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExistingSheet("RebarX BBS", null, new ExistingTable[0], 1048577));
            Assert.Equal(1048576, new ExistingSheet("RebarX BBS", null, new ExistingTable[0], 1048576).LastUsedRow);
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
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, plan.KeptTables);
        }

        [Fact]
        public void A_rewrite_inserts_and_deletes_whole_rows_from_the_bottom_up_so_each_kept_table_lands_on_its_new_header()
        {
            // Two more summary lines, three fewer schedule rows, one more mass by bar size.
            ResultSheetPlan plan = PlanWith(BbsSheet(4, 7, 3, 3), Written(BbsSheet(2, 10, 2, 3))).Plan;

            Assert.Equal(new[] { RowChange.Insert(32, 1), RowChange.Delete(23, 3), RowChange.Insert(7, 2) }, plan.RowChanges);
            Assert.Equal(new[] { 17, 27, 34 }, plan.Layout.Blocks.Skip(1).Select(b => b.HeaderRow));
            Assert.Equal(new[] { 17, 27, 34 }, new[] { 15, 28, 34 }.Select(row => Follow(row, plan.RowChanges)));
            Assert.Equal("insert 1 at 32", plan.RowChanges[0].ToString());
            Assert.Equal("delete 3 at 23", plan.RowChanges[1].ToString());
        }

        [Fact]
        public void Rows_under_the_results_move_with_them_only_when_something_lies_there()
        {
            // Six more rows of mass by pile type, at the very end.
            Assert.Empty(PlanWith(BbsSheet(2, 10, 2, 9), Written(BbsSheet(2, 10, 2, 3))).Plan.RowChanges);

            ResultSheetPlan moved = PlanWith(BbsSheet(2, 10, 2, 9), Written(BbsSheet(2, 10, 2, 3), below: 5)).Plan;
            Assert.Equal(new[] { RowChange.Insert(39, 6) }, moved.RowChanges);
            Assert.Equal(45, Follow(39, moved.RowChanges));

            // Two fewer: the old last rows go, and whatever lay under them moves up to right under the results.
            ResultSheetPlan shrunk = PlanWith(BbsSheet(2, 10, 2, 1), Written(BbsSheet(2, 10, 2, 3), below: 5)).Plan;
            Assert.Equal(new[] { RowChange.Delete(37, 2) }, shrunk.RowChanges);
            Assert.Equal(37, Follow(39, shrunk.RowChanges));
        }

        [Fact]
        public void A_user_s_table_among_the_results_refuses_the_write_but_one_under_them_moves_with_them()
        {
            ResultSheetPlan among = PlanWith(BbsSheet(), Written(BbsSheet(), userTables: new ExistingTable("Notes", 20, 6, 2, 22))).Plan;
            Assert.NotNull(among.Refusal);
            Assert.Equal(ResultSheetRefusalKind.UserTableAmongResults, among.Refusal.Kind);
            Assert.Equal("RebarX BBS", among.Refusal.SheetName);
            Assert.Equal(new[] { ("Notes", "RebarX BBS") }, TablePairs(among.Refusal));
            Assert.Empty(among.Refusal.Names);
            Assert.Equal("RebarX BBS", among.SheetName);
            Assert.False(among.CreatesSheet);
            Assert.False(among.IsDiverted);
            Assert.Null(among.OldStamp);

            // The results end on row 38, the last row of the last table kept: a header there is among them, one under it is not.
            ResultSheetPlan onRow38 = PlanWith(BbsSheet(), Written(BbsSheet(), below: 2, userTables: new ExistingTable("Notes", 38, 6, 2, 40))).Plan;
            Assert.NotNull(onRow38.Refusal);
            Assert.Equal(ResultSheetRefusalKind.UserTableAmongResults, onRow38.Refusal.Kind);
            Assert.Equal("RebarX BBS", onRow38.Refusal.SheetName);
            Assert.Equal(new[] { ("Notes", "RebarX BBS") }, TablePairs(onRow38.Refusal));
            Assert.False(onRow38.CreatesSheet);

            ResultSheetPlan onRow39 = PlanWith(BbsSheet(), Written(BbsSheet(), below: 2, userTables: new ExistingTable("Notes", 39, 6, 2, 40))).Plan;
            Assert.Null(onRow39.Refusal);
            Assert.False(onRow39.CreatesSheet);

            ExistingSheet found = Written(BbsSheet(2, 10, 2, 3), below: 15, userTables: new ExistingTable("Notes", 45, 1, 3, 53));
            ResultSheetPlan under = PlanWith(BbsSheet(4, 10, 2, 3), found).Plan;
            Assert.Null(under.Refusal);
            Assert.False(under.CreatesSheet);
            Assert.Equal(new[] { RowChange.Insert(7, 2) }, under.RowChanges);
            Assert.Equal(47, Follow(45, under.RowChanges));
        }

        [Fact]
        public void A_module_table_off_column_A_inside_the_stamp_or_out_of_order_is_deleted_then_created()
        {
            object[,] stamp = StampValue2(Stamp());
            ExistingSheet moved = new ExistingSheet("RebarX BBS", stamp, new[]
            {
                new ExistingTable("rebarx_bbs", 15, 1, 2, 25),
                new ExistingTable("RebarX_MassBySize", 28, 2, 2, 31),
                new ExistingTable("RebarX_MassByType", 34, 1, 2, 38),
            }, 38);
            ResultSheetPlan plan = PlanWith(BbsSheet(), moved).Plan;
            Assert.Equal(new[] { "RebarX_MassBySize" }, plan.TablesToDelete);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassByType" }, plan.KeptTables);
            Assert.Empty(plan.RowChanges);

            ExistingSheet outOfOrder = new ExistingSheet("RebarX BBS", stamp, new[]
            {
                new ExistingTable("RebarX_MassByType", 8, 1, 2, 12),
                new ExistingTable("RebarX_BBS", 20, 1, 2, 30),
                new ExistingTable("RebarX_MassBySize", 32, 1, 2, 35),
            }, 40);
            plan = PlanWith(BbsSheet(), outOfOrder).Plan;
            Assert.Equal(new[] { "RebarX_MassByType" }, plan.TablesToDelete);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize" }, plan.KeptTables);
            Assert.Equal(new[] { 15, 28 }, new[] { 20, 32 }.Select(row => Follow(row, plan.RowChanges)));

            ExistingSheet inStamp = new ExistingSheet("RebarX BBS", stamp, new[] { new ExistingTable("RebarX_BBS", 6, 1, 2, 9) }, 9);
            plan = PlanWith(BbsSheet(), inStamp).Plan;
            Assert.Equal(new[] { "RebarX_BBS" }, plan.TablesToDelete);
            Assert.Empty(plan.KeptTables);
        }

        [Fact]
        public void A_sheet_with_the_stamp_but_none_of_the_tables_is_rewritten_down_to_its_last_used_row()
        {
            object[,] stamp = StampValue2(Stamp());
            ResultSheetPlan plan = PlanWith(BbsSheet(), new ExistingSheet("RebarX BBS", stamp, new ExistingTable[0], 50)).Plan;
            Assert.False(plan.CreatesSheet);
            Assert.Equal(new[] { RowChange.Delete(8, 12) }, plan.RowChanges);

            Assert.Empty(PlanWith(BbsSheet(), new ExistingSheet("RebarX BBS", stamp, new ExistingTable[0], 6)).Plan.RowChanges);
            Assert.Empty(PlanWith(BbsSheet(), new ExistingSheet("RebarX BBS", stamp, new ExistingTable[0], 0)).Plan.RowChanges);

            // With no table of the module's to show where its results end, a table of the user's anywhere sits among them.
            ExistingSheet notes = new ExistingSheet("RebarX BBS", stamp, new[] { new ExistingTable("Notes", 60, 1, 2, 70) }, 70);
            ResultSheetPlan refused = PlanWith(BbsSheet(), notes).Plan;
            Assert.NotNull(refused.Refusal);
            Assert.Equal(ResultSheetRefusalKind.UserTableAmongResults, refused.Refusal.Kind);
            Assert.Equal("RebarX BBS", refused.Refusal.SheetName);
            Assert.Equal(new[] { ("Notes", "RebarX BBS") }, TablePairs(refused.Refusal));
            Assert.Equal("RebarX BBS", refused.SheetName);
            Assert.False(refused.CreatesSheet);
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
            ExistingSheet notes = Users("Notes", 20, new ExistingTable("RebarX_MassByType", 2, 1, 2, 6));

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
            int moves = 0;
            for (int run = 0; run < 400; run++)
            {
                (ResultStamp stamp, ResultSheet after) = RandomSheet(random);
                (ResultStamp oldStamp, ResultSheet old) = RandomSheet(random);
                ExistingSheet found = Disturbed(Written(oldStamp, old), random);
                ResultSheetPlan plan = PlanWith(stamp, after, found).Plan;
                string context = "run " + run;

                Assert.False(plan.CreatesSheet, context);
                Assert.All(plan.RowChanges, change => Assert.True(change.Row >= 7 && change.Count > 0, context + ": " + change));
                for (int row = 1; row <= 6; row++)
                    Assert.Equal(row, Follow(row, plan.RowChanges));

                List<ExistingTable> kept = plan.KeptTables.Select(name => found.Tables.Single(t => t.Name == name)).ToList();
                Dictionary<string, int> headers = after.Blocks.Select((b, i) => (b.Table, plan.Layout.Blocks[i].HeaderRow))
                    .Where(x => x.Table != null).ToDictionary(x => x.Table.Name, x => x.HeaderRow);
                foreach (ExistingTable table in kept)
                    Assert.True(headers[table.Name] == Follow(table.HeaderRow, plan.RowChanges), context + ": " + table.Name);

                // Rule 3: rows change in the gaps, never through a table. While they change, a kept table spans its
                // header and the shorter of its two heights, since one that shrinks is resized first and one that grows last.
                Dictionary<string, int> heights = after.Blocks.Select((b, i) => (b.Table, Place: plan.Layout.Blocks[i]))
                    .Where(x => x.Table != null).ToDictionary(x => x.Table.Name, x => x.Place.LastRow - x.Place.HeaderRow + 1);
                var spans = kept.Select(t => (t.Name, Header: t.HeaderRow, Last: t.HeaderRow + Math.Min(t.LastRow - t.HeaderRow + 1, heights[t.Name]) - 1))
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

                Assert.Equal(after.Tables.Select(t => t.Name).Where(plan.KeptTables.Contains), plan.KeptTables);
                Assert.Empty(plan.KeptTables.Intersect(plan.TablesToDelete));
                Assert.All(found.Tables.Where(t => headers.ContainsKey(t.Name)),
                           t => Assert.True(plan.KeptTables.Contains(t.Name) ^ plan.TablesToDelete.Contains(t.Name), context));

                int oldEnd = kept.Count > 0 ? kept[kept.Count - 1].LastRow : found.LastUsedRow;
                if (found.LastUsedRow > oldEnd)
                {
                    Assert.True(plan.Layout.LastRow + 1 == Follow(oldEnd + 1, plan.RowChanges), context);
                    Assert.True(plan.Layout.LastRow + found.LastUsedRow - oldEnd == Follow(found.LastUsedRow, plan.RowChanges), context);
                }
                if (plan.RowChanges.Count > 0) moves++;
            }
            Assert.True(moves > 300, "only " + moves + " runs moved rows");
        }

        private static (ResultStamp Stamp, ResultSheet Sheet) RandomSheet(Random random)
        {
            ResultSheet sheet = BbsSheet(random.Next(0, 6), random.Next(0, 40), random.Next(0, 8), random.Next(0, 8));
            return (Stamp(Enumerable.Repeat(Tolerance, random.Next(0, 4)).ToArray()), sheet);
        }

        // The sheet as a user may have left it: rows inserted between the tables, a table deleted or moved off column A,
        // and sometimes notes and a table of their own under the results.
        private static ExistingSheet Disturbed(ExistingSheet written, Random random)
        {
            var tables = new List<ExistingTable>();
            int shift = random.Next(0, 4);
            foreach (ExistingTable table in written.Tables)
            {
                int roll = random.Next(10);
                if (roll == 0) continue;
                tables.Add(new ExistingTable(table.Name, table.HeaderRow + shift, roll == 1 ? 2 : 1, table.ColumnCount, table.LastRow + shift));
                shift += random.Next(0, 4);
            }

            // A table of the user's goes under the results only when one of the module's is kept to show where they end;
            // with none, every row is the module's, and a table among them sends the results to another name (tested apart).
            int last = tables.Count == 0 ? written.LastUsedRow + shift : tables.Max(t => t.LastRow);
            int below = random.Next(3) == 0 ? random.Next(1, 12) : 0;
            if (below > 3 && tables.Any(t => t.FirstColumn == 1)) tables.Add(new ExistingTable("Notes", last + 2, 1, 2, last + below));
            return new ExistingSheet(written.Name, written.StampValue2, tables, last + below);
        }
    }
}
