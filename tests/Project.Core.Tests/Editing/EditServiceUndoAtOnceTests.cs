using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>
    /// An undo written at once puts the deleted row back before the numbers below it, and takes it out again where the numbers are
    /// refused (#2419): only where the table still holds that row alone, so that nothing of the user's goes with it.
    /// </summary>
    public class EditServiceUndoAtOnceTests
    {
        private const string Before = "1a:10 2b:20 3c:30 4d:40", Deleted = "1a:10 2c:30 3d:40";

        private static readonly TableSchema Schema = new TableSchema("items", "Demo_Items", new[] { "No" }, new[]
        {
            new ColumnSpec("No", ColumnType.Integer, required: false),
            new ColumnSpec("Name", ColumnType.Text, required: false),
            new ColumnSpec("Length", ColumnType.Number, required: false),
        }, new TableSheetLayout("Items"));

        private readonly InMemoryTableStore _sheet = new InMemoryTableStore(TextHasher.Instance);
        private readonly Between _store;
        private readonly EditService _edits;

        public EditServiceUndoAtOnceTests()
        {
            _sheet.Add("items", "Demo_Items", 3, new[] { "No", "Name", "Length" }, new[] { Row(1, "a", 10), Row(2, "b", 20), Row(3, "c", 30), Row(4, "d", 40) });
            _store = new Between(_sheet);
            _edits = new EditService(new[] { Schema }, _store, TextHasher.Instance);
            _edits.Reload();
            _edits.Submit(new EditBatch("Delete") { DeletesFirst = true }.DeleteRow("items", new RowRef("2", 5))
                .Set("items", new RowRef("3", 6), "No", N(2)).Set("items", new RowRef("4", 7), "No", N(3)));
            Assert.Equal(Deleted, Sheet());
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
            EditTicket ticket = Undo(writes =>
            {
                if (what == "typed in the row") _sheet.SetCell("items", 5, "Length", N(777));
                else if (what == "sorted") _sheet.MoveRow("items", 5, 7);
                else if (what == "row above") _sheet.InsertRows(Schema, 0, new[] { new Dictionary<string, CellValue> { ["Length"] = N(5) } });
                else _sheet.SetCell("items", writes[0].Row.SheetRow, "No", writes[0].Value);
            }, WriteOutcome.Busy);

            Assert.Equal((left, left), (Sheet(), Shown()));
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(ticket.Batch.Inserts.Single()));
            Assert.Equal((false, false), (_edits.CanUndo, _edits.CanRedo));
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

        private string Sheet() => Text(_sheet.Read(Schema).Snapshot);

        private string Shown() => Text(_edits.Current.Tables["items"]);

        private static string Text(TableSnapshot table) => string.Join(" ", table.Rows.Select(r => r["No"] + r["Name"].ToString() + ":" + r["Length"]));

        private static CellValue N(double value) => CellValue.FromNumber(value);

        private static CellValue[] Row(double no, string name, double length) => new[] { N(no), CellValue.FromText(name), N(length) };

        /// <summary>A sheet where something happens between the row and its numbers.</summary>
        private sealed class Between : ITableStore
        {
            private readonly InMemoryTableStore _sheet;

            public Between(InMemoryTableStore sheet) => _sheet = sheet;

            /// <summary>Answers the next write of cells, once.</summary>
            public Func<IReadOnlyList<CellWrite>, WriteResult> OnWrite;

            public ReadResult Read(TableSchema schema) => _sheet.Read(schema);

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            {
                Func<IReadOnlyList<CellWrite>, WriteResult> answer = OnWrite;
                OnWrite = null;
                return answer == null ? _sheet.Write(schema, writes) : answer(writes);
            }

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) =>
                _sheet.InsertRows(schema, position, rows);

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _sheet.DeleteRows(schema, rows);
        }
    }
}
