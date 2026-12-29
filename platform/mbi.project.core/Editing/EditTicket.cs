using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>Where a submitted batch stands (design 3.6.4).</summary>
    public enum EditStatus
    {
        /// <summary>
        /// Written to the tables; <see cref="EditService.Current"/> shows it, or, when Excel would not let the window read the
        /// table back at once, shows it from the next read.
        /// </summary>
        Written,

        /// <summary>Not written yet: Excel refused for now, or an older edit waits before it. No timer tries again.</summary>
        Waiting,

        /// <summary>Not written and dropped, for <see cref="EditTicket.Refusal"/>.</summary>
        Refused,
    }

    /// <summary>Why a batch was refused.</summary>
    public enum EditRefusal
    {
        /// <summary>Not refused.</summary>
        None,

        /// <summary>The workbook is read-only, so the window only shows it (D-S4 #171, option B).</summary>
        ReadOnly,

        /// <summary>A value breaks its column's rules; <see cref="EditTicket.Problems"/> says which (stage 1).</summary>
        InvalidValue,

        /// <summary>After the batch, two rows would share a key; <see cref="EditTicket.Problems"/> says which (design 3.6.5).</summary>
        DuplicateKey,

        /// <summary>A row or a cell is no longer what the window saw: changed by hand, never overwritten.</summary>
        Conflict,

        /// <summary>The table or a column is gone, a column could not be added, or rows are hidden; <see cref="EditTicket.Detail"/> says which.</summary>
        Missing,

        /// <summary>Excel failed for another reason; <see cref="EditTicket.Detail"/> says what.</summary>
        Failed,

        /// <summary>
        /// An undo or redo while an edit still waits for Excel: it would be written before the waiting edit, out of order
        /// (design 3.6.4 step 6, 3.6.7). The step stays where it was.
        /// </summary>
        Waiting,
    }

    /// <summary>What a waiting batch waits for.</summary>
    public enum WaitReason
    {
        /// <summary>Not waiting.</summary>
        None,

        /// <summary>Excel is busy: a cell being edited, a calculation, a modal dialog.</summary>
        Busy,

        /// <summary>A locked cell on a protected sheet.</summary>
        Locked,

        /// <summary>An older waiting edit goes first, so edits keep their order (design 3.6.4 step 6).</summary>
        Queued,
    }

    /// <summary>
    /// What became of one part of a batch: a cell it sets, a row it inserts or a row it deletes
    /// (<see cref="EditTicket.OutcomeOf(CellSet)"/>, #1310).
    /// </summary>
    public enum PartOutcome
    {
        /// <summary>Excel wrote it.</summary>
        Written,

        /// <summary>Not written yet: the batch waits (<see cref="EditStatus.Waiting"/>).</summary>
        Waiting,

        /// <summary>Not written, and dropped with the batch (<see cref="EditStatus.Refused"/>), for <see cref="EditTicket.Refusal"/>.</summary>
        Refused,

        /// <summary>
        /// Not this batch's to write any more: a newer batch set the same cell while this one waited, so the newer batch's
        /// ticket says what became of it (design 3.6.4 step 6). Only a cell is replaced.
        /// </summary>
        Replaced,
    }

    /// <summary>What the window tells the user about a batch that was written.</summary>
    public enum EditNotice
    {
        /// <summary>Nothing to tell.</summary>
        None,

        /// <summary>
        /// An undo or redo brought rows back into a table that had formulas: the rows hold their values, not their
        /// formulas (the owner's answer on #793, option 1).
        /// </summary>
        RowsBackWithoutFormulas,
    }

    /// <summary>The end of <see cref="EditService.Submit"/>, or of a waiting batch.</summary>
    public sealed class EditTicket
    {
        private static readonly IReadOnlyList<TableProblem> None = new ReadOnlyCollection<TableProblem>(new TableProblem[0]);

        private EditTicket(EditBatch batch, EditStatus status, EditRefusal refusal, WaitReason waitingFor,
                           IReadOnlyList<TableProblem> problems, string detail, bool partlyWritten)
        {
            Batch = batch;
            Status = status;
            Refusal = refusal;
            WaitingFor = waitingFor;
            Problems = problems;
            Detail = detail;
            PartlyWritten = partlyWritten;
        }

        /// <summary>The batch this ticket is for.</summary>
        public EditBatch Batch { get; }

        /// <summary>What the window tells the user about a written batch; <see cref="EditNotice.None"/> otherwise.</summary>
        public EditNotice Notice { get; private set; }

        /// <summary>Written, waiting or refused.</summary>
        public EditStatus Status { get; }

        /// <summary>Why it was refused; <see cref="EditRefusal.None"/> otherwise.</summary>
        public EditRefusal Refusal { get; }

        /// <summary>What it waits for; <see cref="WaitReason.None"/> otherwise.</summary>
        public WaitReason WaitingFor { get; }

        /// <summary>The values or keys that refused it, each naming its row and column.</summary>
        public IReadOnlyList<TableProblem> Problems { get; }

        /// <summary>A sentence for the log; <c>null</c> when written.</summary>
        public string Detail { get; }

        /// <summary>
        /// Whether a refused batch had already written part of itself: a batch over several tables, or a write followed by
        /// an insert, is several store calls, and a call refused after another was written leaves the first written.
        /// <see cref="OutcomeOf(CellSet)"/> names which parts were written.
        /// </summary>
        public bool PartlyWritten { get; }

        /// <summary>
        /// Where each row the batch inserted sits when the ticket is given (returned by <see cref="EditService.Submit"/>, or
        /// raised by <see cref="EditService.PendingEnded"/>), by the key Excel holds it under and its sheet row, in the order of
        /// <see cref="EditBatch.Inserts"/>: later batches written in the same call, which delete or insert rows above it, are
        /// counted in. An entry is <c>null</c> for a row such a later batch deleted, and for a row not inserted
        /// (<see cref="OutcomeOf(RowInsert)"/>). Empty while the batch waits, and when it inserted no row: a refused batch that
        /// inserted rows before the refusal names them too (#1310). Only the service knows where a queued insert landed.
        /// </summary>
        public IReadOnlyList<RowRef> Inserted { get; private set; } = NoRows;

        /// <summary>Names where the batch's inserted rows sit now (<see cref="Inserted"/>).</summary>
        internal void SetInserted(IList<RowRef> inserted) => Inserted = new ReadOnlyCollection<RowRef>(inserted);

        private static readonly IReadOnlyList<RowRef> NoRows = new ReadOnlyCollection<RowRef>(new RowRef[0]);

        // What the batch had written when the ticket was given, and the cells a newer batch replaced (OutcomeOf); null for none.
        private HashSet<object> _written;
        private HashSet<object> _replaced;

        // Every part of the batch, made the first time an outcome is asked for, to tell another batch's part from this one's.
        private HashSet<object> _parts;

        /// <summary>
        /// What became of one cell the batch sets, as <see cref="EditBatch.Sets"/> holds it (#1310). A written batch wrote every
        /// cell; a waiting one, those written so far; a refused one, those written before the refusal, none unless
        /// <see cref="PartlyWritten"/>, so only the rest shows refused. A cell a newer batch set while this one waited is
        /// <see cref="PartOutcome.Replaced"/> on any of them.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="set"/> is not one of the batch's.</exception>
        public PartOutcome OutcomeOf(CellSet set) => Outcome(set, nameof(set));

        /// <summary>
        /// What became of one row the batch inserts, as <see cref="EditBatch.Inserts"/> holds it, as
        /// <see cref="OutcomeOf(CellSet)"/> says of a cell; a row is never replaced. <see cref="Inserted"/> names where a row
        /// written sits.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="insert"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="insert"/> is not one of the batch's.</exception>
        public PartOutcome OutcomeOf(RowInsert insert) => Outcome(insert, nameof(insert));

        /// <summary>
        /// What became of one row the batch deletes, as <see cref="EditBatch.Deletes"/> holds it, as
        /// <see cref="OutcomeOf(CellSet)"/> says of a cell; a row is never replaced.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="delete"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="delete"/> is not one of the batch's.</exception>
        public PartOutcome OutcomeOf(RowDelete delete) => Outcome(delete, nameof(delete));

        private PartOutcome Outcome(object part, string name)
        {
            if (part == null) throw new ArgumentNullException(name);
            if (_parts == null) _parts = new HashSet<object>(Batch.Sets.Concat<object>(Batch.Inserts).Concat(Batch.Deletes));
            if (!_parts.Contains(part)) throw new ArgumentException("The part is not one of the batch's.", name);
            if (_replaced != null && _replaced.Contains(part)) return PartOutcome.Replaced;
            if (Status == EditStatus.Written || (_written != null && _written.Contains(part))) return PartOutcome.Written;
            return Status == EditStatus.Waiting ? PartOutcome.Waiting : PartOutcome.Refused;
        }

        /// <summary>
        /// Names the parts the batch has written and the cells a newer batch replaced (<see cref="OutcomeOf(CellSet)"/>), as
        /// they are now: the ticket keeps them as given.
        /// </summary>
        internal void SetParts(IEnumerable<object> written, IEnumerable<object> replaced)
        {
            _written = new HashSet<object>(written);
            _replaced = new HashSet<object>(replaced);
        }

        internal static EditTicket Written(EditBatch batch, EditNotice notice = EditNotice.None) =>
            new EditTicket(batch, EditStatus.Written, EditRefusal.None, WaitReason.None, None, null, false) { Notice = notice };

        internal static EditTicket Waiting(EditBatch batch, WaitReason reason, string detail) =>
            new EditTicket(batch, EditStatus.Waiting, EditRefusal.None, reason, None, detail, false);

        internal static EditTicket Refused(EditBatch batch, EditRefusal refusal, string detail, bool partlyWritten = false,
                                           IReadOnlyList<TableProblem> problems = null) =>
            new EditTicket(batch, EditStatus.Refused, refusal, WaitReason.None,
                           problems == null ? None : new ReadOnlyCollection<TableProblem>(new List<TableProblem>(problems)), detail,
                           partlyWritten);
    }

    /// <summary>Who changed the tables.</summary>
    public enum ChangeOrigin
    {
        /// <summary>The window, through <see cref="EditService.Submit"/>.</summary>
        Window,

        /// <summary>The user by hand in the sheet.</summary>
        Manual,

        /// <summary>A co-author.</summary>
        Remote,

        /// <summary>A read of the tables that was not prompted by a change signal.</summary>
        Reload,
    }

    /// <summary>A row whose key changed, so selection, an open editor and findings follow it (design 3.6.5).</summary>
    public sealed class KeyChange
    {
        internal KeyChange(string tableId, string oldKey, string newKey, int sheetRow, int comparison, bool written = false)
        {
            TableId = tableId;
            OldKey = oldKey;
            NewKey = newKey;
            SheetRow = sheetRow;
            Comparison = comparison;
            IsWritten = written;
        }

        /// <summary>
        /// Whether the window wrote the new key itself. Otherwise a read found it by comparing two states of the table, which is a
        /// guess: a row deleted and another typed in its place look the same (#1956, section 4.1).
        /// </summary>
        internal bool IsWritten { get; }

        /// <summary>
        /// Which comparison found it: one window write to a table, or one read of a table against what came before. The
        /// rekeys of one comparison happen together (a swap of two keys swaps them); comparisons follow one another in
        /// <see cref="ModelChange.Rekeyed"/>'s order (TableEntities.Rekeys, #843).
        /// </summary>
        internal int Comparison { get; }

        /// <summary>The schema's table id.</summary>
        public string TableId { get; }

        /// <summary>The key the row had.</summary>
        public string OldKey { get; }

        /// <summary>The key the row has now.</summary>
        public string NewKey { get; }

        /// <summary>The sheet row the row sits at now.</summary>
        public int SheetRow { get; }
    }

    /// <summary>The tables changed; <see cref="EditService.Current"/> already shows it.</summary>
    public sealed class ModelChange : EventArgs
    {
        internal ModelChange(ChangeOrigin origin, IReadOnlyList<string> tables, IReadOnlyList<KeyChange> rekeyed, bool last = true, bool written = false)
        {
            IsWritten = written;
            IsLast = last;
            Origin = origin;
            Tables = new ReadOnlyCollection<string>(new List<string>(tables));
            Rekeyed = new ReadOnlyCollection<KeyChange>(new List<KeyChange>(rekeyed));
        }

        /// <summary>
        /// Whether no other change is told after this one for the same call. The tables already stand as they are after the last
        /// one, so who follows rows by <see cref="Rekeyed"/> takes every change's first, and reads the tables at the last.
        /// </summary>
        internal bool IsLast { get; }

        /// <summary>
        /// Whether the window wrote in this call. A change of the window's own (<see cref="Origin"/>) is not where a table it wrote
        /// before is only now read back.
        /// </summary>
        public bool IsWritten { get; }

        /// <summary>Who changed them.</summary>
        public ChangeOrigin Origin { get; }

        /// <summary>The table ids whose snapshot changed.</summary>
        public IReadOnlyList<string> Tables { get; }

        /// <summary>Every row whose key changed, old key to new.</summary>
        public IReadOnlyList<KeyChange> Rekeyed { get; }
    }

    /// <summary>A batch Excel has not accepted yet: what is left of it, as the window marks it (design 3.6.4 step 5).</summary>
    public sealed class PendingEdit
    {
        internal PendingEdit(EditBatch batch, WaitReason waitingFor, IReadOnlyList<CellSet> sets, IReadOnlyList<RowInsert> inserts,
                             IReadOnlyList<RowDelete> deletes, IReadOnlyDictionary<RowInsert, RowRef> insertedAt)
        {
            InsertedAt = insertedAt;
            Batch = batch;
            WaitingFor = waitingFor;
            Sets = sets;
            Inserts = inserts;
            Deletes = deletes;
        }

        /// <summary>The batch as submitted.</summary>
        public EditBatch Batch { get; }

        /// <summary>What it waits for.</summary>
        public WaitReason WaitingFor { get; }

        /// <summary>The cells still to set, each addressed as <see cref="EditService.Current"/> shows its row now.</summary>
        public IReadOnlyList<CellSet> Sets { get; }

        /// <summary>The rows still to insert.</summary>
        public IReadOnlyList<RowInsert> Inserts { get; }

        /// <summary>Where each row it has inserted stands now: a row with a key is where that key is, if the table still has it.</summary>
        internal IReadOnlyDictionary<RowInsert, RowRef> InsertedAt { get; }

        /// <summary>The rows still to delete.</summary>
        public IReadOnlyList<RowDelete> Deletes { get; }
    }
}
