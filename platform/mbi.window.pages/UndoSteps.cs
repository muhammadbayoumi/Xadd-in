using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;

namespace mbi.window.pages
{
    /// <summary>The result of one window undo or redo. Each open session reports its own changed cells.</summary>
    public sealed class UndoAnswer
    {
        internal UndoAnswer(int? number, CellState? became, string words = null, EntityRef? place = null, RowRef row = null)
        {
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

        /// <summary>The precise row of a row or cell, including when several rows have no name.</summary>
        public RowRef Row { get; }
    }

    /// <summary>One window's access to the project's undo and redo lists, across all tables.</summary>
    public sealed class UndoSteps : IDisposable
    {
        private const string NotSaved = "The change could not be saved.";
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
        /// <param name="later">Posts work on the service thread after the current call, as for <see cref="TableSession"/>: the end of a
        /// wait and a late read are then told after every open table has told its cells and rows. Null tells them at once.</param>
        public UndoSteps(EditService edits, EditNumbers numbers, Func<string> readOnlyReason, Func<bool> hasLater, Action<Action> later = null)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _numbers = numbers;
            _readOnlyReason = readOnlyReason;
            _hasLater = hasLater;
            _later = later ?? (tell => tell());
            edits.PendingEnded += PendingEnded;
            edits.ModelChanged += KeepRenames;
        }

        /// <summary>Reports the result, again when a wait ends or the written table is read.</summary>
        public event EventHandler<UndoAnswer> Answered;

        /// <summary>Take back the last change.</summary>
        public void Undo(int? number = null) => Apply(number, true);

        /// <summary>Bring back the last change taken back.</summary>
        public void Redo(int? number = null) => Apply(number, false);

        /// <summary>Stop reporting results for this window. An undo or redo asked for afterwards does nothing.</summary>
        public void Dispose()
        {
            _disposed = true;
            _edits.PendingEnded -= PendingEnded;
            _edits.ModelChanged -= KeepRenames;
            _edits.ModelChanged -= Read;
            _open.Clear();
        }

        private void Tell(UndoAnswer answer) => Answered?.Invoke(this, answer);

        private void Apply(int? number, bool undo)
        {
            // A key can already be on its way when the window closes.
            if (_disposed) return;
            if (number.HasValue) _numbers?.Receive(number.Value);
            if (!(undo ? _edits.CanUndo : _edits.CanRedo))
            {
                Tell(new UndoAnswer(number, null));
                return;
            }
            if (_hasLater?.Invoke() == true)
            {
                Tell(new UndoAnswer(number, CellState.Refused, "An edit is still waiting for Excel; " +
                    (undo ? "undo" : "redo") + " waits until it is written or discarded."));
                return;
            }
            var step = new Step(number, _edits.Current);
            _open.Add(step);
            try
            {
                step.Ended(undo ? _edits.Undo() : _edits.Redo(), _edits.Current);
            }
            catch
            {
                _open.Remove(step);
                // The service keeps the step where nothing was written, and clears both lists where a part was.
                bool part = !_edits.CanUndo && !_edits.CanRedo;
                Tell(new UndoAnswer(number, CellState.Refused, part ? NotSaved + PartWritten : NotSaved));
                throw;
            }
            Answer(step);
        }

        private void PendingEnded(object sender, EditTicket ticket)
        {
            Step step = _open.FirstOrDefault(s => s.Ticket?.Batch == ticket.Batch);
            if (step == null) return;
            step.Ended(ticket, _edits.Current);
            _later(() => Answer(step));
        }

