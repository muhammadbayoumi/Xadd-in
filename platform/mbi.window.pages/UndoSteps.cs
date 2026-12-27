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
        private readonly EditService _edits;
        private readonly EditNumbers _numbers;
        private readonly Func<string> _readOnlyReason;
        private readonly Func<bool> _hasLater;
        private readonly List<(EditTicket Ticket, int? Number)> _unread = new List<(EditTicket, int?)>();
        private EditBatch _waiting;
        private int? _waitingNumber;

        /// <summary>Connect a window. A window without page numbers or project-specific words passes null for them.</summary>
        public UndoSteps(EditService edits, EditNumbers numbers, Func<string> readOnlyReason, Func<bool> hasLater)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _numbers = numbers;
            _readOnlyReason = readOnlyReason;
            _hasLater = hasLater;
            edits.PendingEnded += PendingEnded;
        }

        /// <summary>Reports the result, again when a wait ends or the written table is read.</summary>
        public event EventHandler<UndoAnswer> Answered;

        /// <summary>Take back the last change.</summary>
        public void Undo(int? number = null) => Apply(number, true);

        /// <summary>Bring back the last change taken back.</summary>
        public void Redo(int? number = null) => Apply(number, false);

        /// <summary>Stop reporting results for this window.</summary>
        public void Dispose()
        {
            _edits.PendingEnded -= PendingEnded;
            _edits.ModelChanged -= Read;
            _unread.Clear();
            _waiting = null;
        }

        private void Tell(UndoAnswer answer) => Answered?.Invoke(this, answer);

        private void Apply(int? number, bool undo)
        {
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
            EditTicket ticket;
            try
            {
                ticket = undo ? _edits.Undo() : _edits.Redo();
            }
            catch
            {
                Tell(new UndoAnswer(number, CellState.Refused, "The change could not be saved."));
                throw;
            }
            Answer(ticket, number);
        }

        private void PendingEnded(object sender, EditTicket ticket)
        {
            if (ticket.Batch != _waiting) return;
            _waiting = null;
            Answer(ticket, _waitingNumber);
        }

        private void Answer(EditTicket ticket, int? number)
        {
            if (ticket.Status == EditStatus.Waiting)
            {
                // The service refuses any other undo or redo until this batch ends.
                _waiting = ticket.Batch;
                _waitingNumber = number;
                Tell(new UndoAnswer(number, CellState.Waiting));
            }
            else if (ticket.Status == EditStatus.Refused)
            {
                string words = ticket.Detail;
                if (ticket.Refusal == EditRefusal.ReadOnly && _readOnlyReason != null)
                {
                    string reason = _readOnlyReason();
                    words = string.IsNullOrWhiteSpace(reason) ? "The project is read-only, so the window only shows it." : reason;
                }
                if (ticket.PartlyWritten) words += " Part of it was changed, and earlier changes can no longer be undone.";
                Tell(new UndoAnswer(number, CellState.Refused, words));
            }
            else if (Unread(ticket))
            {
                // Subscribe after the open sessions so their cell answers precede the place.
                if (_unread.Count == 0) _edits.ModelChanged += Read;
                _unread.Add((ticket, number));
                Tell(new UndoAnswer(number, CellState.Written, "The change is saved. The table shows it once Excel is free."));
            }
            else Tell(Written(ticket, number));
        }

        private bool Unread(EditTicket ticket) =>
            ticket.Batch.Sets.Any(s => ticket.OutcomeOf(s) == PartOutcome.Written && _edits.IsUnread(s.TableId)) ||
            ticket.Batch.Inserts.Any(i => _edits.IsUnread(i.TableId)) ||
            ticket.Batch.Deletes.Any(d => _edits.IsUnread(d.TableId));

        private void Read(object sender, ModelChange change)
        {
            if (!change.IsLast) return;
            foreach (var step in _unread.Where(s => !Unread(s.Ticket)).ToList())
            {
                _unread.Remove(step);
                Tell(Written(step.Ticket, step.Number));
            }
            if (_unread.Count == 0) _edits.ModelChanged -= Read;
        }

        private UndoAnswer Written(EditTicket ticket, int? number)
        {
            string words = ticket.Notice == EditNotice.RowsBackWithoutFormulas
                ? "The deleted rows are back with their values, but without their formulas." : null;
            EditBatch batch = ticket.Batch;
            if (ticket.Inserted.Count > 0)
            {
                RowRef row = ticket.Inserted[0];
                return new UndoAnswer(number, CellState.Written, words, TableEntities.Row(batch.Inserts[0].TableId, row.Key), row);
            }

            CellSet set = batch.Sets.FirstOrDefault(s => ticket.OutcomeOf(s) == PartOutcome.Written);
            if (set != null && _edits.Current.Tables.TryGetValue(set.TableId, out TableSnapshot table))
            {
                // The batch addresses the row before its deletes. Read the key after both the moves and any rename.
                int sheetRow = set.Row.SheetRow - batch.Deletes.Count(d => d.TableId == set.TableId &&
                    d.Row.SheetRow < set.Row.SheetRow && ticket.OutcomeOf(d) == PartOutcome.Written);
                RowSnapshot current = table.Rows.FirstOrDefault(r => r.SheetRow == sheetRow);
                if (current != null)
                {
                    // A one-row settings table has an empty key without a missing-key finding.
                    if (current.Key.Length == 0 && table.Rows.Count == 1 && !table.Problems.Any(p => p.Kind == TableProblemKind.MissingKey))
                        return new UndoAnswer(number, CellState.Written, words, TableEntities.Column(set.TableId, set.Header));
                    return new UndoAnswer(number, CellState.Written, words, TableEntities.Cell(set.TableId, current.Key, set.Header),
                                          new RowRef(current.Key, current.SheetRow));
                }
            }
            RowDelete removed = batch.Deletes.FirstOrDefault(d => ticket.OutcomeOf(d) == PartOutcome.Written);
            return new UndoAnswer(number, CellState.Written, words, removed == null ? (EntityRef?)null : TableEntities.Table(removed.TableId));
        }
    }
}
