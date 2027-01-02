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
        private const string LatePaste = "The page changed before the paste arrived, so nothing was pasted. Paste it again.";
        private const string LateFill = "The page changed before the fill arrived, so nothing was filled. Fill it again.";

        /// <summary>One step on its way to the project, and the numbers of the edits that sent it: a value typed again waits with it.</summary>
        private sealed class Edit
        {
            public readonly List<int> Numbers = new List<int>();
            public readonly List<Piece> Parts = new List<Piece>();
            public readonly List<Line> Inserts = new List<Line>();
            public readonly List<Line> Deletes = new List<Line>();
            public int Remaining;
            public string Failure;
            public PasteRun Paste;
            public bool Waited;
            public readonly List<Line> Created = new List<Line>();
            // What the cells of a clear were before it: one that is refused leaves them so.
            // A mixed clear drops empty local rows only once the project accepts the rest.
            public readonly List<(Line Line, string Header, CellValue Value, bool Entered)> Local = new List<(Line, string, CellValue, bool)>();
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
            // What a pasted value opens with: it comes back so where what took its place is refused.
            public string Pasted;
            public CellValue Value;
            // What the service was given of it.
            public CellSet Set;
            public RowDelete Erased;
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
            // A value in a row of Add can be a copy. A paste that waited can keep its value but give back its edit number.
            public bool Entered;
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
            public TablePart Began;
            public bool Sent;
            // A local row the user can stand in, from Add or from erasing its last value.
            public bool Asked;
            // Where to put the row back after the same clear removed rows above it.
            public int EmptyAt;
            public string Reason;
            public Edit Delete;
            public bool DeleteAfterInsert;
            public readonly List<Piece> Later = new List<Piece>();
            public RowState State => Delete != null ? RowState.Deleting : !Row.IsNew ? RowState.Written :
                Row.Pending == RowPending.Added ? RowState.Adding : RowState.New;

            public TableEditorRow Row { get; }

            public readonly Dictionary<string, Typing> Typed = new Dictionary<string, Typing>(TableHeaders.Comparer);
        }

        // A paste can have a second step for cells whose row does not yet have a sheet position.
        private sealed class PasteRun
        {
            public int Number, Remaining;
            public string Name, Header, Failure;
            public Line First;
            public bool Waiting, Written;
        }

        private TableMarks.PasteWarning _warning;
        // Where a paste was refused before anything was sent. As in today's table its sign goes with the next change: nothing can be
        // typed over it in a column that is worked out.
        private Typing _rejected;
        private readonly List<Edit> _pastes = new List<Edit>();
        private readonly List<Edit> _clears = new List<Edit>();
        private readonly HashSet<int> _gone = new HashSet<int>();
        private readonly Dictionary<int, TablePart> _drafts = new Dictionary<int, TablePart>();
        // The parts of the choices before, oldest first, and whether the user made the next one. The page gives out no id above the number
        // once it has seen the next one.
        private readonly List<(int Above, TablePart Part, bool Own)> _replaced = new List<(int, TablePart, bool)>();
        private readonly Action<Action> _later;
        private int _posted;
        private readonly Func<string> _readOnlyReason;
        private Line _filling;
        private int _cursor;
        private Edit _deleting;
        private bool _disposed;
        private string _toldAdd;
        private IReadOnlyList<string> _toldCopied = new string[0];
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
        // Whether one of the changes the service is telling now was in this table.
        private bool _touched;
        private bool _choicesChanged;

        /// <summary>Opens a table as the service holds it now.</summary>
        /// <param name="edits">The project's edits.</param>
        /// <param name="part">What the product gives of the table.</param>
        /// <param name="numbers">The window's edit numbers, one for all its tables.</param>
        /// <param name="separators">The user's separators.</param>
        /// <param name="findings">The project's findings, which tell of a change on the service's thread; null for a table that marks none.</param>
        /// <param name="later">Posts work on the service thread after the current call.</param>
        /// <param name="readOnlyReason">The project's own words when read-only, if any.</param>
        public TableSession(EditService edits, TablePart part, EditNumbers numbers, NumberFormatInfo separators, IFindingsView findings = null, Action<Action> later = null, Func<string> readOnlyReason = null)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            Part = part ?? throw new ArgumentNullException(nameof(part));
            _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
            _separators = separators;
            _findings = findings;
            _readOnlyReason = readOnlyReason;
            Action<Action> post = later ?? Post;
            _later = action =>
            {
                _posted++;
                post(() =>
                {
                    _posted--;
                    action();
                });
            };
            _cells = new TableCells(part, separators);
            Headers = HeadersOf(part);
            _steps = new TableSteps(edits, part.Schema, this, (ticket, table) => Part.RefusalWords?.Invoke(ticket, table),
                                    post, FillNewRow, deleted => Part.AfterDelete?.Invoke(deleted),
                                    copy => Part.RowsBeside?.Invoke(copy), part.Related);
            Read();
            Changes();
            _edits.ModelChanged += OnModelChanged;
            if (_findings != null) _findings.Changed += OnFindings;
        }

        // Existing callers can use the window thread's message loop. A host without one supplies its own later turn.
        private static void Post(Action action)
        {
            var context = System.Threading.SynchronizationContext.Current;
            if (context == null) throw new InvalidOperationException("A table with waiting row edits needs a later turn on the service thread.");
            context.Post(_ => action(), null);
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

        /// <summary>Whole-row fields in sheet order. Empty names stand for the user's own columns.</summary>
        public IReadOnlyList<string> CopiedColumns { get; private set; } = new string[0];

        /// <summary>Values for the empty names in CopiedColumns, by shown row id.</summary>
        public IReadOnlyDictionary<int, string[]> ExtraFields { get; private set; } = new Dictionary<int, string[]>();

        /// <summary>The ids of the rows that are shown, in their order. An id lost by deletion is never used again.</summary>
        public IReadOnlyList<int> Rows => _toldOrder;

        /// <summary>The marks on whole rows, by the row's id: what stands on no one cell of it.</summary>
        public IReadOnlyDictionary<int, TableMark> RowMarks => _toldRows;

        /// <summary>The marks on the columns' headers.</summary>
        public IReadOnlyDictionary<string, TableMark> HeaderMarks => _toldHeaders;

        /// <summary>What is wrong in the table and stands on no shown row and no column: a hidden row's problem has its key.</summary>
        public IReadOnlyList<TableProblem> Problems => _toldAbove;

        /// <summary>The cell the user is typing in, as <see cref="Draft"/> told it last; null for none, or where the table shows no such cell to type in.</summary>
        public OpenCell Open => _open != null && !_edits.ReadOnly && (_told.ContainsKey(_open.Row) || (_drafts.TryGetValue(_open.Row, out var draft) && SameChoice(draft, Part) && AddReason == null)) && Headers.Contains(_open.Header) && !_cells.WorkedOut(_open.Header) ? _open : null;

        /// <summary>
        /// Whether something the user typed is here alone: a cell that waits, one that was refused, or the one they are typing in, in a
        /// row that is not shown too; and a row that is not saved yet, awaits its first name after Add, or waits to be deleted. A window that lets such a session go
        /// loses it.
        /// </summary>
        public bool HoldsTyped => _open != null && _drafts.ContainsKey(_open.Row) || _lines.Any(line => line.Id == _open?.Row || line.Row.IsNew && !IsKeptEmpty(line) ||
            line.Row.CopiedFrom != null && line.Row.Key.Length == 0 ||
            line.Delete != null || line.Typed.Values.Any(cell => cell.Open.Count > 0 || cell.Reason != null));

        // The row of a record that has nothing filled in: the page needs it for the first value, and the project reads none (#2974).
        private bool IsKeptEmpty(Line line) => Part.KeepsRow && line.State == RowState.New && !HoldsValue(line);

        private bool Unwritten(Line line) => line.Row.IsNew && line.Sent && line.Row.Values.Any(v =>
            !v.Value.IsBlank && !_cells.WorkedOut(v.Key) && !line.Began.Filled.Contains(v.Key, TableHeaders.Comparer) &&
            (!line.Asked || line.Typed.TryGetValue(v.Key, out Typing cell) && cell.Entered));

        private OpenCell DraftToFinish => _open != null && !_cells.WorkedOut(_open.Header) ? _open : null;

        private (string Header, string Reason)? Refusal(Line line)
        {
            foreach (var pair in line.Typed)
                if (pair.Value.Refused != null && !_cells.WorkedOut(pair.Key) && pair.Value.Reason != null)
                    return (pair.Key, pair.Value.Reason);
            return null;
        }

        /// <summary>Whether the session still holds user input outside the table.</summary>
        public bool IsTyping => DraftToFinish != null || _lines.Any(line => Unwritten(line) ||
            Refusal(line) != null || line.Typed.Values.Any(cell => cell.Open.Count > 0));

        /// <summary>The first unfinished text or refused value in row order, including hidden rows.</summary>
        public string WhyNotFinished => FirstUnfinished()?.Reason;

        /// <summary>The row id and column of the first reason, including a draft on the new-row line.</summary>
        public (int Row, string Header)? Unfinished
        {
            get
            {
                var first = FirstUnfinished();
                if (!first.HasValue) return null;
                return (first.Value.Row, first.Value.Header);
            }
        }

        private (int Row, string Header, string Reason)? FirstUnfinished()
        {
            OpenCell draft = DraftToFinish;
            foreach (Line line in _lines)
            {
                if (draft?.Row == line.Id) break;
                var refusal = Refusal(line);
                if (refusal.HasValue) return (line.Id, refusal.Value.Header, refusal.Value.Reason);
                if (line.State == RowState.New && Unwritten(line))
                    return (line.Id, Headers.First(h => !_cells.WorkedOut(h)),
                        line.Reason ?? "A new row is not in the table yet. Finish it, or delete it.");
            }
            // A draft on the new-row line has no Line yet.
            if (draft == null) return null;
            return (draft.Row, draft.Header, DraftReason(draft));
        }

        private static string DraftReason(OpenCell draft) =>
            $"'{draft.Text}' in {draft.Header} is not finished. Go to its cell and press Enter, or Esc.";

        /// <summary>The choice under which an unwritten row or new-row draft began.</summary>
        public string DraftChoiceOf(int row) => _drafts.TryGetValue(row, out TablePart part) ? part.DraftChoice
            : _lines.FirstOrDefault(line => line.Id == row && line.Row.IsNew)?.Began.DraftChoice;

        /// <summary>The highest edit number the window's tables received, answered or not.</summary>
        public int HighestEdit => _numbers.Highest;

        /// <summary>Whether a step still awaits its turn to be sent.</summary>
        public bool HasLater => !_disposed && (_posted != 0 || _steps.HasLater);

        /// <summary>The lowest page row id received across the window's tables.</summary>
        public int LowestRow => _numbers.LowestRow;

        /// <summary>A row's cells, in the order of <see cref="Headers"/>; none for a row that is gone.</summary>
        public IReadOnlyList<ShownCell> CellsOf(int row) => _told.TryGetValue(row, out ShownCell[] cells) ? cells : new ShownCell[0];

        /// <summary>Nothing more is told. An edit that waits is still written.</summary>
        public void Dispose()
        {
            _edits.ModelChanged -= OnModelChanged;
            if (_findings != null) _findings.Changed -= OnFindings;
            _disposed = true;
            _steps.Dispose();
        }

        /// <summary>
        /// Takes what the product gives of the same table now, after <see cref="IProductPages.BodyChanged"/>. Rows keep their ids, and
        /// what was typed, waits or was refused stays. It is told at once, in one answer with no number (<see cref="TableAnswer.NewPart"/>).
        /// </summary>
        /// <param name="part">The table as the product gives it.</param>
        /// <param name="other">Whether it shows another choice. The page has yet to see it, and can be beginning a row in the one before.</param>
        /// <param name="own">Whether the user made that choice, and so knows of it: such a row goes to it. Else it stays where it was begun.</param>
        /// <exception cref="ArgumentNullException"><paramref name="part"/> is null.</exception>
        /// <exception cref="ArgumentException">It is another table's.</exception>
        public void Take(TablePart part, bool other = false, bool own = false)
        {
            if (part == null) throw new ArgumentNullException(nameof(part));
            if (part.Schema.TableId != Part.Schema.TableId) throw new ArgumentException("The part is of the table '" + part.Schema.TableId + "', and this is '" + Part.Schema.TableId + "'.", nameof(part));
            _cells = new TableCells(part, _separators);
            Headers = HeadersOf(part);
            // Other columns need their values. A table that waits to be read back is shown as it was written, and is read then.
            bool read = !part.Schema.Columns.Select(c => c.Header).SequenceEqual(Part.Schema.Columns.Select(c => c.Header), TableHeaders.Comparer) && !_edits.IsUnread(part.Schema.TableId);
            bool anew = part != Part;
            if (other) _replaced.Add((_numbers.PassRows(), Part, own));
            Part = part;
            if (read && !AwaitingRows()) Read();
            TellChange(anew);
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
            _numbers.ReceiveRow(row);
            _open = null;
            if (_cells.WorkedOut(column)) return;
            if (!_told.ContainsKey(row))
            {
                if (row >= 0 || _gone.Contains(row) || _lines.Any(l => l.Id == row) || Part.Words == null) return;
                if (!_drafts.ContainsKey(row)) _drafts.Add(row, PartOf(row));
            }
            _open = new OpenCell(row, column, text);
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
            if (_warning?.At(line.Row, header) == true) _warning = null;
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
            ForgetRejected();
            _numbers.ReceiveRow(row);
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
            if (line.Row.IsNew && Refusal(line) == null) line.Reason = null;
            DropEmpty(line);
            Tell(edit, CellState.Written, null, new[] { (line, column) });
            // What was refused is gone, and nobody would send the rest of the row.
            if (ReadOnlyWords == null && IsReady(line)) Insert(0, new[] { line }, null, null);
        }

        // A new row that is on its way nowhere, with a value of the user's and no refused text.
        private bool IsReady(Line line) => _lines.Contains(line) && line.State == RowState.New && Unwritten(line) && Refusal(line) == null;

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
            ForgetRejected();
            Line line = _lines.FirstOrDefault(l => l.Id == row);
            _numbers.ReceiveRow(row);
            bool begin = line == null && row < 0 && !_gone.Contains(row);
            string off = ReadOnlyWords ?? (begin ? AddReason : line == null ? RowGone : line.Delete != null ? _words.DeletingRowLocked : null);
            if (off != null || _cells.WorkedOut(column))
            {
                // The user goes on in a row of Add before its answers come, and would not see a text of it go.
                if (line != null && !Part.KeepsRow && line.Delete == null && (line.Asked || line.State == RowState.New) && ReadOnlyWords != null && !_cells.WorkedOut(column) && !string.IsNullOrWhiteSpace(text))
                {
                    Typing lost = TypingOf(line, column);
                    lost.Newest = number;
                    lost.Refused = text;
                    lost.Reason = off;
                }
                Tell(number, CellState.Refused, off ?? NothingTyped, line == null ? Nothing : new[] { (line, column) });
                return;
            }

            if (_open?.Row == row && _open.Header == column) _open = null;
            if (begin && string.IsNullOrWhiteSpace(text))
            {
                Tell(number, CellState.Written, null, Nothing);
                return;
            }
            if (begin) line = Begin(row);
            CloseDraft(line, column);
            line.Reason = null;
            Typing cell = TypingOf(line, column);
            CellValue held = cell.Value, value = _cells.Typed(text, column, held);
            // The cell is this edit's from here on, and what was refused before goes.
            cell.Newest = number;
            cell.Refused = cell.Reason = null;
            if (line.State == RowState.New)
            {
                SetLocal(line, column, value);
                // A row with nothing of the user's in it makes no insert, and an insert that is not sent is never answered.
                if (DropEmpty(line) || value.IsBlank && !line.Sent || !HoldsValue(line))
                    Tell(number, CellState.Written, null, new[] { (line, column) });
                else Insert(number, new[] { line }, column, text);
                return;
            }
            Piece previous = line.Later.FirstOrDefault(p => p.Header == column);
            if (previous != null)
            {
                line.Later.Remove(previous);
                cell.Open.Remove(previous);
                held = cell.Value;
                line.Row.Set(column, held);
                Tell(previous.Edit.Numbers[0], CellState.Written, null, CellsOf(previous.Edit));
            }
            if (line.State == RowState.Adding)
            {
                QueueValue(line, number, column, text, value);
                return;
            }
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
            ForgetRejected();
            Dictionary<int, Line> lines = _lines.ToDictionary(line => line.Id);
            foreach (var cell in named) _numbers.ReceiveRow(cell.Row);
            string off = ReadOnlyWords ?? (named.Any(c => lines.TryGetValue(c.Row, out Line l) && l.Delete != null) ? _words.DeletingRowLocked : null);
            if (off != null)
            {
                Tell(number, CellState.Refused, off, named.Where(c => lines.ContainsKey(c.Row)).Select(c => (lines[c.Row], c.Header)).ToList());
                return;
            }
            var edit = new Edit();
            foreach ((int row, string header) in named)
            {
                if (!lines.TryGetValue(row, out Line line) || _cells.WorkedOut(header)) continue;
                CloseDraft(line, header);
                line.Reason = null;
                line.Typed.TryGetValue(header, out Typing cell);
                bool blank = line.Row[header].IsBlank && !(cell?.Open.Count > 0);
                // Nothing was ever typed here. Else the cell is this edit's, though it writes nothing: an older one that is refused
                // late puts nothing back in it, unless this one is refused too.
                if (blank && cell == null) continue;
                cell = TypingOf(line, header);
                edit.Took.Add(new Was { Cell = cell, Number = number, Newest = cell.Newest, Refused = cell.Refused, Reason = cell.Reason, Waited = cell.Open.LastOrDefault() });
                cell.Newest = number;
                cell.Refused = cell.Reason = null;
                if (line.State == RowState.New)
                {
                    edit.Local.Add((line, header, line.Row[header], cell.Entered));
                    SetLocal(line, header, CellValue.Empty);
                }
                else if (!blank) edit.Parts.Add(new Piece { Edit = edit, Line = line, Header = header, Value = CellValue.Empty });
            }
            edit.Numbers.Add(number);
            if (edit.Parts.Any(p => p.Line.Row.IsNew))
            {
                // Keep a mixed clear together until every insert has a sheet row.
                _clears.Add(edit);
                foreach (Piece part in edit.Parts)
                {
                    TypingOf(part.Line, part.Header).Open.Add(part);
                    part.Line.Row.Set(part.Header, CellValue.Empty);
                }
                Tell(number, CellState.Waiting, null, CellsOf(edit));
            }
            else SendClear(edit);
        }

        /// <summary>Pastes the host's clipboard at the selected rows and columns, in display order.</summary>
        /// <param name="number">The edit's number, above every one before it.</param>
        /// <param name="rows">The selected rows.</param>
        /// <param name="headers">The selected columns.</param>
        /// <param name="copied">What the clipboard holds.</param>
        /// <param name="late">Whether the page that asked no longer hears of the table: its rows can have changed places since, so a
        /// paste that goes on below the selected rows is refused.</param>
        public void Paste(int number, IReadOnlyList<int> rows, IReadOnlyList<string> headers, CopiedText copied, bool late = false) =>
            ApplyBlock(number, rows, headers, copied ?? throw new ArgumentNullException(nameof(copied)), late);

        /// <summary>Fills from the first selected row, or from the row above a single selection.</summary>
        /// <param name="number">The edit's number, above every one before it.</param>
        /// <param name="rows">The selected rows.</param>
        /// <param name="headers">The selected columns.</param>
        /// <param name="late">As for <see cref="Paste"/>: the row above a single selection can be another one now, so that is refused.</param>
        public void Fill(int number, IReadOnlyList<int> rows, IReadOnlyList<string> headers, bool late = false) =>
            ApplyBlock(number, rows, headers, null, late);

        private void ApplyBlock(int number, IReadOnlyList<int> rows, IReadOnlyList<string> headers, CopiedText copied, bool late)
        {
            int[] fields = null;
            // Whole rows say the columns they were copied with, which the sheet need not have any more.
            IReadOnlyList<string> named = copied != null && headers.Contains(string.Empty) ? TablePaste.PasteColumns(headers, out fields) : headers;
            var columns = named.Select(ColumnOf).ToList();
            var ids = rows.ToList();
            if (ids.Count == 0 || columns.Count == 0 || ids.Distinct().Count() != ids.Count || columns.Distinct().Count() != columns.Count)
                throw new ArgumentException("Select distinct rows and columns.");
            _numbers.Receive(number);
            foreach (int id in ids) _numbers.ReceiveRow(id);
            var shown = _lines.Where(l => _told.ContainsKey(l.Id)).ToDictionary(l => l.Id);
            Line AtId(int id) => shown.TryGetValue(id, out Line line) ? line : null;
            int last = ids.Last();
            bool newLine = last < 0 && !_gone.Contains(last) && !_lines.Any(l => l.Id == last);
            bool begin = ids.Count == 1 && newLine;
            bool append = copied != null && newLine && Part.Words != null;
            var run = new PasteRun { Number = number, Header = columns[0], First = ids.Select(AtId).FirstOrDefault(l => l != null),
                Name = copied == null ? "Fill down" : "Paste" };
            if (copied != null) _warning = null;
            ForgetRejected();
            if (copied?.Busy == true) { RejectBlock(run, _words.ClipboardBusy); return; }
            if (copied != null && string.IsNullOrEmpty(copied.Text)) { Tell(number, CellState.Written, null, Nothing); return; }
            // A saved row of the previous choice still exists, but is no longer on the page.
            if (Part.DraftChoice != null && ids.Any(id => AtId(id) == null && SheetRowOf(id) != 0))
            {
                Tell(number, CellState.Refused, copied == null ? LateFill : LatePaste, Nothing);
                return;
            }
            if (run.First == null && !begin) { Tell(number, CellState.Refused, RowGone, Nothing); return; }
            // On the new-row line alone, what is pasted takes the place of what was typed there.
            if (append && !begin && DraftToFinish?.Row == last) { RejectBlock(run, DraftReason(_open)); return; }
            string off = ReadOnlyWords;
            if (off != null) { RejectBlock(run, off); return; }

            List<string[]> block = copied == null ? null : TablePaste.ClipboardBlock(copied.Text);
            // Another program has the clipboard since the page looked at it: these are not the columns it named.
            if (fields != null && block.Any(line => line.Length != headers.Count)) { RejectBlock(run, _words.ClipboardBusy); return; }
            // A block that starts a new row goes below the table, whatever the order.
            if (late && !begin && (copied == null ? ids.Count == 1 : block.Count > ids.Count))
            {
                RejectBlock(run, copied == null ? LateFill : LatePaste);
                return;
            }

            TableEditorRow source = null;
            if (copied == null)
            {
                if (ids.Count == 1)
                {
                    int index = Array.IndexOf(_toldOrder, ids[0]);
                    if (index <= 0) { Tell(number, CellState.Written, null, Nothing); return; }
                    source = shown[_toldOrder[index - 1]].Row;
                }
                else
                {
                    source = AtId(ids[0])?.Row;
                    ids.RemoveAt(0);
                    run.First = ids.Select(AtId).FirstOrDefault(l => l != null);
                    if (source == null || run.First == null) { Tell(number, CellState.Refused, RowGone, Nothing); return; }
                }
            }

            int width = columns.Count, height = ids.Count;
            columns.AddRange(Headers.SkipWhile(h => h != columns.Last()).Skip(1).Except(columns).ToArray());
            var targets = ids.Select(id => AtId(id)?.Row).ToList();
            // Count the new-row line in the selection height, but let the planner insert there.
            // A null target inside the list is reserved for a deleted row.
            if (append || begin) targets.RemoveAt(targets.Count - 1);
            else targets.AddRange(Rows.SkipWhile(id => id != ids.Last()).Skip(1).Except(ids).Select(id => shown[id].Row));
            var plan = TablePaste.Plan(Part.Schema, _cells, columns, targets, height, width,
                block, copied?.Exact, _words, source, canAdd: Part.Words != null, fields: fields);
            var lines = shown.Values.ToDictionary(l => l.Row);
            if (plan.Refusal != null)
            {
                if (plan.Refusal.Row != null)
                {
                    run.First = lines[plan.Refusal.Row];
                    run.Header = plan.Refusal.Header;
                }
                RejectBlock(run, plan.Refusal.Message);
                return;
            }

            // A delete queued behind an insert has no delete ticket yet. Its row still says Added.
            var deleting = plan.Covered.FirstOrDefault(at => lines[at.Row].Delete != null);
            if (deleting.Row != null)
            {
                run.First = lines[deleting.Row];
                run.Header = deleting.Header;
                RejectBlock(run, _words.DeletingRowLocked);
                return;
            }

            var now = new Edit { Paste = run };
            var later = new Edit { Paste = run };
            now.Numbers.Add(number);
            later.Numbers.Add(number);
            var taken = new HashSet<Typing>();
            foreach (var at in plan.Covered)
            {
                Line line = lines[at.Row];
                CloseDraft(line, at.Header);
                Typing cell = TypingOf(line, at.Header);
                Edit edit = line.State == RowState.Adding ? later : now;
                if (cell.Open.Count > 0) taken.Add(cell);
                edit.Took.Add(new Was { Cell = cell, Number = number, Newest = cell.Newest, Refused = cell.Refused,
                    Reason = cell.Reason, Waited = cell.Open.LastOrDefault() });
                cell.Newest = number;
                cell.Refused = cell.Reason = null;
            }
            // A value that waits is taken over, though it is the same: its own edit can still be refused, or gives way to this one.
            // In a new row it is the user's from now on, though Add had copied the same.
            var same = plan.Covered.Where(at => (taken.Contains(TypingOf(lines[at.Row], at.Header)) || lines[at.Row].State == RowState.New) && !plan.Edits.Any(e => e.Row == at.Row && e.Header == at.Header))
                .Select(at => new CellEditedEventArgs(at.Row, at.Header, at.Row[at.Header], at.Row[at.Header]));
            foreach (var change in plan.Edits.Concat(same.ToList()))
            {
                Line line = lines[change.Row];
                line.Reason = null;
                if (line.State == RowState.New)
                {
                    now.Local.Add((line, change.Header, change.Before, line.Typed[change.Header].Entered));
                    SetLocal(line, change.Header, change.After);
                    continue;
                }
                Edit edit = line.State == RowState.Adding ? later : now;
                var part = new Piece { Line = line, Header = change.Header, Edit = edit, Value = change.After,
                    Pasted = change.After.IsBlank ? null : _cells.OpeningText(change.Header, change.After) };
                edit.Parts.Add(part);
                if (edit == later)
                {
                    line.Typed[change.Header].Open.Add(part);
                    line.Row.Set(change.Header, change.After);
                }
            }
            foreach (Line line in now.Local.Select(c => c.Line).Distinct())
                if (HoldsValue(line) && (line.Sent || now.Local.Any(c => c.Line == line && !line.Row[c.Header].IsBlank)))
                    now.Inserts.Add(line);
            foreach (var values in plan.Inserted.Where(v => v.Values.Any(value => !value.IsBlank)))
            {
                Line line = Begin(append && now.Created.Count == 0 ? last : ++_lastId);
                // Only the first one has the page's id, which says what part the paste was made in.
                if (append && now.Created.Count > 0) line.Began = now.Created[0].Began;
                if (run.First == null) run.First = line;
                foreach (var field in values) line.Row.Set(field.Key, field.Value);
                now.Created.Add(line);
                now.Inserts.Add(line);
            }
            if (begin && run.First != null) CloseDraft(run.First, run.Header);
            string warning = plan.Warning(_words);
            if (warning != null && run.First != null)
                _warning = new TableMarks.PasteWarning(run.First.Row, run.Header, warning, _words);
            run.Remaining = 1;
            if (later.Parts.Count > 0)
            {
                run.Remaining++;
                _pastes.Add(later);
            }
            if (now.Parts.Count + now.Inserts.Count > 0) Send(0, now, run.Name);
            else EndPaste(now, null, null, null);
        }

        /// <summary>
        /// Takes the sign of a paste or fill that was refused as a whole off its cell, as the next typed edit does, and tells it: an
        /// undo or redo is no edit of this table's, and can change none of its cells.
        /// </summary>
        public void ForgetRefusedBlock()
        {
            if (_disposed || _rejected == null) return;
            ForgetRejected();
            TellChange();
        }

        private void ForgetRejected()
        {
            if (_rejected != null && _rejected.Refused == null) _rejected.Reason = null;
            _rejected = null;
        }

        private void RejectBlock(PasteRun run, string words)
        {
            if (run.First != null)
            {
                var cell = TypingOf(run.First, run.Header);
                // A text that was refused here before keeps its own reason: the answer has this one.
                if (cell.Newest <= run.Number && cell.Refused == null)
                {
                    cell.Reason = words;
                    _rejected = cell;
                }
            }
            Tell(run.Number, CellState.Refused, words, run.First == null ? Nothing : new[] { (run.First, run.Header) });
        }

        private void WaitForPaste(PasteRun run)
        {
            if (run.Waiting) { TellChange(); return; }
            run.Waiting = true;
            Tell(run.Number, CellState.Waiting, null, Nothing);
        }

        private void FinishPaste(Edit edit)
        {
            if (_disposed) return;
            foreach (Piece part in edit.Parts.ToArray())
            {
                Line line = part.Line;
                Typing cell = line.Typed[part.Header];
                cell.Open.Remove(part);
                part.Replaced = !edit.Numbers.Contains(cell.Newest);
                line.Row.Set(part.Header, cell.Value);
                if (!edit.Numbers.Contains(cell.Newest) || !_lines.Contains(line) || line.Delete != null || cell.Value == part.Value)
                    edit.Parts.Remove(part);
                else if (line.Row.IsNew)
                {
                    SetLocal(line, part.Header, part.Value);
                    edit.Parts.Remove(part);
                    edit.Failure = line.Reason ?? NotSaved;
                }
            }
            if (edit.Parts.Count > 0) Send(0, edit, edit.Paste.Name);
            else EndPaste(edit, edit.Failure, null, null);
        }

        private void EndPaste(Edit edit, string words, EditTicket ticket, TableStep step)
        {
            PasteRun run = edit.Paste;
            words = words ?? edit.Failure;
            run.Written |= ticket?.PartlyWritten == true || ticket?.Status == EditStatus.Written;
            bool rollback = words != null && !edit.Waited && ticket?.PartlyWritten != true;
            if (rollback)
            {
                foreach (Line line in edit.Created) _lines.Remove(line);
            }
            EndLocalClear(edit, !rollback);
            if (words != null)
            {
                run.Failure = run.Failure ?? words;
                var named = NamedBy(ticket, step, edit);
                var saved = new HashSet<Typing>(edit.Parts.Where(p => ticket?.OutcomeOf(p.Set) == PartOutcome.Written)
                    .Select(p => p.Line.Typed[p.Header]));
                edit.Took.RemoveAll(w => saved.Contains(w.Cell));
                Restore(edit, words);
                foreach (Piece part in named)
                {
                    Typing cell = part.Line.Typed[part.Header];
                    if (cell.Newest <= run.Number && !saved.Contains(cell) && cell.Refused == null) cell.Reason = words;
                }
                if (named.Count == 0 && ticket?.PartlyWritten != true)
                {
                    // A later step starts at its own first cell. An earlier written cell is already saved.
                    Piece start = edit.Parts.FirstOrDefault();
                    Line line = edit.Waited || run.Written ? start?.Line : run.First;
                    if (line != null)
                    {
                        Typing first = TypingOf(line, edit.Waited || run.Written ? start.Header : run.Header);
                        if (first.Newest <= run.Number && first.Refused == null) first.Reason = words;
                    }
                }
                foreach (Piece part in edit.Parts.Where(p => p.Text != null))
                {
                    Typing cell = part.Line.Typed[part.Header];
                    if (!edit.Numbers.Contains(cell.Newest) || saved.Contains(cell)) continue;
                    cell.Refused = part.Text;
                    cell.Reason = words;
                }
            }
            foreach (int number in edit.Numbers.Skip(1))
                Tell(number, words == null ? CellState.Written : CellState.Refused, words, CellsOf(edit));
            if (--run.Remaining > 0) { WaitForPaste(run); return; }
            if (run.Failure != null && run.Written) run.Failure += " " + _words.PartlyWritten;
            Tell(run.Number, run.Failure == null ? CellState.Written : CellState.Refused, run.Failure, Nothing);
        }

        private void EndLocalClear(Edit edit, bool written)
        {
            foreach (var local in edit.Local)
            {
                if (written) DropEmpty(local.Line);
                else if (local.Line.State == RowState.New && edit.Numbers.Contains(local.Line.Typed[local.Header].Newest))
                    SetLocal(local.Line, local.Header, local.Value, local.Entered);
            }
        }

        private void FinishClear(Edit edit)
        {
            if (_disposed) return;
            foreach (Piece part in edit.Parts.ToArray())
            {
                Line line = part.Line;
                Typing cell = TypingOf(line, part.Header);
                cell.Open.Remove(part);
                if (!edit.Numbers.Contains(cell.Newest) || !_lines.Contains(line) || line.Delete != null || line.Row.IsNew || cell.Value.IsBlank)
                {
                    edit.Parts.Remove(part);
                    if (edit.Numbers.Contains(cell.Newest) && line.State == RowState.New)
                    {
                        edit.Local.Add((line, part.Header, cell.Value, cell.Entered));
                        SetLocal(line, part.Header, CellValue.Empty);
                    }
                    else line.Row.Set(part.Header, cell.Value);
                }
            }
            SendClear(edit);
        }

        private void SendClear(Edit edit)
        {
            foreach (Line line in edit.Local.Select(c => c.Line).Distinct())
                if (IsReady(line)) edit.Inserts.Add(line);
            if (edit.Inserts.Count > 0) Send(0, edit, "Clear");
            else if (edit.Parts.Count > 0) Send(0, edit, edit.Parts.Count == 1 ? "Edit " + edit.Parts[0].Header : "Clear");
            else
            {
                EndLocalClear(edit, true);
                foreach (int number in edit.Numbers) Tell(number, CellState.Written, null, Nothing);
            }
        }

        /// <summary>Raised when a row moves on the sheet.</summary>
        public event EventHandler Moved;

        /// <summary>The current sheet position, or zero for a missing or unsaved row.</summary>
        public int SheetRowOf(int row) => _lines.FirstOrDefault(l => l.Id == row)?.Row.SheetRow ?? 0;

        /// <summary>The visible id of a project row, or zero when it is not shown.</summary>
        public int RowId(RowRef named)
        {
            if (!_edits.Current.Tables.TryGetValue(Part.Schema.TableId, out TableSnapshot table)) return 0;
            RowSnapshot row = TableRows.Find(table, named);
            return row == null ? 0 : _lines.FirstOrDefault(line => line.Row.SheetRow == row.SheetRow && _told.ContainsKey(line.Id))?.Id ?? 0;
        }

        /// <summary>What stands beside each shown row.</summary>
        public IReadOnlyDictionary<int, ShownRow> States { get; private set; } = new Dictionary<int, ShownRow>();

        private string ReadOnlyWords
        {
            get
            {
                if (!_edits.ReadOnly) return null;
                string reason = _readOnlyReason?.Invoke();
                return string.IsNullOrWhiteSpace(reason) ? "The project is read-only, so the window only shows it." : reason;
            }
        }

        /// <summary>Why Add is off, or null when the table takes rows.</summary>
        public string AddReason => ReadOnlyWords ?? (Part.Words == null ? "This table takes no new rows." : null);

        /// <summary>Why this row cannot be deleted, or null.</summary>
        public string DeleteReason(int row) => ReadOnlyWords ?? DeleteOff(_lines.FirstOrDefault(l => l.Id == row));

        private string DeleteOff(Line line) => line == null ? RowGone : Part.Schema.KeyHeaders.Count == 0 ? _words.OneRowRule :
            line.Delete != null ? _words.AlreadyDeleting : null;

        /// <summary>Checks whether the project became writable or read-only.</summary>
        public void FollowReadOnly() => TellChange();

        // The part that a new row belongs to: the one that the page showed as it gave out the id, or the user's own choice if that came last.
        private TablePart PartOf(int id) => _replaced.Count == 0 || _replaced.Last().Own ? Part
            : _replaced.Where(r => id < 0 && id > r.Above).Select(r => r.Part).FirstOrDefault() ?? Part;

        private static bool SameChoice(TablePart began, TablePart part) =>
            string.Equals(began.DraftChoice, part.DraftChoice, StringComparison.OrdinalIgnoreCase);

        private static bool ShownIn(Line line, TablePart part) => line.Row.IsNew
            ? SameChoice(line.Began, part)
            : part.Shows == null || part.Shows(ProjectsOwn(line));

        private Line Begin(int id)
        {
            var values = Part.Schema.Columns.ToDictionary(c => c.Header, c => CellValue.Empty, TableHeaders.Comparer);
            var line = new Line(id, new TableEditorRow("", 0, values)) { Began = _drafts.TryGetValue(id, out TablePart part) ? part : PartOf(id) };
            _drafts.Remove(id);
            _lines.Add(line);
            return line;
        }

        /// <summary>Adds a row, writing a copy immediately when requested. Returns its id, or zero when Add is off.</summary>
        public int Add()
        {
            if (AddReason != null)
            {
                FollowReadOnly();
                return 0;
            }
            int id = ++_lastId;
            if (!AddLine(id, 0)) TellChange();
            return _lines.Any(l => l.Id == id) ? id : 0;
        }

        /// <summary>Adds the row that the page made at a press on Add. A copied row can be sent as one edit.</summary>
        /// <param name="number">The edit's number, above every one before it.</param>
        /// <param name="row">The page's own id for the row, below zero.</param>
        /// <exception cref="ArgumentOutOfRangeException">The number is not above the highest one, or the id is not below zero. Nothing is added.</exception>
        public void Add(int number, int row)
        {
            if (row >= 0) throw new ArgumentOutOfRangeException(nameof(row), row, "A row that the page makes has a number below zero.");
            _numbers.Receive(number);
            _numbers.ReceiveRow(row);
            bool there = _lines.Any(l => l.Id == row);
            string off = AddReason ?? (there || _gone.Contains(row) ? RowGone : null);
            if (off == null)
            {
                if (AddLine(row, number)) return;
            }
            // What was typed in it is on its way, and makes no row of its own.
            else if (!there) Retire(row);
            Tell(number, off == null ? CellState.Written : CellState.Refused, off, Nothing);
        }

        // True when the insert owns the answer to Add.
        private bool AddLine(int id, int number)
        {
            Line line = Begin(id);
            var part = line.Began;
            Line last = _lines.LastOrDefault(l => l.Row.Values.Values.Any(v => !v.IsBlank) && ShownIn(l, part));
            line.Asked = true;
            if (part.AddCopiesLast && part.RowsBeside != null) line.Row.CopiedFrom = last?.Row;
            foreach (var pair in part.AddedRow(last?.Row.Values)) line.Row.Set(pair.Key, pair.Value);
            if (!part.WriteCopy || !HoldsValue(line)) return false;
            line.Row.ImmediateCopy = true;
            Insert(number, new[] { line }, null, null);
            return true;
        }

        private static void SetLocal(Line line, string header, CellValue value, bool entered = true)
        {
            line.Row.Set(header, value);
            if (!line.Typed.TryGetValue(header, out Typing cell)) return;
            cell.Project = value;
            cell.Entered = entered && !value.IsBlank;
            cell.Reason = cell.Refused = null;
        }

        /// <summary>Tracks the row under the cursor, or zero when the cursor leaves this table.</summary>
        public void SelectRow(int row)
        {
            if (_cursor == row) return;
            int before = _cursor;
            _cursor = row;
            if (!States.TryGetValue(before, out ShownRow shown) || shown.State != RowState.New) return;
            Line previous = _lines.FirstOrDefault(l => l.Id == before);
            if (previous?.Row.Read != null && DropEmpty(previous))
            {
                Retire(previous.Id);
                TellChange();
            }
        }

        private bool DropEmpty(Line line)
        {
            if (Part.KeepsRow) return false;
            // Add stays until deleted. A previously saved row stays only until the cursor leaves.
            if (line.Asked && (line.Row.Read == null || line.Id == _cursor) && Part.Schema.KeyHeaders.Count > 0) return false;
            if (line.State != RowState.New || line.Typed.Values.Any(c => c.Refused != null) || HoldsValue(line)) return false;
            _lines.Remove(line);
            return true;
        }

        // What the page fills in itself is no value of the user's.
        private static bool HoldsValue(Line line) =>
            line.Row.Values.Any(v => !v.Value.IsBlank && !line.Began.Filled.Contains(v.Key, TableHeaders.Comparer));

        private void Retire(int id)
        {
            if (id < 0) _gone.Add(id);
            _drafts.Remove(id);
            if (_open?.Row == id) _open = null;
        }

        /// <summary>Deletes the named rows in one step, leaving out missing and locked rows.</summary>
        public void Delete(int number, IEnumerable<int> rows)
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            int[] ids = rows.Distinct().ToArray();
            _numbers.Receive(number);
            ForgetRejected();
            foreach (int id in ids) _numbers.ReceiveRow(id);
            string reason = ReadOnlyWords;
            var edit = new Edit();
            edit.Numbers.Add(number);
            var ready = new List<Line>();
            if (reason == null)
            {
                foreach (int id in ids)
                {
                    Line line = _lines.FirstOrDefault(l => l.Id == id);
                    if (line == null) { Retire(id); continue; }
                    string off = DeleteOff(line);
                    if (off != null) { reason = reason ?? off; continue; }
                    line.Reason = null;
                    edit.Deletes.Add(line);
                    if (line.State == RowState.New)
                    {
                        Retire(id);
                        _lines.Remove(line);
                        continue;
                    }
                    line.DeleteAfterInsert = line.State == RowState.Adding;
                    if (line.DeleteAfterInsert) edit.Remaining++;
                    else ready.Add(line);
                    line.Delete = edit;
                }
            }
            if (ready.Count > 0)
            {
                edit.Remaining++;
                SendDelete(edit, ready);
            }
            else if (edit.Remaining > 0) Tell(number, CellState.Waiting, null, Nothing);
            else if (edit.Deletes.Count == 0 && reason != null) Tell(number, CellState.Refused, reason, Nothing);
            else Tell(number, CellState.Written, null, Nothing);
        }

        private void SendDelete(Edit edit, List<Line> lines)
        {
            _sending = true;
            _deleting = edit;
            try { _steps.Delete(lines.Select(l => l.Row).ToList()); }
            finally { _sending = false; _deleting = null; }
        }

        private void EndDelete(Edit edit, string words)
        {
            edit.Failure = edit.Failure ?? words;
            bool waits = --edit.Remaining > 0;
            Tell(edit.Numbers[0], waits ? CellState.Waiting : edit.Failure == null ? CellState.Written : CellState.Refused, waits ? null : edit.Failure, Nothing);
        }

        // A single step can place rows apart. The service can read one back while another still waits.
        internal void InsertRows(int number, IReadOnlyList<(int Id, string Header, CellValue Value)> rows)
        {
            var used = new HashSet<int>(_lines.Select(l => l.Id));
            if (rows.Count == 0 || rows.Any(r => r.Id >= 0 || _gone.Contains(r.Id) || !used.Add(r.Id) ||
                r.Value.IsBlank || _cells.WorkedOut(ColumnOf(r.Header))))
                throw new ArgumentException("Each insert needs a fresh page id and a value in an editable column.", nameof(rows));
            _numbers.Receive(number);
            if (AddReason != null)
            {
                Tell(number, CellState.Refused, AddReason, Nothing);
                return;
            }
            var lines = new List<Line>();
            foreach (var row in rows)
            {
                _numbers.ReceiveRow(row.Id);
                var line = Begin(row.Id);
                line.Row.Set(row.Header, row.Value);
                lines.Add(line);
            }
            Insert(number, lines, null, null);
        }

        private NewRowFill FillNewRow(NewRowRead read)
        {
            NewRowFill fill = _filling.Began.NewRow?.Invoke(read);
            // Put a replacement back between its neighbours.
            if (_filling.EmptyAt == 0 || read.Table == null) return fill;
            return new NewRowFill(fill?.Values ?? new Dictionary<string, CellValue>(),
                _filling.EmptyAt - read.Table.HeaderRow - 1);
        }

        private void Insert(int number, IEnumerable<Line> lines, string header, string text)
        {
            var step = new TableStep(header == null ? "Edit" : "Edit " + header);
            var edit = new Edit();
            edit.Numbers.Add(number);
            foreach (Line line in lines)
            {
                _filling = line;
                _steps.Insert(step, line.Row);
                line.Sent = true;
                edit.Inserts.Add(line);
                if (header != null) edit.Parts.Add(new Piece { Line = line, Header = header, Text = text, Edit = edit, Value = line.Row[header] });
            }
            _sent.Add(step, edit);
            _sending = true;
            try { _steps.Send(step); }
            finally { _sending = false; }
        }

        private void QueueValue(Line line, int number, string header, string text, CellValue value)
        {
            var edit = new Edit();
            edit.Numbers.Add(number);
            var part = new Piece { Edit = edit, Line = line, Header = header, Text = text, Value = value };
            line.Later.Add(part);
            edit.Parts.Add(part);
            TypingOf(line, header).Open.Add(part);
            line.Row.Set(header, value);
            Tell(number, CellState.Waiting, null, CellsOf(edit));
        }

        private void FollowInsert(Line line)
        {
            if (line.Later.Count == 0 && !line.DeleteAfterInsert) return;
            if (line.Row.IsNew || line.Delete != null || !_lines.Contains(line)) FinishLater(line);
            // Only a delete requested before the insert ended is ours to post. A later one sends itself.
            if (line.DeleteAfterInsert)
            {
                line.DeleteAfterInsert = false;
                if (!_lines.Contains(line)) EndDelete(line.Delete, null);
                else _later(() =>
                {
                    if (_disposed) return;
                    if (_lines.Contains(line)) SendDelete(line.Delete, new List<Line> { line });
                    else EndDelete(line.Delete, null);
                });
            }
            else if (line.Later.Count > 0) _later(() => { if (!_disposed) FinishLater(line); });
        }

        private void FinishLater(Line line)
        {
            // Each waiting cell keeps its number, but all the values still needed travel in one undo step.
            var edit = new Edit();
            foreach (Piece part in line.Later.ToArray())
            {
                line.Later.Remove(part);
                Typing cell = TypingOf(line, part.Header);
                cell.Open.Remove(part);
                int number = part.Edit.Numbers[0];
                if (line.Row.IsNew && cell.Newest == number)
                {
                    // A clear from before this value can still wait for its turn, and does not count over it.
                    cell.Open.Clear();
                    cell.Project = part.Value;
                    cell.Entered = !part.Value.IsBlank;
                }
                if (line.Row.IsNew || line.Delete != null || !_lines.Contains(line) || cell.Newest != number || cell.Project == part.Value)
                {
                    part.Replaced = cell.Newest != number;
                    line.Row.Set(part.Header, cell.Value);
                    Tell(number, CellState.Written, null, CellsOf(part.Edit));
                }
                else
                {
                    edit.Numbers.Add(number);
                    part.Edit = edit;
                    edit.Parts.Add(part);
                }
            }
            if (edit.Parts.Count > 0) Send(0, edit, "Edit");
        }

        private static readonly (Line, string)[] Nothing = new (Line, string)[0];

        private static Typing TypingOf(Line line, string header)
        {
            if (!line.Typed.TryGetValue(header, out Typing cell)) line.Typed.Add(header, cell = new Typing { Project = line.Row[header] });
            return cell;
        }

        // An empty sheet row is absent from a snapshot but would still be saved to the file. Remove it in
        // the clear's own batch. A named row must still pass the usual key checks, and extra cells count too.
        private void EraseRows(Edit edit, TableStep step)
        {
            // Without a cursor this is a cell edit only. Undo then locates the original cell by sheet row.
            if (_cursor == 0 || edit.Paste != null || Part.Schema.KeyHeaders.Count == 0 ||
                _edits.IsUnread(Part.Schema.TableId) || !edit.Parts.Any(p => p.Value.IsBlank)) return;
            foreach (var group in edit.Parts.GroupBy(p => p.Line))
            {
                Line line = group.Key;
                TableEditorRow row = line.Row;
                if (row.IsNew || row.Key.Length != 0 || row.Read == null || group.Any(p => !p.Value.IsBlank) ||
                    line.Typed.Values.Any(c => c.Open.Count != 0)) continue;
                var cleared = new HashSet<string>(group.Select(p => p.Header), TableHeaders.Comparer);
                if (row.Values.Any(v => !v.Value.IsBlank && !cleared.Contains(v.Key))) continue;
                // Only the first occurrence of a header is editable.
                if (row.ReadHeaders.Where((h, i) => !cleared.Remove(TableHeaders.Normalize(h)) && !row.Read.At(i).IsBlank).Any()) continue;
                step.Batch.DeleteRow(Part.Schema.TableId, TableSteps.RefOf(row));
                RowDelete erased = step.Batch.Deletes.Last();
                foreach (Piece part in group) part.Erased = erased;
                line.Delete = edit;
            }
        }

        private void Send(int number, Edit edit, string name)
        {
            if (number != 0) edit.Numbers.Add(number);
            var step = new TableStep(name) { IsBlockEdit = edit.Paste != null };
            _sent.Add(step, edit);
            _sending = true;
            try
            {
                foreach (Line line in edit.Inserts)
                {
                    _filling = line;
                    _steps.Insert(step, line.Row);
                    line.Sent = true;
                }
                EraseRows(edit, step);
                foreach (Piece part in edit.Parts)
                {
                    if (part.Erased == null)
                    {
                        var cell = new CellEdit(part.Line.Row, part.Header, part.Line.Row[part.Header], part.Value);
                        _steps.Set(step, cell);
                        part.Set = cell.Part;
                    }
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

        bool ITableStepsOwner.Has(TableEditorRow row) => _lines.Any(l => l.Row == row);

        void ITableStepsOwner.FillRow(TableEditorRow row, IReadOnlyDictionary<string, CellValue> values)
        {
            foreach (var pair in values) row.Set(pair.Key, pair.Value);
        }

        void ITableStepsOwner.RowWaits(TableEditorRow row, RowPending pending) => row.Pending = pending;

        bool ITableStepsOwner.RowAdded(TableEditorRow row, RowRef at)
        {
            row.Key = at.Key ?? "";
            row.SheetRow = at.SheetRow;
            return true;
        }

        void ITableStepsOwner.RowLeft(TableEditorRow row)
        {
            Line line = _lines.FirstOrDefault(l => l.Row == row);
            if (line == null) return;
            Retire(line.Id);
            _lines.Remove(line);
        }

        void ITableStepsOwner.InsertRefused(TableEditorRow row, string words) { }

        void ITableStepsOwner.DeleteRefused(TableEditorRow row, string words) { }

        void ITableStepsOwner.StepRefused(EditTicket ticket) { }

        void ITableStepsOwner.StepAnswered(EditTicket ticket, TableStep step, string words)
        {
            Edit edit = EditOf(step);
            _sent[step] = edit;
            if (ticket.Status == EditStatus.Waiting)
            {
                // Older steps can have ended while this one was sent, and their read was kept back for it.
                TakeKeptRead();
                edit.Waited = true;
                if (edit.Paste != null) WaitForPaste(edit.Paste);
                else foreach (int number in edit.Numbers) Tell(number, CellState.Waiting, null, CellsOf(edit));
                return;
            }
            // The service's own words for a store that threw are for the log.
            if (words != null && _edits.ReadOnly) words = ReadOnlyWords;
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
            Edit edit = EditOf(step);
            _sent.Remove(step);
            if (step.Deletes.Count > 0)
            {
                foreach (Line line in edit.Deletes.Where(l => step.Deletes.Contains(l.Row)))
                {
                    line.Delete = null;
                    line.Row.Pending = RowPending.None;
                    line.Reason = words;
                }
                TakeKeptRead();
                EndDelete(edit, words);
                return;
            }
            // The step's cells end before a read that was kept back is taken: a row
            // with no name is told by what it holds, and so by what this step wrote in it.
            bool unread = _touched || _edits.IsUnread(Part.Schema.TableId);
            // The typed cell of a new row is no cell of the step: it goes with its insert.
            foreach (Piece part in edit.Parts)
            {
                if (part.Set == null && part.Erased == null) continue;
                if (!part.Line.Typed.TryGetValue(part.Header, out Typing cell)) continue;
                cell.Open.Remove(part);
                PartOutcome? outcome = part.Erased == null ? ticket?.OutcomeOf(part.Set) : ticket?.OutcomeOf(part.Erased);
                part.Replaced = outcome == PartOutcome.Replaced;
                // What was read after the write is what the project holds. Until it is read back, it holds what was written.
                if (unread && outcome == PartOutcome.Written) cell.Project = part.Value;
                part.Line.Row.Set(part.Header, cell.Value);
            }
            if (step.Batch.Deletes.Count != 0)
            {
                foreach (var erased in edit.Parts.Where(p => p.Erased != null).GroupBy(p => p.Line))
                {
                    Line line = erased.Key;
                    line.Delete = null;
                    if (ticket?.OutcomeOf(erased.First().Erased) != PartOutcome.Written) continue;
                    if (line.Id == _cursor) KeepEmpty(line, step.Batch.Deletes.Count(d => d.Row.SheetRow < line.Row.SheetRow));
                    else
                    {
                        _lines.Remove(line);
                        Retire(line.Id);
                    }
                }
                TakeKeptRead();
            }
            if (edit.Inserts.Count > 0)
            {
                foreach (Line line in edit.Inserts)
                {
                    line.Row.Pending = line.Delete == null ? RowPending.None : RowPending.Deleted;
                    if (!line.Row.IsNew) continue;
                    if (line.Delete != null || line.Row.ImmediateCopy)
                    {
                        _lines.Remove(line);
                        Retire(line.Id);
                        continue;
                    }
                    if (edit.Paste == null) RefuseInsert(line, edit, words, ticket);
                    else if (edit.Waited || ticket?.PartlyWritten == true) line.Reason = words;
                }
                TakeKeptRead();
                if (edit.Local.Count > 0 && edit.Paste == null) EndCells(edit, words, ticket, step);
                if (edit.Paste == null)
                    foreach (int number in edit.Numbers) Tell(number, words == null ? CellState.Written : CellState.Refused, words, CellsOf(edit));
                foreach (Line line in edit.Inserts) FollowInsert(line);
                foreach (Edit clear in _clears.Where(c => c.Parts.All(p => p.Line.State != RowState.Adding)).ToList())
                {
                    _clears.Remove(clear);
                    _later(() => FinishClear(clear));
                }
                foreach (Edit paste in _pastes.Where(p => p.Parts.All(c => c.Line.State != RowState.Adding)).ToList())
                {
                    _pastes.Remove(paste);
                    _later(() => FinishPaste(paste));
                }
                if (edit.Paste == null) return;
            }
            if (edit.Paste != null)
            {
                EndPaste(edit, words, ticket, step);
                return;
            }
            EndCells(edit, words, ticket, step);
            foreach (int number in edit.Numbers) Tell(number, words == null ? CellState.Written : CellState.Refused, words, CellsOf(edit));
        }

        private void EndCells(Edit edit, string words, EditTicket ticket, TableStep step)
        {
            EndLocalClear(edit, words == null);
            if (words != null && !_edits.ReadOnly) Refuse(edit, words, NamedBy(ticket, step, edit));
        }

        private void RefuseInsert(Line line, Edit edit, string words, EditTicket ticket)
        {
            line.Reason = words;
            if (ticket == null) return;
            foreach (TableProblem problem in ticket.Problems)
            {
                if (edit.Inserts.Count > 1 && !TableReading.KeyComparer.Equals(problem.Key, TableReading.KeyOf(Part.Schema, line.Row.Values))) continue;
                string header = problem.Header;
                if (header == null && Part.Schema.KeyHeaders.Count == 1 && problem.Kind == TableProblemKind.DuplicateKey) header = Part.Schema.KeyHeaders[0];
                if (header == null || _cells.WorkedOut(header)) continue;
                Typing cell = TypingOf(line, header);
                if (cell.Newest > edit.Numbers[0]) continue;
                Piece typed = edit.Parts.FirstOrDefault(p => p.Line == line && p.Header == header);
                string text = typed?.Text ?? _cells.OpeningText(header, line.Row[header]);
                SetLocal(line, header, CellValue.Empty);
                cell.Refused = text;
                cell.Reason = words;
            }
        }

        /// <summary>
        /// Marks the cells of an edit that was refused, where they are still that edit's: with the text that was typed, or, where they
        /// were cleared, as they were before, with the reason on those that the refusal names, or on all where it names none.
        /// </summary>
        private static void Refuse(Edit edit, string words, IReadOnlyList<Piece> named)
        {
            foreach (Piece part in edit.Parts)
            {
                Typing cell = part.Line.Typed[part.Header];
                if (!edit.Numbers.Contains(cell.Newest) || (part.Text == null && named.Count > 0 && !named.Contains(part))) continue;
                if (part.Text != null) cell.Refused = part.Text;
                cell.Reason = words;
            }
            Restore(edit, words);
        }

        private static void Restore(Edit edit, string words)
        {
            foreach (Was was in edit.Took.Where(w => w.Cell.Newest == w.Number))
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
            string text = was.Waited.Text ?? was.Waited.Pasted;
            if (text != null) return (text, words);
            Was earlier = was.Waited.Edit.Took.FirstOrDefault(took => took.Cell == was.Cell);
            return earlier == null ? (null, was.Reason) : Before(earlier, words);
        }

        /// <summary>The cells that a refusal names: by the sheet row they were sent with, or by where they stand now for a step that waited.</summary>
        private static IReadOnlyList<Piece> NamedBy(EditTicket ticket, TableStep step, Edit edit)
        {
            if (ticket == null) return new Piece[0];
            List<Piece> Named(Func<int, int> sheetRow) => edit.Parts.Where((part, i) => ticket.Problems.Any(problem => problem.SheetRow == sheetRow(i)
                && (problem.Header == null || TableHeaders.Comparer.Equals(problem.Header, part.Header)))).ToList();
            List<Piece> sent = step.Batch.Deletes.Count == 0
                ? Named(i => step.Cells[i].Part.Row.SheetRow)
                : Named(i => (edit.Parts[i].Set?.Row ?? edit.Parts[i].Erased.Row).SheetRow);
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
            news.Part |= newPart;
            if (news.Any) Answered?.Invoke(this, TableAnswer.ToChange(news));
        }

        private void OnFindings(object sender, FindingsChanged change)
        {
            // While an edit is being sent, they go with its answer.
            if (!_sending && !AwaitingRows()) TellChange();
        }

        /// <summary>What is not as it was told last. It counts as told from now on.</summary>
        private News Changes()
        {
            List<Line> shown = _lines.Where(line => ShownIn(line, Part)).ToList();
            List<TableEditorRow> rows = shown.Select(line => line.Row).ToList();
            // A table whose rows' faults come with the project's findings says each of them once (#1887).
            TableMarks read = TableMarks.Problems(rows, Headers, Part.FaultsInFindings && _findings != null ? _problems.Where(p => p.Key == null) : _problems, _words);
            TableMarks found = TableMarks.Findings(Part.Schema, rows, Headers, _findings?.Current.Findings ?? new Finding[0], _words);

            string add = AddReason;
            var news = new News { AddReason = add, AddChanged = _toldAdd != add };
            news.Part = !_toldCopied.SequenceEqual(CopiedColumns);
            _toldCopied = CopiedColumns;
            if (CopiedColumns.Contains(string.Empty) || ExtraFields.Count != 0)
            {
                var places = Enumerable.Range(0, CopiedColumns.Count).Where(i => CopiedColumns[i].Length == 0).ToArray();
                var extra = new Dictionary<int, string[]>();
                if (places.Length != 0)
                    foreach (Line line in shown)
                    {
                        var values = places.Select(i => TablePaste.ExtraField(_cells, line.Row, i)).ToArray();
                        if (values.All(string.IsNullOrEmpty)) continue;
                        extra.Add(line.Id, values);
                        news.Part |= !ExtraFields.TryGetValue(line.Id, out string[] before) || !values.SequenceEqual(before);
                    }
                news.Part |= extra.Count != ExtraFields.Count;
                ExtraFields = extra;
            }
            _toldAdd = news.AddReason;
            var states = new Dictionary<int, ShownRow>(shown.Count);
            string readOnly = ReadOnlyWords;
            foreach (Line line in shown)
            {
                string off = readOnly ?? DeleteOff(line);
                if (!States.TryGetValue(line.Id, out ShownRow state) || state.State != line.State || state.Reason != line.Reason || state.DeleteReason != off)
                    news.States[line.Id] = state = new ShownRow(line.State, line.Reason, off);
                states.Add(line.Id, state);
            }
            States = states;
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
            if (_warning != null && !_lines.Any(l => l.Row == _warning.Row)) _warning = null;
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
            return TableMarks.Cell(_words, At(read.Cells, (line.Row, header)), At(found.Cells, (line.Row, header)),
                _warning?.At(line.Row, header) == true ? _warning.Mark : null, offList);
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
            line.Typed.TryGetValue(header, out Typing cell);
            if (worked.TryGetValue(header, out IReadOnlyList<CellValue> values))
                return ShownCell.Of(_cells, line.Id, header, line.Row, values != null && at < values.Count ? values[at] : CellValue.Empty,
                    cell?.Reason == null ? CellState.Written : CellState.Refused, mark, cell?.Reason);
            CellValue value = line.Row[header];
            // A new part can fill a column itself: no text of the user's can stand there then, as they could not take it back.
            bool typed = !_cells.WorkedOut(header);
            if (typed && cell?.Refused != null) return ShownCell.Refused(_cells, line.Id, header, cell.Refused, cell.Reason, value, mark);
            string reason = typed || cell?.Refused == null ? cell?.Reason : null;
            CellState state = reason != null ? CellState.Refused : cell?.Open.Count > 0 ? CellState.Waiting : CellState.Written;
            return ShownCell.Of(_cells, line.Id, header, line.Row, value, state, mark, reason);
        }

        // ---- What the project holds ----

        private void FollowDrafts(ModelChange change)
        {
            string table = Part.ChoiceTable;
            if (table == null || !change.Tables.Contains(table) || _edits.IsUnread(table) ||
                !_edits.Current.Tables.TryGetValue(table, out var choices)) return;

            _choicesChanged = true;
            TablePart Follow(TablePart began)
            {
                string name = began.DraftChoice;
                if (name == null) return began;
                name = TablePart.FollowChoice(name, change, choices);
                if (name == null) return null;
                return name == began.DraftChoice ? began : began.ForChoice(name);
            }

            foreach (var line in _lines.Where(l => l.State == RowState.New).ToList())
            {
                line.Began = Follow(line.Began);
                if (line.Began != null) continue;
                _lines.Remove(line);
                Retire(line.Id);
            }
            foreach (var id in _drafts.Keys.ToList())
            {
                var part = Follow(_drafts[id]);
                if (part == null) Retire(id);
                else _drafts[id] = part;
            }
        }

        private void OnModelChanged(object sender, ModelChange change)
        {
            // The service holds the tables as they are after the last of its changes. So the rows are followed through all of them
            // before the table is taken: a name in it may be explained only by the last one.
            FollowDrafts(change);
            Rekey(change.Rekeyed);
            _touched |= change.Tables.Contains(Part.Schema.TableId);
            if (!change.IsLast) return;
            // Only when this table was read: it can wait to be read back, and is shown as it was before the write until then.
            if (AwaitingRows()) return;
            TakeRead();
            if (_sending) return;
            TellChange();
        }

        // The service announces a read before it ends the ticket that says which rows came and which went. Taken before that, a new
        // row gets a second id, and of two rows alike the one that stays can lose its own.
        private bool AwaitingRows() => _deleting != null || _sent.Any(sent => (sent.Value.Inserts.Count > 0 || sent.Key.Batch.Deletes.Count > 0)
            && !_edits.Pending.Any(p => p.Batch == sent.Key.Batch));

        private void TakeKeptRead()
        {
            if ((_touched || _choicesChanged) && !AwaitingRows()) TakeRead();
        }

        // TableSteps makes the step of a delete, so the first answer to it says which one it is.
        private Edit EditOf(TableStep step)
        {
            if (_sent.TryGetValue(step, out Edit edit)) return edit;
            edit = _deleting;
            _deleting = null;
            return edit;
        }

        private void TakeRead()
        {
            if (_touched) Read();
            _touched = false;
            // A rename can move the row in the same step. Ask only after reading its final values.
            if (!_choicesChanged || Part.CanShow == null || _edits.IsUnread(Part.Schema.TableId) || _edits.IsUnread(Part.ChoiceTable)) return;
            _choicesChanged = false;
            foreach (Line line in _lines)
            {
                if (line.Row.IsNew || (line.Id != _open?.Row && !line.Typed.Values.Any(cell => cell.Refused != null))) continue;
                if (Part.CanShow(ProjectsOwn(line))) continue;
                if (line.Id == _open?.Row) CloseDraft();
                foreach (Typing cell in line.Typed.Values)
                    if (cell.Refused != null) cell.Refused = cell.Reason = null;
            }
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

        // The same local row as Add, with its last read retained for placement and undo.
        private void KeepEmpty(Line line, int removedAbove = 0)
        {
            line.EmptyAt = line.Row.SheetRow - removedAbove;
            line.Row.SheetRow = 0;
            line.Row.Key = "";
            line.Row.ImmediateCopy = false;
            line.Row.CopiedFrom = null;
            line.Began = Part;
            line.Asked = true;
            line.Sent = false;
            foreach (Typing cell in line.Typed.Values) cell.Project = CellValue.Empty;
        }

        /// <summary>
        /// Takes the table as the service read it. A row the session holds goes on, with its id and what was typed in it; a cell whose
        /// edit has not ended keeps its value, and the project's stands beside it. A table that is gone has no rows.
        /// </summary>
        private void Read()
        {
            if (!_edits.Current.Tables.TryGetValue(Part.Schema.TableId, out TableSnapshot table))
            {
                foreach (Line lost in _lines.Where(l => !l.Row.IsNew || IsKeptEmpty(l)).ToList())
                {
                    _lines.Remove(lost);
                    Retire(lost.Id);
                }
                _problems = new TableProblem[0];
                CopiedColumns = new string[0];
                _bodyRows = 0;
                return;
            }
            CopiedColumns = TablePaste.CopyColumns(Part.Schema, table);
            _steps.BeforeBind();
            // Only the service can place a pending insert. A name alone may be somebody else's row.
            Dictionary<TableEditorRow, Line> held = _lines.Where(l => !l.Row.IsNew || l.Row.Placed != null).ToDictionary(line => line.Row);
            bool moved = false;
            TableEditorRow[] same = TableRows.Match(Part.Schema, table, _bodyRows, held.Keys.ToList(), (row, header) => Waits(held[row], header));
            // Undo can bring back the row that a clear left blank. Bind it once, with its local id.
            Line empty = _lines.FirstOrDefault(l => l.State == RowState.New && (Part.KeepsRow || l.Row.Read != null && !HoldsValue(l)));
            var lines = new List<Line>(table.Rows.Count);
            for (int i = 0; i < table.Rows.Count; i++)
            {
                RowSnapshot read = table.Rows[i];
                Line line = same[i] != null ? held[same[i]] :
                    empty != null && Part.KeepsRow ? i == 0 ? empty : null :
                    empty?.Row.Read.SheetRow == read.SheetRow && Part.Schema.Columns.All(c => empty.Row.Read[c.Header] == read[c.Header]) ? empty : null;
                line = line ?? new Line(++_lastId, new TableEditorRow(read.Key ?? string.Empty, read.SheetRow, new Dictionary<string, CellValue>(TableHeaders.Comparer)));
                moved |= !line.Row.IsNew && line.Row.SheetRow != read.SheetRow;
                held.Remove(line.Row);
                line.EmptyAt = 0;
                if (line == empty)
                {
                    // A value that was never written stands beside the row's own as a refused one, for the user to say.
                    foreach (var typed in line.Typed.Where(t => Part.KeepsRow && t.Value.Refused == null && t.Value.Entered && !t.Value.Project.IsBlank && t.Value.Project != read[t.Key]))
                    {
                        typed.Value.Refused = _cells.OpeningText(typed.Key, typed.Value.Project);
                        typed.Value.Reason = line.Reason ?? "This value is not in the table yet. Press Enter in its cell to write it, or Esc to drop it.";
                    }
                    line.Reason = null;
                }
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
            foreach (Line lost in held.Values.Where(l => !l.Row.IsNew))
            {
                if (Part.KeepsRow && lines.Count == 0 && !_lines.Any(l => l.Row.IsNew))
                {
                    // Emptied, or undone: it goes on as the same row, with nothing but what still waits in it.
                    KeepEmpty(lost);
                    foreach (ColumnSpec column in Part.Schema.Columns)
                        lost.Row.Set(column.Header, lost.Typed.TryGetValue(column.Header, out Typing cell) ? cell.Value : CellValue.Empty);
                    continue;
                }
                if (lost.Id != _cursor || lost.Delete != null || Part.Schema.KeyHeaders.Count == 0 ||
                    lost.Row.Values.Values.Any(v => !v.IsBlank))
                {
                    Retire(lost.Id);
                    continue;
                }
                KeepEmpty(lost);
            }
            foreach (Line local in _lines.Where(l => l.Row.IsNew))
            {
                int before = local.Row.Read == null ? -1 : lines.FindIndex(l => l.Row.SheetRow >= local.EmptyAt);
                if (before < 0) lines.Add(local);
                else lines.Insert(before, local);
            }
            _lines = lines;
            if (Part.KeepsRow && lines.Count == 0) Begin(++_lastId);
            _problems = table.Problems;
            _bodyRows = table.BodyRowCount;
            if (moved) Moved?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Whether the table as read does not hold a typed value, for telling rows apart by what they hold. While the service tells of
        /// a call, none of its edits has ended here yet: one that was written and read back stands in it, and one refused does not.
        /// </summary>
        private bool Waits(Line line, string header) =>
            line.Typed.TryGetValue(header, out Typing cell) && cell.Open.Count > 0 && !IsRead(cell.Open[cell.Open.Count - 1]);

        // A value that waits for its row's insert was not sent yet.
        private bool IsRead(Piece part) => part.Set != null && _edits.Shows(part.Set);

        // As today's table places them: two that follow one column stand in the order the product gave them.
        private static IReadOnlyList<string> HeadersOf(TablePart part) =>
            part.Schema.Columns.SelectMany(column => new[] { column.Header }.Concat(part.Derived.Where(d => TableHeaders.Comparer.Equals(d.After, column.Header)).Select(d => d.Header))).ToArray();
    }
}
