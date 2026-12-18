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
    }
}
