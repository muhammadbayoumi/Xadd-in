using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public partial class EditServiceTests
    {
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