        private void Answer(Step step)
        {
            if (_disposed) return;
            EditTicket ticket = step.Ticket;
            if (ticket.Status == EditStatus.Waiting)
            {
                Tell(new UndoAnswer(step.Number, CellState.Waiting));
                return;
            }
            if (ticket.Status == EditStatus.Written && Unread(ticket))
            {
                step.Unread = true;
                // Subscribe after the open sessions so their cell answers precede the place.
                _edits.ModelChanged -= Read;
                _edits.ModelChanged += Read;
                Tell(new UndoAnswer(step.Number, CellState.Written, "The change is saved. The table shows it once Excel is free."));
                return;
            }
            _open.Remove(step);
            if (ticket.Status == EditStatus.Written)
            {
                Tell(Written(step));
                return;
            }
            string words = ticket.Detail;
            if (ticket.Refusal == EditRefusal.ReadOnly && _readOnlyReason != null)
            {
                string reason = _readOnlyReason();
                words = string.IsNullOrWhiteSpace(reason) ? "The project is read-only, so the window only shows it." : reason;
            }
            // The detail of a failed store is written for the log.
            else if (ticket.Refusal == EditRefusal.Failed) words = NotSaved;
            if (ticket.PartlyWritten) words += PartWritten;
            Tell(new UndoAnswer(step.Number, CellState.Refused, words));
        }

        private bool Unread(EditTicket ticket) =>
            ticket.Batch.Sets.Any(s => ticket.OutcomeOf(s) == PartOutcome.Written && _edits.IsUnread(s.TableId)) ||
            ticket.Batch.Inserts.Any(i => _edits.IsUnread(i.TableId)) ||
            ticket.Batch.Deletes.Any(d => _edits.IsUnread(d.TableId));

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
                RowSnapshot row = InsertedNow(step, batch.Inserts[i], ticket.Inserted[i]);
                if (row != null)
                    return new UndoAnswer(step.Number, CellState.Written, words, TableEntities.Row(batch.Inserts[i].TableId, row.Key), new RowRef(row.Key, row.SheetRow));
            }

            List<CellSet> sets = batch.Sets.Where(s => ticket.OutcomeOf(s) == PartOutcome.Written).ToList();
            foreach (var cells in sets.GroupBy(s => (s.TableId, s.Row.SheetRow, s.Row.Key.ToUpperInvariant())))
            {
                CellSet set = cells.First();
                // The batch addresses the row before its deletes.
                int sheetRow = set.Row.SheetRow - batch.Deletes.Count(d => d.TableId == set.TableId && d.Row.SheetRow < set.Row.SheetRow);
                RowSnapshot row = RowNow(step, set.TableId, set.Row, sheetRow, cells.ToDictionary(s => TableHeaders.Normalize(s.Header), s => s.Value, TableHeaders.Comparer), false);
                if (row == null) continue;
                // A one-row settings table has an empty key without a missing-key finding.
                TableSnapshot table = _edits.Current.Tables[set.TableId];
                if (row.Key.Length == 0 && table.Rows.Count == 1 && !table.Problems.Any(p => p.Kind == TableProblemKind.MissingKey))
                    return new UndoAnswer(step.Number, CellState.Written, words, TableEntities.Column(set.TableId, set.Header));
                return new UndoAnswer(step.Number, CellState.Written, words, TableEntities.Cell(set.TableId, row.Key, set.Header), new RowRef(row.Key, row.SheetRow));
            }

