using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>SH-2 t5: undo and redo of the window's own edits (design 3.6.7), over the in-memory store.</summary>
    public partial class EditServiceTests
    {
        /// <summary>The whole table as the store holds it: each row's sheet row, each value with its kind, and the body's row count.</summary>
        private static string Picture(Rig rig, string tableId = "items")
        {
            TableSchema schema = tableId == "items" ? Items() : Parts();
            TableSnapshot table = rig.Store.Read(schema).Snapshot;
            return table.BodyRowCount + " rows: " +
                   string.Join("; ", table.Rows.Select(r => r.SheetRow + "=" + string.Join("|", table.Headers.Select(h => r[h].Kind + ":" + r[h]))));
        }

        private static Dictionary<string, CellValue> NewRow(double no, string name) =>
            new Dictionary<string, CellValue> { { "No", N(no) }, { "Name", T(name) } };

        /// <summary>Submits the batch, undoes it, checks the table is back, redoes it and checks it is written again.</summary>
        private static void RoundTrip(Rig rig, EditBatch batch)
        {
            string before = Picture(rig);
            Assert.Equal(EditStatus.Written, rig.Service.Submit(batch).Status);
            string after = Picture(rig);
            Assert.NotEqual(before, after);

            Assert.True(rig.Service.CanUndo);
            Assert.Equal(batch.Description, rig.Service.UndoDescription);
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(before, Picture(rig));
            Assert.False(rig.Service.CanUndo);
            Assert.True(rig.Service.CanRedo);
            Assert.Equal(batch.Description, rig.Service.RedoDescription);

            Assert.Equal(EditStatus.Written, rig.Service.Redo().Status);
            Assert.Equal(after, Picture(rig));
            Assert.True(rig.Service.CanUndo);
            Assert.False(rig.Service.CanRedo);

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(before, Picture(rig));
        }

        [Fact]
        public void Nothing_to_undo_or_redo_at_first_and_calling_either_is_the_callers_mistake()
        {
            Rig rig = Three();

            Assert.False(rig.Service.CanUndo);
            Assert.False(rig.Service.CanRedo);
            Assert.Null(rig.Service.UndoDescription);
            Assert.Null(rig.Service.RedoDescription);
            Assert.Throws<InvalidOperationException>(() => rig.Service.Undo());
            Assert.Throws<InvalidOperationException>(() => rig.Service.Redo());
        }

        [Fact]
        public void A_set_is_undone_and_redone()
        {
            Rig rig = Three();

            RoundTrip(rig, new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)).Set("items", rig.At(5), "Name", T("bb")));

            Assert.Equal(ChangeOrigin.Window, rig.Changes.Last().Origin);
        }

        [Fact]
        public void A_renumbering_is_undone_and_names_each_rekey_back()
        {
            Rig rig = Three();

            RoundTrip(rig, new EditBatch("Renumber").Set("items", rig.At(5), "No", N(3)).Set("items", rig.At(6), "No", N(4)));

            ModelChange undo = rig.Changes.Last();
            Assert.Equal(new[] { ("3", "2", 5), ("4", "3", 6) },
                         undo.Rekeyed.Select(k => (k.OldKey, k.NewKey, k.SheetRow)).OrderBy(k => k.Item1));
        }

        [Fact]
        public void A_delete_in_the_middle_is_undone_with_every_value()
        {
            Rig rig = Three();

            RoundTrip(rig, new EditBatch("Delete").DeleteRow("items", rig.At(5)));
        }

        [Fact]
        public void Two_adjacent_deletes_and_a_delete_of_the_last_row_are_undone_in_order()
        {
            Rig rig = new Rig(Row(1, "a", 10), Row(2, "b", 20), Row(3, "c", 30), Row(4, "d", 40), Row(5, "e", 50));

            RoundTrip(rig, new EditBatch("Delete").DeleteRow("items", rig.At(5)).DeleteRow("items", rig.At(6)).DeleteRow("items", rig.At(8)));
        }

        [Fact]
        public void Undo_of_a_delete_restores_cover_typed_by_hand_since_the_last_read()
        {
            Rig rig = new Rig(new[] { "No", "Name", "Length", "Cover" },
                              new[] { N(1), T("P1"), N(11), CellValue.Empty });
            rig.Store.SetCell("items", 4, "Cover", N(80));

            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", rig.At(4))).Status);
            Assert.Empty(rig.Store.Read(Items()).Snapshot.Rows);
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            RowSnapshot row = Assert.Single(rig.Store.Read(Items()).Snapshot.Rows);
            Assert.Equal(N(11), row["Length"]);
            Assert.Equal(N(80), row["Cover"]);
        }

        [Fact]
        public void A_deleted_row_comes_back_with_the_users_own_columns()
        {
            Rig rig = new Rig(new[] { "No", "Name", "Length", "Note" },
                              new[] { N(1), T("a"), N(10), T("mine") }, new[] { N(2), T("b"), N(20), T("also mine") });

            RoundTrip(rig, new EditBatch("Delete").DeleteRow("items", rig.At(4)));

            rig.Service.Redo();
            rig.Service.Undo();
            Assert.Equal("mine", rig.Store.Read(Items()).Snapshot.Rows[0]["Note"].Text);
        }

        [Fact]
        public void Inserts_at_the_top_in_the_middle_and_at_the_end_are_undone()
        {
            Rig rig = Three();

            RoundTrip(rig, new EditBatch("Insert")
                .InsertRow("items", 0, NewRow(7, "top"))
                .InsertRow("items", 2, NewRow(8, "middle"))
                .InsertRow("items", 2, NewRow(9, "middle too"))
                .InsertRow("items", 3, NewRow(10, "end")));
        }

        [Fact]
        public void A_blank_new_row_is_undone()
        {
            Rig rig = Three();

            RoundTrip(rig, new EditBatch("New row").InsertRow("items", 1, new Dictionary<string, CellValue>()));
        }

        [Fact]
        public void Deletes_and_inserts_of_one_batch_at_one_slot_are_undone()
        {
            Rig rig = Three();

            RoundTrip(rig, new EditBatch("Replace")
                .DeleteRow("items", rig.At(4))
                .DeleteRow("items", rig.At(5))
                .InsertRow("items", 1, NewRow(7, "at the slot"))
                .InsertRow("items", 2, NewRow(8, "after"))
                .InsertRow("items", 0, NewRow(6, "top")));
        }

        [Fact]
        public void A_set_on_a_row_the_batchs_insert_moves_is_undone_where_the_row_went()
        {
            Rig rig = Three();

            RoundTrip(rig, new EditBatch("Mixed")
                .Set("items", rig.At(6), "Length", N(31))
                .DeleteRow("items", rig.At(5))
                .InsertRow("items", 0, NewRow(7, "top"))
                .InsertRow("items", 0, NewRow(8, "top too")));
        }

        [Fact]
        public void A_set_on_a_repeated_key_is_undone_on_its_own_row_after_the_batchs_insert_moved_it()
        {
            // Two rows hold key 1, so only the sheet row tells them apart: the step must follow the set row to row 6.
            Rig rig = new Rig(Row(1, "a", 10), Row(1, "b", 20), Row(2, "c", 30));

            RoundTrip(rig, new EditBatch("Mixed")
                .Set("items", new RowRef("1", 5), "Length", N(25))
                .InsertRow("items", 0, NewRow(7, "top")));
        }

        [Fact]
        public void A_new_row_with_empty_text_is_undone()
        {
            Rig rig = Three();

            RoundTrip(rig, new EditBatch("New row").InsertRow("items", 1,
                new Dictionary<string, CellValue> { { "No", N(7) }, { "Name", T("") }, { "Length", CellValue.Empty } }));
        }

        [Fact]
        public void A_batch_over_two_tables_is_undone_in_both()
        {
            Rig rig = Three();
            string parts = Picture(rig, "parts");

            RoundTrip(rig, new EditBatch("Both")
                .Set("items", rig.At(4), "Length", N(11))
                .Set("parts", new RowRef("P1", 2), "Part", T("P9"))
                .InsertRow("parts", 1, new Dictionary<string, CellValue> { { "Part", T("P2") } }));

            Assert.Equal(parts, Picture(rig, "parts"));
        }

        [Fact]
        public void An_undo_of_a_fix_writes_back_the_value_that_broke_its_rule()
        {
            Rig rig = new Rig(new[] { N(1), T("a"), T("long") }, Row(2, "b", 20));

            RoundTrip(rig, new EditBatch("Fix").Set("items", rig.At(4), "Length", N(12)));
        }

        [Fact]
        public void Steps_are_undone_last_first_and_redone_first_last()
        {
            Rig rig = Three();
            string start = Picture(rig);
            rig.Service.Submit(new EditBatch("Insert").InsertRow("items", 0, NewRow(7, "top")));
            string one = Picture(rig);
            rig.Service.Submit(new EditBatch("Set").Set("items", rig.At(7), "Length", N(33)));
            string two = Picture(rig);
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", rig.At(5)));

            Assert.Equal("Delete", rig.Service.UndoDescription);
            rig.Service.Undo();
            Assert.Equal(two, Picture(rig));
            rig.Service.Undo();
            Assert.Equal(one, Picture(rig));
            rig.Service.Undo();
            Assert.Equal(start, Picture(rig));
            Assert.Equal("Insert", rig.Service.RedoDescription);
            rig.Service.Redo();
            rig.Service.Redo();
            Assert.Equal(two, Picture(rig));
            Assert.Equal("Delete", rig.Service.RedoDescription);
        }

        [Fact]
        public void A_cell_changed_by_hand_refuses_the_undo_and_the_step_stays()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.SetCell("items", 5, "Length", N(26));
            rig.Service.Reload();

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Equal(N(26), rig.Cell(5, "Length"));
            Assert.True(rig.Service.CanUndo);
            Assert.Equal("Length", rig.Service.UndoDescription);
            Assert.False(rig.Service.CanRedo);
        }

        [Fact]
        public void A_cell_changed_by_hand_and_not_read_yet_refuses_the_undo()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.SetCell("items", 5, "Length", N(26));

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Equal(N(26), rig.Cell(5, "Length"));
            Assert.True(rig.Service.CanUndo);
        }

        [Fact]
        public void A_row_added_or_an_inserted_row_changed_by_hand_refuses_the_undo()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", rig.At(5)));
            rig.Store.InsertRows(Items(), 2, new[] { NewRow(9, "by hand") });
            rig.Service.Reload();

            Assert.Equal(EditRefusal.Conflict, rig.Service.Undo().Refusal);
            Assert.Equal(3, rig.Table.BodyRowCount);

            Rig other = Three();
            other.Service.Submit(new EditBatch("Insert").InsertRow("items", 1, NewRow(7, "new")));
            other.Store.SetCell("items", 5, "Name", T("typed over"));
            other.Service.Reload();

            Assert.Equal(EditRefusal.Conflict, other.Service.Undo().Refusal);
            Assert.Equal(4, other.Table.BodyRowCount);
            Assert.True(other.Service.CanUndo);
        }

        [Fact]
        public void A_sort_by_hand_keeps_the_undo_of_a_set_on_its_row()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(4), "Length", N(11)));
            rig.Store.MoveRow("items", 4, 6);
            rig.Service.Reload();

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(N(10), rig.Cell(6, "Length"));
        }

        [Fact]
        public void A_busy_undo_waits_and_lands_on_redo_once_written()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.FailNext(WriteOutcome.Busy);

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditStatus.Waiting, ticket.Status);
            Assert.False(rig.Service.CanUndo);
            Assert.False(rig.Service.CanRedo);
            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(N(20), rig.Cell(5, "Length"));
            Assert.Equal(EditStatus.Written, Assert.Single(rig.Ended).Status);
            Assert.True(rig.Service.CanRedo);
            Assert.False(rig.Service.CanUndo);
        }

        [Fact]
        public void A_waiting_undo_that_is_discarded_puts_its_step_back()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Undo();

            rig.Service.DiscardPending();

            Assert.True(rig.Service.CanUndo);
            Assert.Equal(N(25), rig.Cell(5, "Length"));
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(N(20), rig.Cell(5, "Length"));
        }

        [Fact]
        public void Undo_and_redo_are_refused_while_an_edit_waits()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(4), "Name", T("x")));

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.Equal(EditRefusal.Waiting, ticket.Refusal);
            Assert.True(rig.Service.CanUndo);
            Assert.Equal("Length", rig.Service.UndoDescription);
            Assert.Single(rig.Service.Pending);
        }

        [Fact]
        public void A_waiting_edit_written_later_is_a_step_and_clears_redo()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Service.Undo();
            Assert.True(rig.Service.CanRedo);
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(4), "Name", T("x")));
            Assert.True(rig.Service.CanRedo);

            rig.Service.RetryPending();

            Assert.False(rig.Service.CanRedo);
            Assert.Equal("Name", rig.Service.UndoDescription);
        }

        [Fact]
        public void A_new_edit_clears_redo()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Service.Undo();

            rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(4), "Name", T("x")));

            Assert.False(rig.Service.CanRedo);
            Assert.Equal("Name", rig.Service.UndoDescription);
        }

        [Fact]
        public void A_refused_edit_is_no_step_and_keeps_the_stacks()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(4), "Name", T("x")));
            rig.Service.Undo();

            rig.Service.Submit(new EditBatch("Bad").Set("items", rig.At(4), "Length", T("long")));

            Assert.Equal("Length", rig.Service.UndoDescription);
            Assert.Equal("Name", rig.Service.RedoDescription);
        }

        [Fact]
        public void An_edit_refused_after_a_partial_write_clears_both_stacks()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(4), "Name", T("x")));
            rig.Service.Undo();
            rig.Store.Remove("parts");

            EditTicket ticket = rig.Service.Submit(new EditBatch("Two").Set("items", rig.At(6), "Length", N(33))
                                                                        .Set("parts", new RowRef("P1", 2), "Part", T("P2")));

            Assert.True(ticket.PartlyWritten);
            Assert.False(rig.Service.CanUndo);
            Assert.False(rig.Service.CanRedo);
        }

        [Fact]
        public void An_undo_refused_after_a_partial_write_clears_both_stacks()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Service.Submit(new EditBatch("Both").Set("items", rig.At(4), "Name", T("x"))
                                                    .InsertRow("parts", 1, new Dictionary<string, CellValue> { { "Part", T("P2") } }));
            // The undo sets the items cell back, then Excel fails the parts table's delete.
            rig.Script.BeforeDelete = () => rig.Store.FailNext(WriteOutcome.Failed);

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditRefusal.Failed, ticket.Refusal);
            Assert.True(ticket.PartlyWritten);
            Assert.Equal(T("a"), rig.Cell(4, "Name"));
            Assert.False(rig.Service.CanUndo);
            Assert.False(rig.Service.CanRedo);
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
        public void The_hundred_and_first_step_drops_the_oldest()
        {
            Rig rig = Three();
            for (int i = 1; i <= 101; i++)
                rig.Service.Submit(new EditBatch("Length " + i).Set("items", rig.At(5), "Length", N(100 + i)));

            int undone = 0;
            while (rig.Service.CanUndo)
            {
                Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
                undone++;
            }

            Assert.Equal(100, undone);
            Assert.Equal(N(101), rig.Cell(5, "Length"));
        }

        [Fact]
        public void A_waiting_undo_whose_cells_a_newer_edit_replaces_still_ends_on_a_stack()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Undo();

            rig.Service.Submit(new EditBatch("Again").Set("items", rig.At(5), "Length", N(27)));

            Assert.Empty(rig.Service.Pending);
            Assert.Equal(N(27), rig.Cell(5, "Length"));
            Assert.Equal("Again", rig.Service.UndoDescription);
            rig.Service.Undo();
            Assert.Equal(N(25), rig.Cell(5, "Length"));
            Assert.Equal("Length", rig.Service.UndoDescription);
        }
        // #770 gate, architecture MUST-1, MUST-2, SHOULD-1, SHOULD-2: an undo never deletes or overwrites what the user typed.

        [Fact]
        public void An_undo_of_an_insert_is_refused_when_a_cell_it_left_blank_was_filled_by_hand()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Insert").InsertRow("items", 1, NewRow(7, "new")));
            rig.Store.SetCell("items", 5, "Length", N(99));
            rig.Service.Reload();

            Assert.Equal(EditRefusal.Conflict, rig.Service.Undo().Refusal);
            Assert.Equal(N(99), rig.Cell(5, "Length"));
            Assert.True(rig.Service.CanUndo);
        }

        [Fact]
        public void An_undo_of_a_blank_new_row_is_refused_once_the_user_typed_in_it()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("New row").InsertRow("items", 1, new Dictionary<string, CellValue>()));
            rig.Store.SetCell("items", 5, "Name", T("typed by hand"));
            rig.Service.Reload();

            Assert.Equal(EditRefusal.Conflict, rig.Service.Undo().Refusal);
            Assert.Equal(4, rig.Store.Read(Items()).Snapshot.BodyRowCount);
        }

        [Fact]
        public void An_undo_of_an_insert_is_refused_when_the_row_was_changed_by_hand_and_not_read_yet()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Insert").InsertRow("items", 1, NewRow(7, "new")));
            rig.Store.SetCell("items", 5, "Name", T("typed over"));

            Assert.Equal(EditRefusal.Conflict, rig.Service.Undo().Refusal);
            Assert.Equal(T("typed over"), rig.Cell(5, "Name"));
            Assert.True(rig.Service.CanUndo);
        }

        [Fact]
        public void A_waiting_undo_of_an_insert_is_refused_when_the_row_is_changed_by_hand_meanwhile()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Insert").InsertRow("items", 1, NewRow(7, "new")));
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);
            rig.Store.SetCell("items", 5, "Name", T("typed over"));

            rig.Service.RetryPending();

            Assert.Equal(EditRefusal.Conflict, rig.Ended.Last().Refusal);
            Assert.Equal(T("typed over"), rig.Cell(5, "Name"));
            Assert.True(rig.Service.CanUndo);
        }

        [Fact]
        public void A_waiting_undo_of_a_delete_is_refused_when_a_row_is_added_by_hand_meanwhile()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", rig.At(5)));
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);
            rig.Store.InsertRows(Items(), 0, new[] { NewRow(9, "by hand") });

            rig.Service.RetryPending();

            Assert.Equal(EditRefusal.Conflict, rig.Ended.Last().Refusal);
            Assert.Equal(3, rig.Store.Read(Items()).Snapshot.BodyRowCount);
            Assert.True(rig.Service.CanUndo);
        }

        [Fact]
        public void Typing_twice_behind_a_waiting_undo_preserves_the_earlier_step()
        {
            Rig rig = new Rig(Row(1, "P1", 11), Row(2, "P2", 12));
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(3))).Status);
            TypeTwiceWhilePasteWaits(rig, redo: false);

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(N(12), rig.Cell(5, "Length"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Typing_twice_behind_a_waiting_undo_or_redo_restores_its_value(bool redo)
        {
            Rig rig = new Rig(Row(1, "P1", 11), Row(2, "P2", 12));
            TypeTwiceWhilePasteWaits(rig, redo);
            Assert.Equal(N(redo ? 5 : 12), rig.Cell(5, "Length"));
        }

        private static void TypeTwiceWhilePasteWaits(Rig rig, bool redo)
        {
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Paste")
                .Set("items", rig.At(4), "Length", N(1)).Set("items", rig.At(5), "Length", N(5))).Status);
            if (redo) Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, (redo ? rig.Service.Redo() : rig.Service.Undo()).Status);
            foreach (int length in new[] { 7, 8 })
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                Assert.Equal(EditStatus.Waiting, rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(length))).Status);
            }

            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(N(redo ? 1 : 11), rig.Cell(4, "Length"));
            Assert.Equal(N(8), rig.Cell(5, "Length"));
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
        }

        [Fact]
        public void A_newer_edit_that_replaces_part_of_a_waiting_undo_undoes_to_the_undone_value()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("S").Set("items", rig.At(5), "Length", N(25)).Set("items", rig.At(4), "Name", T("x")));
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);

            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("E").Set("items", rig.At(5), "Length", N(27))).Status);
            Assert.Equal(T("a"), rig.Cell(4, "Name"));
            Assert.Equal(N(27), rig.Cell(5, "Length"));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(N(20), rig.Cell(5, "Length"));
            Assert.Equal(T("a"), rig.Cell(4, "Name"));
        }
        // #770 gate, correctness SHOULD-1: an undo brings back a repeated key the table held, as a finding, never refused.

        [Fact]
        public void An_undo_of_a_delete_of_a_repeated_key_brings_the_duplicate_back()
        {
            Rig rig = new Rig(Row(1, "a", 10), Row(1, "b", 20), Row(2, "c", 30));
            rig.Service.Submit(new EditBatch("Length").Set("items", new RowRef("2", 6), "Length", N(31)));
            string before = Picture(rig);
            rig.Service.Submit(new EditBatch("Delete duplicate").DeleteRow("items", new RowRef("1", 5)));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(before, Picture(rig));
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(N(30), rig.Cell(6, "Length"));
        }

        [Fact]
        public void An_undo_of_a_rekey_that_ended_a_duplicate_brings_the_duplicate_back()
        {
            Rig rig = new Rig(Row(1, "a", 10), Row(1, "b", 20), Row(2, "c", 30));

            RoundTrip(rig, new EditBatch("Renumber").Set("items", new RowRef("1", 5), "No", N(3)));

            Assert.Contains(rig.Table.Problems, p => p.RuleId == TableRuleIds.DuplicateKey);
        }
    }
}
