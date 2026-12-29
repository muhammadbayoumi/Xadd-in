using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.window.core;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.pages;

namespace mbi.window.web
{
    /// <summary>
    /// One open table as the page gets it (#2125): the whole table in one message, <c>table</c>, and what changes after that in small
    /// ones, <c>rows</c>. All of it is the table's session's, and the page works nothing out. What a reader would take without
    /// being told is left out, so 500 rows are a fifth of what they would be.
    /// </summary>
    public sealed class TableMessages
    {
        private readonly string _page;
        private readonly string[] _tables;
        private readonly TableSession _session;
        internal Func<PageSelection> Cursor { get; set; }

        internal static int VisibleRow(TableSession session, PageSelection cell)
        {
            if (cell == null || session == null || session.Part.Schema.TableId != cell.TableId ||
                session.Part.WhyNoRows != null || !session.Headers.Contains(cell.Column)) return 0;
            return session.RowId(new RowRef(cell.Key ?? string.Empty, cell.SheetRow ?? 1));
        }

        private bool _sent;
        private readonly HashSet<int> _shown = new HashSet<int>();
        private readonly TableEditorWords _words = new TableEditorWords();

        /// <summary>Creates the messages of one table.</summary>
        /// <param name="page">The id of the page it stands on.</param>
        /// <param name="tables">The ids of all that page's tables, in their order.</param>
        /// <param name="session">The open table.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public TableMessages(string page, IEnumerable<string> tables, TableSession session)
        {
            _page = page ?? throw new ArgumentNullException(nameof(page));
            _tables = (tables ?? throw new ArgumentNullException(nameof(tables))).ToArray();
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        private string Id => _session.Part.Schema.TableId;

        /// <summary>Hands this table's edits and drafts to the session. The listener receives answers through <see cref="TableSession.Answered"/>.</summary>
        /// <exception cref="PageMessageException">A required field is missing or invalid, or the column is unknown.</exception>
        public bool Take(PageMessage message) => Take(message, out _);

        internal static bool IsBlock(string name) => name == WebMessages.Paste || name == WebMessages.Fill || name == WebMessages.Clear;

        internal bool Take(PageMessage message, out int added, IWindowClipboard clipboard = null, bool late = false)
        {
            added = 0;
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (message.Name != WebMessages.Typed && message.Name != WebMessages.Draft &&
                message.Name != WebMessages.Add && message.Name != WebMessages.Delete && !IsBlock(message.Name)) return false;
            if (message.Text("page") != _page || message.Text("table") != Id) return false;

            if (message.Name == WebMessages.Add)
            {
                // An older page makes no row, and the cursor is sent to this one.
                if (!message.Has("row")) added = _session.Add();
                else
                {
                    int number = message.Number("edit"), made = message.Number("row");
                    if (made >= 0) throw new PageMessageException("A row that the page makes has a number below zero.");
                    if (number <= _session.HighestEdit) throw new PageMessageException("An edit needs a new number.");
                    _session.Add(number, made);
                }
                return true;
            }
            if (message.Name == WebMessages.Delete || IsBlock(message.Name))
            {
                int edit = message.Number("edit");
                var rows = new List<int>();
                foreach (string field in message.Text("rows").Split(','))
                {
                    if (!int.TryParse(field, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int id) || id == 0)
                        throw new PageMessageException("Expected comma-separated, nonzero row numbers.");
                    rows.Add(id);
                }
                if (message.Name == WebMessages.Delete) _session.Delete(edit, rows);
                else
                {
                    List<string> columns = ReadColumns(message.Text("columns"));
                    if (columns.Contains(string.Empty) && message.Name != WebMessages.Paste)
                        throw new PageMessageException("Only a whole-row paste can skip added columns.");
                    if (edit <= _session.HighestEdit)
                        throw new PageMessageException("An edit needs a new number.");
                    var named = columns.Where(h => h.Length != 0).ToList();
                    if (rows.Distinct().Count() != rows.Count || named.Count == 0 || named.Distinct().Count() != named.Count)
                        throw new PageMessageException("Select distinct rows and columns.");
                    if (message.Name == WebMessages.Fill) _session.Fill(edit, rows, columns, late);
                    else if (message.Name == WebMessages.Clear)
                        _session.Clear(edit, rows.SelectMany(id => columns.Select(header => (id, header))));
                    else _session.Paste(edit, rows, columns, Read(clipboard), late);
                }
                return true;
            }

            int row = message.Number("row");
            string column = message.Text("column");
            string text = message.Text("text");
            if (message.Name == WebMessages.Draft && !message.Flag("open"))
            {
                _session.CloseDraft();
                return true;
            }

            if (!_session.Headers.Contains(column))
                throw new PageMessageException($"The table '{Id}' has no column '{column}'.");
            if (message.Name == WebMessages.Draft)
                _session.Draft(row, column, text);
            else
            {
                int edit = message.Number("edit");
                if (message.Flag("back")) _session.TakeBack(edit, row, column);
                else _session.Type(edit, row, column, text);
            }
            return true;
        }

        private List<string> ReadColumns(string text)
        {
            var columns = new List<string>();
            int start = 0;
            do
            {
                int colon = text.IndexOf(':', start);
                if (colon <= start || !int.TryParse(text.Substring(start, colon - start), NumberStyles.None,
                    CultureInfo.InvariantCulture, out int length) || length > text.Length - colon - 1)
                    throw new PageMessageException("Each column needs its length, a colon and its name.");
                string name = text.Substring(colon + 1, length);
                if (length != 0 && !_session.Headers.Contains(name))
                    throw new PageMessageException($"The table '{Id}' has no column '{name}'.");
                columns.Add(name);
                start = colon + 1 + length;
            } while (start < text.Length);
            return columns;
        }

        private static CopiedText Read(IWindowClipboard clipboard)
        {
            string text;
            try { text = clipboard?.ReadText(); }
            catch (System.Runtime.InteropServices.ExternalException) { return new CopiedText(null, null, false, true); }
            if (text == null) return new CopiedText(null, null, false, false);
            string xml = clipboard.ReadSpreadsheet(text, out bool failed);
            return new CopiedText(text, xml, failed, false);
        }

        internal string Go(int row, string header = null, int? edit = null, string line = null)
        {
            string name = header ?? Columns().FirstOrDefault(column => column.Kind == "typed")?.Name;
            if (name == null) return null;
            JsonText go = WebMessages.Message(WebMessages.Go).Add("page", _page).Add("table", Id).Add("row", row).Add("column", name);
            if (line != null) go.Add("line", line);
            // The undo or redo it answers: it waits for a cell that is open, and the page leaves out one pressed before its last Add.
            return (edit.HasValue ? go.Add("edit", edit.Value) : go).ToString();
        }

        /// <summary>The messages for one session answer, in the order the page needs them.</summary>
        public IReadOnlyList<string> Texts(TableAnswer answer)
        {
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            if (!answer.Number.HasValue) return new[] { Changed(answer) };
            if (!_sent) return new[] { Whole() };

            JsonText message = WebMessages.Message(WebMessages.Answer).Add("id", Id).Add("edit", answer.Number.Value);
            if (answer.Became == CellState.Waiting) message.Add("state", "waiting");
            if (answer.Became == CellState.Refused) message.Add("state", "refused").Add("reason", answer.Reason);
            string text = Add(message, answer).ToString();
            return HeadChanged(answer) ? new[] { text, Whole() } : new[] { text };
        }

        /// <summary>The whole table, for a page that has loaded or that opens it.</summary>
        public string Whole()
        {
            Column[] columns = Columns();
            JsonText message = WebMessages.Message(WebMessages.Table).Add("page", _page).Add("tables", _tables).Add("id", Id).Add("last", _session.HighestEdit).Add("lowest", _session.LowestRow);
            var cursor = Cursor?.Invoke();
            int line = VisibleRow(_session, cursor);
            if (line != 0) message.Add("cursor", new JsonText().Add("row", line).Add("column", cursor.Column));
            OpenCell open = _session.Open;
            if (open != null)
                message.Add("draft", Cell(open.Row, Array.FindIndex(columns, column => column.Name == open.Header), open.Text));
            message.Add("head", Head(columns)).Add("rows", _session.Rows.Select(row => Row(row, columns)));
            _shown.Clear();
            _shown.UnionWith(_session.Rows);
            _sent = true;
            return message.ToString();
        }

        /// <summary>
        /// What changed with no edit of the window: the changed cells, and the rows' order where that changed. The whole table while
        /// the page has none, the product gives a new part or the head's marks or problems change.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="answer"/> is null.</exception>
        /// <exception cref="ArgumentException">It answers an edit: its number would be lost here.</exception>
        public string Changed(TableAnswer answer)
        {
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            if (answer.Number.HasValue) throw new ArgumentException("The answer to edit " + answer.Number + " goes with its number.", nameof(answer));
            return !_sent || HeadChanged(answer) ? Whole() : Add(WebMessages.Message(WebMessages.Rows).Add("id", Id), answer).ToString();
        }

        private static bool HeadChanged(TableAnswer answer) =>
            answer.NewPart || answer.AddChanged || answer.HeaderMarks.Count > 0 || answer.Problems != null;

        /// <summary>Adds an answer's changed order and row marks, and its cells, each of them whole.</summary>
        internal JsonText Add(JsonText message, TableAnswer answer)
        {
            Column[] columns = Columns();
            if (answer.Order != null) message.Add("order", answer.Order);
            if (answer.RowMarks.Count > 0 || answer.States.Count > 0)
            {
                // A written row arriving from the project has no previous state to clear.
                var states = answer.States.Where(pair => pair.Value.State != RowState.Written ||
                    pair.Value.Reason != null || _shown.Contains(pair.Key));
                var changed = answer.RowMarks.Select(pair => pair.Key).Union(states.Select(pair => pair.Key)).ToArray();
                if (changed.Length > 0) message.Add("marks", changed.Select(row => Status(new JsonText().Add("row", row), row)));
            }
            if (answer.Order != null)
            {
                _shown.Clear();
                _shown.UnionWith(answer.Order);
            }
            return message.Add("cells", answer.Cells.Select(cell =>
            {
                int at = Array.FindIndex(columns, column => column.Name == cell.Header);
                var said = Cell(cell.Row, at, cell.Text);
                AddMore(said, cell, columns[at]);
                return said;
            }));
        }

        private static JsonText Cell(int row, int at, string text) => new JsonText().Add("row", row).Add("at", at).Add("text", text);

        private static JsonText Marked(JsonText message, TableMark mark) =>
            mark == null ? message : message.Add("mark", mark.Severity == Severity.Error ? "error" : "warning").Add("note", mark.Text);

        // ---- What is said once ----

        /// <summary>A column, and what its cells are taken to be until they say another thing.</summary>
        private sealed class Column
        {
            public string Name, Title, Says, Tip;
            public bool Right;
            public string Kind;
            public IReadOnlyList<string> List;

            /// <summary>The page fills some columns itself; their values are worked out.</summary>
            public ValueKind Values => Kind == "typed" ? ValueKind.Typed : ValueKind.Derived;
        }

        private Column[] Columns()
        {
            TablePart part = _session.Part;
            // Titles, sides and lists hold no number, so the user's separators do not matter here.
            var cells = new TableCells(part, NumberFormatInfo.InvariantInfo);
            return _session.Headers.Select(header =>
            {
                DerivedColumn derived = cells.DerivedOf(header);
                return new Column
                {
                    Name = header,
                    Title = cells.HeaderText(header),
                    Right = cells.HeaderOnTheRight(header),
                    Kind = derived != null ? "derived" : cells.WorkedOut(header) ? "filled" : "typed",
                    Says = Written(derived != null ? derived.Description : part.Fallbacks.LastOrDefault(f => string.Equals(f.Header.Trim(), header, StringComparison.OrdinalIgnoreCase))?.Description),
                    Tip = Written(derived?.Tip?.Text),
                    List = cells.ItemsOf(header),
                };
            }).ToArray();
        }

        private JsonText Head(IEnumerable<Column> columns)
        {
            TablePart part = _session.Part;
            var head = new JsonText();
            AddText(head, "caption", part.Caption);
            if (part.Kinds) head.Add("kinds", true);
            AddText(head, "about", part.About);
            AddText(head, "none", part.WhyNoRows);
            string off = _session.AddReason;
            // A missing row has its own refusal unless the entire project is read-only.
            string readOnly = part.Words != null || off == _session.DeleteReason(0) ? off : null;
            if (part.Words != null)
            {
                head.Add("add", part.Words.Add);
                if (off == null) head.Add("newRow", part.Words.NewRow);
                head.Add("empty", part.Words.Empty).Add("numbered", part.Words.RowMarks);
                AddText(head, "addOff", Written(off));
            }
            var keys = part.Schema.KeyHeaders;
            AddText(head, "readOnly", Written(readOnly));
            AddText(head, "deleteOff", Written(readOnly ?? (keys.Count == 0 ? _words.OneRowRule : null)));
            head.Add("deletes", keys.Count > 0);
            AddText(head, "deleting", Written(_words.AlreadyDeleting));
            head.Add("keys", columns.Select((column, at) => new { column.Name, at })
                .Where(column => keys.Contains(column.Name, StringComparer.OrdinalIgnoreCase)).Select(column => column.at));
            head.Add("copied", _session.CopiedColumns);
            if (_session.ExtraFields.Count != 0)
            {
                var extra = new JsonText();
                foreach (var row in _session.ExtraFields)
                    extra.Add(row.Key.ToString(CultureInfo.InvariantCulture), row.Value);
                head.Add("extra", extra);
            }
            head.Add("columns", columns.Select(column =>
            {
                JsonText said = new JsonText().Add("name", column.Name).Add("title", column.Title).Add("side", column.Right ? "right" : "left").Add("kind", column.Kind);
                AddText(said, "says", column.Says);
                AddText(said, "tip", column.Tip);
                if (column.List.Count > 0) said.Add("list", column.List);
                _session.HeaderMarks.TryGetValue(column.Name, out TableMark mark);
                return Marked(said, mark);
            }));
            if (_session.Problems.Count > 0) head.Add("problems", _session.Problems.Select(problem => problem.Message));
            return head;
        }

        // ---- What each row says ----

        private JsonText Status(JsonText message, int row)
        {
            _session.RowMarks.TryGetValue(row, out TableMark mark);
            Marked(message, mark);
            if (_session.States.TryGetValue(row, out ShownRow shown))
            {
                if (shown.State != RowState.Written)
                {
                    bool deleting = shown.State == RowState.Deleting;
                    message.Add("state", deleting ? "deleting" : shown.State == RowState.Adding ? "adding" : "new");
                    AddText(message, "says", Written(deleting ? _words.DeletedRow : _words.AddedRow));
                }
                AddText(message, "reason", Written(shown.Reason));
            }
            return message;
        }

        private JsonText Row(int row, Column[] columns)
        {
            IReadOnlyList<ShownCell> cells = _session.CellsOf(row);
            var more = new List<JsonText>();
            for (int at = 0; at < cells.Count; at++)
            {
                JsonText said = new JsonText().Add("at", at);
                if (AddMore(said, cells[at], columns[at])) more.Add(said);
            }
            JsonText written = Status(new JsonText().Add("id", row), row).Add("texts", cells.Select(cell => cell.Text));
            return more.Count > 0 ? written.Add("more", more) : written;
        }

        /// <summary>Adds what a cell has besides its text and is not what a reader takes it for; whether there was anything.</summary>
        private static bool AddMore(JsonText said, ShownCell cell, Column column)
        {
            bool any = false;
            void Say(string name, string text)
            {
                said.Add(name, text);
                any = true;
            }

            if (cell.Opens != cell.Text) Say("open", cell.Opens);
            // Only a blank that shows a value copies neither text.
            if (cell.Copies != cell.Text && cell.Copies != cell.Opens) Say("copy", cell.Copies);
            if (cell.Text.Length > 0 && cell.Side != (column.Right ? TextSide.Right : TextSide.Left)) Say("side", NameOf(cell.Side));
            if (cell.Kind != column.Values) Say("kind", NameOf(cell.Kind));
            string says = Written(cell.Says) ?? string.Empty;
            if (cell.Kind != ValueKind.Typed && says != (column.Says ?? string.Empty)) Say("says", says);
            if (cell.State != CellState.Written) Say("state", cell.State == CellState.Waiting ? "waiting" : "refused");
            if (cell.Reason != null) Say("reason", cell.Reason);
            if (cell.Held != null) Say("held", cell.Held);
            Marked(said, cell.Mark);
            return any || cell.Mark != null;
        }

        // Words that are not written yet are not said: the page shows no placeholder to a user. Today's window does (#147 item 18).
        private static string Written(string words) => words == TableEditorWords.Pending ? null : words;

        private static string NameOf(TextSide side) => side == TextSide.Left ? "left" : side == TextSide.Right ? "right" : "middle";

        private static string NameOf(ValueKind kind) => kind == ValueKind.Typed ? "typed" : kind == ValueKind.Derived ? "derived" : "inherited";

        private static void AddText(JsonText to, string name, string text)
        {
            if (text != null) to.Add(name, text);
        }
    }
}
