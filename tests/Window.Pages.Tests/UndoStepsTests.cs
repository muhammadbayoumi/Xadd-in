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
                Assert.True(d.Edits.CanUndo);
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

            [Fact]
            public void Read_after_busy_reports_the_place_after_the_cells()
            {
                d.Type(1, 1, Length, "5");
                d.Shy.AfterWrite = () => d.Shy.Unread = true;
                steps.Undo(2);
                Assert.Equal("The change is saved. The table shows it once Excel is free.", Last.Words);
                Assert.Null(Last.Place);
                d.Shy.Unread = false;
                d.Told.Clear();
                steps.Answered += (_, _) => Assert.Null(Assert.Single(d.Told).Number);
                d.Edits.Reload();
                Assert.Equal(2, answers.Count);
                Assert.Equal(2, Last.Number);
                Assert.Equal(TableEntities.Cell(Piles, "P1", Length), Last.Place);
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
            }
        }
    }
}
