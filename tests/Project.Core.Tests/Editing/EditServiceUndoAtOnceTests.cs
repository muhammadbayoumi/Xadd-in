using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>
    /// An undo written at once puts the deleted rows back before the numbers below them, and takes them out again where the
    /// numbers or a later row are refused. The redo of a deletion writes its numbers back where its delete is refused
    /// (#2419, #2467), and only where the table still holds what the run put there, so that nothing of the user's goes.
    /// </summary>
    public class EditServiceUndoAtOnceTests
    {
        private const string Before = "1a:10 2b:20 3c:30 4d:40", Deleted = "1a:10 2c:30 3d:40";

        /// <summary>Two rows deleted in one gesture: b and c stand together; b and d stand apart.</summary>
        private const string Together = "1a:10 2d:40", Apart = "1a:10 2c:30";

        private static readonly (string Left, double[] Gone)[] Twos = { (Together, new[] { 2d, 3d }), (Apart, new[] { 2d, 4d }) };

        private static readonly TableSchema Schema = new TableSchema("items", "Demo_Items", new[] { "No" }, new[]
        {
            new ColumnSpec("No", ColumnType.Integer, required: false),
            new ColumnSpec("Name", ColumnType.Text, required: false),
            new ColumnSpec("Length", ColumnType.Number, required: false),
        }, new TableSheetLayout("Items"));

        private InMemoryTableStore _sheet;
        private Between _store;
        private EditService _edits;

        public EditServiceUndoAtOnceTests() => Start(Deleted, 2);

        private void StartUndeleted()
        {
            _sheet = new InMemoryTableStore(TextHasher.Instance);
            _sheet.Add("items", "Demo_Items", 3, new[] { "No", "Name", "Length" }, new[] { Row(1, "a", 10), Row(2, "b", 20), Row(3, "c", 30), Row(4, "d", 40) });
            _store = new Between(_sheet);
            _edits = new EditService(new[] { Schema }, _store, TextHasher.Instance);
            _edits.Reload();
        }

        /// <summary>Starts from the sheet where these rows were deleted in one gesture, and no other took another number.</summary>
        private void StartUnnumbered(params double[] gone)
        {
            StartUndeleted();
            _edits.Submit(gone.Aggregate(new EditBatch("Delete") { DeletesFirst = true }, (batch, no) => batch.DeleteRow("items", At(no))));
        }

        /// <summary>Starts from the sheet where the rows with these numbers were deleted in one gesture, the others numbered
        /// again.</summary>
        private void Start(string left, params double[] gone)
        {
            StartUndeleted();
            var delete = new EditBatch("Delete") { DeletesFirst = true };
            double no = 0;
            for (double had = 1; had <= 4; had++)
            {
                RowRef row = At(had);
                if (gone.Contains(had)) delete.DeleteRow("items", row);
                else if (++no != had) delete.Set("items", row, "No", N(no));
            }
            _edits.Submit(delete);
            Assert.Equal(left, Sheet());
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Locked, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Conflict, EditStatus.Refused)]
        [InlineData(WriteOutcome.Moved, EditStatus.Refused)]
        [InlineData(WriteOutcome.Failed, EditStatus.Refused)]
        public void Refused_numbers_leave_the_sheet_and_both_lists_as_they_were_with_two_rows_back(WriteOutcome outcome, EditStatus status)
        {
            foreach ((string left, double[] gone) in Twos)
            {
                Start(left, gone);
                for (int time = 0; time < 3; time++)
                {
                    _store.Deleted.Clear();
                    EditTicket ticket = Undo(_ => { }, outcome);
                    Assert.Equal(2, Assert.Single(_store.Deleted).Count);
                    Refused(ticket, outcome);
                    Assert.Equal((status, false, left, left), (ticket.Status, ticket.PartlyWritten, Sheet(), Shown()));
                    Assert.Equal((true, false), (_edits.CanUndo, _edits.CanRedo));
                }
                Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
                Assert.Equal(Before, Sheet());
                Assert.Equal(EditStatus.Written, _edits.StepAtOnce(false).Status);
                Assert.Equal(left, Sheet());
            }
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Locked, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Conflict, EditStatus.Refused)]
        [InlineData(WriteOutcome.Moved, EditStatus.Refused)]
        [InlineData(WriteOutcome.Failed, EditStatus.Refused)]
        public void A_row_put_back_is_taken_out_where_a_later_row_is_refused(WriteOutcome outcome, EditStatus status)
        {
            Start(Apart, 2, 4);
            // The rows go back lowest first: d comes back, then Excel refuses to put b back.
            for (int time = 0; time < 3; time++)
            {
                _store.OnInsert = rows => rows[0]["No"] == N(2) ? WriteResult.Fail(outcome, "As asked.") : null;
                EditTicket ticket = _edits.StepAtOnce(true);
                Refused(ticket, outcome);
                Assert.Equal((status, false, Apart, Apart), (ticket.Status, ticket.PartlyWritten, Sheet(), Shown()));
                Assert.Equal((true, false), (_edits.CanUndo, _edits.CanRedo));
            }
            _store.OnInsert = null;
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
            Assert.Equal(Before, Sheet());
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(false).Status);
            Assert.Equal(Apart, Sheet());
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Locked, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Conflict, EditStatus.Refused)]
        [InlineData(WriteOutcome.Moved, EditStatus.Refused)]
        [InlineData(WriteOutcome.Failed, EditStatus.Refused)]
        public void Two_rows_that_give_no_row_another_number_go_out_again_too(WriteOutcome outcome, EditStatus status)
        {
            // As in a table that is keyed by names: nothing but the two rows comes back.
            const string left = "1a:10 3c:30";
            StartUnnumbered(2, 4);
            for (int time = 0; time < 3; time++)
            {
                _store.OnInsert = rows => rows[0]["No"] == N(2) ? WriteResult.Fail(outcome, "As asked.") : null;
                EditTicket ticket = _edits.StepAtOnce(true);
                Assert.Equal((status, false, left, left), (ticket.Status, ticket.PartlyWritten, Sheet(), Shown()));
                Assert.Equal((true, false), (_edits.CanUndo, _edits.CanRedo));
            }
            _store.OnInsert = null;
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
            Assert.Equal(Before, Sheet());
            Assert.Empty(_store.Written);
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(false).Status);
            Assert.Equal(left, Sheet());
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Locked, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Conflict, EditStatus.Refused)]
        [InlineData(WriteOutcome.Moved, EditStatus.Refused)]
        [InlineData(WriteOutcome.Failed, EditStatus.Refused)]
        public void A_redo_whose_delete_is_refused_writes_the_numbers_back_and_leaves_the_sheet_and_both_lists_as_they_were(WriteOutcome outcome,
                                                                                                                        EditStatus status)
        {
            foreach ((string left, double[] gone) in Twos.Prepend((Deleted, new double[] { 2 })))
            {
                Start(left, gone);
                Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
                _store.Written.Clear();
                for (int time = 0; time < 3; time++)
                {
                    EditTicket ticket = Redo(() => { }, outcome);
                    Refused(ticket, outcome);
                    Assert.Equal((status, false, Before, Before), (ticket.Status, ticket.PartlyWritten, Sheet(), Shown()));
                    // As before the redo: the undo is done, so one step can be redone again.
                    Assert.Equal((false, true), (_edits.CanUndo, _edits.CanRedo));
                }
                // Each refusal wrote its numbers, then gave them back by one write: the same cells, each proved to hold what
                // had just been written in it.
                IReadOnlyList<CellWrite>[] writes = _store.Written.ToArray();
                Assert.Equal(6, writes.Length);
                for (int time = 0; time < 3; time++)
                {
                    List<CellWrite> forth = writes[2 * time].ToList(), back = writes[2 * time + 1].ToList();
                    Assert.Equal(forth.Select(w => (w.Row.SheetRow, w.Header)), back.Select(w => (w.Row.SheetRow, w.Header)));
                    Assert.Equal(forth.Select(w => w.Value), back.Select(w => w.Expected));
                    Assert.Equal(forth.Select(w => w.Expected), back.Select(w => w.Value));
                }
                _store.OnDelete = null;
                Assert.Equal(EditStatus.Written, _edits.StepAtOnce(false).Status);
                Assert.Equal(left, Sheet());
                Assert.Equal((true, false), (_edits.CanUndo, _edits.CanRedo));
            }
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Locked, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Conflict, EditStatus.Refused)]
        [InlineData(WriteOutcome.Moved, EditStatus.Refused)]
        [InlineData(WriteOutcome.Failed, EditStatus.Refused)]
        public void Refused_numbers_leave_the_sheet_and_both_lists_as_they_were(WriteOutcome outcome, EditStatus status)
        {
            for (int time = 0; time < 3; time++)
            {
                EditTicket ticket = Undo(_ => { }, outcome);
                Assert.Equal((status, false, Deleted, Deleted), (ticket.Status, ticket.PartlyWritten, Sheet(), Shown()));
                Assert.Equal((true, false), (_edits.CanUndo, _edits.CanRedo));
            }
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
            Assert.Equal(Before, Sheet());
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(false).Status);
            Assert.Equal(Deleted, Sheet());
        }

        [Theory]
        [InlineData("typed in the row", "1a:10 2b:777 2c:30 3d:40")]
        [InlineData("sorted", "1a:10 2c:30 3d:40 2b:20")]
        [InlineData("row above", ":5 1a:10 2b:20 2c:30 3d:40")]
        [InlineData("first number written", "1a:10 2b:20 3c:30 3d:40")]
        public void A_table_that_changed_between_keeps_every_value_and_the_undo_says_it_was_written_in_part(string what, string left)
        {
            EditTicket ticket = Undo(writes => Did(what, _sheet, writes), WriteOutcome.Busy);

            Assert.Equal((left, left), (Sheet(), Shown()));
            Assert.Equal((EditStatus.Waiting, PartOutcome.Written), (ticket.Status, ticket.OutcomeOf(ticket.Batch.Inserts.Single())));
            Assert.Equal((false, false), (_edits.CanUndo, _edits.CanRedo));
        }

        [Theory]
        [InlineData("typed in the second row back", "1a:10 2b:20 3c:777 2d:40")]
        [InlineData("sorted", "1a:10 3c:30 2d:40 2b:20")]
        [InlineData("row above", ":5 1a:10 2b:20 3c:30 2d:40")]
        [InlineData("first number written", Before)]
        public void A_table_that_changed_between_keeps_the_rows_that_came_back_and_the_undo_says_it_was_written_in_part(string what, string left)
        {
            Start(Together, 2, 3);
            EditTicket ticket = Undo(writes => Did(what, _sheet, writes), WriteOutcome.Busy);

            Assert.Equal((left, left), (Sheet(), Shown()));
            Assert.Equal(EditStatus.Waiting, ticket.Status);
            Assert.All(ticket.Batch.Inserts, insert => Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(insert)));
            Assert.Equal((false, false), (_edits.CanUndo, _edits.CanRedo));
        }

        [Theory]
        [InlineData("typed in the number", "1a:10 2b:20 9c:30 3d:40")]
        [InlineData("sorted", "1a:10 2c:30 3d:40 2b:20")]
        [InlineData("row above", ":5 1a:10 2b:20 2c:30 3d:40")]
        [InlineData("row deleted", Deleted)]
        [InlineData("another row renumbered", "9a:10 2b:20 2c:30 3d:40")]
        public void A_table_that_changed_between_keeps_the_numbers_and_the_redo_says_it_was_written_in_part(string what, string left)
        {
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
            EditTicket ticket = Redo(() => Did(what, _sheet), WriteOutcome.Busy);

            Assert.Equal((left, left), (Sheet(), Shown()));
            Assert.Equal(EditStatus.Waiting, ticket.Status);
            Assert.All(ticket.Batch.Sets, set => Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(set)));
            Assert.Equal((false, false), (_edits.CanUndo, _edits.CanRedo));
        }

        /// <summary>Excel is as busy for the taking back, or for the read before it: what is in the sheet stays, and is told as written.</summary>
        [Theory]
        [InlineData(WriteOutcome.Busy, true)]
        [InlineData(WriteOutcome.Busy, false)]
        [InlineData(WriteOutcome.Failed, true)]
        [InlineData(WriteOutcome.Failed, false)]
        public void An_undo_that_cannot_be_taken_back_says_it_was_written_in_part(WriteOutcome outcome, bool isRead)
        {
            Start(Together, 2, 3);
            EditTicket ticket = Undo(_ =>
            {
                if (isRead) _store.IsReadRefused = true;
                else _store.OnDelete = () => WriteResult.Fail(outcome, "Not either.");
            }, outcome);

            Assert.Equal(("1a:10 2b:20 3c:30 2d:40", outcome == WriteOutcome.Failed), (Sheet(), ticket.PartlyWritten));
            Assert.Equal(Sheet(), Shown());
            Assert.All(ticket.Batch.Inserts, insert => Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(insert)));
            Assert.All(ticket.Batch.Sets, set => Assert.NotEqual(PartOutcome.Written, ticket.OutcomeOf(set)));
            Assert.Equal((false, false), (_edits.CanUndo, _edits.CanRedo));
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, true)]
        [InlineData(WriteOutcome.Busy, false)]
        [InlineData(WriteOutcome.Failed, true)]
        [InlineData(WriteOutcome.Failed, false)]
        public void A_redo_that_cannot_be_taken_back_says_it_was_written_in_part(WriteOutcome outcome, bool isRead)
        {
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
            EditTicket ticket = Redo(() =>
            {
                if (isRead) _store.IsReadRefused = true;
                else _store.OnWrite = _ => WriteResult.Fail(outcome, "Not either.");
            }, outcome);

            Assert.Equal(("1a:10 2b:20 2c:30 3d:40", outcome == WriteOutcome.Failed), (Sheet(), ticket.PartlyWritten));
            Assert.Equal(Sheet(), Shown());
            Assert.All(ticket.Batch.Sets, set => Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(set)));
            Assert.All(ticket.Batch.Deletes, delete => Assert.NotEqual(PartOutcome.Written, ticket.OutcomeOf(delete)));
            Assert.Equal((false, false), (_edits.CanUndo, _edits.CanRedo));
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Locked, EditStatus.Waiting)]
        [InlineData(WriteOutcome.Conflict, EditStatus.Refused)]
        [InlineData(WriteOutcome.Moved, EditStatus.Refused)]
        [InlineData(WriteOutcome.Failed, EditStatus.Refused)]
        public void A_refused_redo_of_a_deletion_without_numbers_leaves_all_as_it_was(WriteOutcome outcome, EditStatus status)
        {
            StartUnnumbered(2, 4);
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
            for (int time = 0; time < 3; time++)
            {
                EditTicket ticket = Redo(() => { }, outcome);
                Refused(ticket, outcome);
                Assert.Equal((status, false, Before, Before), (ticket.Status, ticket.PartlyWritten, Sheet(), Shown()));
                Assert.Equal((false, true), (_edits.CanUndo, _edits.CanRedo));
            }
            _store.OnDelete = null;
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(false).Status);
            Assert.Equal("1a:10 3c:30", Sheet());
        }

        /// <summary>Numbers that do not stand together are written in two blocks, and Excel can refuse the second.</summary>
        [Theory]
        [InlineData(WriteOutcome.Busy)]
        [InlineData(WriteOutcome.Failed)]
        public void A_number_that_went_in_a_refused_call_is_told_as_written(WriteOutcome outcome)
        {
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
            _store.OnWrite = writes =>
            {
                Assert.Equal(WriteOutcome.Written, _sheet.Write(Schema, writes.Take(1).ToList()).Outcome);
                return WriteResult.Fail(outcome, "As asked.");
            };

            EditTicket ticket = _edits.StepAtOnce(false);

            Assert.Equal(("1a:10 2b:20 2c:30 4d:40", outcome == WriteOutcome.Failed), (Sheet(), ticket.PartlyWritten));
            Assert.Equal(Sheet(), Shown());
            Assert.Equal(1, ticket.Batch.Sets.Count(set => ticket.OutcomeOf(set) == PartOutcome.Written));
            Assert.Equal((false, false), (_edits.CanUndo, _edits.CanRedo));
        }

        /// <summary>Excel adds the rows of one call one by one, and can refuse the second: then one is back, and nobody says that nothing was undone.</summary>
        [Theory]
        [InlineData(WriteOutcome.Busy, true, false)]
        [InlineData(WriteOutcome.Busy, false, false)]
        [InlineData(WriteOutcome.Busy, true, true)]
        [InlineData(WriteOutcome.Failed, true, false)]
        [InlineData(WriteOutcome.Failed, false, true)]
        public void A_row_that_came_back_in_a_refused_call_is_told_as_written(WriteOutcome outcome, bool hasNumbers, bool isBlank)
        {
            if (hasNumbers) Start(Together, 2, 3);
            else StartUnnumbered(2, 3);
            _store.OnInsert = rows =>
            {
                _sheet.InsertRows(Schema, 1, new[] { isBlank ? new Dictionary<string, CellValue>() : rows[0] });
                return WriteResult.Fail(outcome, "As asked.");
            };

            EditTicket ticket = _edits.StepAtOnce(true);

            Assert.Equal(3, _sheet.Read(Schema).Snapshot.BodyRowCount);
            Assert.Equal((Sheet(), outcome == WriteOutcome.Failed), (Shown(), ticket.PartlyWritten));
            Assert.Equal(new[] { PartOutcome.Written, ticket.Status == EditStatus.Waiting ? PartOutcome.Waiting : PartOutcome.Refused }, ticket.Batch.Inserts.Select(ticket.OutcomeOf));
            Assert.Equal((false, false), (_edits.CanUndo, _edits.CanRedo));
        }

        [Theory]
        [InlineData(WriteOutcome.Busy)]
        [InlineData(WriteOutcome.Failed)]
        public void A_row_that_went_in_a_refused_call_is_told_as_written(WriteOutcome outcome)
        {
            StartUnnumbered(2, 4);
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);

            EditTicket ticket = Redo(() => _sheet.DeleteRows(Schema, new[] { At(4) }), outcome);

            Assert.Equal(("1a:10 2b:20 3c:30", "1a:10 2b:20 3c:30", outcome == WriteOutcome.Failed), (Sheet(), Shown(), ticket.PartlyWritten));
            Assert.Equal(1, ticket.Batch.Deletes.Count(d => ticket.OutcomeOf(d) == PartOutcome.Written));
            Assert.Equal((false, false), (_edits.CanUndo, _edits.CanRedo));
        }

        /// <summary>Rows of the user's own are none of the call's: the step stays in its list.</summary>
        [Theory]
        [InlineData(0, 1)]
        [InlineData(2, 1)]
        [InlineData(1, 3)]
        public void Rows_that_the_user_added_meanwhile_are_not_told_as_written(int position, int count)
        {
            Start(Together, 2, 3);
            _store.OnInsert = rows =>
            {
                _sheet.InsertRows(Schema, position, Enumerable.Repeat(new Dictionary<string, CellValue> { ["Length"] = N(5) }, count).ToArray());
                return WriteResult.Fail(WriteOutcome.Busy, "As asked.");
            };

            EditTicket ticket = _edits.StepAtOnce(true);

            Assert.All(ticket.Batch.Inserts, insert => Assert.Equal(PartOutcome.Waiting, ticket.OutcomeOf(insert)));
            Assert.Equal((true, false), (_edits.CanUndo, _edits.CanRedo));
        }

        /// <summary>Where the delete went through and a later row was refused, a number put back would hide what is gone.</summary>
        [Fact]
        public void A_redo_that_deleted_a_row_writes_no_numbers_back()
        {
            var x = new Dictionary<string, CellValue> { ["No"] = N(11), ["Name"] = CellValue.FromText("x"), ["Length"] = N(1) };
            var y = new Dictionary<string, CellValue> { ["No"] = N(12), ["Name"] = CellValue.FromText("y"), ["Length"] = N(2) };
            _edits.Submit(new EditBatch("All").DeleteRow("items", At(2)).Set("items", At(3), "Length", N(555)).InsertRow("items", 1, x).InsertRow("items", 3, y));
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
            _store.OnInsert = rows => rows[0]["No"] == N(11) ? WriteResult.Fail(WriteOutcome.Busy, "As asked.") : null;

            EditTicket ticket = _edits.StepAtOnce(false);

            Assert.Equal((Sheet(), false, false), (Shown(), _edits.CanUndo, _edits.CanRedo));
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(ticket.Batch.Deletes[0]));
            Assert.Contains(":555", Sheet());
        }

        [Fact]
        public void The_window_shows_what_was_typed_in_another_row_before_the_numbers_went_back()
        {
            Assert.Equal(EditStatus.Written, _edits.StepAtOnce(true).Status);
            EditTicket ticket = Redo(() => _sheet.SetCell("items", 4, "Length", N(777)), WriteOutcome.Busy);

            Assert.Equal(("1a:777 2b:20 3c:30 4d:40", "1a:777 2b:20 3c:30 4d:40"), (Sheet(), Shown()));
            Assert.Equal(PartOutcome.Waiting, ticket.OutcomeOf(ticket.Batch.Sets[0]));
            Assert.Equal((false, true), (_edits.CanUndo, _edits.CanRedo));
        }

        [Fact]
        public void An_undo_whose_delete_is_refused_still_leaves_the_cells_it_wrote_and_says_it_was_written_in_part()
        {
            var added = new Dictionary<string, CellValue> { ["No"] = N(5), ["Name"] = CellValue.FromText("e"), ["Length"] = N(50) };
            _edits.Submit(new EditBatch("Add").Set("items", At(1), "Length", N(15)).InsertRow("items", 3, added));
            _store.OnDelete = () => WriteResult.Fail(WriteOutcome.Busy, "As asked.");

            EditTicket ticket = _edits.StepAtOnce(true);

            // Only a redo of a deletion writes its numbers back. Here the cell stays as the undo wrote it, and the
            // step is lost with it.
            Assert.Equal(("1a:10 2c:30 3d:40 5e:50", "1a:10 2c:30 3d:40 5e:50"), (Sheet(), Shown()));
            Assert.Equal((EditStatus.Waiting, false, false), (ticket.Status, _edits.CanUndo, _edits.CanRedo));
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(ticket.Batch.Sets.Single()));
        }

        [Fact]
        public void The_window_shows_what_was_typed_in_another_row_before_the_row_was_taken_back()
        {
            EditTicket ticket = Undo(_ => _sheet.SetCell("items", 4, "Length", N(777)), WriteOutcome.Busy);

            Assert.Equal(PartOutcome.Waiting, ticket.OutcomeOf(ticket.Batch.Inserts.Single()));
            Assert.Equal(("1a:777 2c:30 3d:40", "1a:777 2c:30 3d:40"), (Sheet(), Shown()));
            Assert.True(_edits.CanUndo);
        }

        [Fact]
        public void An_undo_that_may_wait_still_brings_the_row_back_when_it_is_tried_again()
        {
            _store.OnWrite = _ => WriteResult.Fail(WriteOutcome.Busy, "As asked.");
            Assert.Equal(EditStatus.Waiting, _edits.Undo().Status);

            Assert.Equal(0, _edits.RetryPending());

            Assert.Equal((Before, Before), (Sheet(), Shown()));
        }

        private EditTicket Undo(Action<IReadOnlyList<CellWrite>> between, WriteOutcome outcome)
        {
            _store.OnWrite = writes =>
            {
                between(writes);
                return WriteResult.Fail(outcome, "As asked.");
            };
            return _edits.StepAtOnce(true);
        }

        /// <summary>The ticket gives the reason that Excel gave; for a row that moved, the service looks once more and can give its own.</summary>
        private static void Refused(EditTicket ticket, WriteOutcome outcome)
        {
            bool waits = outcome == WriteOutcome.Busy || outcome == WriteOutcome.Locked;
            Assert.Equal(waits ? EditRefusal.None : outcome == WriteOutcome.Failed ? EditRefusal.Failed : EditRefusal.Conflict, ticket.Refusal);
            if (outcome == WriteOutcome.Moved) Assert.NotEmpty(ticket.Detail);
            else Assert.Equal("As asked.", ticket.Detail);
        }

        /// <summary>Redoes while Excel refuses the delete of rows, after the user did something in the sheet.</summary>
        private EditTicket Redo(Action between, WriteOutcome outcome)
        {
            // A row that moved is asked for once more, and Excel answers as before.
            _store.OnDelete = () =>
            {
                between();
                return WriteResult.Fail(outcome, "As asked.");
            };
            return _edits.StepAtOnce(false);
        }

        /// <summary>What the user does in the sheet between the window's writes, as the case names it.</summary>
        private static void Did(string what, InMemoryTableStore sheet, IReadOnlyList<CellWrite> writes = null)
        {
            if (what == "typed in the row") sheet.SetCell("items", 5, "Length", N(777));
            else if (what == "typed in the second row back") sheet.SetCell("items", 6, "Length", N(777));
            else if (what == "typed in the number") sheet.SetCell("items", 6, "No", N(9));
            else if (what == "sorted") sheet.MoveRow("items", 5, 7);
            else if (what == "row above") sheet.InsertRows(Schema, 0, new[] { new Dictionary<string, CellValue> { ["Length"] = N(5) } });
            else if (what == "row deleted") sheet.DeleteRows(Schema, new[] { new RowRef("2", 5) });
            else if (what == "another row renumbered") sheet.SetCell("items", 4, "No", N(9));
            else sheet.SetCell("items", writes[0].Row.SheetRow, "No", writes[0].Value);
        }

        private static RowRef At(double no) => new RowRef(((int)no).ToString(), 3 + (int)no);

        private string Sheet() => Text(_sheet.Read(Schema).Snapshot);

        private string Shown() => Text(_edits.Current.Tables["items"]);

        private static string Text(TableSnapshot table) => string.Join(" ", table.Rows.Select(r => r["No"] + r["Name"].ToString() + ":" + r["Length"]));

        private static CellValue N(double value) => CellValue.FromNumber(value);

        private static CellValue[] Row(double no, string name, double length) => new[] { N(no), CellValue.FromText(name), N(length) };

        /// <summary>A sheet where something happens between the window's writes.</summary>
        private sealed class Between : ITableStore
        {
            private readonly InMemoryTableStore _sheet;

            public Between(InMemoryTableStore sheet) => _sheet = sheet;

            /// <summary>Answers the next write of cells, once.</summary>
            public Func<IReadOnlyList<CellWrite>, WriteResult> OnWrite;

            /// <summary>Answers every insert of rows while set; null lets the sheet insert.</summary>
            public Func<IReadOnlyList<IReadOnlyDictionary<string, CellValue>>, WriteResult> OnInsert;

            /// <summary>Answers every delete of rows while set; null lets the sheet delete.</summary>
            public Func<WriteResult> OnDelete;

            /// <summary>Every write of cells the window asked for, in order.</summary>
            public List<IReadOnlyList<CellWrite>> Written { get; } = new List<IReadOnlyList<CellWrite>>();

            /// <summary>Every delete of rows the window asked for, in order.</summary>
            public List<IReadOnlyList<RowRef>> Deleted { get; } = new List<IReadOnlyList<RowRef>>();

            /// <summary>Refuses the next read, once.</summary>
            public bool IsReadRefused { get; set; }

            public ReadResult Read(TableSchema schema)
            {
                bool isRefused = IsReadRefused;
                IsReadRefused = false;
                return isRefused ? ReadResult.Fail(WriteOutcome.Busy, "Not read.") : _sheet.Read(schema);
            }

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            {
                Written.Add(writes);
                Func<IReadOnlyList<CellWrite>, WriteResult> answer = OnWrite;
                OnWrite = null;
                return answer == null ? _sheet.Write(schema, writes) : answer(writes);
            }

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) =>
                OnInsert?.Invoke(rows) ?? _sheet.InsertRows(schema, position, rows);

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
            {
                Deleted.Add(rows);
                return OnDelete?.Invoke() ?? _sheet.DeleteRows(schema, rows);
            }
        }
    }
}
