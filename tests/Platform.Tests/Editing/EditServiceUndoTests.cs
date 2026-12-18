using System;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>SH-2 t5 (#764): undo and redo on EditService (design 3.6.7).</summary>
    public partial class EditServiceTests
    {
        private static string[] KeysOf(Rig rig) => rig.Table.Rows.Select(r => r.Key).ToArray();

        [Fact]
        public void A_set_is_undone_and_redone()
        {
            Rig rig = Three();
            Assert.False(rig.Service.CanUndo);
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            Assert.True(rig.Service.CanUndo);
            Assert.Equal("Length", rig.Service.UndoDescription);

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(N(20), rig.Cell(5, "Length"));
            Assert.False(rig.Service.CanUndo);
            Assert.True(rig.Service.CanRedo);
            Assert.Equal("Length", rig.Service.RedoDescription);

            Assert.Equal(EditStatus.Written, rig.Service.Redo().Status);
            Assert.Equal(N(25), rig.Cell(5, "Length"));
            Assert.True(rig.Service.CanUndo);
            Assert.False(rig.Service.CanRedo);
        }

        [Fact]
        public void A_chain_of_rekeys_is_undone()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("renumber").Set("items", rig.At(6), "No", N(4)).Set("items", rig.At(5), "No", N(3)));
            Assert.Equal(new[] { "1", "3", "4" }, KeysOf(rig));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(new[] { "1", "2", "3" }, KeysOf(rig));
            rig.Service.Redo();
            Assert.Equal(new[] { "1", "3", "4" }, KeysOf(rig));
        }

        [Theory]
        [InlineData(new[] { 6 })]
        [InlineData(new[] { 5, 6 })]
        [InlineData(new[] { 8 })]
        [InlineData(new[] { 4, 8 })]
        public void Deleted_rows_come_back_where_they_were_with_their_values(int[] sheetRows)
        {
            Rig rig = Five();
            var batch = new EditBatch("delete");
            foreach (int row in sheetRows) batch.DeleteRow("items", rig.At(row));
            rig.Service.Submit(batch);

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, KeysOf(rig));
            Assert.Equal(T("c"), rig.Cell(6, "Name"));
            Assert.Equal(N(50), rig.Cell(8, "Length"));

            rig.Service.Redo();
            Assert.Equal(5 - sheetRows.Length, rig.Table.Rows.Count);
        }

        [Fact]
        public void Inserts_at_the_top_the_middle_and_the_end_are_undone_and_redone()
        {
            Rig rig = Five();
            rig.Service.Submit(new EditBatch("add").InsertRow("items", 0, Values(7, "x")).InsertRow("items", 2, Values(8, "y"))
                                                    .InsertRow("items", 5, Values(9, "z")));
            string[] after = KeysOf(rig);
            Assert.Equal(new[] { "7", "1", "2", "8", "3", "4", "5", "9" }, after);

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, KeysOf(rig));
            Assert.Equal(EditStatus.Written, rig.Service.Redo().Status);
            Assert.Equal(after, KeysOf(rig));
        }

        [Fact]
        public void A_delete_and_an_insert_at_one_slot_are_undone_and_redone()
        {
            Rig rig = Five();
            rig.Service.Submit(new EditBatch("swap").DeleteRow("items", rig.At(6)).DeleteRow("items", rig.At(7))
                                                     .InsertRow("items", 2, Values(9, "z")).InsertRow("items", 4, Values(8, "y")));
            string[] after = KeysOf(rig);
            Assert.Equal(new[] { "1", "2", "9", "8", "5" }, after);

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, KeysOf(rig));
            Assert.Equal(EditStatus.Written, rig.Service.Redo().Status);
            Assert.Equal(after, KeysOf(rig));
        }

        [Fact]
        public void A_batch_over_two_tables_is_undone_in_both()
        {
            Rig rig = Three();
            RowSnapshot part = rig.Service.Current.Tables["parts"].Rows.Single();
            rig.Service.Submit(new EditBatch("both").Set("items", rig.At(4), "Name", T("q"))
                                                     .Set("parts", new RowRef(part.Key, part.SheetRow), "Part", T("P2")));

            rig.Service.Undo();

            Assert.Equal(T("a"), rig.Cell(4, "Name"));
            Assert.Equal("P1", rig.Service.Current.Tables["parts"].Rows.Single()["Part"].Text);
        }

        [Fact]
        public void A_deleted_row_comes_back_with_the_users_own_column()
        {
            var rig = new Rig(new[] { "No", "Name", "Length", "Note" },
                              new[] { N(1), T("a"), N(10), T("x") }, new[] { N(2), T("b"), N(20), T("y") });
            rig.Service.Submit(new EditBatch("delete").DeleteRow("items", rig.At(4)));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);

            Assert.Equal(T("x"), rig.Table.Rows.First()["Note"]);
        }

        [Fact]
        public void A_cell_changed_by_hand_since_refuses_the_undo_and_keeps_the_step()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.SetCell("items", 5, "Length", N(26));
            rig.Service.Reload();

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Equal(N(26), rig.Cell(5, "Length"));
            Assert.True(rig.Service.CanUndo);
        }

        [Fact]
        public void A_row_added_by_hand_since_refuses_the_undo()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("delete").DeleteRow("items", rig.At(6)));
            // The user adds a row by hand at the end of the table.
            rig.Store.InsertRows(Items(), 2, new[] { Values(8, "h") });
            rig.Service.Reload();

            Assert.Equal(EditRefusal.Conflict, rig.Service.Undo().Refusal);
            Assert.True(rig.Service.CanUndo);
        }

        [Fact]
        public void An_inserted_row_changed_by_hand_since_refuses_the_undo()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("add").InsertRow("items", 1, Values(9, "z")));
            rig.Store.SetCell("items", 5, "Name", T("hand"));
            rig.Service.Reload();

            Assert.Equal(EditRefusal.Conflict, rig.Service.Undo().Refusal);
            Assert.Equal(new[] { "1", "9", "2", "3" }, KeysOf(rig));
        }

        [Fact]
        public void An_undo_Excel_is_busy_for_waits_and_then_lands_on_redo()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.FailNext(WriteOutcome.Busy);

            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);
            Assert.False(rig.Service.CanUndo);
            Assert.False(rig.Service.CanRedo);

            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(N(20), rig.Cell(5, "Length"));
            Assert.True(rig.Service.CanRedo);
        }

        [Fact]
        public void Undo_and_redo_are_refused_while_an_edit_waits()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(4), "Name", T("q")));

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Equal(N(25), rig.Cell(5, "Length"));
            Assert.True(rig.Service.CanUndo);
            Assert.Single(rig.Service.Pending);
        }

        [Fact]
        public void A_discarded_waiting_undo_puts_its_step_back()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Undo();

            rig.Service.DiscardPending();

            Assert.True(rig.Service.CanUndo);
            Assert.Equal("Length", rig.Service.UndoDescription);
        }

        [Fact]
        public void The_101st_step_drops_the_oldest()
        {
            Rig rig = Three();
            for (int i = 1; i <= 101; i++) rig.Service.Submit(new EditBatch("n" + i).Set("items", rig.At(5), "Length", N(100 + i)));

            for (int i = 0; i < 100; i++) Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);

            Assert.False(rig.Service.CanUndo);
            Assert.Equal(N(101), rig.Cell(5, "Length"));
        }

        [Fact]
        public void A_new_edit_clears_redo()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Service.Undo();
            rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(4), "Name", T("q")));

            Assert.False(rig.Service.CanRedo);
            Assert.Equal("Name", rig.Service.UndoDescription);
        }

        [Fact]
        public void A_read_only_workbook_refuses_undo_and_keeps_the_step()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Service.ReadOnly = true;

            Assert.Equal(EditRefusal.ReadOnly, rig.Service.Undo().Refusal);
            Assert.True(rig.Service.CanUndo);
            Assert.Equal(N(25), rig.Cell(5, "Length"));
        }

        [Fact]
        public void Undo_or_redo_with_nothing_to_do_is_the_callers_mistake()
        {
            Rig rig = Three();
            Assert.Throws<InvalidOperationException>(() => rig.Service.Undo());
            Assert.Throws<InvalidOperationException>(() => rig.Service.Redo());
            Assert.Null(rig.Service.UndoDescription);
            Assert.Null(rig.Service.RedoDescription);
        }

        [Fact]
        public void A_batch_refused_after_a_partial_write_is_no_step()
        {
            Rig rig = Three();
            // The set is written; before the delete, the user renumbers the row it deletes, so the delete is refused.
            rig.Script.BeforeDelete = () => rig.Store.SetCell("items", 6, "No", N(8));
            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)).DeleteRow("items", rig.At(6)));

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.True(ticket.PartlyWritten);
            Assert.False(rig.Service.CanUndo);
        }

        [Fact]
        public void An_undo_refused_after_a_partial_write_clears_both_stacks()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("first").Set("items", rig.At(4), "Name", T("q")));
            rig.Service.Submit(new EditBatch("second").Set("items", rig.At(5), "Length", N(21)).InsertRow("items", 3, Values(9, "z")));
            // The undo sets Length back, then deletes row 7 (key 9); the user renumbers that row first.
            rig.Script.BeforeDelete = () => rig.Store.SetCell("items", 7, "No", N(8));

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.True(ticket.PartlyWritten);
            Assert.False(rig.Service.CanUndo);
            Assert.False(rig.Service.CanRedo);
        }
    }
}
