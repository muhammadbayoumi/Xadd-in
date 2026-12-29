using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>The result of one window undo or redo. Each open session reports its own changed cells.</summary>
    public sealed class UndoAnswer
    {
        internal UndoAnswer(int? number, CellState? became, string words = null, EntityRef? place = null, RowRef row = null,
            IReadOnlyList<RowDelete> gone = null, RowSnapshot removed = null, CellValue? previous = null)
        {
            Previous = previous;
            Removed = removed;
            Gone = gone ?? new RowDelete[0];
            Number = number;
            Became = became;
            Words = words;
            Place = place;
            Row = row;
        }

        /// <summary>The page's edit number, or null for an unnumbered window.</summary>
        public int? Number { get; }

        /// <summary>The step's state, or null when there was no step.</summary>
        public CellState? Became { get; }

        /// <summary>The refusal or notice to show, if any.</summary>
        public string Words { get; }

        /// <summary>Where the written change can be seen, if known.</summary>
        public EntityRef? Place { get; }

        /// <summary>Value before a change to a single-row record column.</summary>
        public CellValue? Previous { get; }

        /// <summary>The precise row of a row or cell, including when several rows have no name.</summary>
        public RowRef Row { get; }

        /// <summary>When the place is a table whose row was removed, the first such row before the step.</summary>
        public RowSnapshot Removed { get; }

        /// <summary>
        /// The rows it took out of tables that Excel would not let be read back, as those tables still show them: what is typed in one
        /// is lost as the read comes, so the window takes them off now.
        /// </summary>
        public IReadOnlyList<RowDelete> Gone { get; }
    }

    /// <summary>One window's access to the project's undo and redo lists, across all tables.</summary>
    public sealed class UndoSteps : IDisposable
    {
        private const string NotSaved = "The change could not be saved.";
        private const string Busy = "Excel is busy, or the sheet is protected. ";
        private const string PartWritten = " Part of it was changed, and earlier changes can no longer be undone.";

        private readonly EditService _edits;
        private readonly EditNumbers _numbers;
        private readonly Func<string> _readOnlyReason;
        private readonly Func<bool> _hasLater;
        private readonly Action<Action> _later;
        // The steps whose last answer is not told yet.
        private readonly List<Step> _open = new List<Step>();
        private bool _disposed;

        /// <summary>Connect a window. A window without page numbers or project-specific words passes null for them.</summary>
        /// <param name="edits">The project's edits.</param>
        /// <param name="numbers">The page's edit numbers, if any.</param>
        /// <param name="readOnlyReason">The project's own words when read-only, if any.</param>
        /// <param name="hasLater">Whether an open table still has a step to send.</param>
        /// <param name="later">Posts work on the service thread after the current call, as for <see cref="TableSession"/>: a late read
        /// is then told after every open table has told its cells and rows. Null tells it at once.</param>
        public UndoSteps(EditService edits, EditNumbers numbers, Func<string> readOnlyReason, Func<bool> hasLater, Action<Action> later = null)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _numbers = numbers;
            _readOnlyReason = readOnlyReason;
            _hasLater = hasLater;
            _later = later ?? (tell => tell());
            edits.ModelChanged += KeepRenames;
        }

        /// <summary>Reports the result, again when a table that was written but not read back is read.</summary>
        public event EventHandler<UndoAnswer> Answered;

        /// <summary>Take back the last change.</summary>
        public void Undo(int? number = null) => Apply(number, true);

        /// <summary>Bring back the last change taken back.</summary>
        public void Redo(int? number = null) => Apply(number, false);

        /// <summary>Stop reporting results for this window. An undo or redo asked for afterwards does nothing.</summary>
        public void Dispose()
        {
            _disposed = true;
            _edits.ModelChanged -= KeepRenames;
            _edits.ModelChanged -= Read;
            _open.Clear();
        }

        private void Tell(UndoAnswer answer)
        {
            // Told of the change, a listener can close the window, and another one throw.
            if (!_disposed) Answered?.Invoke(this, answer);
        }

        private void Apply(int? number, bool undo)
        {
            // A key can already be on its way when the window closes.
            if (_disposed) return;
            if (number.HasValue) _numbers?.Receive(number.Value);
            bool later = _hasLater?.Invoke() == true;
            if (!(undo ? _edits.CanUndo : _edits.CanRedo))
            {
                // An edit that waits is no step yet, and is one once it is written: the user's first one is undone then.
                if (!undo || (!later && _edits.Pending.Count == 0))
                {
                    Tell(new UndoAnswer(number, null));
                    return;
                }
                later = true;
            }
            if (later)
            {
                Tell(new UndoAnswer(number, CellState.Refused, "An edit is still waiting for Excel; " +
                    (undo ? "undo" : "redo") + " waits until it is written or discarded."));
                return;
            }
            var step = new Step(number, _edits.Current);
            _open.Add(step);
            try
            {
                step.Ticket = _edits.StepAtOnce(undo);
            }
            catch
            {
                _open.Remove(step);
                // The service keeps the step where nothing was written, and clears both lists where a part was.
                bool part = !_edits.CanUndo && !_edits.CanRedo;
                Tell(new UndoAnswer(number, CellState.Refused, part ? NotSaved + PartWritten : NotSaved));
                throw;
            }
            Answer(step, undo);
        }

        private void Answer(Step step, bool undo)
        {
            // Told of the change, a listener can close the window.
            if (_disposed) return;
            EditTicket ticket = step.Ticket;
            if (ticket.Status == EditStatus.Written && Unread(ticket))
            {
                step.Unread = true;
                // Subscribe after the open sessions so their cell answers precede the place.
                _edits.ModelChanged -= Read;
                _edits.ModelChanged += Read;
                Tell(new UndoAnswer(step.Number, CellState.Written, "The change is saved. The table shows it once Excel is free.", gone: Gone(ticket)));
                return;
            }
            _open.Remove(step);
            if (ticket.Status == EditStatus.Written)
            {
                Tell(Written(step));
                return;
            }
            string words = ticket.Detail;
            // It never waits: written later, it would change a value, and move the cursor, while the user types elsewhere.
            if (ticket.Status == EditStatus.Waiting)
            {
                words = Busy + (WrittenTables(ticket).Any() ? NotSaved + PartWritten
                    : undo ? "Nothing was undone. Press Ctrl+Z again." : "Nothing was brought back. Press Ctrl+Y again.");
            }
            else if (ticket.Refusal == EditRefusal.ReadOnly && _readOnlyReason != null)
            {
                string reason = _readOnlyReason();
                words = string.IsNullOrWhiteSpace(reason) ? "The project is read-only, so the window only shows it." : reason;
            }
            // The detail of a failed store is written for the log.
            else if (ticket.Refusal == EditRefusal.Failed) words = NotSaved;
            if (ticket.PartlyWritten) words += PartWritten;
            Tell(new UndoAnswer(step.Number, CellState.Refused, words, gone: Gone(ticket)));
        }

        private IReadOnlyList<RowDelete> Gone(EditTicket ticket) =>
            ticket.Batch.Deletes.Where(d => ticket.OutcomeOf(d) == PartOutcome.Written && _edits.IsUnread(d.TableId)).ToList();

        private bool Unread(EditTicket ticket) => WrittenTables(ticket).Any(_edits.IsUnread);

        /// <summary>The tables of the parts that were written.</summary>
        private static IEnumerable<string> WrittenTables(EditTicket ticket) =>
            ticket.Batch.Sets.Where(s => ticket.OutcomeOf(s) == PartOutcome.Written).Select(s => s.TableId)
                .Concat(ticket.Batch.Inserts.Where(i => ticket.OutcomeOf(i) == PartOutcome.Written).Select(i => i.TableId))
                .Concat(ticket.Batch.Deletes.Where(d => ticket.OutcomeOf(d) == PartOutcome.Written).Select(d => d.TableId));

        private void Read(object sender, ModelChange change)
        {
            if (change.IsLast) _later(TellRead);
        }

        private void TellRead()
        {
            // A listener can close the window on the first of them, which leaves none open.
            foreach (Step step in _open.Where(s => s.Unread && !Unread(s.Ticket)).ToList())
                if (_open.Remove(step)) Tell(Written(step));
            if (!_open.Any(s => s.Unread)) _edits.ModelChanged -= Read;
        }

        // The service names a row's new key only in the change that wrote it, so each open step keeps those since it was sent.
        private void KeepRenames(object sender, ModelChange change)
        {
            foreach (Step step in _open) step.Renames.AddRange(change.Rekeyed.Where(r => r.IsWritten));
        }

        private UndoAnswer Written(Step step)
        {
            EditTicket ticket = step.Ticket;
            EditBatch batch = ticket.Batch;
            string words = ticket.Notice == EditNotice.RowsBackWithoutFormulas
                ? "The deleted rows are back with their values, but without their formulas." : null;
            for (int i = 0; i < ticket.Inserted.Count; i++)
            {
                // A later step can have deleted a row that came back.
                if (ticket.Inserted[i] == null) continue;
                RowSnapshot row = RowNow(step, batch.Inserts[i].TableId, ticket.Inserted[i], batch.Inserts[i].Values);
                if (row == null) continue;
                string tableOfRow = batch.Inserts[i].TableId;
                // A setting written in an empty table brings its row: that one setting is the place, not the row.
                var written = batch.Inserts[i].Values.Where(v => !v.Value.IsBlank).ToList();
                if (written.Count == 1 && IsOneUnkeyedRow(tableOfRow))
                    return new UndoAnswer(step.Number, CellState.Written, words, TableEntities.Column(tableOfRow, written[0].Key), previous: CellValue.Empty);
                return new UndoAnswer(step.Number, CellState.Written, words, TableEntities.Row(tableOfRow, row.Key), new RowRef(row.Key, row.SheetRow));
            }

            foreach (var cells in batch.Sets.GroupBy(s => (s.TableId, s.Row.SheetRow, s.Row.Key.ToUpperInvariant())))
            {
                CellSet set = cells.First();
                if (IsOneUnkeyedRow(set.TableId))
                    return new UndoAnswer(step.Number, CellState.Written, words, TableEntities.Column(set.TableId, set.Header),
                        previous: step.Before.Tables[set.TableId].Rows.FirstOrDefault()?[set.Header]);
                // The batch addresses the row before its deletes.
                var at = new RowRef(set.Row.Key, set.Row.SheetRow - batch.Deletes.Count(d => d.TableId == set.TableId && d.Row.SheetRow < set.Row.SheetRow));
                RowSnapshot row = RowNow(step, set.TableId, at, cells.ToDictionary(s => TableHeaders.Normalize(s.Header), s => s.Value, TableHeaders.Comparer));
                if (row != null)
                    return new UndoAnswer(step.Number, CellState.Written, words, TableEntities.Cell(set.TableId, row.Key, set.Header), new RowRef(row.Key, row.SheetRow));
            }

            RowDelete deleted = batch.Deletes.FirstOrDefault(d => ticket.OutcomeOf(d) == PartOutcome.Written);
            if (deleted != null && step.Before.Tables.TryGetValue(deleted.TableId, out TableSnapshot before))
            {
                RowSnapshot removed = TableRows.Find(before, deleted.Row);
                return new UndoAnswer(step.Number, CellState.Written, words, TableEntities.Table(deleted.TableId), removed: removed);
            }

            // Where no row can be named for certain, the table is. Only a step that changes no table has no place.
            string tableId = WrittenTables(ticket).FirstOrDefault();
            return new UndoAnswer(step.Number, CellState.Written, words, tableId == null ? (EntityRef?)null : TableEntities.Table(tableId));
        }

        // A one-row settings table has an empty key without a missing-key finding.
        private bool IsOneUnkeyedRow(string tableId) => _edits.Current.Tables.TryGetValue(tableId, out TableSnapshot table) &&
            table.Rows.Count == 1 && table.Rows[0].Key.Length == 0 && !table.Problems.Any(p => p.Kind == TableProblemKind.MissingKey);

        /// <summary>
        /// The row a step wrote, as the table shows it now; null where it cannot be told for certain. It has the row's key, or the
        /// one the window gave it since, and holds the values written. Rows move by a sort, so the sheet
        /// row tells rows that share a key apart only in an answer given at once.
        /// </summary>
        private RowSnapshot RowNow(Step step, string tableId, RowRef at, IReadOnlyDictionary<string, CellValue> values)
        {
            if (!_edits.Current.Tables.TryGetValue(tableId, out TableSnapshot now)) return null;
            List<KeyChange> renames = step.Renames.Where(r => r.TableId == tableId).ToList();
            var keys = new HashSet<string>(TableReading.KeyComparer) { at.Key };
            foreach (KeyChange rename in renames)
                if (keys.Contains(rename.OldKey)) keys.Add(rename.NewKey);
            List<RowSnapshot> holding = now.Rows.Where(r => keys.Contains(r.Key) && values.All(v => Holds(r, v.Key, v.Value))).ToList();

            int had = step.Before.Tables.TryGetValue(tableId, out TableSnapshot before) ? before.Rows.Count(r => keys.Contains(r.Key)) : 0;
            if (at.Key.Length > 0 && had < 2) return holding.Count == 1 ? holding[0] : null;
            if (step.Unread) return null;
            // A key another row has too is this row's where it had it before, or where the window wrote it on this very sheet row.
            return holding.FirstOrDefault(r => r.SheetRow == at.SheetRow && (TableReading.KeyComparer.Equals(r.Key, at.Key) || renames.Any(n => n.SheetRow == at.SheetRow)));
        }

        private static bool Holds(RowSnapshot row, string header, CellValue value)
        {
            try
            {
                return row[header] == value || row[header].IsBlank && value.IsBlank;
            }
            catch (KeyNotFoundException)
            {
                // A user's own column the user took out since.
                return false;
            }
        }

        /// <summary>An undo or redo from the call until its last answer.</summary>
        private sealed class Step
        {
            public Step(int? number, WorkbookSnapshot before)
            {
                Number = number;
                Before = before;
            }

            public int? Number { get; }

            /// <summary>The tables as the window showed them when the step was asked for.</summary>
            public WorkbookSnapshot Before { get; }

            public EditTicket Ticket { get; set; }

            /// <summary>Whether it was told as written while a table it wrote was not read back, so that other changes can have come between.</summary>
            public bool Unread { get; set; }

            /// <summary>The keys the window wrote since, oldest first.</summary>
            public List<KeyChange> Renames { get; } = new List<KeyChange>();
        }
    }
}
