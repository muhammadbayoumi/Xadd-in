using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public partial class EditServiceTests
    {
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void WaitingCell_Numbered_again_does_not_give_the_previous_row_the_length(bool running, bool sortAfter)
        {
            CellValue[] Item(int no, string name, int length) => running
                ? new[] { N(no), T(name), N(length), N(HeaderRow + no - 4) }
                : Row(no, name, length);
            var rig = new Rig(running ? new[] { "No", "Name", "Length", "Running" } : Headers,
                Item(1, "a", 10), Item(2, "b", 10), Item(3, "c", 30));
            rig.Script.Formulas = running;
            rig.Service.Reload();
            WaitForExcel(rig, LengthEdit(rig, "b", 100));
            rig.Store.InsertRows(Items(), 0, new[] { (IReadOnlyDictionary<string, CellValue>)
                new Dictionary<string, CellValue> { ["No"] = N(4), ["Name"] = T("new"), ["Length"] = N(40) } });
            for (int n = 1; n <= 4; n++) rig.Store.SetCell("items", HeaderRow + n, "No", N(n));
            if (sortAfter) rig.Store.MoveRow("items", 5, 4);
            if (running)
                for (int n = 1; n <= 4; n++) rig.Store.SetCell("items", HeaderRow + n, "Running", N(HeaderRow + n - 4));

            rig.Service.RetryPending();
            Assert.Equal(sortAfter ? "a:10 new:40 b:10 c:30" : "new:40 a:10 b:10 c:30", Lengths(rig));
            EditTicket ticket = Assert.Single(rig.Ended);
            Assert.Equal((EditStatus.Refused, EditRefusal.Conflict), (ticket.Status, ticket.Refusal));
            Assert.Contains("moved or changed in the sheet", ticket.Detail);
            Assert.Equal(N(100), Assert.Single(ticket.Batch.Sets).Value);
        }

        [Theory]
        [InlineData(true, 1)]
        [InlineData(true, 20)]
        [InlineData(false, 1)]
        public void WaitingCell_Sort_of_twins_distinguishes_calculated_and_hand_entered_numbers(bool formulas, int step)
        {
            // =ROW()-4 or length times a position-dependent factor, or the same running numbers filled by hand.
            var rig = new Rig(new[] { "No", "Name", "Length", "Extra" },
                new[] { N(1), T("same"), N(10), N(0) }, new[] { N(2), T("same"), N(10), N(step) });
            rig.Script.Formulas = formulas;
            rig.Service.Reload();
            WaitForExcel(rig, new EditBatch("Length").Set("items", rig.At(5), "Length", N(100)));
            rig.Store.MoveRow("items", 5, 4);
            rig.Store.SetCell("items", 4, "Extra", N(0));
            rig.Store.SetCell("items", 5, "Extra", N(step));

            rig.Service.RetryPending();
            EditTicket ticket = Assert.Single(rig.Ended);
            Assert.Equal(formulas ? EditStatus.Written : EditStatus.Refused, ticket.Status);
            Assert.Equal(N(2), rig.Cell(4, "No"));
            Assert.Equal(N(formulas ? 100 : 10), rig.Cell(4, "Length"));
            Assert.Equal(N(10), rig.Cell(5, "Length"));
        }

        private static EditBatch LengthEdit(Rig rig, string name, int value) =>
            new EditBatch("Length").Set("items", Named(rig, name), "Length", N(value));

        private static void WaitForExcel(Rig rig, EditBatch edit)
        {
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Submit(edit).Status);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WaitingCell_Reused_key_at_another_place_refuses_as_when_the_delete_was_read(bool blank)
        {
            CellValue length = blank ? None : N(12);
            EditTicket Retry(bool readDelete)
            {
                var rig = new Rig(new[] { "No", "Name", "Length", "Cover" },
                    new[] { N(2), T("P2"), length, N(40) }, new[] { N(3), T("P3"), N(30), N(50) });
                WaitForExcel(rig, LengthEdit(rig, "P2", 100));
                rig.Store.DeleteRows(Items(), new[] { rig.At(4) });
                if (readDelete) rig.Service.Reload();
                rig.Store.InsertRows(Items(), 1, new[] { (IReadOnlyDictionary<string, CellValue>)
                    new Dictionary<string, CellValue> { ["No"] = N(2), ["Name"] = T("P2"), ["Length"] = length, ["Cover"] = N(60) } });
                int calls = rig.Store.Calls;
                Assert.Equal(0, rig.Service.RetryPending());
                EditTicket ticket = Assert.Single(rig.Ended);
                Assert.Equal(EditStatus.Refused, ticket.Status);
                Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
                Assert.Equal(length, rig.Cell(5, "Length"));
                Assert.Equal(calls, rig.Store.Calls);
                return ticket;
            }

            Assert.Equal(Retry(true).Detail, Retry(false).Detail);
        }

        [Theory]
        [InlineData("unchanged")]
        [InlineData("moved")]
        [InlineData("sorted")]
        [InlineData("renamed")]
        public void WaitingCell_Still_writes_to_the_existing_row(string change)
        {
            Rig rig = Three();
            WaitForExcel(rig, LengthEdit(rig, "a", 100));
            if (change == "moved") rig.Store.MoveRow("items", 4, 5);
            if (change == "sorted")
            {
                rig.Store.MoveRow("items", 6, 4);
                rig.Store.MoveRow("items", 6, 5);
            }
            if (change == "renamed") rig.Store.SetCell("items", 4, "Name", T("renamed"));

            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(EditStatus.Written, Assert.Single(rig.Ended).Status);
            Assert.Equal(N(100), rig.Table.Rows.Single(r => r["No"] == N(1))["Length"]);
        }

        // Excel is busy exactly while its Sort or its Insert dialog is open. A value typed in the window then waits, and what the dialog does moves its
        // row. A running number, such as =ROW()-4, changes with it in every row that moved: nobody touched the row, so the value is its own still.
        [Theory]
        [InlineData("sorted", "a")]
        [InlineData("a row above", "a")]
        [InlineData("a row above the last alone", "c")]
        public void WaitingCell_Follows_its_row_though_Excel_worked_a_cell_of_it_out_again(string change, string name)
        {
            string[] headers = { "No", "Name", "Length", "Running" };
            var rig = new Rig(headers, new[] { N(1), T("a"), N(10), N(1) }, new[] { N(2), T("b"), N(20), N(2) }, new[] { N(3), T("c"), N(30), N(3) });
            rig.Script.Formulas = true;
            rig.Service.Reload();
            WaitForExcel(rig, LengthEdit(rig, name, 100));
            if (change == "sorted")
            {
                rig.Store.MoveRow("items", 6, 4);
                rig.Store.MoveRow("items", 6, 5);
            }
            else rig.Store.InsertRows(Items(), name == "c" ? 2 : 0, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue> { ["No"] = N(9), ["Name"] = T("new") } });
            foreach (RowSnapshot row in rig.Store.Read(Items()).Snapshot.Rows.ToList()) rig.Store.SetCell("items", row.SheetRow, "Running", N(row.SheetRow - HeaderRow));

            rig.Service.RetryPending();
            EditTicket ticket = Assert.Single(rig.Ended);
            Assert.True(ticket.Status == EditStatus.Written, ticket.Status + ": " + ticket.Detail);
            Assert.Equal(N(100), rig.Table.Rows.Single(r => r["Name"] == T(name))["Length"]);
        }

        // The same moment with formulas in the table: the new row is still told by a cell that Excel did not work out.
        [Fact]
        public void WaitingCell_Reused_key_is_told_in_a_table_with_formulas_too()
        {
            string[] headers = { "No", "Name", "Length", "Cover", "Running" };
            var rig = new Rig(headers, new[] { N(1), T("a"), N(12), N(40), N(1) }, new[] { N(2), T("b"), N(20), N(50), N(2) }, new[] { N(3), T("c"), N(30), N(50), N(3) });
            rig.Script.Formulas = true;
            rig.Service.Reload();
            WaitForExcel(rig, LengthEdit(rig, "a", 100));
            rig.Store.DeleteRows(Items(), new[] { rig.At(4) });
            rig.Store.InsertRows(Items(), 2, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue>
                { ["No"] = N(1), ["Name"] = T("a"), ["Length"] = N(12), ["Cover"] = N(60) } });
            foreach (RowSnapshot row in rig.Store.Read(Items()).Snapshot.Rows.ToList()) rig.Store.SetCell("items", row.SheetRow, "Running", N(row.SheetRow - HeaderRow));

            rig.Service.RetryPending();
            Assert.Equal(EditStatus.Refused, Assert.Single(rig.Ended).Status);
            Assert.Equal(N(12), rig.Table.Rows.Single(r => r["No"] == N(1))["Length"]);
        }

        // What cannot be told: a row changed in Excel where it stands, and a new one typed in its very place, are the same to whoever reads the table. The
        // first is a usual thing, so the value is written.
        [Fact]
        public void WaitingCell_Is_written_where_the_row_stands_though_another_cell_of_it_changed()
        {
            Rig rig = Three();
            WaitForExcel(rig, LengthEdit(rig, "a", 100));
            rig.Store.SetCell("items", 4, "Name", T("another"));
            rig.Service.RetryPending();
            Assert.Equal(EditStatus.Written, Assert.Single(rig.Ended).Status);
            Assert.Equal((T("another"), N(100)), (rig.Cell(4, "Name"), rig.Cell(4, "Length")));
        }

        // The same for a row that waits to be deleted: the new row of that name is not the one the user chose.
        [Fact]
        public void WaitingDelete_Leaves_a_new_row_under_the_same_key()
        {
            var rig = new Rig(new[] { "No", "Name", "Length", "Cover" }, new[] { N(2), T("P2"), N(12), N(40) }, new[] { N(3), T("P3"), N(30), N(50) });
            WaitForExcel(rig, new EditBatch("Delete").DeleteRow("items", rig.At(4)));
            rig.Store.DeleteRows(Items(), new[] { rig.At(4) });
            rig.Store.InsertRows(Items(), 1, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue>
                { ["No"] = N(2), ["Name"] = T("P2"), ["Length"] = N(12), ["Cover"] = N(60) } });
            rig.Service.RetryPending();
            Assert.Contains(rig.Table.Rows, r => r["No"] == N(2) && r["Cover"] == N(60));
            EditTicket ticket = Assert.Single(rig.Ended);
            Assert.Equal((EditStatus.Refused, EditRefusal.Conflict), (ticket.Status, ticket.Refusal));
        }

        [Fact]
        public void WaitingDelete_Follows_its_row()
        {
            Rig rig = Three();
            WaitForExcel(rig, new EditBatch("Delete").DeleteRow("items", rig.At(4)).DeleteRow("items", rig.At(5)));
            rig.Store.MoveRow("items", 4, 6);
            rig.Service.RetryPending();
            Assert.Equal(EditStatus.Written, Assert.Single(rig.Ended).Status);
            Assert.Equal(T("c"), Assert.Single(rig.Table.Rows)["Name"]);
        }

        [Fact]
        public void WaitingCell_Move_leaves_only_the_latest_edit_and_one_undo_step()
        {
            Rig rig = Three();
            EditBatch first = LengthEdit(rig, "a", 20);
            WaitForExcel(rig, first);
            rig.Store.MoveRow("items", 4, 6);
            rig.Service.Reload();
            WaitForExcel(rig, LengthEdit(rig, "a", 30));
            Assert.Single(rig.Service.Pending);
            Assert.Equal(PartOutcome.Replaced, Assert.Single(rig.Ended).OutcomeOf(first.Sets[0]));
            rig.Service.RetryPending();
            Assert.Equal("b:20 c:30 a:30", Lengths(rig));
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal("b:20 c:30 a:10", Lengths(rig));
            Assert.False(rig.Service.CanUndo);
            Assert.Equal(EditStatus.Written, rig.Service.Redo().Status);
            Assert.Equal("b:20 c:30 a:30", Lengths(rig));
        }

        [Fact]
        public void WaitingCell_Undo_and_redo_follow_the_row_while_busy()
        {
            Rig rig = Three();
            Assert.Equal(EditStatus.Written, rig.Service.Submit(LengthEdit(rig, "a", 40)).Status);
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);
            rig.Store.MoveRow("items", 4, 6);
            rig.Service.Reload();
            Assert.Equal(6, Assert.Single(Assert.Single(rig.Service.Pending).Sets).Row.SheetRow);
            rig.Service.RetryPending();
            Assert.Equal("b:20 c:30 a:10", Lengths(rig));

            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Redo().Status);
            rig.Store.MoveRow("items", 6, 4);
            rig.Service.Reload();
            Assert.Equal(4, Assert.Single(Assert.Single(rig.Service.Pending).Sets).Row.SheetRow);
            rig.Service.RetryPending();
            Assert.Equal("a:40 b:20 c:30", Lengths(rig));
        }

        [Fact]
        public void WaitingCell_Changed_key_does_not_match_by_place()
        {
            Rig rig = Three();
            WaitForExcel(rig, LengthEdit(rig, "a", 20));
            rig.Store.SetCell("items", 4, "No", N(9));
            rig.Service.Reload();
            Assert.Equal(EditStatus.Written, rig.Service.Submit(LengthEdit(rig, "a", 30)).Status);
            Assert.Equal(EditStatus.Refused, Assert.Single(rig.Ended).Status);
            Assert.Equal(N(30), rig.Cell(4, "Length"));
        }

        [Fact]
        public void WaitingCell_Shared_key_does_not_merge_two_rows_after_a_move()
        {
            Rig rig = Alike(N(1));
            WaitForExcel(rig, LengthEdit(rig, "a", 20));
            rig.Store.MoveRow("items", 5, 6);
            rig.Service.Reload();
            Assert.Equal(EditStatus.Written, rig.Service.Submit(LengthEdit(rig, "b", 30)).Status);
            Assert.Equal("z:90 b:30 a:20 c:", Lengths(rig));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WaitingCell_Deleted_row_cannot_claim_the_insert_in_its_place(bool reuseKey)
        {
            Rig rig = Three();
            WaitForExcel(rig, LengthEdit(rig, "b", 25));
            rig.Store.DeleteRows(Items(), new[] { rig.At(5) });
            if (reuseKey) rig.Service.Reload();
            InsertAbove(rig, N(reuseKey ? 2 : 9));
            rig.Service.Reload();
            Assert.Equal(EditStatus.Written, rig.Service.Submit(LengthEdit(rig, "new", 35)).Status);
            Assert.Equal(EditStatus.Refused, Assert.Single(rig.Ended).Status);
            Assert.Equal("a:10 new:35 c:30", Lengths(rig));
        }

        [Fact]
        public void WaitingCell_Insert_ahead_of_both_edits_keeps_its_position()
        {
            Rig rig = Three();
            WaitForExcel(rig, new EditBatch("insert").InsertRow("items", 0, Values(9, "z")));
            WaitForExcel(rig, LengthEdit(rig, "a", 20));
            rig.Store.MoveRow("items", 4, 6);
            rig.Service.Reload();
            Assert.Equal(EditStatus.Written, rig.Service.Submit(LengthEdit(rig, "a", 30)).Status);
            Assert.Equal("z: b:20 c:30 a:30", Lengths(rig));
        }

        [Fact]
        public void WaitingCell_New_length_wins_after_an_insert_above_P1()
        {
            TableSchema schema = Piles.Schema();
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, "RebarX_Piles", 1, new[] { "Mark", "Length" }, new[] { new[] { T("P1"), N(10) } });
            var service = new EditService(new[] { schema }, store, TextHasher.Instance);
            service.Reload();

            EditTicket SetLength(int length)
            {
                RowSnapshot row = service.Current.Tables[schema.TableId].Rows.Single(r => r["Mark"] == T("P1"));
                return service.Submit(new EditBatch("Length").Set(schema.TableId, new RowRef(row.Key, row.SheetRow), "Length", N(length)));
            }

            store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, SetLength(20).Status);
            store.InsertRows(schema, 0, new[] { (IReadOnlyDictionary<string, CellValue>)
                new Dictionary<string, CellValue> { ["Mark"] = T("P0"), ["Length"] = N(5) } });
            service.Reload();
            EditTicket newer = SetLength(30);
            CellValue actual = store.Read(schema).Snapshot.Rows[1]["Length"];
            Assert.True(newer.Status == EditStatus.Written && actual == N(30),
                $"Excel holds {actual}, 30 was {newer.Status}. {newer.Detail}");
        }
    }
}
