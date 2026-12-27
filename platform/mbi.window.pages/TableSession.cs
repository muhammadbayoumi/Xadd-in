using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.validation;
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

        /// <summary>One step on its way to the project, and the numbers of the edits that sent it: a value typed again waits with it.</summary>
        private sealed class Edit
        {
            public readonly List<int> Numbers = new List<int>();
            public readonly List<Piece> Parts = new List<Piece>();
            public EditBatch Batch;
            // What the cells of a clear were before it: one that is refused leaves them so.
            public readonly List<Was> Took = new List<Was>();
        }

        /// <summary>A cell as a clear found it: whose it was, its refused text, and the value that waited.</summary>
        private sealed class Was
        {
            public Typing Cell;
            public int Newest, Number;
            public string Refused, Reason;
            public Piece Waited;
        }

        /// <summary>One cell of a step: its value, and the text it was typed as; no text where it was cleared with others.</summary>
        private sealed class Piece
        {
            public Edit Edit;
            public Line Line;
            public string Header, Text;
            public CellValue Value;
            // A newer step took the cell before this one wrote it.
            public bool Replaced;
        }

        /// <summary>
        /// A cell that was typed in: the project's value, the edits that have not ended, oldest first, and the text that was
        /// refused, which is never a value of the row. A reason with no text is a clear's that was refused here.
        /// </summary>
        private sealed class Typing
        {
            public CellValue Project;
            public readonly List<Piece> Open = new List<Piece>();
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
        private readonly NumberFormatInfo _separators;
        private readonly IFindingsView _findings;
        private readonly TableEditorWords _words = new TableEditorWords();
        private TableCells _cells;
        private readonly TableSteps _steps;
        // The edit that each step carries, until its last answer.
        private readonly Dictionary<TableStep, Edit> _sent = new Dictionary<TableStep, Edit>();
        private List<Line> _lines = new List<Line>();
        private int _bodyRows, _lastId;
        // What the window was told last, by row.
        private Dictionary<int, ShownCell[]> _told = new Dictionary<int, ShownCell[]>();
        private int[] _toldOrder = new int[0];
        private Dictionary<int, TableMark> _toldRows = new Dictionary<int, TableMark>();
        private Dictionary<string, TableMark> _toldHeaders = new Dictionary<string, TableMark>(TableHeaders.Comparer);
        private TableProblem[] _toldAbove = new TableProblem[0];
        // The last read's problems.
        private IReadOnlyList<TableProblem> _problems = new TableProblem[0];
        private OpenCell _open;
        // While an edit is being sent, what a read brings goes into the edit's answer.
        private bool _sending;
        // Whether one of the changes the service is telling now was in this table, and whether the window's own write was.
        private bool _touched, _wrote;

        /// <summary>Opens a table as the service holds it now.</summary>
        /// <param name="edits">The project's edits.</param>
        /// <param name="part">What the product gives of the table.</param>
        /// <param name="numbers">The window's edit numbers, one for all its tables.</param>
        /// <param name="separators">The user's separators.</param>
        /// <param name="findings">The project's findings, which tell of a change on the service's thread; null for a table that marks none.</param>
        /// <exception cref="ArgumentNullException">An argument but <paramref name="findings"/> is null.</exception>
        public TableSession(EditService edits, TablePart part, EditNumbers numbers, NumberFormatInfo separators, IFindingsView findings = null)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            Part = part ?? throw new ArgumentNullException(nameof(part));
            _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
            _separators = separators;
            _findings = findings;
            _cells = new TableCells(part, separators);
            Headers = HeadersOf(part);
            Read();
            Changes();
            _edits.ModelChanged += OnModelChanged;
            if (_findings != null) _findings.Changed += OnFindings;
            _steps = new TableSteps(edits, part.Schema, this, (ticket, table) => Part.RefusalWords?.Invoke(ticket, table),
                                    action => { }, read => Part.NewRow?.Invoke(read), deleted => Part.AfterDelete?.Invoke(deleted));
        }

        /// <summary>
        /// What the window has to show anew: the answer to an edit, or a change that none of its edits made. It is raised inside the
        /// service's own events. The handler may read the session's rows, cells and part, and calls nothing of the session or of the
        /// service that changes something.
        /// </summary>
        public event EventHandler<TableAnswer> Answered;

        /// <summary>What the product gives of the table.</summary>
        public TablePart Part { get; private set; }

        /// <summary>The columns' headers in the order they are shown: the table's, and each worked-out one after the column it follows.</summary>
        public IReadOnlyList<string> Headers { get; private set; }

        /// <summary>The ids of the rows that are shown, in their order. An id is never used again while the table is open.</summary>
        public IReadOnlyList<int> Rows => _toldOrder;

        /// <summary>The marks on whole rows, by the row's id: what stands on no one cell of it.</summary>
        public IReadOnlyDictionary<int, TableMark> RowMarks => _toldRows;

        /// <summary>The marks on the columns' headers.</summary>
        public IReadOnlyDictionary<string, TableMark> HeaderMarks => _toldHeaders;

        /// <summary>What is wrong in the table and stands on no shown row and no column: a hidden row's problem has its key.</summary>
        public IReadOnlyList<TableProblem> Problems => _toldAbove;

        /// <summary>The cell the user is typing in, as <see cref="Draft"/> told it last; null for none, or where the table shows no such cell to type in.</summary>
        public OpenCell Open => _open != null && _told.ContainsKey(_open.Row) && Headers.Contains(_open.Header) && !_cells.WorkedOut(_open.Header) ? _open : null;

        /// <summary>The highest edit number the window's tables received, answered or not.</summary>
        public int HighestEdit => _numbers.Highest;

        /// <summary>A row's cells, in the order of <see cref="Headers"/>; none for a row that is gone.</summary>
        public IReadOnlyList<ShownCell> CellsOf(int row) => _told.TryGetValue(row, out ShownCell[] cells) ? cells : new ShownCell[0];

        /// <summary>Nothing more is told. An edit that waits is still written.</summary>
        public void Dispose()
        {
            _edits.ModelChanged -= OnModelChanged;
            if (_findings != null) _findings.Changed -= OnFindings;
            _steps.Dispose();
        }

        /// <summary>
        /// Takes what the product gives of the same table now, after <see cref="IProductPages.BodyChanged"/>. Rows keep their ids, and
        /// what was typed, waits or was refused stays. It is told at once, in one answer with no number (<see cref="TableAnswer.NewPart"/>).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="part"/> is null.</exception>
        /// <exception cref="ArgumentException">It is another table's.</exception>
        public void Take(TablePart part)
        {
            if (part == null) throw new ArgumentNullException(nameof(part));
            if (part.Schema.TableId != Part.Schema.TableId) throw new ArgumentException("The part is of the table '" + part.Schema.TableId + "', and this is '" + Part.Schema.TableId + "'.", nameof(part));
            _cells = new TableCells(part, _separators);
            Headers = HeadersOf(part);
            // Other columns need their values. A table that waits to be read back is shown as it was written, and is read then.
            bool read = !part.Schema.Columns.Select(c => c.Header).SequenceEqual(Part.Schema.Columns.Select(c => c.Header), TableHeaders.Comparer) && !_edits.IsUnread(part.Schema.TableId);
            bool other = part != Part;
            Part = part;
            if (read) Read();
            TellChange(other);
        }

        /// <summary>
        /// Keeps the text of the cell the user is typing in, so that a page that starts again opens it as it was. It is no edit: the
        /// cell shows what it did. One cell is open at a time. An edit of that cell closes it, and it goes with its row.
        /// </summary>
        /// <param name="row">The row's id. A row that is gone opens nothing.</param>
        /// <param name="header">The column's header.</param>
        /// <param name="text">The text so far.</param>
        /// <exception cref="ArgumentNullException"><paramref name="header"/> or <paramref name="text"/> is null.</exception>
        /// <exception cref="ArgumentException">The table shows no such column.</exception>
        public void Draft(int row, string header, string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            string column = ColumnOf(header);
            _open = _lines.Any(line => line.Id == row) && !_cells.WorkedOut(column) ? new OpenCell(row, column, text) : null;
        }

        /// <summary>No cell is open any more, as after Escape.</summary>
        public void CloseDraft() => _open = null;

        private string ColumnOf(string header)
        {
            if (header == null) throw new ArgumentNullException(nameof(header));
            return Headers.FirstOrDefault(h => TableHeaders.Comparer.Equals(h, TableHeaders.Normalize(header))) ?? throw new ArgumentException("The table shows no column '" + header + "'.", nameof(header));
        }

        private void CloseDraft(Line line, string header)
        {
            if (_open?.Row == line.Id && _open.Header == header) _open = null;
        }

        /// <summary>
        /// Takes a refused text back, as Escape does: the cell shows the project's value again, or the one that waits. Nothing is
        /// read as typed and nothing is written. It is answered as written, also where nothing was refused.
        /// </summary>
        /// <param name="edit">The edit's number, above every one before it.</param>
        /// <param name="row">The row's id.</param>
        /// <param name="header">The column's header.</param>
        /// <exception cref="ArgumentNullException"><paramref name="header"/> is null.</exception>
        /// <exception cref="ArgumentException">The table shows no such column.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The number is not above the highest one.</exception>
        public void TakeBack(int edit, int row, string header)
        {
            string column = ColumnOf(header);
            _numbers.Receive(edit);
            Line line = _lines.FirstOrDefault(l => l.Id == row);
            if (line == null)
            {
                Tell(edit, CellState.Refused, RowGone, Nothing);
                return;
            }

            CloseDraft(line, column);
            if (line.Typed.TryGetValue(column, out Typing cell))
            {
                cell.Refused = cell.Reason = null;
                // The value that waits owns the cell again: should it be refused, its text and the reason stand there.
                cell.Newest = cell.Open.LastOrDefault()?.Edit.Numbers.Last() ?? edit;
            }
            Tell(edit, CellState.Written, null, new[] { (line, column) });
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
            string column = ColumnOf(header);
            _numbers.Receive(number);
            Line line = _lines.FirstOrDefault(l => l.Id == row);
            if (line == null || _cells.WorkedOut(column))
            {
                Tell(number, CellState.Refused, line == null ? RowGone : NothingTyped, line == null ? Nothing : new[] { (line, column) });
                return;
            }

            CloseDraft(line, column);
            Typing cell = TypingOf(line, column);
            CellValue held = cell.Value, value = _cells.Typed(text, column, held);
            // The cell is this edit's from here on, and what was refused before goes.
            cell.Newest = number;
            cell.Refused = cell.Reason = null;
            if (value == held)
            {
                // Nothing to write. The value can be one that still waits: then this edit waits with it, and its spelling counts.
                Piece waiting = cell.Open.LastOrDefault();
                waiting?.Edit.Numbers.Add(number);
                if (waiting != null) waiting.Text = text;
                Tell(number, waiting == null ? CellState.Written : CellState.Waiting, null, new[] { (line, column) });
                return;
            }
            var edit = new Edit();
            edit.Parts.Add(new Piece { Edit = edit, Line = line, Header = column, Text = text, Value = value });
            Send(number, edit, "Edit " + column);
        }

        /// <summary>
        /// Empties cells in one step. Those already blank, those worked out, and those of a row that is gone are left out; a cell that
        /// only waits to be blank is taken over from the step it waits with. A refused text goes first: the value under it is cleared
        /// with the rest, if there is one. It is taken whole or refused whole, and one that is refused leaves every cell as it was,
        /// with the reason on the cells that refused it. It is answered as <see cref="Type"/> is.
        /// </summary>
        /// <param name="number">The edit's number, above every one before it.</param>
        /// <param name="cells">The cells, each by its row's id and its header.</param>
        /// <exception cref="ArgumentNullException"><paramref name="cells"/> or a header is null.</exception>
        /// <exception cref="ArgumentException">The table shows no such column.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The number is not above the highest one. Nothing is written.</exception>
        public void Clear(int number, IEnumerable<(int Row, string Header)> cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            List<(int Row, string Header)> named = cells.Select(cell => (cell.Row, ColumnOf(cell.Header))).Distinct().ToList();
            _numbers.Receive(number);
            Dictionary<int, Line> lines = _lines.ToDictionary(line => line.Id);
            var edit = new Edit();
            foreach ((int row, string header) in named)
            {
                if (!lines.TryGetValue(row, out Line line) || _cells.WorkedOut(header)) continue;
                CloseDraft(line, header);
                line.Typed.TryGetValue(header, out Typing cell);
                bool blank = line.Row[header].IsBlank && !(cell?.Open.Count > 0);
                // Nothing was ever typed here. Else the cell is this edit's, though it writes nothing: an older one that is refused
                // late puts nothing back in it, unless this one is refused too.
                if (blank && cell == null) continue;
                cell = TypingOf(line, header);
                edit.Took.Add(new Was { Cell = cell, Number = number, Newest = cell.Newest, Refused = cell.Refused, Reason = cell.Reason, Waited = cell.Open.LastOrDefault() });
                cell.Newest = number;
                cell.Refused = cell.Reason = null;
                if (!blank) edit.Parts.Add(new Piece { Edit = edit, Line = line, Header = header, Value = CellValue.Empty });
            }
            if (edit.Parts.Count > 0) Send(number, edit, edit.Parts.Count == 1 ? "Edit " + edit.Parts[0].Header : "Clear");
            else Tell(number, CellState.Written, null, Nothing);
        }

        private static readonly (Line, string)[] Nothing = new (Line, string)[0];

        private static Typing TypingOf(Line line, string header)
        {
            if (!line.Typed.TryGetValue(header, out Typing cell)) line.Typed.Add(header, cell = new Typing { Project = line.Row[header] });
            return cell;
        }

        private void Send(int number, Edit edit, string name)
        {
            edit.Numbers.Add(number);
            var step = new TableStep(name);
            edit.Batch = step.Batch;
            _sent.Add(step, edit);
            _sending = true;
            try
            {
                foreach (Piece part in edit.Parts)
                {
                    _steps.Set(step, new CellEdit(part.Line.Row, part.Header, part.Line.Row[part.Header], part.Value));
                    // From here on no read takes the value (#1441): the cell has an edit that has not ended.
                    TypingOf(part.Line, part.Header).Open.Add(part);
                    part.Line.Row.Set(part.Header, part.Value);
                }
                _steps.Send(step);
            }
            finally
            {
                _sending = false;
            }
        }

        // ---- What becomes of an edit ----

        // Told part by part, before the step's own answer, which holds all that its cells need.
        void ITableStepsOwner.CellWaits(TableEditorRow row, string header) { }

        void ITableStepsOwner.CellEnded(TableEditorRow row, string header) { }

        void ITableStepsOwner.CellRefused(TableEditorRow row, string header, CellValue held, string words) { }

        // The session does not send inserts or deletes yet.
        bool ITableStepsOwner.Has(TableEditorRow row) => false;

        void ITableStepsOwner.FillRow(TableEditorRow row, IReadOnlyDictionary<string, CellValue> values) { }

        void ITableStepsOwner.RowWaits(TableEditorRow row, RowPending pending) { }

        bool ITableStepsOwner.RowAdded(TableEditorRow row, RowRef at) => false;

        void ITableStepsOwner.RowLeft(TableEditorRow row) { }

        void ITableStepsOwner.InsertRefused(TableEditorRow row, string words) { }

        void ITableStepsOwner.DeleteRefused(TableEditorRow row, string words) { }

        void ITableStepsOwner.StepRefused(EditTicket ticket) { }

        void ITableStepsOwner.StepAnswered(EditTicket ticket, TableStep step, string words)
        {
            Edit edit = _sent[step];
            if (ticket.Status == EditStatus.Waiting)
            {
                foreach (int number in edit.Numbers) Tell(number, CellState.Waiting, null, CellsOf(edit));
                return;
            }
            // The service's own words for a store that threw are for the log.
            if (words != null && ticket.Refusal == EditRefusal.Failed && words == ticket.Detail) words = NotSaved;
            End(step, words, ticket);
        }

        void ITableStepsOwner.StepDropped(TableStep step) => End(step, NotSaved, null);

        /// <summary>
        /// The last answer of a step's edits. <paramref name="words"/> is null where it was not refused, and
        /// <paramref name="ticket"/> where the store threw.
        /// </summary>
        private void End(TableStep step, string words, EditTicket ticket)
        {
            Edit edit = _sent[step];
            _sent.Remove(step);
            bool unread = _edits.IsUnread(Part.Schema.TableId);
            // The step's cells are its parts, one for one and in order (Send).
            for (int i = 0; i < edit.Parts.Count; i++)
            {
                Piece part = edit.Parts[i];
                if (!part.Line.Typed.TryGetValue(part.Header, out Typing cell)) continue;
                cell.Open.Remove(part);
                part.Replaced = ticket?.OutcomeOf(step.Cells[i].Part) == PartOutcome.Replaced;
                // What was read after the write is what the project holds. Where the table was not read back, it holds what was written.
                if (unread && ticket?.OutcomeOf(step.Cells[i].Part) == PartOutcome.Written) cell.Project = part.Value;
                part.Line.Row.Set(part.Header, cell.Value);
            }
            if (words != null) Refuse(edit, words, NamedBy(ticket, step, edit));
            foreach (int number in edit.Numbers) Tell(number, words == null ? CellState.Written : CellState.Refused, words, CellsOf(edit));
        }

        /// <summary>
        /// Marks the cells of an edit that was refused, where they are still that edit's: with the text that was typed, or, where they
        /// were cleared, as they were before, with the reason on those that the refusal names, or on all where it names none.
        /// </summary>
        private static void Refuse(Edit edit, string words, IReadOnlyList<Piece> named)
        {
            List<Was> took = edit.Took.Where(was => was.Cell.Newest == was.Number).ToList();
            foreach (Piece part in edit.Parts)
            {
                Typing cell = part.Line.Typed[part.Header];
                if (!edit.Numbers.Contains(cell.Newest) || (part.Text == null && named.Count > 0 && !named.Contains(part))) continue;
                if (part.Text != null) cell.Refused = part.Text;
                cell.Reason = words;
            }
            foreach (Was was in took)
            {
                (string text, string reason) = Before(was, words);
                was.Cell.Refused = text;
                // The clear's own reason, where it stands on a cell with no text, is the newer one.
                if (text != null || was.Cell.Reason == null) was.Cell.Reason = reason;
                was.Cell.Newest = was.Newest;
            }
        }

        /// <summary>
        /// The text that nobody wrote in a cell before a clear, and why: the refused one, or one that waited and that this clear, or
        /// one before it, took the place of. No text where the project's value stood there.
        /// </summary>
        private static (string Text, string Reason) Before(Was was, string words)
        {
            if (was.Refused != null || was.Waited?.Replaced != true) return (was.Refused, was.Reason);
            if (was.Waited.Text != null) return (was.Waited.Text, words);
            Was earlier = was.Waited.Edit.Took.FirstOrDefault(took => took.Cell == was.Cell);
            return earlier == null ? (null, was.Reason) : Before(earlier, words);
        }

        /// <summary>The cells that a refusal names: by the sheet row they were sent with, or by where they stand now for a step that waited.</summary>
        private static IReadOnlyList<Piece> NamedBy(EditTicket ticket, TableStep step, Edit edit)
        {
            if (ticket == null) return new Piece[0];
            List<Piece> Named(Func<int, int> sheetRow) => edit.Parts.Where((part, i) => ticket.Problems.Any(problem => problem.SheetRow == sheetRow(i)
                && (problem.Header == null || TableHeaders.Comparer.Equals(problem.Header, part.Header)))).ToList();
            List<Piece> sent = Named(i => step.Cells[i].Part.Row.SheetRow);
            return sent.Count > 0 ? sent : Named(i => edit.Parts[i].Line.Row.SheetRow);
        }

        private static IReadOnlyList<(Line, string)> CellsOf(Edit edit) => edit.Parts.Select(part => (part.Line, part.Header)).ToList();

        // ---- What the window is told ----

        private void Tell(int number, CellState became, string reason, IReadOnlyList<(Line Line, string Header)> cells)
        {
            News news = Changes();
            // The edit's own cells always, changed or not: the page shows what was typed, and has to hear how it reads. There is none
            // where its row is gone or not shown.
            List<ShownCell> own = cells.Select(cell => CellsOf(cell.Line.Id).FirstOrDefault(c => c.Header == cell.Header)).Where(cell => cell != null).ToList();
            var first = new HashSet<ShownCell>(own);
            news.Cells = own.Concat(news.Cells.Where(cell => !first.Contains(cell))).ToList();
            Answered?.Invoke(this, TableAnswer.ToEdit(number, became, reason, news));
        }

        private void TellChange(bool newPart = false)
        {
            News news = Changes();
            news.Part = newPart;
            if (news.Any) Answered?.Invoke(this, TableAnswer.ToChange(news));
        }

        private void OnFindings(object sender, FindingsChanged change)
        {
            // While an edit is being sent, they go with its answer.
            if (!_sending) TellChange();
        }

        /// <summary>What is not as it was told last. It counts as told from now on.</summary>
        private News Changes()
        {
            List<Line> shown = Part.Shows == null ? _lines : _lines.Where(line => Part.Shows(ProjectsOwn(line))).ToList();
            List<TableEditorRow> rows = shown.Select(line => line.Row).ToList();
            // A table whose rows' faults come with the project's findings says each of them once (#1887).
            TableMarks read = TableMarks.Problems(rows, Headers, Part.FaultsInFindings && _findings != null ? _problems.Where(p => p.Key == null) : _problems, _words);
            TableMarks found = TableMarks.Findings(Part.Schema, rows, Headers, _findings?.Current.Findings ?? new Finding[0], _words);

            var news = new News();
            var told = new Dictionary<int, ShownCell[]>(shown.Count);
            Dictionary<string, IReadOnlyList<CellValue>> worked = _cells.Derived.ToDictionary(d => d.Header, d => d.Values(rows), TableHeaders.Comparer);
            for (int i = 0; i < shown.Count; i++)
            {
                Line line = shown[i];
                _told.TryGetValue(line.Id, out ShownCell[] before);
                // Another part can have other columns: then each cell is new.
                if (before?.Length != Headers.Count) before = null;
                var now = new ShownCell[Headers.Count];
                for (int c = 0; c < now.Length; c++)
                {
                    now[c] = Shown(line, Headers[c], worked, i, MarkOf(line, Headers[c], read, found));
                    if (before != null && now[c].Equals(before[c])) now[c] = before[c];
                    else news.Cells.Add(now[c]);
                }
                told.Add(line.Id, now);
            }
            _told = told;
            int[] ids = shown.Select(line => line.Id).ToArray();
            if (!ids.SequenceEqual(_toldOrder)) news.Order = _toldOrder = ids;

            news.Rows = Marked(ref _toldRows, shown.ToDictionary(line => line.Id, line => TableMarks.Row(_words, At(read.Rows, line.Row), At(found.Rows, line.Row), null)));
            news.Headers = Marked(ref _toldHeaders, Headers.ToDictionary(h => h, h => TableMark.Joined(_words, At(read.Headers, h), At(found.Headers, h)), TableHeaders.Comparer));
            if (!read.Above.Select(Saying).SequenceEqual(_toldAbove.Select(Saying))) news.Problems = _toldAbove = read.Above.ToArray();
            return news;
        }

        private static (string, string, string, int, bool) Saying(TableProblem problem) => (problem.Message, problem.Key, problem.Header, problem.SheetRow, problem.IsWarning);

        private static TableMark At<T>(IReadOnlyDictionary<T, TableMark> marks, T at) => marks.TryGetValue(at, out TableMark mark) ? mark : null;

        /// <summary>The marks that are not as they were told, null for one that went. A row or a column that is no longer shown is not told of.</summary>
        private static List<KeyValuePair<T, TableMark>> Marked<T>(ref Dictionary<T, TableMark> told, Dictionary<T, TableMark> now)
        {
            Dictionary<T, TableMark> before = told;
            List<KeyValuePair<T, TableMark>> changed = now.Where(mark => !ShownCell.Alike(mark.Value, At(before, mark.Key))).ToList();
            told = now.Where(mark => mark.Value != null).ToDictionary(mark => mark.Key, mark => mark.Value, before.Comparer);
            return changed;
        }

        /// <summary>
        /// What is wrong with a cell besides a refusal, which has its own reason: the read's problem and the project's findings, else
        /// the words for a value that is not on its column's list. A refused text is no value, so no list is asked about it.
        /// </summary>
        private TableMark MarkOf(Line line, string header, TableMarks read, TableMarks found)
        {
            string offList = line.Typed.TryGetValue(header, out Typing cell) && cell.Refused != null ? null : _cells.OffListWords(header, line.Row[header]);
            return TableMarks.Cell(_words, At(read.Cells, (line.Row, header)), At(found.Cells, (line.Row, header)), null, offList);
        }

        /// <summary>A row's values as the project holds them: a value that waits moves no row in or out of the table.</summary>
        private static IReadOnlyDictionary<string, CellValue> ProjectsOwn(Line line)
        {
            if (line.Typed.Values.All(cell => cell.Open.Count == 0)) return line.Row.Values;
            Dictionary<string, CellValue> values = line.Row.Values.ToDictionary(value => value.Key, value => value.Value, TableHeaders.Comparer);
            foreach (KeyValuePair<string, Typing> typed in line.Typed) values[typed.Key] = typed.Value.Project;
            return values;
        }

        private ShownCell Shown(Line line, string header, Dictionary<string, IReadOnlyList<CellValue>> worked, int at, TableMark mark)
        {
            if (worked.TryGetValue(header, out IReadOnlyList<CellValue> values))
                return ShownCell.Of(_cells, line.Id, header, line.Row, values != null && at < values.Count ? values[at] : CellValue.Empty, CellState.Written, mark);
            CellValue value = line.Row[header];
            line.Typed.TryGetValue(header, out Typing cell);
            // A new part can fill a column itself: no text of the user's can stand there then, as they could not take it back.
            bool typed = !_cells.WorkedOut(header);
            if (typed && cell?.Refused != null) return ShownCell.Refused(_cells, line.Id, header, cell.Refused, cell.Reason, value, mark);
            CellState state = cell == null ? CellState.Written : typed && cell.Reason != null ? CellState.Refused : cell.Open.Count > 0 ? CellState.Waiting : CellState.Written;
            return ShownCell.Of(_cells, line.Id, header, line.Row, value, state, mark, typed ? cell?.Reason : null);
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
            TellChange();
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
                _problems = new TableProblem[0];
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
            _problems = table.Problems;
            _bodyRows = table.BodyRowCount;
        }

        /// <summary>
        /// Whether the sheet does not hold a typed value yet, for telling rows apart by what they hold. An edit has not ended while
        /// the service tells of its write, though the sheet holds its value by then.
        /// </summary>
        private bool Waits(Line line, string header) =>
            line.Typed.TryGetValue(header, out Typing cell) && cell.Open.Count > 0 && (!_wrote || cell.Open.Any(part => _edits.Pending.Any(pending => pending.Batch == part.Edit.Batch)));

        // As today's table places them: two that follow one column stand in the order the product gave them.
        private static IReadOnlyList<string> HeadersOf(TablePart part) =>
            part.Schema.Columns.SelectMany(column => new[] { column.Header }.Concat(part.Derived.Where(d => TableHeaders.Comparer.Equals(d.After, column.Header)).Select(d => d.Header))).ToArray();
    }
}
