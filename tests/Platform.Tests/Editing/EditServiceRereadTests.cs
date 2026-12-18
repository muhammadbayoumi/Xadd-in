using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>SH-2 t6 (#800): manual and remote re-reads (design 3.6.6) and the close paths for waiting edits (3.2.4).</summary>
    public partial class EditServiceTests
    {
        // ---- Change signals (3.6.6) ----

        [Fact]
        public void A_hand_edit_is_read_only_when_the_marked_tables_are_read()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 5, "Length", N(99));
            int reads = rig.Script.Reads;

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");

            Assert.True(rig.Service.HasMarked);
            Assert.Equal(reads, rig.Script.Reads);
            Assert.Empty(rig.Changes);
            Assert.Equal(N(20), rig.Table.Rows.Single(r => r.SheetRow == 5)["Length"]);

            rig.Service.ReadChanged();

            Assert.False(rig.Service.HasMarked);
            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Manual, change.Origin);
            Assert.Equal(new[] { "items" }, change.Tables);
            Assert.Empty(change.Rekeyed);
            Assert.Equal(N(99), rig.Table.Rows.Single(r => r.SheetRow == 5)["Length"]);
        }

        [Fact]
        public void A_signal_that_changed_nothing_the_window_shows_raises_nothing()
        {
            Rig rig = Three();
            long version = rig.Service.Current.Version;
            TableSnapshot before = rig.Table;

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Empty(rig.Changes);
            Assert.Equal(version, rig.Service.Current.Version);
            Assert.Same(before, rig.Table);
            Assert.False(rig.Service.HasMarked);
        }

        [Fact]
        public void A_sort_is_a_change_though_the_fingerprint_stays()
        {
            Rig rig = Three();
            string fingerprint = rig.Table.Fingerprint;
            rig.Store.MoveRow("items", 6, 4);

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Manual, change.Origin);
            Assert.Equal(fingerprint, rig.Table.Fingerprint);
            Assert.Equal(new[] { "3", "1", "2" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_change_to_a_users_own_column_is_a_change()
        {
            Rig rig = new Rig(new[] { "No", "Name", "Length", "Mine" },
                              new[] { N(1), T("a"), N(10), T("x") }, new[] { N(2), T("b"), N(20), T("y") });
            rig.Store.SetCell("items", 5, "Mine", T("z"));

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
            Assert.Equal(T("z"), rig.Table.Rows.Single(r => r.SheetRow == 5)["Mine"]);
        }

        [Fact]
        public void A_value_of_another_kind_is_a_change()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 5, "Length", T("20"));

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
        }

        [Fact]
        public void A_renamed_table_is_a_change()
        {
            Rig rig = Three();
            CellValue[][] rows = { Row(1, "a", 10), Row(2, "b", 20), Row(3, "c", 30) };
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items2", HeaderRow, Headers, rows);

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
            Assert.Equal("Demo_Items2", rig.Table.ExcelName);
        }

        [Fact]
        public void A_table_moved_down_the_sheet_is_a_change()
        {
            Rig rig = Three();
            CellValue[][] rows = { Row(1, "a", 10), Row(2, "b", 20), Row(3, "c", 30) };
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow + 2, Headers, rows);

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
            Assert.Equal(HeaderRow + 2, rig.Table.HeaderRow);
        }

        [Fact]
        public void A_blank_row_added_by_hand_is_a_change()
        {
            Rig rig = Three();
            CellValue[][] rows = { Row(1, "a", 10), Row(2, "b", 20), Row(3, "c", 30), new[] { CellValue.Empty, CellValue.Empty, CellValue.Empty } };
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, Headers, rows);

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
            Assert.Equal(4, rig.Table.BodyRowCount);
            Assert.Equal(3, rig.Table.Rows.Count);
        }

        [Fact]
        public void A_column_added_by_hand_is_a_change()
        {
            Rig rig = Three();
            CellValue[][] rows =
            {
                new[] { N(1), T("a"), N(10), CellValue.Empty }, new[] { N(2), T("b"), N(20), CellValue.Empty },
                new[] { N(3), T("c"), N(30), CellValue.Empty },
            };
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length", "Mine" }, rows);

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
        }

        [Fact]
        public void A_blank_row_that_moved_is_a_change_though_the_keys_keep_their_order()
        {
            CellValue[] blank = { CellValue.Empty, CellValue.Empty, CellValue.Empty };
            Rig rig = new Rig(Row(1, "a", 10), blank, Row(2, "b", 20));
            rig.Store.MoveRow("items", 5, 6);

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
            Assert.Equal(new[] { 4, 5 }, rig.Table.Rows.Select(r => r.SheetRow));
        }

        [Fact]
        public void An_empty_table_moved_down_the_sheet_is_a_change()
        {
            Rig rig = new Rig();
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow + 2, Headers, new CellValue[0][]);

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
            Assert.Equal(HeaderRow + 2, rig.Table.HeaderRow);
        }

        [Fact]
        public void A_value_turned_into_a_formula_giving_the_same_value_is_a_change()
        {
            Rig rig = Three();
            Assert.False(rig.Table.HasFormulas);
            rig.Script.Formulas = true;

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
            Assert.True(rig.Table.HasFormulas);
        }

        [Fact]
        public void A_window_write_not_read_back_then_reverted_by_hand_lets_the_next_edit_through()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25))).Status);
            rig.Store.SetCell("items", 5, "Length", N(20));

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();
            EditTicket ticket = rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(6), "Name", T("z")));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(T("z"), rig.Cell(6, "Name"));
        }

        [Fact]
        public void A_hand_rekey_is_named_with_the_change()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 5, "No", N(9));

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(("2", "9", 5), change.Rekeyed.Select(k => (k.OldKey, k.NewKey, k.SheetRow)).Single());
        }

        [Fact]
        public void A_remote_signal_reads_every_table_and_names_only_those_that_changed()
        {
            Rig rig = Three();
            rig.Store.SetCell("parts", 2, "Part", T("P2"));
            int reads = rig.Script.Reads;

            rig.Service.MarkChanged(ChangeOrigin.Remote);
            rig.Service.ReadChanged();

            Assert.Equal(reads + 2, rig.Script.Reads);
            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Remote, change.Origin);
            Assert.Equal(new[] { "parts" }, change.Tables);
        }

        [Fact]
        public void A_table_marked_twice_is_read_once_and_the_first_signal_names_it()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 5, "Length", N(99));
            int reads = rig.Script.Reads;

            rig.Service.MarkChanged(ChangeOrigin.Remote, "items");
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Equal(reads + 1, rig.Script.Reads);
            Assert.Equal(ChangeOrigin.Remote, Assert.Single(rig.Changes).Origin);
        }

        [Fact]
        public void Reading_with_nothing_marked_reads_nothing()
        {
            Rig rig = Three();
            int reads = rig.Script.Reads;

            rig.Service.ReadChanged();

            Assert.Equal(reads, rig.Script.Reads);
            Assert.Empty(rig.Changes);
        }

        [Fact]
        public void A_read_Excel_refuses_stays_marked_and_is_read_next_time()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 5, "Length", N(99));
            rig.Script.ReadsRefused = 1;

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Empty(rig.Changes);
            Assert.True(rig.Service.HasMarked);

            rig.Service.ReadChanged();

            Assert.Equal(ChangeOrigin.Manual, Assert.Single(rig.Changes).Origin);
            Assert.False(rig.Service.HasMarked);
        }

        [Fact]
        public void A_deleted_table_leaves_the_snapshot_once()
        {
            Rig rig = Three();
            rig.Store.Remove("items");

            rig.Service.MarkChanged(ChangeOrigin.Manual);
            rig.Service.ReadChanged();

            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(new[] { "items" }, change.Tables);
            Assert.False(rig.Service.Current.Tables.ContainsKey("items"));
            Assert.False(rig.Service.HasMarked);

            rig.Service.MarkChanged(ChangeOrigin.Manual);
            rig.Service.ReadChanged();

            Assert.Single(rig.Changes);
        }

        [Fact]
        public void A_table_that_comes_back_is_a_change()
        {
            Rig rig = Three();
            rig.Store.Remove("items");
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();
            rig.Store.Add("items", "Demo_Items", HeaderRow, Headers, new[] { Row(1, "a", 10) });

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            Assert.Equal(2, rig.Changes.Count);
            Assert.True(rig.Service.Current.Tables.ContainsKey("items"));
        }

        [Fact]
        public void The_windows_own_write_signalled_inside_the_write_raises_nothing_more()
        {
            Rig rig = Three();
            rig.Script.DuringWrite = () => rig.Service.MarkChanged(ChangeOrigin.Manual, "items");

            EditTicket ticket = rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            Assert.Equal(EditStatus.Written, ticket.Status);

            rig.Service.ReadChanged();

            Assert.Equal(ChangeOrigin.Window, Assert.Single(rig.Changes).Origin);
            Assert.False(rig.Service.HasMarked);
        }

        [Fact]
        public void A_hand_edit_made_beside_the_windows_write_is_still_manual()
        {
            Rig rig = Three();
            rig.Script.DuringWrite = () => rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.SetCell("items", 6, "Length", N(31));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");

            rig.Service.ReadChanged();

            Assert.Equal(new[] { ChangeOrigin.Window, ChangeOrigin.Manual }, rig.Changes.Select(c => c.Origin));
            Assert.Equal(N(31), rig.Table.Rows.Single(r => r.SheetRow == 6)["Length"]);
        }

        [Fact]
        public void A_window_write_not_read_back_is_named_window_when_a_signal_reads_it()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;
            EditTicket ticket = rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            Assert.Equal(EditStatus.Written, ticket.Status);
            int changes = rig.Changes.Count;

            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            ModelChange change = rig.Changes.Skip(changes).Single();
            Assert.Equal(ChangeOrigin.Window, change.Origin);
            Assert.Equal(N(25), rig.Table.Rows.Single(r => r.SheetRow == 5)["Length"]);
        }

        [Fact]
        public void A_hand_edit_read_by_a_signal_makes_an_undo_over_it_refused()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.SetCell("items", 5, "Length", N(26));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Equal(N(26), rig.Cell(5, "Length"));
        }

        [Fact]
        public void A_signal_names_a_table_the_schemas_know_and_never_the_window()
        {
            Rig rig = Three();

            Assert.Throws<ArgumentException>(() => rig.Service.MarkChanged(ChangeOrigin.Manual, "nope"));
            Assert.Throws<ArgumentNullException>(() => rig.Service.MarkChanged(ChangeOrigin.Manual, null));
            Assert.Throws<ArgumentException>(() => rig.Service.MarkChanged(ChangeOrigin.Window, "items"));
            Assert.Throws<ArgumentException>(() => rig.Service.MarkChanged(ChangeOrigin.Window));
            Assert.False(rig.Service.HasMarked);
        }

        [Fact]
        public void A_marked_table_is_read_with_its_origin_before_an_edit_is_planned_on_it()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 5, "No", N(9));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");

            EditTicket ticket = rig.Service.Submit(new EditBatch("Length").Set("items", new RowRef("9", 5), "Length", N(25)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.False(rig.Service.HasMarked);
            Assert.Equal(new[] { ChangeOrigin.Manual, ChangeOrigin.Window }, rig.Changes.Select(c => c.Origin));
            Assert.Equal(("2", "9", 5), rig.Changes[0].Rekeyed.Select(k => (k.OldKey, k.NewKey, k.SheetRow)).Single());
            Assert.Equal(N(25), rig.Cell(5, "Length"));
        }

        [Fact]
        public void A_reload_reads_what_was_marked_too()
        {
            Rig rig = Three();
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");

            rig.Service.Reload();

            Assert.False(rig.Service.HasMarked);
        }

        // ---- Close paths (3.2.4) ----

        private static Rig Waiting(int busy)
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, busy);
            EditTicket ticket = rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            Assert.Equal(EditStatus.Waiting, ticket.Status);
            return rig;
        }

        [Theory]
        [InlineData(ClosePath.Window)]
        [InlineData(ClosePath.Module)]
        [InlineData(ClosePath.Workbook)]
        [InlineData(ClosePath.Fault)]
        [InlineData(ClosePath.ExcelExit)]
        public void Nothing_waiting_closes_at_once_on_every_path(ClosePath path)
        {
            Rig rig = Three();
            int calls = rig.Store.Calls;

            CloseCheck check = rig.Service.BeforeClose(path);

            Assert.True(check.CanClose);
            Assert.Empty(check.Choices);
            Assert.Equal(0, check.Waiting);
            Assert.Equal(0, check.Discarded);
            Assert.Equal(calls, rig.Store.Calls);
        }

        [Theory]
        [InlineData(ClosePath.Window)]
        [InlineData(ClosePath.Module)]
        [InlineData(ClosePath.Workbook)]
        public void A_waiting_edit_Excel_now_accepts_is_written_and_the_close_goes_on(ClosePath path)
        {
            Rig rig = Waiting(1);

            CloseCheck check = rig.Service.BeforeClose(path);

            Assert.True(check.CanClose);
            Assert.Equal(0, check.Discarded);
            Assert.Equal(N(25), rig.Cell(5, "Length"));
            Assert.Empty(rig.Service.Pending);
        }

        [Theory]
        [InlineData(ClosePath.Window, new[] { CloseChoice.RetryNow, CloseChoice.Discard, CloseChoice.KeepOpen })]
        [InlineData(ClosePath.Module, new[] { CloseChoice.RetryNow, CloseChoice.Discard, CloseChoice.KeepOpen })]
        [InlineData(ClosePath.Workbook, new[] { CloseChoice.KeepOpen, CloseChoice.Discard })]
        [InlineData(ClosePath.Fault, new[] { CloseChoice.RetryNow, CloseChoice.Discard })]
        public void A_waiting_edit_still_refused_asks_once_with_the_paths_choices(ClosePath path, CloseChoice[] choices)
        {
            Rig rig = Waiting(2);

            CloseCheck check = rig.Service.BeforeClose(path);

            Assert.False(check.CanClose);
            Assert.Equal(1, check.Waiting);
            Assert.Equal(choices, check.Choices);
            Assert.Equal(N(20), rig.Cell(5, "Length"));
            Assert.Single(rig.Service.Pending);
        }

        [Fact]
        public void Excel_exit_drops_every_waiting_edit_without_trying_it_and_counts_them()
        {
            Rig rig = Waiting(2);
            rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(6), "Name", T("z")));
            int calls = rig.Store.Calls;

            CloseCheck check = rig.Service.BeforeClose(ClosePath.ExcelExit);

            Assert.True(check.CanClose);
            Assert.Equal(2, check.Discarded);
            Assert.Empty(check.Choices);
            Assert.Equal(calls, rig.Store.Calls);
            Assert.Equal(N(20), rig.Cell(5, "Length"));
            Assert.Empty(rig.Service.Pending);
        }

        [Fact]
        public void Retry_now_writes_what_Excel_accepts_and_closes()
        {
            Rig rig = Waiting(2);
            rig.Service.BeforeClose(ClosePath.Window);

            CloseCheck check = rig.Service.Answer(ClosePath.Window, CloseChoice.RetryNow);

            Assert.True(check.CanClose);
            Assert.Equal(N(25), rig.Cell(5, "Length"));
        }

        [Fact]
        public void Retry_now_asks_again_while_Excel_still_refuses()
        {
            Rig rig = Waiting(3);
            rig.Service.BeforeClose(ClosePath.Fault);

            CloseCheck check = rig.Service.Answer(ClosePath.Fault, CloseChoice.RetryNow);

            Assert.False(check.CanClose);
            Assert.Equal(1, check.Waiting);
            Assert.Equal(new[] { CloseChoice.RetryNow, CloseChoice.Discard }, check.Choices);
        }

        [Fact]
        public void Discard_drops_the_waiting_edits_and_closes()
        {
            Rig rig = Waiting(2);
            rig.Service.BeforeClose(ClosePath.Workbook);
            int calls = rig.Store.Calls;

            CloseCheck check = rig.Service.Answer(ClosePath.Workbook, CloseChoice.Discard);

            Assert.True(check.CanClose);
            Assert.Equal(1, check.Discarded);
            Assert.Empty(rig.Service.Pending);
            Assert.Equal(calls, rig.Store.Calls);
            Assert.Equal(N(20), rig.Cell(5, "Length"));
        }

        [Fact]
        public void Keep_open_closes_nothing_and_keeps_the_waiting_edits()
        {
            Rig rig = Waiting(2);
            rig.Service.BeforeClose(ClosePath.Window);
            int calls = rig.Store.Calls;

            CloseCheck check = rig.Service.Answer(ClosePath.Window, CloseChoice.KeepOpen);

            Assert.False(check.CanClose);
            Assert.Empty(check.Choices);
            Assert.Equal(1, check.Waiting);
            Assert.Single(rig.Service.Pending);
            Assert.Equal(calls, rig.Store.Calls);
        }

        [Theory]
        [InlineData(ClosePath.Workbook, CloseChoice.RetryNow)]
        [InlineData(ClosePath.Fault, CloseChoice.KeepOpen)]
        [InlineData(ClosePath.ExcelExit, CloseChoice.Discard)]
        public void An_answer_the_path_does_not_offer_throws(ClosePath path, CloseChoice choice)
        {
            Rig rig = Waiting(2);

            Assert.Throws<ArgumentException>(() => rig.Service.Answer(path, choice));
            Assert.Single(rig.Service.Pending);
        }

        [Fact]
        public void A_read_only_workbook_ends_its_waiting_edits_and_closes()
        {
            Rig rig = Waiting(2);
            rig.Service.ReadOnly = true;

            CloseCheck check = rig.Service.BeforeClose(ClosePath.Window);

            Assert.True(check.CanClose);
            Assert.Empty(rig.Service.Pending);
            Assert.Equal(EditRefusal.ReadOnly, Assert.Single(rig.Ended).Refusal);
        }

        [Fact]
        public void A_waiting_undo_dropped_on_close_goes_back_to_its_stack()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.FailNext(WriteOutcome.Busy, 1);
            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);

            CloseCheck check = rig.Service.BeforeClose(ClosePath.ExcelExit);

            Assert.Equal(1, check.Discarded);
            Assert.True(rig.Service.CanUndo);
        }
    }
}
