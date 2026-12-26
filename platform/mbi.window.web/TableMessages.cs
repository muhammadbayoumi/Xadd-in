using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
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
        // Null until the page has the table.
        private string _sentHead;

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

        /// <summary>The whole table, for a page that has loaded or that opens it.</summary>
        public string Whole()
        {
            Column[] columns = Columns();
            return Whole(columns, Head(columns));
        }

        private string Whole(Column[] columns, JsonText head)
        {
            JsonText message = WebMessages.Message(WebMessages.Table).Add("page", _page).Add("tables", _tables).Add("id", Id).Add("last", _session.HighestEdit);
            OpenCell open = _session.Open;
            if (open != null)
                message.Add("draft", Cell(open.Row, Array.FindIndex(columns, column => column.Name == open.Header), open.Text));
            message.Add("head", head).Add("rows", _session.Rows.Select(row => Row(row, columns)));
            _sentHead = head.ToString();
            return message.ToString();
        }

        /// <summary>
        /// What changed with no edit of the window: the changed cells, and the rows' order where that changed. The whole table while
        /// the page has none or its head has changed.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="answer"/> is null.</exception>
        /// <exception cref="ArgumentException">It answers an edit: its number would be lost here.</exception>
        public string Changed(TableAnswer answer)
        {
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            if (answer.Number.HasValue) throw new ArgumentException("The answer to edit " + answer.Number + " goes with its number.", nameof(answer));
            Column[] columns = Columns();
            return WholeIfHeadChanged(columns) ?? Add(WebMessages.Message(WebMessages.Rows).Add("id", Id), answer, columns).ToString();
        }

        /// <summary>The table to send after a numbered answer if its head changed, otherwise null.</summary>
        internal string WholeIfHeadChanged() => WholeIfHeadChanged(Columns());

        private string WholeIfHeadChanged(Column[] columns)
        {
            JsonText head = Head(columns);
            return head.ToString() != _sentHead ? Whole(columns, head) : null;
        }

        /// <summary>Adds an answer's changed order and row marks, and its cells, each of them whole.</summary>
        internal JsonText Add(JsonText message, TableAnswer answer) => Add(message, answer, Columns());

        private JsonText Add(JsonText message, TableAnswer answer, Column[] columns)
        {
            if (answer.Order != null) message.Add("order", answer.Order);
            if (answer.RowMarks.Count > 0)
                message.Add("marks", answer.RowMarks.Select(pair => Marked(new JsonText().Add("row", pair.Key), pair.Value)));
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
            AddText(head, "none", part.WhyNoRows);
            if (part.Words != null) head.Add("add", part.Words.Add).Add("newRow", part.Words.NewRow).Add("empty", part.Words.Empty).Add("numbered", part.Words.RowMarks);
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

        private JsonText Row(int row, Column[] columns)
        {
            IReadOnlyList<ShownCell> cells = _session.CellsOf(row);
            var more = new List<JsonText>();
            for (int at = 0; at < cells.Count; at++)
            {
                JsonText said = new JsonText().Add("at", at);
                if (AddMore(said, cells[at], columns[at])) more.Add(said);
            }
            _session.RowMarks.TryGetValue(row, out TableMark mark);
            JsonText written = Marked(new JsonText().Add("id", row), mark).Add("texts", cells.Select(cell => cell.Text));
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
