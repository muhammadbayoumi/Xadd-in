using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>A cell that a step sets, with the value it held before.</summary>
    internal sealed class CellEdit
    {
        public CellEdit(TableEditorRow row, string header, CellValue before, CellValue after)
        {
            Row = row;
            Header = header;
            Before = before;
            After = after;
        }

        public TableEditorRow Row { get; }

        public string Header { get; }

        public CellValue Before { get; }

        public CellValue After { get; }

        /// <summary>The batch's set of the cell, once sent: what the ticket names the outcome of (<see cref="EditTicket.OutcomeOf(CellSet)"/>).</summary>
        public CellSet Part { get; set; }
    }

    /// <summary>One gesture of the user, which is one undo step: its batch, and the cells and rows of the table that the answer is about.</summary>
    internal sealed class TableStep
    {
        public TableStep(string description) => Batch = new EditBatch(description);

        public EditBatch Batch { get; }

        public readonly List<CellEdit> Cells = new List<CellEdit>();
        /// <summary>The added rows, the batch's inserts one for one and in order.</summary>
        public readonly List<TableEditorRow> Inserts = new List<TableEditorRow>();
        /// <summary>The deleted rows, the batch's deletes one for one and in order.</summary>
        public readonly List<TableEditorRow> Deletes = new List<TableEditorRow>();
    }

    /// <summary>What <see cref="TableSteps"/> tells the one that holds the table: today's window, or the web window's session.</summary>
    internal interface ITableStepsOwner
    {
        /// <summary>The cell waits for the project's store.</summary>
        void CellWaits(TableEditorRow row, string header);

        /// <summary>The cell waits no more: it is written, or nothing holds it.</summary>
        void CellEnded(TableEditorRow row, string header);

        /// <summary>The cell was refused: what the project holds in it, and why.</summary>
        void CellRefused(TableEditorRow row, string header, CellValue held, string words);

        /// <summary>The step was refused, told before its cells.</summary>
        void StepRefused(EditTicket ticket);

        /// <summary>The step's cells are told; its rows are the owner's to answer. <paramref name="words"/> is null where the step was not refused.</summary>
        void StepAnswered(EditTicket ticket, TableStep step, string words);

        /// <summary>The store threw and the step is dropped, told before its cells; the exception goes on after them.</summary>
        void StepDropped(TableStep step);
    }

    /// <summary>
    /// Sends one table's steps to its <see cref="EditService"/>, and finds the cells that each answer is about (#2100). Today's
    /// window and the web window's session send by the same code. The caller calls it on the service's thread.
    /// </summary>
    internal sealed class TableSteps : IDisposable
    {
        private readonly EditService _edits;
        private readonly string _tableId;
        private readonly ITableStepsOwner _owner;
        // A page's own words for a refusal; null for the service's.
        private readonly Func<EditTicket, TableSnapshot, string> _refusalWords;
        // The batches the store has not taken yet.
        private readonly Dictionary<EditBatch, TableStep> _waiting = new Dictionary<EditBatch, TableStep>();
        // The step being submitted: the service may end older batches' tickets before it answers this one.
        private TableStep _sending;

        public TableSteps(EditService edits, string tableId, ITableStepsOwner owner, Func<EditTicket, TableSnapshot, string> refusalWords)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _tableId = tableId ?? throw new ArgumentNullException(nameof(tableId));
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
            _refusalWords = refusalWords;
            _edits.PendingEnded += OnPendingEnded;
        }

        /// <summary>Nothing more is told.</summary>
        public void Dispose() => _edits.PendingEnded -= OnPendingEnded;

        public static RowRef RefOf(TableEditorRow row) => new RowRef(row.Key, row.SheetRow);

        /// <summary>A cell's <c>Set</c> on its row as the table knows it now, kept with the batch's set of it to read its outcome by (#1310).</summary>
        public void Set(TableStep step, CellEdit cell)
        {
            cell.Part = step.Batch.SetCell(_tableId, RefOf(cell.Row), cell.Header, cell.After);
            step.Cells.Add(cell);
        }

        /// <summary>Sends the step and tells its answer. A step that changes nothing is not sent. What the store throws goes on.</summary>
        public void Send(TableStep step)
        {
            if (step.Batch.IsEmpty) return;
            EditTicket ticket;
            _sending = step;
            try
            {
                ticket = _edits.Submit(step.Batch);
            }
            catch
            {
                // A cell it took over from an older step waits no more, unless a step the service holds sets it (#1310).
                _owner.StepDropped(step);
                ILookup<TableEditorRow, string> takenOver = TakenOver();
                foreach (CellEdit cell in step.Cells)
                {
                    if (!takenOver[cell.Row].Contains(cell.Header, TableHeaders.Comparer)) _owner.CellEnded(cell.Row, cell.Header);
                }
                throw;
            }
            finally
            {
                _sending = null;
            }
            if (ticket.Status != EditStatus.Waiting)
            {
                Answer(ticket, step);
                return;
            }
            _waiting[ticket.Batch] = step;
            foreach (CellEdit cell in step.Cells) _owner.CellWaits(cell.Row, cell.Header);
            _owner.StepAnswered(ticket, step, null);
        }

        private void OnPendingEnded(object sender, EditTicket ticket)
        {
            TableStep step;
            if (!_waiting.TryGetValue(ticket.Batch, out step)) return;
            _waiting.Remove(ticket.Batch);
            Answer(ticket, step);
        }

        /// <summary>
        /// Tells the ticket part by part (<see cref="EditTicket.OutcomeOf(CellSet)"/>, #1310): what was written ends, also in a step
        /// refused after it; what was refused goes back with its words; a cell that a newer step set again is left to that step's
        /// answer while the service holds it (<see cref="TakenOver"/>), and else waits no more.
        /// </summary>
        private void Answer(EditTicket ticket, TableStep step)
        {
            string words = null;
            if (ticket.Status != EditStatus.Written)
            {
                words = WordsOf(ticket);
                _owner.StepRefused(ticket);
            }
            ILookup<TableEditorRow, string> takenOver = null;
            foreach (CellEdit cell in step.Cells)
            {
                PartOutcome outcome = ticket.OutcomeOf(cell.Part);
                if (outcome == PartOutcome.Written) _owner.CellEnded(cell.Row, cell.Header);
                else if (outcome != PartOutcome.Replaced) _owner.CellRefused(cell.Row, cell.Header, HeldValue(cell), words);
                else
                {
                    takenOver = takenOver ?? TakenOver();
                    if (!takenOver[cell.Row].Contains(cell.Header, TableHeaders.Comparer)) _owner.CellEnded(cell.Row, cell.Header);
                }
            }
            _owner.StepAnswered(ticket, step, words);
        }

        /// <summary>Whether a step that the service still holds sets the cell.</summary>
        public bool Holds(TableEditorRow row, string header) => TakenOver()[row].Contains(header, TableHeaders.Comparer);

        /// <summary>
        /// The cells, by row, that a step the service still holds sets: a waiting one, or the one being submitted, answered after
        /// the tickets the service ends meanwhile. A step the service dropped holds none: the store threw on it, or a newer step
        /// took all its cells (#1443). So a cell taken over from an older step waits only while one holds it.
        /// </summary>
        private ILookup<TableEditorRow, string> TakenOver()
        {
            var held = new HashSet<EditBatch>(_edits.Pending.Select(pending => pending.Batch));
            return _waiting.Values.Append(_sending).Where(step => step != null && held.Contains(step.Batch))
                           .SelectMany(step => step.Cells).ToLookup(cell => cell.Row, cell => cell.Header);
        }

        /// <summary>The words for a refusal: the page's, else the service's detail, else its first problem's.</summary>
        private string WordsOf(EditTicket ticket)
        {
            TableSnapshot table;
            string own = _refusalWords != null && _edits.Current.Tables.TryGetValue(_tableId, out table) ? _refusalWords(ticket, table) : null;
            if (!string.IsNullOrWhiteSpace(own)) return own;
            if (!string.IsNullOrWhiteSpace(ticket.Detail)) return ticket.Detail;
            TableProblem problem = ticket.Problems.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Message));
            return problem != null ? problem.Message : "The change was not saved.";
        }

        /// <summary>What the project holds in a refused cell, as the service read it after the refusal; the value before the edit when the row is gone.</summary>
        private CellValue HeldValue(CellEdit cell)
        {
            TableSnapshot table;
            if (!_edits.Current.Tables.TryGetValue(_tableId, out table)) return cell.Before;
            RowSnapshot row = table.Rows.FirstOrDefault(r => r.SheetRow == cell.Row.SheetRow && TableReading.KeyComparer.Equals(r.Key, cell.Row.Key))
                              ?? (cell.Row.Key.Length > 0 ? table.Rows.FirstOrDefault(r => TableReading.KeyComparer.Equals(r.Key, cell.Row.Key)) : null);
            return row != null ? row[cell.Header] : cell.Before;
        }
    }
}
