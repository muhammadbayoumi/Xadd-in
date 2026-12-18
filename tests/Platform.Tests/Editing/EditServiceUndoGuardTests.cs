using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>SH-2 t5: guards the #770 gate's tests dimension found missing (SHOULD-1 to SHOULD-3).</summary>
    public partial class EditServiceTests
    {
        [Fact]
        public void Two_blank_new_rows_in_two_groups_are_undone()
        {
            Rig rig = Three();

            RoundTrip(rig, new EditBatch("New rows")
                .InsertRow("items", 0, new Dictionary<string, CellValue>())
                .InsertRow("items", 1, new Dictionary<string, CellValue>()));
        }

        [Fact]
        public void A_set_undone_keeps_each_values_kind()
        {
            Rig rig = Three();
            string before = Picture(rig);
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);

            Assert.Equal(before, Picture(rig));
        }

        [Fact]
        public void A_store_that_throws_during_an_undo_keeps_the_step()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Script.ThrowNext = true;

            Assert.Throws<InvalidOperationException>(() => rig.Service.Undo());

            Assert.True(rig.Service.CanUndo);
            Assert.Equal("Length", rig.Service.UndoDescription);
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(N(20), rig.Cell(5, "Length"));
        }

        [Fact]
        public void An_undo_of_a_table_removed_and_read_again_is_refused_missing_and_keeps_the_step()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Part").Set("parts", new RowRef("P1", 2), "Part", T("P2")));
            rig.Store.Remove("parts");
            rig.Service.Reload();

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditRefusal.Missing, ticket.Refusal);
            Assert.False(ticket.PartlyWritten);
            Assert.True(rig.Service.CanUndo);
        }

        [Fact]
        public void A_waiting_redo_that_is_discarded_puts_its_step_back()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Service.Undo();
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Redo().Status);

            rig.Service.DiscardPending();

            Assert.True(rig.Service.CanRedo);
            Assert.Equal(EditStatus.Written, rig.Service.Redo().Status);
            Assert.Equal(N(25), rig.Cell(5, "Length"));
        }

        [Fact]
        public void A_waiting_undo_refused_read_only_on_retry_puts_its_step_back()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Undo();
            rig.Service.ReadOnly = true;

            rig.Service.RetryPending();

            Assert.True(rig.Service.CanUndo);
            Assert.Equal("Length", rig.Service.UndoDescription);
        }

        [Fact]
        public void An_inserted_row_deleted_by_hand_while_another_is_added_refuses_as_changed_by_hand()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Insert").InsertRow("items", 1, NewRow(7, "new")));
            rig.Store.DeleteRows(Items(), new[] { new RowRef("7", 5) });
            rig.Store.InsertRows(Items(), 0, new[] { NewRow(9, "by hand") });
            rig.Service.Reload();

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Contains("changed by hand", ticket.Detail);
        }

        [Fact]
        public void A_deleted_row_comes_back_with_each_values_kind()
        {
            Rig rig = Three();
            string before = Picture(rig);
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", rig.At(5)));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);

            Assert.Equal(before, Picture(rig));
        }
        // #770 gate round 2, correctness MUST-1, MUST-2, SHOULD-1.

        [Fact]
        public void A_blank_new_row_in_a_table_with_a_users_own_column_is_undone()
        {
            Rig rig = new Rig(new[] { "No", "Name", "Length", "Note" }, new[] { N(1), T("a"), N(10), T("x") }, new[] { N(2), T("b"), N(20), T("y") });

            RoundTrip(rig, new EditBatch("New").InsertRow("items", 1, new Dictionary<string, CellValue>()));
        }

        [Fact]
        public void A_partly_written_undo_that_waited_never_deletes_a_row_typed_in_meanwhile()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Both").Set("items", rig.At(5), "Length", N(25)).InsertRow("items", 3, NewRow(7, "new")));
            rig.Script.DeletesBusy = 1;
            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);
            Assert.Equal(N(20), rig.Cell(5, "Length"));
            rig.Store.SetCell("items", 7, "Length", N(99));

            rig.Service.RetryPending();

            Assert.Equal(EditRefusal.Conflict, rig.Ended.Last().Refusal);
            Assert.Equal(N(99), rig.Cell(7, "Length"));
        }

        [Fact]
        public void An_undo_never_makes_a_repeated_key_the_table_did_not_hold_before_the_step()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Renumber").Set("items", rig.At(4), "No", N(4)));
            rig.Store.SetCell("items", 5, "No", N(1));
            rig.Service.Reload();

            EditTicket undo = rig.Service.Undo();

            Assert.Equal(EditRefusal.DuplicateKey, undo.Refusal);
            Assert.Equal(new[] { "4", "1", "3" }, rig.Table.Rows.Select(r => r.Key));
            Assert.True(rig.Service.CanUndo);
        }

        // #770 gate round 2, architecture MUST-1, MUST-2, SHOULD-1, SHOULD-2 (the reviewer's probes).


        // N1: Replace sets E's Before to the undo's value before knowing the undo will be written.
        [Fact] public void A_newer_edit_replacing_part_of_a_waiting_undo_that_is_then_refused_undoes_to_the_cells_value()
        {   Rig rig = Three();
            rig.Service.Submit(new EditBatch("S").Set("items", rig.At(5), "Length", N(25)).Set("items", rig.At(4), "Name", T("x")));
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);
            rig.Store.SetCell("items", 4, "Name", T("hand"));   // the undo's other cell, changed by hand: the undo is refused on retry
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("E").Set("items", rig.At(5), "Length", N(27))).Status);
            Assert.Equal(EditRefusal.Conflict, rig.Ended.Last(t => t.Batch.Description == "S").Refusal);
            Assert.Equal(N(27), rig.Cell(5, "Length"));
            Assert.Equal("E", rig.Service.UndoDescription);
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(N(25), rig.Cell(5, "Length")); }   // the value before E

        // N2: Apply's read refused, then RunTable's read succeeds on the first run: no re-check.
        [Fact] public void An_undo_whose_first_read_is_refused_is_still_checked_before_it_writes()
        {   Rig rig = Three();
            rig.Service.Submit(new EditBatch("Insert").InsertRow("items", 1, NewRow(7, "new")));
            rig.Store.SetCell("items", 5, "Length", N(99));
            rig.Script.ReadsRefused = 1;   // the undo's read before its write is refused: it waits, and is checked on retry
            EditTicket ticket = rig.Service.Undo();
            Assert.Equal(EditStatus.Waiting, ticket.Status);
            rig.Service.RetryPending();
            Assert.Equal(EditRefusal.Conflict, rig.Ended.Last().Refusal);
            Assert.Equal(N(99), rig.Cell(5, "Length"));
            Assert.True(rig.Service.CanUndo); }

        // N3: key rules skipped for undo: a key a hand change took meanwhile is written again.
        [Fact] public void An_undo_of_a_rekey_never_writes_a_key_another_row_took_by_hand()
        {   Rig rig = Three();
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Renumber").Set("items", rig.At(4), "No", N(9))).Status);
            rig.Store.SetCell("items", 6, "No", N(1));   // by hand: key 1 is free, the user takes it
            rig.Service.Reload();
            EditTicket ticket = rig.Service.Undo();
            TableSnapshot table = rig.Store.Read(Items()).Snapshot;
            Assert.True(ticket.Status == EditStatus.Refused,
                        ticket.Status + "; keys now " + string.Join(",", table.Rows.Select(r => r.SheetRow + "=" + r.Key))); }

        // N4: ReadBackInserted reads at Finish, so a hand change read while the batch waited on another table becomes the step's own.
        [Fact] public void A_hand_change_read_while_a_batch_waited_is_not_taken_as_the_steps_own()
        {   Rig rig = Three();
            rig.Script.DeletesBusy = 1;
            EditTicket t = rig.Service.Submit(new EditBatch("Two tables").Set("items", rig.At(4), "Name", T("set")).InsertRow("items", 1, NewRow(7, "new"))
                                                                          .DeleteRow("parts", new RowRef("P1", 2)));
            Assert.Equal(EditStatus.Waiting, t.Status);
            Assert.Equal(4, rig.Store.Read(Items()).Snapshot.BodyRowCount);
            rig.Store.SetCell("items", 5, "Length", N(99));   // typed in the window's new row while the batch waits
            rig.Service.Reload();
            rig.Service.RetryPending();
            Assert.Equal(EditStatus.Written, rig.Ended.Last().Status);
            EditTicket undo = rig.Service.Undo();
            Assert.Equal(EditRefusal.Conflict, undo.Refusal);
            Assert.Equal(N(99), rig.Cell(5, "Length")); }
        // #770 gate round 2, the session's own mutants R3-5 and R3-9.

        [Fact]
        public void A_partly_written_undo_that_waited_is_written_on_retry_when_nothing_changed()
        {
            Rig rig = Three();
            string before = Picture(rig);
            rig.Service.Submit(new EditBatch("Both").Set("items", rig.At(5), "Length", N(25)).InsertRow("items", 3, NewRow(7, "new")));
            rig.Script.DeletesBusy = 1;
            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);

            Assert.Equal(0, rig.Service.RetryPending());

            Assert.Equal(EditStatus.Written, rig.Ended.Last().Status);
            Assert.Equal(before, Picture(rig));
            Assert.True(rig.Service.CanRedo);
        }

        [Fact]
        public void An_insert_not_read_back_is_still_refused_once_a_cell_it_left_blank_is_filled_by_hand()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Insert").InsertRow("items", 1, NewRow(7, "new"))).Status);
            rig.Store.SetCell("items", 5, "Length", N(99));
            rig.Service.Reload();

            Assert.Equal(EditRefusal.Conflict, rig.Service.Undo().Refusal);
            Assert.Equal(N(99), rig.Cell(5, "Length"));
        }
    }
}