            // Where no row can be named for certain, the table is. Only a step whose every part was replaced has no place.
            string tableId = sets.FirstOrDefault()?.TableId ?? batch.Inserts.FirstOrDefault()?.TableId ?? batch.Deletes.FirstOrDefault()?.TableId;
            return new UndoAnswer(step.Number, CellState.Written, words, tableId == null ? (EntityRef?)null : TableEntities.Table(tableId));
        }

        /// <summary>A row the step brought in, as the table shows it now; null where it shows none for certain.</summary>
        private RowSnapshot InsertedNow(Step step, RowInsert insert, RowRef at)
        {
            // The ticket names the row in the tables as they were when it was given. While those stand, it is exact.
            if (_edits.Current.Tables.TryGetValue(insert.TableId, out TableSnapshot now) &&
                step.After.Tables.TryGetValue(insert.TableId, out TableSnapshot then) && now == then)
                return now.Rows.FirstOrDefault(r => r.SheetRow == at.SheetRow);
            return RowNow(step, insert.TableId, at, at.SheetRow, insert.Values, true);
        }

        /// <summary>
        /// The row a step wrote, as the table shows it now; null where it cannot be told for certain. Rows move by a sort, or by
        /// a step that waited behind this one, so the sheet row alone can name another row. A key that no other row had, a blank one
        /// too, finds its row anywhere. Rows that share a blank or repeated key are told apart by their place and their other values, and only
        /// while the table has the rows this step left: otherwise the row itself can be the one that is gone.
        /// </summary>
        private RowSnapshot RowNow(Step step, string tableId, RowRef from, int sheetRow, IReadOnlyDictionary<string, CellValue> values, bool inserted)
        {
            if (!_edits.Current.Tables.TryGetValue(tableId, out TableSnapshot now)) return null;
            var keys = new HashSet<string>(TableReading.KeyComparer) { from.Key };
            foreach (KeyChange rename in step.Renames.Where(r => r.TableId == tableId))
                if (keys.Contains(rename.OldKey)) keys.Add(rename.NewKey);
            List<RowSnapshot> named = now.Rows.Where(r => keys.Contains(r.Key)).ToList();
            List<RowSnapshot> holding = named.Where(r => values.All(v => Holds(r, v.Key, v.Value))).ToList();

            step.Before.Tables.TryGetValue(tableId, out TableSnapshot before);
            List<RowSnapshot> had = before == null ? new List<RowSnapshot>() : before.Rows.Where(r => keys.Contains(r.Key)).ToList();
            RowSnapshot was = null;
            if (!inserted)
            {
                List<RowSnapshot> same = had.Where(r => TableReading.KeyComparer.Equals(r.Key, from.Key)).ToList();
                was = same.FirstOrDefault(r => r.SheetRow == from.SheetRow) ?? (from.Key.Length > 0 && same.Count == 1 ? same[0] : null);
            }
            if (had.All(r => r == was))
            {
                // A calculated column of a row that came back can differ from what was put in it; its own key is enough.
                List<RowSnapshot> found = inserted ? named : holding;
                if (found.Count < 2) return found.FirstOrDefault();
            }

            EditBatch batch = step.Ticket.Batch;
            if (before == null || now.BodyRowCount != before.BodyRowCount + batch.Inserts.Count(i => i.TableId == tableId) -
                                                      batch.Deletes.Count(d => d.TableId == tableId)) return null;
            RowSnapshot here = holding.FirstOrDefault(r => r.SheetRow == sheetRow);
            if (here != null && (was == null || SameElsewhere(now.Headers, was, here, values))) return here;
            return holding.Count == 1 ? holding[0] : null;
        }

        private static bool Holds(RowSnapshot row, string header, CellValue value)
        {
            try
            {
                return Same(row[header], value);
            }
            catch (KeyNotFoundException)
            {
                // A user's own column the user took out since.
                return false;
            }
        }

        private static bool Same(CellValue a, CellValue b) => a == b || a.IsBlank && b.IsBlank;

        /// <summary>Whether two rows hold the same in every column the step did not write.</summary>
        private static bool SameElsewhere(IReadOnlyList<string> headers, RowSnapshot was, RowSnapshot row, IReadOnlyDictionary<string, CellValue> written) =>
            Enumerable.Range(0, headers.Count).All(i => written.ContainsKey(headers[i]) || Same(was.At(i), row.At(i)));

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

            /// <summary>The tables when <see cref="Ticket"/> was given.</summary>
            public WorkbookSnapshot After { get; private set; }

            public EditTicket Ticket { get; private set; }

            /// <summary>Whether it was told as written while a table it wrote was not read back.</summary>
            public bool Unread { get; set; }

            /// <summary>The keys the window wrote since, oldest first.</summary>
            public List<KeyChange> Renames { get; } = new List<KeyChange>();

            public void Ended(EditTicket ticket, WorkbookSnapshot after)
            {
                Ticket = ticket;
                After = after;
            }
        }
    }
}
