using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>
    /// A store over <see cref="InMemoryTableStore"/> that refuses or throws on chosen calls, for the paths the in-memory
    /// store's own <c>FailNext</c> cannot reach: an insert refused after the batch's set was written, the second insert
    /// of a batch, a write refused after another was written, a throw.
    /// </summary>
    internal sealed class GateStore : ITableStore
    {
        public GateStore(InMemoryTableStore inner)
        {
            Inner = inner;
        }

        public InMemoryTableStore Inner { get; }

        /// <summary>Every insert is refused with this outcome while it is set.</summary>
        public WriteOutcome? FailInserts;

        /// <summary>When 0 or more: that many inserts are written, then the next one is refused with <see cref="FailWith"/>, once.</summary>
        public int InsertsBeforeFail = -1;

        /// <summary>
        /// When 0 or more: that many cell writes are written, then the next one is refused with <see cref="FailWith"/>, once:
        /// a batch written and the one queued behind it refused in the same retry.
        /// </summary>
        public int WritesBeforeFail = -1;

        public WriteOutcome FailWith = WriteOutcome.Busy;

        /// <summary>The next write, insert or delete throws.</summary>
        public bool ThrowNext;

        public ReadResult Read(TableSchema schema) => Inner.Read(schema);

        public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
        {
            Throw();
            if (WritesBeforeFail == 0)
            {
                WritesBeforeFail = -1;
                return WriteResult.Fail(FailWith, "Write refused as asked (" + FailWith + ").");
            }
            if (WritesBeforeFail > 0) WritesBeforeFail--;
            return Inner.Write(schema, writes);
        }

        public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            Throw();
            if (FailInserts.HasValue) return WriteResult.Fail(FailInserts.Value, "Insert refused as asked (" + FailInserts.Value + ").");
            if (InsertsBeforeFail == 0)
            {
                InsertsBeforeFail = -1;
                return WriteResult.Fail(FailWith, "Insert refused as asked (" + FailWith + ").");
            }
            if (InsertsBeforeFail > 0) InsertsBeforeFail--;
            return Inner.InsertRows(schema, position, rows);
        }

        public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
        {
            Throw();
            return Inner.DeleteRows(schema, rows);
        }

        private void Throw()
        {
            if (!ThrowNext) return;
            ThrowNext = false;
            throw new InvalidOperationException("The store threw as asked.");
        }
    }

    /// <summary>
    /// <see cref="EditTicket.Inserted"/>: where each row a written batch inserted sits when its ticket is given (#1280 gate):
    /// several rows, several groups, a group written in an earlier run of the same batch, a later batch of the same call,
    /// and a ticket already given, which no later call changes.
    /// </summary>
    public class EditTicketInsertedTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private const int FirstRow = TableSheetLayout.HeaderRow + 1;

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static Dictionary<string, CellValue> Pile(string key) =>
            new Dictionary<string, CellValue>(TableHeaders.Comparer) { ["Pile"] = T(key) };

        private static (GateStore Store, EditService Edits) Make()
        {
            var inner = new InMemoryTableStore(TextHasher.Instance);
            inner.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), new[]
            {
                new[] { T("A-01"), N(12) },
                new[] { T("A-02"), N(14) },
            });
            var store = new GateStore(inner);
            var edits = new EditService(new[] { Piles }, store, TextHasher.Instance);
            edits.Reload();
            return (store, edits);
        }

        private static void Is(string key, int sheetRow, RowRef row)
        {
            Assert.NotNull(row);
            Assert.Equal(key, row.Key);
            Assert.Equal(sheetRow, row.SheetRow);
        }

        [Fact]
        public void OneBatch_TwoRows_EachOnItsOwnRow_InTheBatchOrder()
        {
            (GateStore _, EditService edits) = Make();
            var batch = new EditBatch("Paste").InsertRow(Piles.TableId, 2, Pile("C-01")).InsertRow(Piles.TableId, 2, Pile("C-02"));

            EditTicket ticket = edits.Submit(batch);

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(2, ticket.Inserted.Count);
            Is("C-01", FirstRow + 2, ticket.Inserted[0]);
            Is("C-02", FirstRow + 3, ticket.Inserted[1]);
        }

        [Fact]
        public void TwoGroups_TheLowerInsertMovesTheOneBelowIt()
        {
            (GateStore _, EditService edits) = Make();
            // The end first in the batch; the groups run lowest rows first, so the insert at 0 moves the one at the end.
            var batch = new EditBatch("Paste").InsertRow(Piles.TableId, 2, Pile("C-01")).InsertRow(Piles.TableId, 0, Pile("C-00"));

            EditTicket ticket = edits.Submit(batch);

            Is("C-01", FirstRow + 3, ticket.Inserted[0]);
            Is("C-00", FirstRow, ticket.Inserted[1]);
        }

        [Fact]
        public void AGroupWrittenInAnEarlierRun_IsMovedByTheGroupWrittenOnRetry()
        {
            (GateStore store, EditService edits) = Make();
            // The end's group is written, then Excel is busy for the group at 0: the batch waits with one row in.
            store.InsertsBeforeFail = 1;
            var batch = new EditBatch("Paste").InsertRow(Piles.TableId, 2, Pile("C-01")).InsertRow(Piles.TableId, 0, Pile("C-00"));
            Assert.Equal(EditStatus.Waiting, edits.Submit(batch).Status);

            EditTicket ended = null;
            edits.PendingEnded += (s, t) => ended = t;
            Assert.Equal(0, edits.RetryPending());

            Assert.Equal(EditStatus.Written, ended.Status);
            Is("C-01", FirstRow + 3, ended.Inserted[0]);
            Is("C-00", FirstRow, ended.Inserted[1]);
        }

        [Fact]
        public void ALaterBatchOfTheSameCall_DeletingAbove_IsCountedIn()
        {
            (GateStore store, EditService edits) = Make();
            store.Inner.FailNext(WriteOutcome.Busy, 2);
            Assert.Equal(EditStatus.Waiting, edits.Submit(new EditBatch("Add").InsertRow(Piles.TableId, 2, Pile("C-01"))).Status);
            Assert.Equal(EditStatus.Waiting, edits.Submit(new EditBatch("Delete").DeleteRow(Piles.TableId, new RowRef("A-01", FirstRow))).Status);

            var ended = new List<EditTicket>();
            edits.PendingEnded += (s, t) => ended.Add(t);
            Assert.Equal(0, edits.RetryPending());

            Assert.Equal(2, ended.Count);
            Is("C-01", FirstRow + 1, ended[0].Inserted[0]);
            Assert.Empty(ended[1].Inserted);
        }

        [Fact]
        public void AGivenTicket_IsNotChangedByALaterCall()
        {
            (GateStore _, EditService edits) = Make();
            EditTicket added = edits.Submit(new EditBatch("Add").InsertRow(Piles.TableId, 2, Pile("C-01")));
            Is("C-01", FirstRow + 2, added.Inserted[0]);

            Assert.Equal(EditStatus.Written, edits.Submit(new EditBatch("Delete").DeleteRow(Piles.TableId, new RowRef("A-01", FirstRow))).Status);

            // The ticket was true when it was given; a later call never rewrites it.
            Is("C-01", FirstRow + 2, added.Inserted[0]);
        }

        [Fact]
        public void NotWritten_InsertedIsEmpty()
        {
            (GateStore store, EditService edits) = Make();
            store.FailInserts = WriteOutcome.Conflict;
            EditTicket refused = edits.Submit(new EditBatch("Add").InsertRow(Piles.TableId, 2, Pile("C-01")));

            Assert.Equal(EditStatus.Refused, refused.Status);
            Assert.Empty(refused.Inserted);
        }
    }
}
