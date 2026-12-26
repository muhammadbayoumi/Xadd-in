using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>
    /// One table that a window shows (#2101). The window gives it what the user typed, with the edit's number; it writes that as one
    /// step of the <see cref="EditService"/>, and tells every cell that changed (<see cref="Answered"/>). It needs no control.
    /// Every member is called on the service's thread.
    /// </summary>
    public sealed class TableSession : ITableStepsOwner, IDisposable
    {
        private const string RowGone = "This row was deleted, so the value was not saved.";
        private const string NothingTyped = "This column is worked out, so nothing can be typed in it.";
        private const string NotSaved = "The change could not be saved.";

        /// <summary>One typed value on its way to the project, and the numbers of the edits that sent it: a value typed again waits with it.</summary>
        private sealed class Edit
        {
            public readonly List<int> Numbers = new List<int>();
            public Line Line;
            public string Header, Text;
            public EditBatch Batch;
            public CellValue Value;
        }

        /// <summary>
        /// A cell that was typed in: the project's value, the edits that have not ended, oldest first, and the text that was
        /// refused, which is never a value of the row.
        /// </summary>
        private sealed class Typing
        {
            public CellValue Project;
            public readonly List<Edit> Open = new List<Edit>();
            // The cell is its newest edit's: an older one that ends late changes only the value beside it.
            public int Newest;
            public string Refused, Reason;

            /// <summary>What the cell holds under a refused text: the value that waits, else the project's.</summary>
            public CellValue Value => Open.Count > 0 ? Open[Open.Count - 1].Value : Project;
        }

        /// <summary>A row and its id.</summary>
        private sealed class Line
        {
            public Line(int id, TableEditorRow row)
            {
                Id = id;
                Row = row;
            }

            public int Id { get; }

            public TableEditorRow Row { get; }

            public readonly Dictionary<string, Typing> Typed = new Dictionary<string, Typing>(TableHeaders.Comparer);
        }

        private readonly EditService _edits;
        private readonly EditNumbers _numbers;
        private readonly TableCells _cells;
        private readonly TableSteps _steps;
        // The edit that each step carries, until its last answer.
        private readonly Dictionary<TableStep, Edit> _sent = new Dictionary<TableStep, Edit>();
        private List<Line> _lines = new List<Line>();
        private int _bodyRows, _lastId;
        // What the window was told last, by row.
        private Dictionary<int, ShownCell[]> _told = new Dictionary<int, ShownCell[]>();
        private int[] _toldOrder = new int[0];
        // While an edit is being sent, what a read brings goes into the edit's answer.
        private bool _sending;
        // Whether one of the changes the service is telling now was in this table, and whether the window's own write was.
        private bool _touched, _wrote;

        /// <summary>Opens a table as the service holds it now.</summary>
        /// <param name="edits">The project's edits.</param>
        /// <param name="part">What the product gives of the table.</param>
        /// <param name="numbers">The window's edit numbers, one for all its tables.</param>
        /// <param name="separators">The user's separators.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public TableSession(EditService edits, TablePart part, EditNumbers numbers, NumberFormatInfo separators)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            Part = part ?? throw new ArgumentNullException(nameof(part));
            _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
            _cells = new TableCells(part, separators);
            Headers = HeadersOf(part);
            Read();
            Changes(out _);
            _edits.ModelChanged += OnModelChanged;
            _steps = new TableSteps(edits, part.Schema.TableId, this, part.RefusalWords);
        }

        /// <summary>
        /// What the window has to show anew: the answer to an edit, or a change that none of its edits made. It is raised inside the
        /// service's own events. The handler may read the session's rows, cells and part, and calls nothing of the session or of the
        /// service that changes something.
        /// </summary>
        public event EventHandler<TableAnswer> Answered;

        /// <summary>What the product gives of the table.</summary>
        public TablePart Part { get; }

        /// <summary>The columns' headers in the order they are shown: the table's, and each worked-out one after the column it follows.</summary>
        public IReadOnlyList<string> Headers { get; }

        /// <summary>The ids of the rows that are shown, in their order. An id is never used again while the table is open.</summary>
        public IReadOnlyList<int> Rows => _toldOrder;

        /// <summary>The highest edit number the window's tables received, answered or not.</summary>
        public int HighestEdit => _numbers.Highest;

        /// <summary>A row's cells, in the order of <see cref="Headers"/>; none for a row that is gone.</summary>
        public IReadOnlyList<ShownCell> CellsOf(int row) => _told.TryGetValue(row, out ShownCell[] cells) ? cells : new ShownCell[0];

        /// <summary>Nothing more is told. An edit that waits is still written.</summary>
        public void Dispose()
        {
            _edits.ModelChanged -= OnModelChanged;
            _steps.Dispose();
        }

        /// <summary>
        /// Takes the text the user typed in a cell. Its answer is told before this returns; one that waits is told again when it has
        /// ended. What the store throws goes on, after the edit was answered as refused.
        /// </summary>
        /// <param name="number">The edit's number, above every one before it.</param>
        /// <param name="row">The row's id.</param>
        /// <param name="header">The column's header.</param>
        /// <param name="text">The text.</param>
        /// <exception cref="ArgumentNullException"><paramref name="header"/> or <paramref name="text"/> is null.</exception>
        /// <exception cref="ArgumentException">The table shows no such column.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The number is not above the highest one. Nothing is written.</exception>
        public void Type(int number, int row, string header, string text)
        {
            if (header == null) throw new ArgumentNullException(nameof(header));
            if (text == null) throw new ArgumentNullException(nameof(text));
            string column = Headers.FirstOrDefault(h => TableHeaders.Comparer.Equals(h, TableHeaders.Normalize(header))) ?? throw new ArgumentException("The table shows no column '" + header + "'.", nameof(header));
            _numbers.Receive(number);
            Line line = _lines.FirstOrDefault(l => l.Id == row);
            if (line == null || _cells.WorkedOut(column))
            {
                Tell(number, CellState.Refused, line == null ? RowGone : NothingTyped, line, column);
                return;
            }

            if (!line.Typed.TryGetValue(column, out Typing cell)) line.Typed.Add(column, cell = new Typing { Project = line.Row[column] });
            CellValue held = cell.Value, value = _cells.Typed(text, column, held);
            // The cell is this edit's from here on, and what was refused before goes.
            cell.Newest = number;
            cell.Refused = cell.Reason = null;
            if (value == held)
            {
                // Nothing to write. The value can be one that still waits: then this edit waits with it, and its spelling counts.
                Edit waiting = cell.Open.LastOrDefault();
                waiting?.Numbers.Add(number);
                if (waiting != null) waiting.Text = text;
                Tell(number, waiting == null ? CellState.Written : CellState.Waiting, null, line, column);
                return;
            }

            var edit = new Edit { Line = line, Header = column, Text = text, Value = value };
            edit.Numbers.Add(number);
            // From here on no read takes the value (#1441): the cell has an edit that has not ended.
            cell.Open.Add(edit);
            var step = new TableStep("Edit " + column);
            edit.Batch = step.Batch;
            _sent.Add(step, edit);
            _sending = true;
            try
            {
                _steps.Set(step, new CellEdit(line.Row, column, held, value));
                line.Row.Set(column, value);
                _steps.Send(step);
            }
            finally
            {
                _sending = false;
            }
        }

        // ---- What becomes of an edit ----

        // Told part by part, before the step's own answer, which holds all that one cell needs.
        void ITableStepsOwner.CellWaits(TableEditorRow row, string header) { }

        void ITableStepsOwner.CellEnded(TableEditorRow row, string header) { }

        void ITableStepsOwner.CellRefused(TableEditorRow row, string header, CellValue held, string words) { }

        void ITableStepsOwner.StepRefused(EditTicket ticket) { }

        void ITableStepsOwner.StepAnswered(EditTicket ticket, TableStep step, string words)
        {
            Edit edit = _sent[step];
            if (ticket.Status == EditStatus.Waiting)
            {
                foreach (int number in edit.Numbers) Tell(number, CellState.Waiting, null, edit.Line, edit.Header);
                return;
            }
            // The service's own words for a store that threw are for the log.
            if (words != null && ticket.Refusal == EditRefusal.Failed && words == ticket.Detail) words = NotSaved;
            End(step, words, ticket.OutcomeOf(step.Cells[0].Part) == PartOutcome.Written);
        }

        void ITableStepsOwner.StepDropped(TableStep step) => End(step, NotSaved, false);

        /// <summary>The last answer of a step's edits. <paramref name="words"/> is null where it was not refused.</summary>
        private void End(TableStep step, string words, bool written)
        {
            Edit edit = _sent[step];
            _sent.Remove(step);
            if (edit.Line.Typed.TryGetValue(edit.Header, out Typing cell))
            {
                cell.Open.Remove(edit);
                // What was read after the write is what the project holds. Where the table was not read back, it holds what was written.
                if (written && _edits.IsUnread(Part.Schema.TableId)) cell.Project = edit.Value;
                edit.Line.Row.Set(edit.Header, cell.Value);
            }
            Mark(edit, words);
            foreach (int number in edit.Numbers) Tell(number, words == null ? CellState.Written : CellState.Refused, words, edit.Line, edit.Header);
        }

        /// <summary>Marks the cell of an edit that was refused, where the cell is still that edit's.</summary>
        private static void Mark(Edit edit, string words)
        {
            if (words == null || !edit.Line.Typed.TryGetValue(edit.Header, out Typing cell) || !edit.Numbers.Contains(cell.Newest)) return;
            cell.Refused = edit.Text;
            cell.Reason = words;
        }

        // ---- What the window is told ----

        private void Tell(int number, CellState became, string reason, Line line, string header)
        {
            List<ShownCell> cells = Changes(out int[] order);
            // The edit's own cell always, changed or not: the page shows what was typed, and has to hear how it reads. There is none
            // where its row is gone.
            ShownCell own = line == null ? null : CellsOf(line.Id).FirstOrDefault(c => c.Header == header);
            if (own != null)
            {
                cells.Remove(own);
                cells.Insert(0, own);
            }
            Answered?.Invoke(this, TableAnswer.ToEdit(number, became, reason, cells, order));
        }

        /// <summary>The cells that are not as they were told last, and the rows' ids where that list changed, else null. They count as told from now on.</summary>
        private List<ShownCell> Changes(out int[] order)
        {
            var changed = new List<ShownCell>();
            var told = new Dictionary<int, ShownCell[]>(_lines.Count);
            List<TableEditorRow> rows = _lines.Select(line => line.Row).ToList();
            Dictionary<string, IReadOnlyList<CellValue>> worked = _cells.Derived.ToDictionary(d => d.Header, d => d.Values(rows), TableHeaders.Comparer);
            for (int i = 0; i < _lines.Count; i++)
            {
                Line line = _lines[i];
                _told.TryGetValue(line.Id, out ShownCell[] before);
                var now = new ShownCell[Headers.Count];
                for (int c = 0; c < now.Length; c++)
                {
                    now[c] = Shown(line, Headers[c], worked, i);
                    if (before != null && now[c].Equals(before[c])) now[c] = before[c];
                    else changed.Add(now[c]);
                }
                told.Add(line.Id, now);
            }
            _told = told;
            int[] ids = _lines.Select(line => line.Id).ToArray();
            order = ids.SequenceEqual(_toldOrder) ? null : ids;
            if (order != null) _toldOrder = ids;
            return changed;
        }

        private ShownCell Shown(Line line, string header, Dictionary<string, IReadOnlyList<CellValue>> worked, int at)
        {
            if (worked.TryGetValue(header, out IReadOnlyList<CellValue> values))
                return ShownCell.Of(_cells, line.Id, header, line.Row, values != null && at < values.Count ? values[at] : CellValue.Empty, CellState.Written);
            CellValue value = line.Row[header];
            if (!line.Typed.TryGetValue(header, out Typing cell)) return ShownCell.Of(_cells, line.Id, header, line.Row, value, CellState.Written);
            return cell.Refused != null
                ? ShownCell.Refused(_cells, line.Id, header, cell.Refused, cell.Reason, value)
                : ShownCell.Of(_cells, line.Id, header, line.Row, value, cell.Open.Count > 0 ? CellState.Waiting : CellState.Written);
        }

        // ---- What the project holds ----

        private void OnModelChanged(object sender, ModelChange change)
        {
            // The service holds the tables as they are after the last of its changes. So the rows are followed through all of them
            // before the table is taken: a name in it may be explained only by the last one.
            Rekey(change.Rekeyed);
            if (change.Tables.Contains(Part.Schema.TableId))
            {
                _touched = true;
                _wrote |= change.Origin == ChangeOrigin.Window;
            }
            if (!change.IsLast) return;
            // Only when this table was read: it can wait to be read back, and is shown as it was before the write until then.
            if (_touched) Read();
            _touched = _wrote = false;
            if (_sending) return;
            List<ShownCell> cells = Changes(out int[] order);
            if (cells.Count > 0 || order != null) Answered?.Invoke(this, TableAnswer.ToChange(cells, order));
        }

        /// <summary>Follows the rows whose key changed, as today's table does: a whole comparison is found before any of its keys moves.</summary>
        private void Rekey(IEnumerable<KeyChange> changes)
        {
            foreach (IGrouping<int, KeyChange> comparison in changes.Where(c => c.TableId == Part.Schema.TableId).GroupBy(c => c.Comparison))
            {
                foreach (var found in comparison.Select(change => new { Change = change, Row = RowOf(change) }).Where(f => f.Row != null).ToList())
                {
                    found.Row.Key = found.Change.NewKey ?? string.Empty;
                    found.Row.SheetRow = found.Change.SheetRow;
                }
            }
        }

        // Where rows share the old key, it is the one that waited for the new one, or the write says where it was; the rest is
        // TableRows.Match's. The row that waited comes first: a sort since has given it another place than the session knows.
        private TableEditorRow RowOf(KeyChange change)
        {
            if (string.IsNullOrEmpty(change.OldKey)) return null;
            List<TableEditorRow> named = _lines.Select(line => line.Row).Where(row => TableReading.KeyComparer.Equals(row.Key, change.OldKey)).ToList();
            if (named.Count < 2) return named.FirstOrDefault();
            if (!change.IsWritten) return null;
            List<TableEditorRow> waited = named.Where(row => TableReading.KeyComparer.Equals(TableReading.KeyOf(Part.Schema, row.Values), change.NewKey)).ToList();
            return waited.Count == 1 ? waited[0] : named.FirstOrDefault(row => row.SheetRow == change.SheetRow);
        }

        /// <summary>
        /// Takes the table as the service read it. A row the session holds goes on, with its id and what was typed in it; a cell whose
        /// edit has not ended keeps its value, and the project's stands beside it. A table that is gone has no rows.
        /// </summary>
        private void Read()
        {
            if (!_edits.Current.Tables.TryGetValue(Part.Schema.TableId, out TableSnapshot table))
            {
                _lines = new List<Line>();
                _bodyRows = 0;
                return;
            }
            Dictionary<TableEditorRow, Line> held = _lines.ToDictionary(line => line.Row);
            TableEditorRow[] same = TableRows.Match(Part.Schema, table, _bodyRows, held.Keys.ToList(), (row, header) => Waits(held[row], header));
            var lines = new List<Line>(table.Rows.Count);
            for (int i = 0; i < table.Rows.Count; i++)
            {
                RowSnapshot read = table.Rows[i];
                Line line = same[i] != null ? held[same[i]] : new Line(++_lastId, new TableEditorRow(read.Key ?? string.Empty, read.SheetRow, new Dictionary<string, CellValue>(TableHeaders.Comparer)));
                line.Row.Key = read.Key ?? string.Empty;
                line.Row.SheetRow = read.SheetRow;
                foreach (ColumnSpec column in Part.Schema.Columns)
                {
                    CellValue value = read[column.Header];
                    if (line.Typed.TryGetValue(column.Header, out Typing cell))
                    {
                        cell.Project = value;
                        value = cell.Value;
                    }
                    line.Row.Set(column.Header, value);
                }
                line.Row.ReadFrom(read, table.Headers);
                lines.Add(line);
            }
            _lines = lines;
            _bodyRows = table.BodyRowCount;
        }

        /// <summary>
        /// Whether the sheet does not hold a typed value yet, for telling rows apart by what they hold. An edit has not ended while
        /// the service tells of its write, though the sheet holds its value by then.
        /// </summary>
        private bool Waits(Line line, string header) =>
            line.Typed.TryGetValue(header, out Typing cell) && cell.Open.Count > 0 && (!_wrote || cell.Open.Any(edit => _edits.Pending.Any(pending => pending.Batch == edit.Batch)));

        // As today's table places them: two that follow one column stand in the order the product gave them.
        private static IReadOnlyList<string> HeadersOf(TablePart part) =>
            part.Schema.Columns.SelectMany(column => new[] { column.Header }.Concat(part.Derived.Where(d => TableHeaders.Comparer.Equals(d.After, column.Header)).Select(d => d.Header))).ToArray();
    }
}
