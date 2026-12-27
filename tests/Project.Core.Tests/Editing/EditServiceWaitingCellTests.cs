using System;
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
            // =ROW()-4 goes with its row. The same numbers typed by hand do not, nor does another formula: two rows may have changed their keys.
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
            bool isRunning = formulas && step == 1;
            Assert.Equal(isRunning ? EditStatus.Written : EditStatus.Refused, ticket.Status);
            Assert.Equal(N(2), rig.Cell(4, "No"));
            Assert.Equal(N(isRunning ? 100 : 10), rig.Cell(4, "Length"));
            Assert.Equal(N(10), rig.Cell(5, "Length"));
        }

        // Rows of a made-up sheet: their number, name, length and cover, a running number and a running total. What a wait brings is done to the rows
        // themselves, so the test knows which one the user meant, whatever its number is by then.
        private sealed class Thing
        {
            internal int Id, No, Length, Cover;
            internal string Name;
        }

        private static CellValue[][] Sheets(IEnumerable<Thing> things, string formulas)
        {
            int total = 0;
            return things.Select((x, i) => new[] { N(x.No), T(x.Name), N(x.Length), N(x.Cover) }
                .Concat(formulas.Contains("number") ? new[] { N(i + 1) } : new CellValue[0])
                .Concat(formulas.Contains("total") ? new[] { N(total += x.Length) } : new CellValue[0]).ToArray()).ToArray();
        }

        // The row that got the waiting value: its id, or 0 where it was kept back. The value is for the row with this id. What happens meanwhile is
        // read each time, as Excel's own signal has it read, and the value is tried again after the last.
        private static int WhoGot(List<Thing> things, string formulas, int id, params Func<List<Thing>, IEnumerable<Thing>>[] meanwhile)
        {
            string[] headers = new[] { "No", "Name", "Length", "Cover" }.Concat(formulas.Split(' ').Where(f => f.Length > 0)).ToArray();
            var rig = new Rig(headers, Sheets(things, formulas));
            rig.Script.Formulas = formulas.Length > 0;
            rig.Service.Reload();
            WaitForExcel(rig, new EditBatch("Length").Set("items", rig.At(HeaderRow + 1 + things.FindIndex(x => x.Id == id)), "Length", N(777)));

            List<Thing> then = things;
            foreach (Func<List<Thing>, IEnumerable<Thing>> step in meanwhile)
            {
                if (then != things) rig.Service.Reload();
                int more = -rig.Store.Read(Items()).Snapshot.Rows.Count;
                then = step(then).ToList();
                for (more += then.Count; more > 0; more--)
                    rig.Store.InsertRows(Items(), 0, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue> { ["No"] = N(50) } });
                if (more < 0) rig.Store.DeleteRows(Items(), rig.Table.Rows.Take(-more).Select(r => new RowRef(r.Key, r.SheetRow)).ToArray());
                CellValue[][] cells = Sheets(then, formulas);
                for (int row = 0; row < cells.Length; row++)
                    for (int c = 0; c < headers.Length; c++) rig.Store.SetCell("items", HeaderRow + 1 + row, headers[c], cells[row][c]);
            }

            rig.Service.RetryPending();
            EditTicket ticket = Assert.Single(rig.Ended);
            int at = rig.Store.Read(Items()).Snapshot.Rows.ToList().FindIndex(r => r["Length"] == N(777));
            Assert.Equal(at >= 0 ? EditStatus.Written : EditStatus.Refused, ticket.Status);
            return at < 0 ? 0 : then[at].Id;
        }

        private static List<Thing> Things(params string[] rows) => rows.Select((row, i) =>
        {
            string[] cells = row.Split(' ');
            return new Thing { Id = i + 1, No = i + 1, Name = cells[0], Length = int.Parse(cells[1]), Cover = int.Parse(cells[2]) };
        }).ToList();

        private static IEnumerable<Thing> Numbered(IEnumerable<Thing> things) => things.Select((x, i) => { x.No = i + 1; return x; });

        [Theory]
        [InlineData("number")]
        [InlineData("total")]
        [InlineData("number total")]
        public void WaitingCell_A_cell_changed_in_its_row_is_no_other_row_though_a_twin_stands_beside_it(string formulas) =>
            Assert.Equal(2, WhoGot(Things("same 10 75", "same 10 75", "same 30 75"), formulas, 2, all => { all[1].Cover = 50; return all; }));

        [Theory]
        [InlineData("number")]
        [InlineData("total")]
        [InlineData("number total")]
        public void WaitingCell_A_length_changed_in_another_row_is_no_sign_of_a_move(string formulas) =>
            Assert.Equal(2, WhoGot(Things("same 10 75", "same 10 75", "same 30 75"), formulas, 2, all => { all[0].Length = 20; return all; }));

        // The total of the row the value is for stands beside the next one now, but every name is where it was.
        [Fact]
        public void WaitingCell_A_total_that_went_down_by_a_row_is_no_sign_of_a_move() =>
            Assert.Equal(2, WhoGot(Things("a 20 75", "b 10 75", "c 10 75"), "total", 2, all => { all[0].Length = 10; return all; }));

        // One number and texts in a column: the number stands at one distance from its row, and the texts tell the rows apart.
        [Fact]
        public void WaitingCell_A_column_of_texts_with_a_number_among_them_tells_the_rows()
        {
            var rig = new Rig(new[] { "No", "Mark", "Length", "Running" }, new[] { N(1), N(1), N(10), N(1) }, new[] { N(2), T("B"), N(10), N(2) }, new[] { N(3), T("A"), N(10), N(3) });
            rig.Script.Formulas = true;
            rig.Service.Reload();
            WaitForExcel(rig, new EditBatch("Length").Set("items", rig.At(5), "Length", N(777)));
            rig.Store.SetCell("items", 5, "Mark", T("A"));
            rig.Store.SetCell("items", 6, "Mark", T("B"));
            rig.Service.RetryPending();
            Assert.Equal(EditStatus.Refused, Assert.Single(rig.Ended).Status);
            Assert.All(rig.Store.Read(Items()).Snapshot.Rows, row => Assert.Equal(N(10), row["Length"]));
        }

        // Excel gives a running number to a new row only where the column is one formula. Else the new cell is blank, and goes with its row.
        [Fact]
        public void WaitingCell_A_running_number_with_a_blank_among_them_is_one_still()
        {
            var rig = new Rig(new[] { "No", "Length", "Running" }, new[] { N(1), N(10), None }, new[] { N(2), N(10), N(2) }, new[] { N(3), N(10), N(3) });
            rig.Script.Formulas = true;
            rig.Service.Reload();
            WaitForExcel(rig, new EditBatch("Length").Set("items", rig.At(6), "Length", N(777)));
            foreach ((int row, int no, CellValue running) in new[] { (4, 3, N(1)), (5, 1, None), (6, 2, N(3)) })
            {
                rig.Store.SetCell("items", row, "No", N(no));
                rig.Store.SetCell("items", row, "Running", running);
            }
            rig.Service.RetryPending();
            Assert.Equal((N(3), N(777)), (rig.Cell(4, "No"), rig.Cell(4, "Length")));
        }

        // A new row of the same name takes the user's place, so every name stands where it stood. There is one row more.
        [Fact]
        public void WaitingCell_Names_that_stand_still_prove_nothing_where_a_row_came() =>
            Assert.Equal(0, WhoGot(Things("a 10 25", "b 10 75", "b 20 75", "b 30 75"), "total", 2, all =>
            {
                all[0].Cover = 30;
                return Numbered(new[] { all[0], new Thing { Id = 9, Name = "b", Length = 10, Cover = 50 } }.Concat(all.Skip(1)));
            }));

        [Theory]
        [InlineData("")]
        [InlineData("number")]
        [InlineData("total")]
        [InlineData("number total")]
        public void WaitingCell_Is_kept_back_where_rows_were_sorted_and_then_numbered_again(string formulas)
        {
            List<Thing> things = Things("a 10 75", "b 10 75", "c 10 75", "d 10 75");
            foreach ((int id, int no) in new[] { (1, 3), (2, 1), (3, 4), (4, 2) }) things.Single(x => x.Id == id).No = no;
            Assert.Equal(0, WhoGot(things, formulas, 1, all => Numbered(all.OrderByDescending(x => x.Name))));
        }

        [Theory]
        [InlineData("")]
        [InlineData("number")]
        [InlineData("total")]
        [InlineData("number total")]
        public void WaitingCell_Is_kept_back_where_a_row_was_added_and_all_numbered_again(string formulas) =>
            Assert.Equal(0, WhoGot(Things("a 10 75", "b 10 75", "c 30 75"), formulas, 2, all => Numbered(new[] { New() }.Concat(all))));

        private static Thing New(int length = 40) => new Thing { Id = 9, Name = "new", Length = length, Cover = 75 };

        // The columns are looked through anew for each read: those of the first, where one cell changed, would not show what the second did.
        [Fact]
        public void WaitingCell_Is_kept_back_where_the_rows_were_numbered_again_after_another_change() =>
            Assert.Equal(0, WhoGot(Things("a 10 75", "b 10 75", "c 30 75"), "total", 2, all => { all[2].Cover = 50; return all.ToList(); }, all => Numbered(new[] { New() }.Concat(all))));

        [Fact]
        public void WaitingCell_Is_kept_back_where_rows_went_and_the_others_were_numbered_again() =>
            Assert.Equal(0, WhoGot(Things("a 10 75", "b 20 75", "c 10 75", "d 30 75", "e 10 75"), "total", 3, all => Numbered(all.Skip(2))));

        // The row that the user meant is gone, and the next one has its number and its place.
        [Theory]
        [InlineData("")]
        [InlineData("number")]
        [InlineData("total")]
        public void WaitingCell_Is_kept_back_where_its_own_row_went_and_the_others_were_numbered_again(string formulas) =>
            Assert.Equal(0, WhoGot(Things("a 10 75", "b 10 75", "c 10 50"), formulas, 2, all => Numbered(all.Where(x => x.Id != 2))));

        // A row made the same as another one is no sign of that: both are there.
        [Theory]
        [InlineData("")]
        [InlineData("number")]
        [InlineData("total")]
        public void WaitingCell_A_row_made_like_another_one_is_its_own_still(string formulas) =>
            Assert.Equal(2, WhoGot(Things("a 10 75", "b 10 75", "a 10 50"), formulas, 2, all => { all[1].Name = "a"; all[1].Cover = 50; return all; }));

        // One name is gone with the row that went, as many rows as before are there, and every total is another one.
        [Fact]
        public void WaitingCell_Is_kept_back_where_a_row_went_another_came_and_all_were_numbered_again() =>
            Assert.Equal(0, WhoGot(Things("a 10 75", "b 10 75", "c 30 75", "d 40 75"), "total", 2, all => Numbered(new[] { New(70) }.Concat(all.Take(3)))));

        // Numbers typed 1, 2, 3 beside a formula move with their rows. They stand at one distance from their rows before and after, but not at the same.
        [Fact]
        public void WaitingCell_Numbers_typed_in_order_tell_the_rows_that_moved()
        {
            var rig = new Rig(new[] { "No", "Length", "Order", "Total" }, new[] { N(1), N(10), N(1), N(10) }, new[] { N(2), N(10), N(2), N(20) }, new[] { N(3), N(10), N(3), N(30) });
            rig.Script.Formulas = true;
            rig.Service.Reload();
            WaitForExcel(rig, new EditBatch("Length").Set("items", rig.At(5), "Length", N(777)));
            rig.Store.InsertRows(Items(), 0, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue> { ["No"] = N(9), ["Length"] = N(40) } });
            for (int i = 1; i <= 4; i++)
            {
                rig.Store.SetCell("items", HeaderRow + i, "No", N(i));
                rig.Store.SetCell("items", HeaderRow + i, "Total", N(30 + 10 * i));
            }
            rig.Service.RetryPending();
            Assert.Equal(EditStatus.Refused, Assert.Single(rig.Ended).Status);
        }

        // Nothing is left out in a table with no formulas: the third column tells the rows, wherever it stands.
        [Fact]
        public void WaitingCell_In_a_table_with_no_formulas_every_column_counts()
        {
            var rig = new Rig(new[] { "No", "Length", "Cover", "Weight" }, new[] { N(1), N(20), N(20), N(5) }, new[] { N(2), N(10), N(30), N(9) }, new[] { N(3), N(10), N(40), N(7) });
            WaitForExcel(rig, new EditBatch("Length").Set("items", rig.At(5), "Length", N(777)));
            rig.Store.SetCell("items", 4, "Length", N(10));
            for (int i = 1; i <= 3; i++) rig.Store.SetCell("items", HeaderRow + i, "Cover", N(10 * i));
            rig.Service.RetryPending();
            Assert.Equal(N(777), rig.Cell(5, "Length"));
        }

        // Each history is one that Excel's dialogs or a few keys give while a value waits: all rows are numbered again in each. A row with the same name,
        // length and cover as the user's cannot be told from it once it has its number and its place, so it may get the value.
        [Theory]
        [InlineData("number")]
        [InlineData("total")]
        public void WaitingCell_Random_histories_reach_no_row_with_other_cells(string formulas)
        {
            for (int seed = 0; seed < 400; seed++)
            {
                var random = new Random(seed);
                List<Thing> things = Enumerable.Range(1, random.Next(2, 7)).Select(i => new Thing { Id = i, Name = "abcdefgh"[random.Next(8)].ToString(), Length = random.Next(1, 4) * 10, Cover = random.Next(1, 4) * 25 }).ToList();
                Numbered(random.Next(2) == 0 ? things : things.OrderBy(_ => random.Next()).ToList()).Count();
                int id = random.Next(things.Count) + 1, history = random.Next(3);
                Thing mine = things[id - 1];
                (string, int, int) was = (mine.Name, mine.Length, mine.Cover);
                List<Thing> then = null;
                int got = WhoGot(things, formulas, id, all =>
                {
                    IEnumerable<Thing> rows = history == 0 ? all : all.OrderBy(x => x.Cover).ThenByDescending(x => x.No).ToList();
                    if (history != 1) rows = rows.Take(id / 2).Concat(new[] { New(random.Next(1, 4) * 10) }).Concat(rows.Skip(id / 2)).ToList();
                    return then = Numbered(rows).ToList();
                });
                Thing who = then.SingleOrDefault(x => x.Id == got);
                Assert.True(who == null || (who.Name, who.Length, who.Cover) == was, $"Seed {seed}, history {history}: the value for row {id} went to row {got}.");
            }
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
