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
    }
}
