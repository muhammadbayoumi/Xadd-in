using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>
    /// <see cref="EditTicket.OutcomeOf(CellSet)"/> (#1310): what became of each set, insert and delete of a batch. A batch
    /// is several store calls, so a refusal can come after a part was written, in the same run or in an earlier one; the
    /// ticket names that part written and only the rest refused. A cell a newer batch set again while the batch waited is
    /// the newer batch's to answer for.
    /// </summary>
    public class EditTicketOutcomeTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static readonly TableSchema Zones = new TableSchema("zones", "Zones", new[] { "Zone" }, new[]
        {
            new ColumnSpec("Zone", ColumnType.Text, true),
            new ColumnSpec("Depth", ColumnType.Number, false),
        }, new TableSheetLayout("Zones"));

        private const int FirstRow = TableSheetLayout.HeaderRow + 1;

        private static readonly RowRef A01 = new RowRef("A-01", FirstRow);

        private static readonly RowRef A02 = new RowRef("A-02", FirstRow + 1);

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static Dictionary<string, CellValue> Pile(string key) =>
            new Dictionary<string, CellValue>(TableHeaders.Comparer) { ["Pile"] = T(key) };

        /// <summary>Two piles and two zones, each table on its own sheet, read by a service over a <see cref="GateStore"/>.</summary>
        private static (GateStore Store, EditService Edits) Make()
        {
            var inner = new InMemoryTableStore(TextHasher.Instance);
            inner.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), new[]
            {
                new[] { T("A-01"), N(12) },
                new[] { T("A-02"), N(14) },
            });
            inner.Add(Zones.TableId, Zones.DefaultName, TableSheetLayout.HeaderRow, Zones.Columns.Select(c => c.Header).ToArray(), new[]
            {
                new[] { T("Z-01"), N(3) },
                new[] { T("Z-02"), N(4) },
            });
            var store = new GateStore(inner);
            var edits = new EditService(new[] { Piles, Zones }, store, TextHasher.Instance);
            edits.Reload();
            return (store, edits);
        }

        /// <summary>A paste of one changed cell and one new row: the issue's own batch.</summary>
        private static EditBatch SetAndInsert() =>
            new EditBatch("Paste").Set(Piles.TableId, A02, "Length", N(20)).InsertRow(Piles.TableId, 2, Pile("C-05"));

        /// <summary>The ticket of every wait that ends from now on.</summary>
        private static List<EditTicket> Ended(EditService edits)
        {
            var ended = new List<EditTicket>();
            edits.PendingEnded += (s, t) => ended.Add(t);
            return ended;
        }

        private static TableSnapshot Stored(GateStore store, TableSchema schema) => store.Inner.Read(schema).Snapshot;

        private static void Is(string key, int sheetRow, RowRef row)
        {
            Assert.NotNull(row);
            Assert.Equal(key, row.Key);
            Assert.Equal(sheetRow, row.SheetRow);
        }

        [Fact]
        public void Written_EveryPartIsWritten()
        {
            (GateStore _, EditService edits) = Make();
            var batch = new EditBatch("Paste").Set(Piles.TableId, A01, "Length", N(20))
                                              .DeleteRow(Piles.TableId, A02)
                                              .InsertRow(Piles.TableId, 2, Pile("C-01"));

            EditTicket ticket = edits.Submit(batch);

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.False(ticket.PartlyWritten);
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(batch.Sets[0]));
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(batch.Deletes[0]));
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(batch.Inserts[0]));
        }

        [Fact]
        public void InsertRefusedAfterTheSetWasWritten_TheSetIsWritten_OnlyTheInsertRefused()
        {
            (GateStore store, EditService edits) = Make();
            store.FailInserts = WriteOutcome.Conflict;
            EditBatch batch = SetAndInsert();

            EditTicket ticket = edits.Submit(batch);

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.True(ticket.PartlyWritten);
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(batch.Sets[0]));
            Assert.Equal(PartOutcome.Refused, ticket.OutcomeOf(batch.Inserts[0]));
            Assert.Equal(N(20), Stored(store, Piles).Rows[1]["Length"]);
            // It inserted no row, so it names none.
            Assert.Empty(ticket.Inserted);
        }

        [Fact]
        public void WaitingAfterTheSetWasWritten_NamesTheSetWritten_AndTheRefusalOnRetryKeepsIt()
        {
            (GateStore store, EditService edits) = Make();
            store.FailInserts = WriteOutcome.Busy;
            EditBatch batch = SetAndInsert();

            EditTicket waiting = edits.Submit(batch);

            Assert.Equal(EditStatus.Waiting, waiting.Status);
            Assert.Equal(PartOutcome.Written, waiting.OutcomeOf(batch.Sets[0]));
            Assert.Equal(PartOutcome.Waiting, waiting.OutcomeOf(batch.Inserts[0]));

            List<EditTicket> ended = Ended(edits);
            store.FailInserts = WriteOutcome.Conflict;
            Assert.Equal(0, edits.RetryPending());

            EditTicket refused = Assert.Single(ended);
            Assert.Equal(EditStatus.Refused, refused.Status);
            Assert.True(refused.PartlyWritten);
            Assert.Equal(PartOutcome.Written, refused.OutcomeOf(batch.Sets[0]));
            Assert.Equal(PartOutcome.Refused, refused.OutcomeOf(batch.Inserts[0]));
            // The ticket given while the batch waited is kept as it was given.
            Assert.Equal(PartOutcome.Waiting, waiting.OutcomeOf(batch.Inserts[0]));
        }

        [Fact]
        public void TheFirstCallRefused_EveryPartIsRefused()
        {
            (GateStore store, EditService edits) = Make();
            store.Inner.FailNext(WriteOutcome.Conflict);
            EditBatch batch = SetAndInsert();

            EditTicket ticket = edits.Submit(batch);

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.False(ticket.PartlyWritten);
            Assert.Equal(PartOutcome.Refused, ticket.OutcomeOf(batch.Sets[0]));
            Assert.Equal(PartOutcome.Refused, ticket.OutcomeOf(batch.Inserts[0]));
        }

        [Fact]
        public void RefusedBeforeAnyCall_EveryPartIsRefused()
        {
            (GateStore store, EditService edits) = Make();
            // The batch names a row the table does not hold: refused when it is planned, before any store call.
            var batch = new EditBatch("Paste").Set(Piles.TableId, new RowRef("Z-99", FirstRow + 5), "Length", N(20))
                                              .InsertRow(Piles.TableId, 2, Pile("C-05"))
                                              .DeleteRow(Piles.TableId, A01);

            EditTicket ticket = edits.Submit(batch);

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.Equal(0, store.Inner.Calls);
            Assert.Equal(PartOutcome.Refused, ticket.OutcomeOf(batch.Sets[0]));
            Assert.Equal(PartOutcome.Refused, ticket.OutcomeOf(batch.Inserts[0]));
            Assert.Equal(PartOutcome.Refused, ticket.OutcomeOf(batch.Deletes[0]));
        }

        [Fact]
        public void TwoTables_TheFirstTablesDeleteWritten_TheSecondTablesInsertRefused()
        {
            (GateStore store, EditService edits) = Make();
            // The piles sheet was deleted after the last read: the insert into it is refused, after the zones delete is written.
            store.Inner.Remove(Piles.TableId);
            var batch = new EditBatch("Paste").DeleteRow(Zones.TableId, new RowRef("Z-01", FirstRow))
                                              .InsertRow(Piles.TableId, 2, Pile("C-05"));

            EditTicket ticket = edits.Submit(batch);

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.Equal(EditRefusal.Missing, ticket.Refusal);
            Assert.True(ticket.PartlyWritten);
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(batch.Deletes[0]));
            Assert.Equal(PartOutcome.Refused, ticket.OutcomeOf(batch.Inserts[0]));
            Assert.Equal("Z-02", Assert.Single(Stored(store, Zones).Rows).Key);
        }

        [Fact]
        public void DeleteWritten_InsertRefused_InOneTable()
        {
            (GateStore store, EditService edits) = Make();
            store.FailInserts = WriteOutcome.Conflict;
            var batch = new EditBatch("Paste").DeleteRow(Piles.TableId, A01).InsertRow(Piles.TableId, 2, Pile("C-05"));

            EditTicket ticket = edits.Submit(batch);

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.True(ticket.PartlyWritten);
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(batch.Deletes[0]));
            Assert.Equal(PartOutcome.Refused, ticket.OutcomeOf(batch.Inserts[0]));
            Assert.Equal("A-02", Assert.Single(Stored(store, Piles).Rows).Key);
        }

        [Fact]
        public void TwoInsertGroups_TheFirstWritten_TheSecondRefused_InsertedNamesTheFirstOnly()
        {
            (GateStore store, EditService edits) = Make();
            // The end's group runs first and is written; the group at 0 is refused.
            store.InsertsBeforeFail = 1;
            store.FailWith = WriteOutcome.Conflict;
            var batch = new EditBatch("Paste").InsertRow(Piles.TableId, 2, Pile("C-01")).InsertRow(Piles.TableId, 0, Pile("C-00"));

            EditTicket ticket = edits.Submit(batch);

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.True(ticket.PartlyWritten);
            Assert.Equal(PartOutcome.Written, ticket.OutcomeOf(batch.Inserts[0]));
            Assert.Equal(PartOutcome.Refused, ticket.OutcomeOf(batch.Inserts[1]));
            Assert.Equal(2, ticket.Inserted.Count);
            Is("C-01", FirstRow + 2, ticket.Inserted[0]);
            Assert.Null(ticket.Inserted[1]);
        }

        [Fact]
        public void RefusedAfterAnEarlierRunsInsert_ALaterBatchOfTheSameCallDeletingAbove_MovesTheRowItNames()
        {
            (GateStore store, EditService edits) = Make();
            // The end's group is written, then Excel is busy for the group at 0: the batch waits with C-01 in.
            store.InsertsBeforeFail = 1;
            var batch = new EditBatch("Paste").InsertRow(Piles.TableId, 2, Pile("C-01")).InsertRow(Piles.TableId, 0, Pile("C-00"));
            EditTicket waiting = edits.Submit(batch);
            Assert.Equal(EditStatus.Waiting, waiting.Status);
            Assert.Equal(PartOutcome.Written, waiting.OutcomeOf(batch.Inserts[0]));
            Assert.Equal(PartOutcome.Waiting, waiting.OutcomeOf(batch.Inserts[1]));
            // A waiting ticket names no row: a later batch could still move it.
            Assert.Empty(waiting.Inserted);

            // Still busy when a delete of A-01 queues behind it.
            store.FailInserts = WriteOutcome.Busy;
            var delete = new EditBatch("Delete").DeleteRow(Piles.TableId, A01);
            Assert.Equal(EditStatus.Waiting, edits.Submit(delete).Status);

            List<EditTicket> ended = Ended(edits);
            store.FailInserts = WriteOutcome.Conflict;
            Assert.Equal(0, edits.RetryPending());

            Assert.Equal(2, ended.Count);
            EditTicket refused = ended[0];
            Assert.Same(batch, refused.Batch);
            Assert.Equal(EditStatus.Refused, refused.Status);
            Assert.True(refused.PartlyWritten);
            Assert.Equal(PartOutcome.Written, refused.OutcomeOf(batch.Inserts[0]));
            Assert.Equal(PartOutcome.Refused, refused.OutcomeOf(batch.Inserts[1]));
            // C-01 went in at the end in the first run; the delete of A-01, written after the refusal in the same call,
            // moved it up a row.
            Is("C-01", FirstRow + 1, refused.Inserted[0]);
            Assert.Null(refused.Inserted[1]);
            Assert.Same(delete, ended[1].Batch);
            Assert.Equal(EditStatus.Written, ended[1].Status);
            Assert.Equal(new[] { "A-02", "C-01" }, Stored(store, Piles).Rows.Select(r => r.Key));
        }

        [Fact]
        public void ACellANewerBatchSetAgain_IsReplacedOnTheOlderTicket_AndWrittenOnTheNewer()
        {
            (GateStore store, EditService edits) = Make();
            // Excel is busy for the paste, and again when the newer edit retries it.
            store.Inner.FailNext(WriteOutcome.Busy, 2);
            var paste = new EditBatch("Paste").Set(Piles.TableId, A01, "Length", N(20)).Set(Piles.TableId, A02, "Length", N(30));
            EditTicket waiting = edits.Submit(paste);
            Assert.Equal(EditStatus.Waiting, waiting.Status);
            var edit = new EditBatch("Edit Length").Set(Piles.TableId, A01, "Length", N(25));
            EditTicket queued = edits.Submit(edit);
            Assert.Equal(EditStatus.Waiting, queued.Status);
            Assert.Equal(PartOutcome.Waiting, queued.OutcomeOf(edit.Sets[0]));

            List<EditTicket> ended = Ended(edits);
            Assert.Equal(0, edits.RetryPending());

            Assert.Equal(2, ended.Count);
            Assert.Same(paste, ended[0].Batch);
            Assert.Equal(EditStatus.Written, ended[0].Status);
            Assert.Equal(PartOutcome.Replaced, ended[0].OutcomeOf(paste.Sets[0]));
            Assert.Equal(PartOutcome.Written, ended[0].OutcomeOf(paste.Sets[1]));
            Assert.Same(edit, ended[1].Batch);
            Assert.Equal(PartOutcome.Written, ended[1].OutcomeOf(edit.Sets[0]));
            // The paste's first ticket was given before the newer edit came, and is kept as it was given.
            Assert.Equal(PartOutcome.Waiting, waiting.OutcomeOf(paste.Sets[0]));
            TableSnapshot stored = Stored(store, Piles);
            Assert.Equal(N(25), stored.Rows[0]["Length"]);
            Assert.Equal(N(30), stored.Rows[1]["Length"]);
        }

        [Fact]
        public void ACellANewerBatchSetAgain_IsReplacedOnTheOlderTicket_WhenTheOlderIsRefused()
        {
            (GateStore store, EditService edits) = Make();
            // Excel is busy for the paste's set, and for its insert when the newer edit retries it.
            store.Inner.FailNext(WriteOutcome.Busy, 2);
            EditBatch paste = SetAndInsert();
            Assert.Equal(EditStatus.Waiting, edits.Submit(paste).Status);
            var edit = new EditBatch("Edit Length").Set(Piles.TableId, A02, "Length", N(25));
            Assert.Equal(EditStatus.Waiting, edits.Submit(edit).Status);

            List<EditTicket> ended = Ended(edits);
            store.FailInserts = WriteOutcome.Conflict;
            Assert.Equal(0, edits.RetryPending());

            Assert.Equal(2, ended.Count);
            Assert.Same(paste, ended[0].Batch);
            Assert.Equal(EditStatus.Refused, ended[0].Status);
            // The paste wrote nothing: its set went to the newer edit, and its insert was refused.
            Assert.False(ended[0].PartlyWritten);
            Assert.Equal(PartOutcome.Replaced, ended[0].OutcomeOf(paste.Sets[0]));
            Assert.Equal(PartOutcome.Refused, ended[0].OutcomeOf(paste.Inserts[0]));
            Assert.Equal(EditStatus.Written, ended[1].Status);
            Assert.Equal(PartOutcome.Written, ended[1].OutcomeOf(edit.Sets[0]));
            Assert.Equal(N(25), Stored(store, Piles).Rows[1]["Length"]);
        }

        [Fact]
        public void APartOfAnotherBatch_OrNone_IsTheCallersMistake()
        {
            (GateStore _, EditService edits) = Make();
            var batch = new EditBatch("Edit Length").Set(Piles.TableId, A01, "Length", N(20));
            // The same cell, row and delete, as another batch's parts: not this batch's.
            var other = new EditBatch("Paste").Set(Piles.TableId, A01, "Length", N(20))
                                              .InsertRow(Piles.TableId, 2, Pile("C-05"))
                                              .DeleteRow(Piles.TableId, A02);
            EditTicket ticket = edits.Submit(batch);
            Assert.Equal(EditStatus.Written, ticket.Status);

            Assert.Throws<ArgumentException>("set", () => ticket.OutcomeOf(other.Sets[0]));
            Assert.Throws<ArgumentException>("insert", () => ticket.OutcomeOf(other.Inserts[0]));
            Assert.Throws<ArgumentException>("delete", () => ticket.OutcomeOf(other.Deletes[0]));
            Assert.Throws<ArgumentNullException>("set", () => ticket.OutcomeOf((CellSet)null));
            Assert.Throws<ArgumentNullException>("insert", () => ticket.OutcomeOf((RowInsert)null));
            Assert.Throws<ArgumentNullException>("delete", () => ticket.OutcomeOf((RowDelete)null));
        }

        [Fact]
        public void StoreThrowsOnRetry_TheFailedTicketNamesTheSetWritten()
        {
            (GateStore store, EditService edits) = Make();
            store.FailInserts = WriteOutcome.Busy;
            EditBatch batch = SetAndInsert();
            Assert.Equal(EditStatus.Waiting, edits.Submit(batch).Status);

            List<EditTicket> ended = Ended(edits);
            store.FailInserts = null;
            store.ThrowNext = true;
            Assert.Throws<InvalidOperationException>(() => edits.RetryPending());

            EditTicket failed = Assert.Single(ended);
            Assert.Equal(EditStatus.Refused, failed.Status);
            Assert.Equal(EditRefusal.Failed, failed.Refusal);
            Assert.True(failed.PartlyWritten);
            Assert.Equal(PartOutcome.Written, failed.OutcomeOf(batch.Sets[0]));
            Assert.Equal(PartOutcome.Refused, failed.OutcomeOf(batch.Inserts[0]));
        }

        [Fact]
        public void ReadOnlyOnRetry_TheRefusedTicketNamesTheRowWritten()
        {
            (GateStore store, EditService edits) = Make();
            // The end's group is written, then Excel is busy for the group at 0.
            store.InsertsBeforeFail = 1;
            var batch = new EditBatch("Paste").InsertRow(Piles.TableId, 2, Pile("C-01")).InsertRow(Piles.TableId, 0, Pile("C-00"));
            Assert.Equal(EditStatus.Waiting, edits.Submit(batch).Status);

            List<EditTicket> ended = Ended(edits);
            edits.ReadOnly = true;
            Assert.Equal(0, edits.RetryPending());

            EditTicket refused = Assert.Single(ended);
            Assert.Equal(EditRefusal.ReadOnly, refused.Refusal);
            Assert.True(refused.PartlyWritten);
            Assert.Equal(PartOutcome.Written, refused.OutcomeOf(batch.Inserts[0]));
            Assert.Equal(PartOutcome.Refused, refused.OutcomeOf(batch.Inserts[1]));
            Is("C-01", FirstRow + 2, refused.Inserted[0]);
            Assert.Null(refused.Inserted[1]);
        }
    }
}
