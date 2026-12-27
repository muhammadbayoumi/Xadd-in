using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.samples;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    public partial class TableSessionTests
    {
        public class UndoStepsTests
        {
            private readonly Desk d = TakingRows();
            private readonly List<UndoAnswer> answers = new();
            private UndoAnswer Last => answers.Last();
            private readonly UndoSteps steps;

            public UndoStepsTests()
            {
                steps = new UndoSteps(d.Edits, d.Numbers, null, () => d.Session.HasLater);
                steps.Answered += (_, answer) => answers.Add(answer);
            }

            [Fact]
            public void Empty_history_takes_the_number_first_even_when_locked()
            {
                d.Edits.ReadOnly = true;
                steps.Undo(7);
                steps.Redo(8);
                Assert.Equal(8, d.Numbers.Highest);
                Assert.All(answers, a => { Assert.Null(a.Became); Assert.Null(a.Words); Assert.Null(a.Place); });
                Assert.Throws<ArgumentOutOfRangeException>(() => steps.Undo(8));
            }

            [Fact]
            public void Cells_come_before_the_number_and_place_both_ways()
            {
                d.Type(1, 1, Length, "5");
                d.Told.Clear();
                steps.Answered += (_, a) =>
                {
                    var change = Assert.Single(d.Told);
                    Assert.Null(change.Number);
                    Assert.Equal(new[] { Length, Double }.OrderBy(h => h), change.Cells.Select(c => c.Header).OrderBy(h => h));
                    Assert.Equal(TableEntities.Cell(Piles, "P1", Length), a.Place);
                    Assert.Equal(2, a.Row.SheetRow);
                    d.Told.Clear();
                };
                steps.Undo(2);
                Assert.Equal(N(11), d.Held(Length));
                steps.Redo(3);
                Assert.Equal(N(5), d.Held(Length));
                Assert.Equal(new int?[] { 2, 3 }, answers.Select(a => a.Number));
            }

            [Fact]
            public void Rename_keeps_the_id_and_uses_the_current_key()
            {
                d.Type(1, 1, Pile, "P9");
                steps.Undo(2);
                Assert.Equal(TableEntities.Cell(Piles, "P1", Pile), Last.Place);
                Assert.Equal("P1", Last.Row.Key);
                Assert.Equal(1, d.Session.Rows.First());
            }

            [Fact]
            public void Paste_prefers_inserted_rows_and_never_reuses_ids()
            {
                Paste(d, 2, Pile, "P2\t20\nP3\t30\nP4\t40");
                steps.Undo(2);
                Assert.Equal(N(12), d.Held(Length, 1));
                Assert.Equal(new[] { 1, 2 }, d.Session.Rows);
                Assert.Equal(TableEntities.Cell(Piles, "P2", Length), Last.Place);
                steps.Redo(3);
                Assert.Equal(new[] { 1, 2, 5, 6 }, d.Session.Rows);
                Assert.Equal(TableEntities.Row(Piles, "P3"), Last.Place);
            }

            [Fact]
            public void Restoring_a_delete_reports_the_loss_of_formulas()
            {
                object[,] Matrix(int rows) => (object[,])Array.CreateInstance(typeof(object), new[] { rows, 3 }, new[] { 1, 1 });
                var headers = Matrix(1);
                var body = Matrix(2);
                headers[1, 1] = Pile; headers[1, 2] = Length; headers[1, 3] = Cover;
                body[1, 1] = "P1"; body[1, 2] = 11d; body[2, 1] = "P2"; body[2, 2] = 12d;
                d.Shy.FormulaRead = s => s == Schema ? ReadResult.Of(TableReading.Read(s,
                    new RawTable("Piles", 1, 3, headers, 2, body, true), new NoHash())) : null;
                d.Edits.Reload();
                d.Shy.FormulaRead = null;
                d.Session.Delete(1, new[] { 1 });
                steps.Undo(2);
                Assert.Equal(new[] { 3, 2 }, d.Session.Rows);
                Assert.Equal(TableEntities.Row(Piles, "P1"), Last.Place);
                Assert.Equal(CellState.Written, Last.Became);
                Assert.Equal("The deleted rows are back with their values, but without their formulas.", Last.Words);
            }

            [Fact]
            public void Removing_a_row_ends_its_draft_and_redo_gives_a_positive_id()
            {
                d.Type(1, -1, Pile, "P3");
                d.Session.Draft(-1, Length, "9.");
                steps.Undo(2);
                Assert.Null(d.Session.Open);
                Assert.Equal(TableEntities.Table(Piles), Last.Place);
                steps.Redo(3);
                Assert.True(d.Session.Rows.Last() > 0);
                Assert.Equal(TableEntities.Row(Piles, "P3"), Last.Place);
            }

            [Fact]
            public void Delete_and_renumber_are_one_step()
            {
                using var project = DuctX.Sample(new Never());
                using var pages = ((IPagedProduct)new DuctX()).CreatePages(project, project.Open);
                var part = ((TablesBody)pages.Body(DuctX.FittingsPage)).Tables[0];
                using var session = new TableSession(project.Edits, part, new EditNumbers(), English);
                using var undo = new UndoSteps(project.Edits, null, null, null);
                session.Type(1, -1, "Kind", "Tee");
                session.Delete(2, new[] { 1 });
                Assert.Equal(2, session.Rows.Count);
                undo.Undo();
                Assert.Equal(new[] { N(1), N(2), N(3) }, project.Edits.Current.Tables["fittings"].Rows.Select(r => r["No."]));
            }

            [Fact]
            public void Hand_change_is_never_overwritten()
            {
                d.Type(1, 1, Length, "5");
                d.Store.Inner.SetCell(Piles, 2, Length, N(6));
                d.Edits.Reload();
                steps.Undo(2);
                Assert.Contains("changed by hand", Last.Words);
                Assert.Null(Last.Place);
                Assert.Equal(N(6), d.Held(Length));
                Assert.True(d.Edits.CanUndo);
            }

            [Fact]
            public void Waiting_insert_and_its_later_turn_both_block_undo()
            {
                d.Type(1, 1, Length, "5");
                d.Store.Inner.FailNext(WriteOutcome.Busy);
                d.Type(2, -1, Pile, "P3");
                d.Type(3, -1, Length, "9");
                steps.Undo(4);
                Assert.Single(d.Edits.Pending);
                d.Edits.RetryPending();
                Assert.Empty(d.Edits.Pending);
                steps.Undo(5);
                Assert.All(answers, a => Assert.Equal("An edit is still waiting for Excel; undo waits until it is written or discarded.", a.Words));
                d.Later.Dequeue()();
                Assert.Equal(N(9), d.Held(Length, 2));
                steps.Undo(6);
                Assert.Equal(CellValue.Empty, d.Held(Length, 2));
                using var other = new UndoSteps(d.Edits, null, null, () => true);
                other.Answered += (_, a) => answers.Add(a);
                other.Redo(7);
                Assert.Equal("An edit is still waiting for Excel; redo waits until it is written or discarded.", Last.Words);
            }

            [Fact]
            public void Read_only_uses_the_project_reason_when_supplied()
            {
                d.Type(1, 1, Length, "5");
                d.Edits.ReadOnly = true;
                steps.Undo(2);
                Assert.Equal("The workbook is read-only, so the window only shows it.", Last.Words);
                using var other = new UndoSteps(d.Edits, d.Numbers, () => "Locked", null);
                other.Answered += (_, a) => answers.Add(a);
                other.Undo(3);
                Assert.Equal("Locked", Last.Words);
                using var silent = new UndoSteps(d.Edits, d.Numbers, () => " ", null);
                silent.Answered += (_, a) => answers.Add(a);
                silent.Undo(4);
                Assert.Equal("The project is read-only, so the window only shows it.", Last.Words);
                Assert.True(d.Edits.CanUndo);
                d.Edits.ReadOnly = false;
                d.Store.Inner.SetCell(Piles, 2, Length, N(6));
                other.Undo(5);
                Assert.Contains("changed by hand", Last.Words);
            }

            [Theory]
            [InlineData(false)]
            [InlineData(true)]
            public void Waiting_step_ends_once_unless_disposed(bool dispose)
            {
                d.Type(1, 1, Length, "5");
                d.Store.Inner.FailNext(WriteOutcome.Busy);
                steps.Undo(2);
                Assert.Equal(CellState.Waiting, Last.Became);
                Assert.Null(Last.Place);
                if (dispose) steps.Dispose();
                d.Edits.RetryPending();
                Assert.All(answers, a => Assert.Equal(2, a.Number));
                Assert.Equal(dispose ? 1 : 2, answers.Count);
                if (!dispose) Assert.Equal(TableEntities.Cell(Piles, "P1", Length), Last.Place);
            }

            [Fact]
            public void Refusal_local_row_and_draft_survive()
            {
                d.Type(1, 1, Length, "5");
                d.Type(2, 1, Length, "x");
                int local = d.Session.Add();
                d.Session.Draft(2, Length, "7.");
                steps.Undo(3);
                Assert.Contains(local, d.Session.Rows);
                Assert.Equal("2.Length=7.", d.Open);
                var cell = d.Session.CellsOf(1).Single(c => c.Header == Length);
                Assert.Equal((CellState.Refused, "x", "11"), (cell.State, cell.Text, cell.Held));
            }

            [Fact]
            public void Nameless_rows_are_told_apart()
            {
                var desk = new Desk(null, new[] { CellValue.Empty, N(11), CellValue.Empty }, new[] { CellValue.Empty, N(12), CellValue.Empty });
                using var undo = new UndoSteps(desk.Edits, desk.Numbers, null, null);
                undo.Answered += (_, a) => answers.Add(a);
                desk.Type(1, 2, Length, "5");
                undo.Undo(2);
                Assert.Equal(TableEntities.Cell(Piles, "", Length), Last.Place);
                Assert.Equal(("", 3), (Last.Row.Key, Last.Row.SheetRow));
            }

            [Fact]
            public void Partial_write_explains_the_lost_history()
            {
                Paste(d, 2, Pile, "P2\t20\nP3\t30");
                d.Shy.AfterWrite = () => d.Store.Inner.FailNext(WriteOutcome.Conflict);
                steps.Undo(2);
                Assert.EndsWith("Part of it was changed, and earlier changes can no longer be undone.", Last.Words);
                Assert.Null(Last.Place);
                Assert.Equal(N(12), d.Held(Length, 1));
                Assert.False(d.Edits.CanUndo || d.Edits.CanRedo);
            }

            [Theory]
            [InlineData("cell")]
            [InlineData("deleted row")]
            [InlineData("added row")]
            public void Read_after_busy_reports_the_place_after_the_cells(string what)
            {
                if (what == "cell") d.Type(1, 1, Length, "5");
                else if (what == "deleted row") d.Session.Delete(1, new[] { 1 });
                else d.Type(1, -1, Pile, "P3");
                // The step reads the table before it writes, so only the read after the write is refused.
                d.Shy.AfterWrite = d.Shy.AfterMove = () => d.Shy.UnreadTable = Piles;
                steps.Undo(2);
                Assert.Equal("The change is saved. The table shows it once Excel is free.", Assert.Single(answers).Words);
                Assert.Null(Last.Place);
                d.Edits.Submit(new EditBatch("Depth").Set(Caps, new RowRef("C1", 2), "Depth", N(8)));
                Assert.Single(answers);
                d.Shy.UnreadTable = null;
                d.Told.Clear();
                steps.Answered += (_, _) => Assert.Null(Assert.Single(d.Told).Number);
                d.Edits.Reload();
                d.Edits.Reload();
                Assert.Equal(2, answers.Count);
                Assert.Equal((2, CellState.Written, null), (Last.Number, Last.Became, Last.Words));
                Assert.Equal(what == "cell" ? TableEntities.Cell(Piles, "P1", Length) : what == "deleted row" ? TableEntities.Row(Piles, "P1") : TableEntities.Table(Piles), Last.Place);
            }

            [Fact]
            public void Replaced_step_has_no_place()
            {
                d.Type(1, 1, Length, "5");
                d.Store.Inner.FailNext(WriteOutcome.Busy);
                steps.Undo(2);
                d.Type(3, 1, Length, "8");
                Assert.Equal(CellState.Written, Last.Became);
                Assert.Null(Last.Place);
                d.Edits.RetryPending();
                Assert.Equal(2, answers.Count);
                Assert.Equal(N(8), d.Held(Length));
            }

            [Fact]
            public void Closed_table_needs_no_session_or_number()
            {
                d.Edits.Submit(new EditBatch("Depth").Set(Caps, new RowRef("C1", 2), "Depth", N(8)));
                using var undo = new UndoSteps(d.Edits, null, null, null);
                undo.Answered += (_, a) => answers.Add(a);
                undo.Undo();
                Assert.Null(Last.Number);
                Assert.Equal(TableEntities.Cell(Caps, "C1", "Depth"), Last.Place);
                Assert.Empty(d.Told);
            }

            [Fact]
            public void Undo_accounts_for_a_deleted_row_above_the_cell()
            {
                d.Edits.Submit(new EditBatch("Insert and edit")
                    .Set(Piles, new RowRef("P1", 2), Length, N(5))
                    .InsertRow(Piles, 0, new Dictionary<string, CellValue> { [Pile] = T("P3") }));
                steps.Undo(1);
                Assert.Equal(TableEntities.Cell(Piles, "P1", Length), Last.Place);
                Assert.Equal(2, Last.Row.SheetRow);
            }

            [Fact]
            public void Keyless_table_points_to_the_column()
            {
                var schema = new TableSchema("settings", "Settings", Array.Empty<string>(),
                    new[] { new ColumnSpec(Length, ColumnType.Number, false) }, new TableSheetLayout("Settings"));
                d.Store.Inner.Add("settings", "Settings", 1, new[] { Length }, new[] { new[] { N(11) } });
                var edits = new EditService(new[] { schema }, d.Store, new NoHash());
                edits.Reload();
                edits.Submit(new EditBatch("Settings").Set("settings", new RowRef("", 2), Length, N(5)));
                using var undo = new UndoSteps(edits, null, null, null);
                undo.Answered += (_, a) => answers.Add(a);
                undo.Undo();
                Assert.Equal(TableEntities.Column("settings", Length), Last.Place);
                Assert.Null(Last.Row);
            }

            [Fact]
            public void Paste_waiting_for_an_insert_blocks_undo_until_sent()
            {
                d.Store.Inner.FailNext(WriteOutcome.Busy);
                d.Type(1, -1, Pile, "P3");
                Paste(d, -1, Length, "9", 2);
                d.Edits.RetryPending();
                steps.Undo(3);
                Assert.Equal(CellState.Refused, Last.Became);
                d.Later.Dequeue()();
                Assert.False(d.Session.HasLater);
                Assert.Equal(N(9), d.Held(Length, 2));
            }

            [Fact]
            public void Exception_answers_then_propagates()
            {
                d.Type(1, 1, Length, "5");
                d.Store.ThrowNext = true;
                Assert.Throws<InvalidOperationException>(() => steps.Undo(2));
                Assert.Equal(CellState.Refused, Last.Became);
                Assert.Equal("The change could not be saved.", Last.Words);
                Assert.True(d.Edits.CanUndo);
            }

            [Fact]
            public void Exception_after_a_part_was_written_says_so()
            {
                Paste(d, 2, Pile, "P2\t20\nP3\t30");
                d.Shy.AfterWrite = () => d.Store.ThrowNext = true;
                Assert.Throws<InvalidOperationException>(() => steps.Undo(2));
                Assert.Equal("The change could not be saved. Part of it was changed, and earlier changes can no longer be undone.", Last.Words);
                Assert.Null(Last.Place);
                d.Edits.Reload();
                Assert.Equal((N(12), T("P3")), (d.Held(Length, 1), d.Held(Pile, 2)));
                Assert.False(d.Edits.CanUndo || d.Edits.CanRedo);
            }

            [Fact]
            public void A_failed_store_has_the_same_words_as_a_typed_value()
            {
                d.Type(1, 1, Length, "5");
                d.Store.Inner.FailNext(WriteOutcome.Failed);
                steps.Undo(2);
                Assert.Equal("The change could not be saved.", Last.Words);
                d.Store.Inner.FailNext(WriteOutcome.Failed);
                d.Type(3, 1, Length, "9");
                Assert.Equal(d.Told.Last().Reason, Last.Words);
                d.Store.Inner.FailNext(WriteOutcome.Busy);
                steps.Undo(4);
                d.Store.ThrowNext = true;
                Assert.Throws<InvalidOperationException>(() => d.Edits.RetryPending());
                Assert.Equal((4, CellState.Refused, "The change could not be saved."), (Last.Number, Last.Became, Last.Words));
            }

            [Fact]
            public void A_failed_store_after_a_part_was_written_says_both()
            {
                Paste(d, 2, Pile, "P2\t20\nP3\t30");
                d.Shy.AfterWrite = () => d.Store.Inner.FailNext(WriteOutcome.Failed);
                steps.Undo(2);
                Assert.Equal("The change could not be saved. Part of it was changed, and earlier changes can no longer be undone.", Last.Words);
            }

            // Four piles, 11 to 14, as a sort or a delete above needs rows to pass.
            private (Desk Desk, UndoSteps Steps) Four(params string[] names)
            {
                if (names.Length == 0) names = new[] { "P1", "P2", "P3", "P4" };
                var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")).WithAddCopyingLast(),
                    names.Select((name, i) => new[] { name.Length == 0 ? CellValue.Empty : T(name), N(11 + i), CellValue.Empty }).ToArray());
                var undo = new UndoSteps(desk.Edits, desk.Numbers, null, () => desk.Session.HasLater);
                undo.Answered += (_, a) => answers.Add(a);
                return (desk, undo);
            }

            private void At(string key, int sheetRow, string header = Length)
            {
                Assert.Equal(CellState.Written, Last.Became);
                Assert.Equal(TableEntities.Cell(Piles, key, header), Last.Place);
                Assert.Equal((key, sheetRow), (Last.Row.Key, Last.Row.SheetRow));
            }

            private void AtTheTable()
            {
                Assert.Equal((CellState.Written, TableEntities.Table(Piles)), (Last.Became, Last.Place));
                Assert.Null(Last.Row);
            }

            [Theory]
            [InlineData(true)]
            [InlineData(false)]
            public void Place_follows_a_sorted_row(bool read)
            {
                var (desk, undo) = Four();
                desk.Type(1, 1, Length, "5");
                desk.Store.Inner.MoveRow(Piles, 2, 5);
                if (read) desk.Edits.Reload();
                undo.Undo(2);
                Assert.Equal(N(11), desk.Held(Length, 3));
                At("P1", 5);
                undo.Redo(3);
                At("P1", 5);
            }

            [Fact]
            public void Place_follows_a_renamed_row_through_a_sort()
            {
                var (desk, undo) = Four();
                desk.Type(1, 1, Pile, "Q1");
                desk.Store.Inner.MoveRow(Piles, 2, 5);
                undo.Undo(2);
                At("P1", 5, Pile);
                undo.Redo(3);
                At("Q1", 5, Pile);
            }

            [Fact]
            public void Place_follows_a_row_sorted_before_a_late_read()
            {
                var (desk, undo) = Four();
                desk.Type(1, 1, Length, "5");
                desk.Shy.AfterWrite = () => desk.Shy.Unread = true;
                undo.Undo(2);
                desk.Shy.Unread = false;
                desk.Store.Inner.MoveRow(Piles, 2, 5);
                desk.Edits.Reload();
                At("P1", 5);
            }

            [Fact]
            public void Place_of_a_returned_row_follows_a_sort_before_a_late_read()
            {
                var (desk, undo) = Four();
                desk.Session.Delete(1, new[] { 1 });
                desk.Shy.AfterMove = () => desk.Shy.Unread = true;
                undo.Undo(2);
                desk.Shy.Unread = false;
                desk.Store.Inner.MoveRow(Piles, 2, 5);
                desk.Edits.Reload();
                Assert.Equal(TableEntities.Row(Piles, "P1"), Last.Place);
                Assert.Equal(("P1", 5), (Last.Row.Key, Last.Row.SheetRow));
            }

            [Fact]
            public void Place_accounts_for_a_delete_queued_behind_the_undo()
            {
                var (desk, undo) = Four();
                desk.Type(1, 3, Length, "5");
                desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
                undo.Undo(2);
                desk.Session.Delete(3, new[] { 1 });
                desk.Edits.RetryPending();
                Assert.Equal(N(13), desk.Held(Length, 1));
                At("P3", 3);
            }

            [Fact]
            public void A_row_deleted_behind_its_undo_leaves_the_table_as_the_place()
            {
                var (desk, undo) = Four();
                desk.Type(1, 1, Length, "5");
                desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
                undo.Undo(2);
                desk.Session.Delete(3, new[] { 1 });
                desk.Edits.RetryPending();
                Assert.Equal(new[] { T("P2"), T("P3"), T("P4") }, desk.Edits.Current.Tables[Piles].Rows.Select(r => r[Pile]));
                AtTheTable();
            }

            [Fact]
            public void Place_follows_a_rename_queued_behind_the_undo()
            {
                var (desk, undo) = Four();
                desk.Type(1, 1, Length, "5");
                desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
                undo.Undo(2);
                desk.Type(3, 1, Pile, "Q1");
                desk.Edits.RetryPending();
                At("Q1", 2);
            }

            [Fact]
            public void A_nameless_row_is_found_after_a_wait_and_never_mistaken()
            {
                // The undo gives the second nameless row 12, which the third one holds too.
                var (desk, undo) = Four("", "", "", "P4");
                desk.Type(1, 3, Length, "12");
                desk.Type(2, 2, Length, "5");
                desk.Store.Inner.FailNext(WriteOutcome.Busy);
                undo.Undo(3);
                desk.Edits.RetryPending();
                At("", 3);
                undo.Redo(4);
                // With the row itself deleted behind the undo, the other one comes to its place with the same value.
                desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
                undo.Undo(5);
                desk.Session.Delete(6, new[] { desk.Session.Rows[1] });
                desk.Edits.RetryPending();
                Assert.Equal((CellValue.Empty, N(12)), (desk.Held(Pile, 1), desk.Held(Length, 1)));
                AtTheTable();
            }

            [Fact]
            public void A_nameless_row_sorted_before_a_late_read_is_told_from_the_other()
            {
                var (desk, undo) = Four("", "", "P3", "P4");
                desk.Store.Inner.SetCell(Piles, 3, Cover, N(80));
                desk.Store.Inner.SetCell(Piles, 3, Length, N(11));
                desk.Edits.Reload();
                desk.Type(1, 1, Length, "5");
                desk.Shy.AfterWrite = () => desk.Shy.Unread = true;
                undo.Undo(2);
                desk.Shy.Unread = false;
                desk.Store.Inner.MoveRow(Piles, 2, 3);
                desk.Edits.Reload();
                Assert.Equal(new[] { N(11), N(11) }, desk.Edits.Current.Tables[Piles].Rows.Take(2).Select(r => r[Length]));
                AtTheTable();
            }

            [Fact]
            public void A_repeated_name_that_comes_back_is_told_from_the_other_row()
            {
                var (desk, undo) = Four("P1", "P2", "P3", "P1");
                desk.Type(1, 1, Pile, "Q1");
                undo.Undo(2);
                At("P1", 2, Pile);
                undo.Redo(3);
                desk.Store.Inner.MoveRow(Piles, 2, 5);
                desk.Store.Inner.MoveRow(Piles, 4, 2);
                undo.Undo(4);
                Assert.Equal(new[] { (T("P1"), N(14)), (T("P1"), N(11)) }, desk.Edits.Current.Tables[Piles].Rows.Where(r => r.Key == "P1").Select(r => (r[Pile], r[Length])));
                AtTheTable();
            }

            [Fact]
            public void A_key_of_several_columns_is_followed_whole()
            {
                var schema = new TableSchema("bars", "Bars", new[] { "Cage", "Mark" }, new[]
                {
                    new ColumnSpec("Cage", ColumnType.Text, true), new ColumnSpec("Mark", ColumnType.Text, true), new ColumnSpec("No", ColumnType.Number, false),
                }, new TableSheetLayout("Bars"));
                d.Store.Inner.Add("bars", "Bars", 1, new[] { "Cage", "Mark", "No" }, new[]
                {
                    new[] { T("A"), T("1"), N(3) }, new[] { T("A"), T("2"), N(4) }, new[] { T("C"), T("1"), N(5) },
                });
                var edits = new EditService(new[] { schema }, d.Store, new NoHash());
                edits.Reload();
                RowRef Bar(int row) => new RowRef(edits.Current.Tables["bars"].Rows[row].Key, row + 2);
                edits.Submit(new EditBatch("Cage").Set("bars", Bar(0), "Cage", T("B")));
                using var undo = new UndoSteps(edits, null, null, null);
                undo.Answered += (_, a) => answers.Add(a);
                // Row A 2 takes the place the row had, and holds the cage the undo writes.
                d.Store.Inner.MoveRow("bars", 2, 4);
                undo.Undo();
                Assert.Equal(TableEntities.Cell("bars", Bar(2).Key, "Cage"), Last.Place);
                Assert.Equal((T("1"), 4), (edits.Current.Tables["bars"].Rows[2]["Mark"], Last.Row.SheetRow));
                undo.Redo();
                d.Store.Inner.FailNext(WriteOutcome.Busy, 2);
                undo.Undo();
                edits.Submit(new EditBatch("Delete").DeleteRow("bars", Bar(2)));
                edits.RetryPending();
                Assert.Equal(new[] { T("A"), T("C") }, edits.Current.Tables["bars"].Rows.Select(r => r["Cage"]));
                Assert.Equal(TableEntities.Table("bars"), Last.Place);
            }

            [Fact]
            public void A_row_left_blank_is_not_shown_so_the_next_cell_or_the_table_is_the_place()
            {
                var (desk, undo) = Four("", "P2");
                desk.Session.Clear(1, new[] { (1, Length) });
                undo.Undo(2);
                At("", 2);
                undo.Redo(3);
                Assert.Single(desk.Edits.Current.Tables[Piles].Rows);
                AtTheTable();
                undo.Undo(4);
                int first = desk.Session.Rows[0];
                desk.Session.Clear(5, new[] { (first, Length), (2, Length) });
                undo.Undo(6);
                At("", 2);
                undo.Redo(7);
                At("P2", 3);
            }

            [Fact]
            public void A_cell_of_a_row_that_was_fully_blank_is_found_at_its_place()
            {
                var (desk, undo) = Four("", "P2", "");
                desk.Store.Inner.SetCell(Piles, 2, Length, N(13));
                desk.Store.Inner.SetCell(Piles, 2, Cover, N(80));
                desk.Edits.Reload();
                desk.Session.Clear(1, new[] { (desk.Session.Rows[2], Length) });
                Assert.Equal(2, desk.Edits.Current.Tables[Piles].Rows.Count);
                undo.Undo(2);
                At("", 4);
            }

            [Fact]
            public void Two_rows_that_were_fully_blank_are_told_apart_by_their_place()
            {
                var (desk, undo) = Four("P1", "P2", "", "");
                desk.Store.Inner.SetCell(Piles, 5, Length, N(13));
                desk.Edits.Reload();
                desk.Session.Clear(1, new[] { (desk.Session.Rows[2], Length), (desk.Session.Rows[3], Length) });
                undo.Undo(2);
                At("", 4);
            }

            [Fact]
            public void One_nameless_row_of_a_table_with_names_is_a_cell()
            {
                var (desk, undo) = Four("");
                desk.Type(1, 1, Length, "5");
                undo.Undo(2);
                At("", 2);
            }

            [Fact]
            public void A_late_answer_comes_after_the_rows_it_names()
            {
                using var late = new UndoSteps(d.Edits, d.Numbers, null, () => d.Session.HasLater, d.Later.Enqueue);
                late.Answered += (_, a) =>
                {
                    answers.Add(a);
                    if (a.Place.HasValue) Assert.Equal("P1", d.Session.CellsOf(d.Session.Rows[0]).Single(c => c.Header == Pile).Text);
                };
                d.Session.Delete(1, new[] { 1 });
                d.Store.Inner.FailNext(WriteOutcome.Busy, 2);
                late.Undo(2);
                d.Type(3, -1, Pile, "P5");
                d.Edits.RetryPending();
                Assert.Equal(CellState.Waiting, Last.Became);
                while (d.Later.Count > 0) d.Later.Dequeue()();
                Assert.Equal((2, TableEntities.Row(Piles, "P1"), 2), (Last.Number, Last.Place, Last.Row.SheetRow));
                Assert.Equal(2, answers.Count);
            }

            [Fact]
            public void A_late_read_is_told_after_a_session_opened_since()
            {
                using var late = new UndoSteps(d.Edits, d.Numbers, null, null, d.Later.Enqueue);
                var order = new List<string>();
                late.Answered += (_, a) => order.Add("undo " + a.Place.HasValue);
                d.Type(1, 1, Length, "5");
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                late.Undo(2);
                using var second = new TableSession(d.Edits, d.Part, new EditNumbers(), English, null, d.Later.Enqueue);
                second.Answered += (_, _) => order.Add("session");
                d.Shy.Unread = false;
                d.Edits.Reload();
                // The table is read again before the turn comes: one answer all the same, and with the place as it is then.
                d.Store.Inner.MoveRow(Piles, 2, 3);
                d.Edits.Reload();
                late.Answered += (_, a) => answers.Add(a);
                while (d.Later.Count > 0) d.Later.Dequeue()();
                Assert.Equal(new[] { "undo False", "session", "session", "undo True" }, order);
                At("P1", 3);
            }

            [Theory]
            [InlineData(false)]
            [InlineData(true)]
            public void A_later_turn_tells_nothing_once_disposed(bool unread)
            {
                var late = new UndoSteps(d.Edits, d.Numbers, null, null, d.Later.Enqueue);
                late.Answered += (_, a) => answers.Add(a);
                d.Type(1, 1, Length, "5");
                if (unread) d.Shy.AfterWrite = () => d.Shy.Unread = true;
                else d.Store.Inner.FailNext(WriteOutcome.Busy);
                late.Undo(2);
                d.Shy.Unread = false;
                if (unread) d.Edits.Reload();
                else d.Edits.RetryPending();
                late.Dispose();
                d.Later.Dequeue()();
                Assert.Single(answers);
            }

            [Fact]
            public void A_returned_row_deleted_behind_the_undo_is_not_the_place()
            {
                d.Edits.Submit(new EditBatch("Delete").DeleteRow(Piles, new RowRef("P1", 2)).DeleteRow(Caps, new RowRef("C1", 2)));
                d.Store.InsertsBeforeFail = 1;
                steps.Undo(1);
                Assert.Equal(CellState.Waiting, Last.Became);
                d.Session.Delete(2, new[] { d.Session.Rows[0] });
                d.Edits.RetryPending();
                Assert.Equal((1, CellState.Written, TableEntities.Row(Caps, "C1")), (Last.Number, Last.Became, Last.Place));
            }

            [Fact]
            public void Only_a_returned_row_deleted_since_leaves_its_table()
            {
                d.Session.Delete(1, new[] { 1 });
                d.Shy.AfterMove = () => d.Shy.Unread = true;
                steps.Undo(2);
                d.Shy.Unread = false;
                d.Store.Inner.DeleteRows(Schema, new[] { new RowRef("P1", 2) });
                d.Edits.Reload();
                AtTheTable();
            }

            [Fact]
            public void Edits_that_end_while_the_undo_still_waits_are_not_its_end()
            {
                Paste(d, 1, Length, "1\n5");
                d.Store.Inner.FailNext(WriteOutcome.Busy, 3);
                steps.Undo(2);
                d.Type(3, 2, Length, "7");
                // The 8 takes the place of the 7, whose edit ends.
                d.Type(4, 2, Length, "8");
                Assert.Single(answers);
                d.Edits.RetryPending();
                At("P1", 2);
                Assert.Equal(2, answers.Count);
            }

            [Fact]
            public void A_replaced_step_has_no_place_even_where_the_newer_edit_is_not_read_back()
            {
                using var late = new UndoSteps(d.Edits, d.Numbers, null, null, d.Later.Enqueue);
                late.Answered += (_, a) => answers.Add(a);
                d.Type(1, 1, Length, "5");
                d.Store.Inner.FailNext(WriteOutcome.Busy);
                late.Undo(2);
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                d.Type(3, 1, Length, "8");
                d.Later.Dequeue()();
                Assert.Equal((CellState.Written, null, null), (Last.Became, Last.Words, Last.Place));
            }

            [Fact]
            public void A_refusal_is_told_while_the_table_is_not_read_back()
            {
                d.Type(1, -1, Pile, "P3");
                d.Type(2, 1, Length, "5");
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                steps.Undo(3);
                steps.Undo(4);
                Assert.Equal((4, CellState.Refused), (Last.Number, Last.Became));
            }

            // Two undone steps not read back yet, the later one in the other table.
            private void TwoUnread()
            {
                d.Edits.Submit(new EditBatch("Depth").Set(Caps, new RowRef("C1", 2), "Depth", N(8)));
                d.Type(1, 1, Length, "5");
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                steps.Undo(2);
                d.Shy.Unread = false;
                d.Shy.UnreadTable = Piles;
                d.Shy.AfterWrite = () => { };
            }

            [Fact]
            public void Each_unread_step_is_told_when_its_own_table_is_read()
            {
                TwoUnread();
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                steps.Undo(3);
                Assert.Equal(2, answers.Count);
                d.Shy.Unread = false;
                d.Edits.Reload();
                Assert.Equal((3, TableEntities.Cell(Caps, "C1", "Depth")), (Last.Number, Last.Place));
                d.Shy.UnreadTable = null;
                d.Edits.Reload();
                Assert.Equal(4, answers.Count);
                Assert.Equal(2, Last.Number);
                At("P1", 2);
            }

            [Fact]
            public void A_window_closed_on_the_first_of_two_answers_hears_no_second()
            {
                TwoUnread();
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                steps.Undo(3);
                d.Shy.Unread = false;
                d.Shy.UnreadTable = null;
                steps.Answered += (_, _) => steps.Dispose();
                d.Edits.Reload();
                Assert.Equal(3, answers.Count);
            }

            [Fact]
            public void A_step_that_waits_is_not_told_by_the_read_of_another()
            {
                TwoUnread();
                d.Store.Inner.FailNext(WriteOutcome.Busy);
                steps.Undo(3);
                Assert.Equal(CellState.Waiting, Last.Became);
                d.Shy.UnreadTable = null;
                d.Edits.Reload();
                Assert.Equal(new int?[] { 2, 3, 2 }, answers.Select(a => a.Number));
            }

            [Fact]
            public void A_read_told_in_two_parts_is_answered_after_the_last()
            {
                d.Type(1, 1, Length, "5");
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                steps.Undo(2);
                d.Shy.Unread = false;
                d.Shy.AfterWrite = () => { };
                d.Edits.MarkChanged(ChangeOrigin.Manual, Piles);
                d.Told.Clear();
                steps.Answered += (_, _) => Assert.NotEmpty(d.Told);
                // The read of the marked table is told first, and then the write.
                d.Edits.Submit(new EditBatch("Depth").Set(Caps, new RowRef("C1", 2), "Depth", N(8)));
                Assert.Equal(2, answers.Count);
                At("P1", 2);
            }

            [Theory]
            [InlineData(true)]
            [InlineData(false)]
            public void A_name_the_user_typed_since_is_not_followed(bool twin)
            {
                // It looks the same as the row deleted and another one typed in its place.
                d.Type(1, 1, Length, "5");
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                steps.Undo(2);
                d.Shy.Unread = false;
                if (twin) d.Store.Inner.InsertRows(Schema, 2, new[] { new Dictionary<string, CellValue> { [Pile] = T("P1"), [Length] = N(11) } });
                else d.Store.Inner.SetCell(Piles, 2, Pile, T("N1"));
                d.Edits.Reload();
                AtTheTable();
            }

            [Fact]
            public void A_returned_row_is_known_by_its_own_name_whatever_was_typed_in_it()
            {
                d.Session.Delete(1, new[] { 1 });
                d.Shy.AfterMove = () => d.Shy.Unread = true;
                steps.Undo(2);
                d.Shy.Unread = false;
                d.Store.Inner.SetCell(Piles, 2, Cover, N(80));
                d.Edits.Reload();
                Assert.Equal(TableEntities.Row(Piles, "P1"), Last.Place);
            }

            [Fact]
            public void A_cell_given_back_blank_is_the_place_however_blank_is_held()
            {
                d.Type(1, 1, Cover, "5");
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                steps.Undo(2);
                d.Shy.Unread = false;
                d.Store.Inner.SetCell(Piles, 2, Cover, T(""));
                d.Edits.Reload();
                At("P1", 2, Cover);
            }

            [Fact]
            public void A_nameless_row_that_came_back_is_found()
            {
                var (desk, undo) = Four("", "", "P3", "P4");
                desk.Session.Delete(1, new[] { 1 });
                desk.Shy.AfterMove = () => desk.Shy.Unread = true;
                undo.Undo(2);
                desk.Shy.Unread = false;
                desk.Shy.AfterMove = () => { };
                desk.Edits.Reload();
                Assert.Equal((TableEntities.Row(Piles, ""), 2), (Last.Place, Last.Row?.SheetRow));
                undo.Redo(3);
                // Behind a wait the ticket names the row itself, also with a row deleted since.
                desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
                undo.Undo(4);
                desk.Session.Delete(5, new[] { 4 });
                desk.Edits.RetryPending();
                Assert.Equal((4, TableEntities.Row(Piles, ""), 2), (Last.Number, Last.Place, Last.Row?.SheetRow));
            }

            [Fact]
            public void A_nameless_row_is_found_by_the_value_written_after_a_sort()
            {
                var (desk, undo) = Four("", "", "P3", "P4");
                desk.Type(1, 1, Length, "5");
                desk.Shy.AfterWrite = () => desk.Shy.Unread = true;
                undo.Undo(2);
                desk.Shy.Unread = false;
                desk.Store.Inner.MoveRow(Piles, 2, 3);
                desk.Edits.Reload();
                Assert.Equal(N(11), desk.Held(Length, 1));
                At("", 3);
            }

            [Fact]
            public void A_nameless_row_below_one_the_undo_takes_out_moves_up()
            {
                var (desk, undo) = Four("", "", "P3", "P4");
                desk.Edits.Submit(new EditBatch("Insert and edit").Set(Piles, new RowRef("", 3), Length, N(5))
                    .InsertRow(Piles, 0, new Dictionary<string, CellValue> { [Pile] = T("P5") }));
                desk.Store.Inner.SetCell(Piles, 5, Pile, CellValue.Empty);
                desk.Store.Inner.SetCell(Piles, 5, Length, N(12));
                desk.Edits.Reload();
                undo.Undo(1);
                At("", 3);
            }

            [Fact]
            public void A_row_sorted_and_read_before_is_known_by_its_name()
            {
                var (desk, undo) = Four();
                desk.Type(1, 1, Length, "5");
                desk.Store.Inner.MoveRow(Piles, 2, 5);
                desk.Edits.Reload();
                desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
                undo.Undo(2);
                desk.Session.Delete(3, new[] { 2 });
                desk.Edits.RetryPending();
                At("P1", 4);
            }

            [Fact]
            public void A_name_changed_in_another_table_is_not_the_rows()
            {
                d.Store.Inner.SetCell(Caps, 2, "Cap", T("P2"));
                d.Store.Inner.SetCell(Piles, 3, Length, N(11));
                d.Edits.Reload();
                d.Edits.Submit(new EditBatch("Two").Set(Piles, new RowRef("P1", 2), Length, N(5)).Set(Caps, new RowRef("P2", 2), "Cap", T("P1")));
                d.Shy.AfterWrite = () => d.Shy.UnreadTable = Piles;
                steps.Undo(1);
                Assert.Equal(T("P2"), d.Edits.Current.Tables[Caps].Rows[0]["Cap"]);
                d.Shy.UnreadTable = null;
                d.Store.Inner.MoveRow(Piles, 2, 3);
                d.Edits.Reload();
                At("P1", 3);
            }

            [Fact]
            public void A_second_row_of_a_table_with_no_names_is_a_cell()
            {
                var schema = new TableSchema("settings", "Settings", Array.Empty<string>(),
                    new[] { new ColumnSpec(Length, ColumnType.Number, false) }, new TableSheetLayout("Settings"));
                d.Store.Inner.Add("settings", "Settings", 1, new[] { Length }, new[] { new[] { N(11) }, new[] { N(12) } });
                var edits = new EditService(new[] { schema }, d.Store, new NoHash());
                edits.Reload();
                edits.Submit(new EditBatch("Settings").Set("settings", new RowRef("", 3), Length, N(5)));
                using var undo = new UndoSteps(edits, null, null, null);
                undo.Answered += (_, a) => answers.Add(a);
                undo.Undo();
                Assert.Equal((TableEntities.Cell("settings", "", Length), 3), (Last.Place, Last.Row?.SheetRow));
            }

            [Fact]
            public void Nothing_is_written_or_told_after_dispose()
            {
                d.Type(1, 1, Length, "5");
                steps.Dispose();
                steps.Undo(2);
                Assert.Equal(N(5), d.Held(Length));
                Assert.Equal(1, d.Numbers.Highest);
                Assert.Empty(answers);
            }
        }
    }
}
