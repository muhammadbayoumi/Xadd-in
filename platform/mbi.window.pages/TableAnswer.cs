using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>The two clipboard formats read by the host for one paste.</summary>
    public sealed class CopiedText
    {
        /// <summary>A failed second read leaves the text usable, with a warning for shown numbers.</summary>
        public CopiedText(string text, string xml, bool failed, bool busy)
        {
            Text = text;
            Busy = busy;
            Exact = xml == null && !failed ? null : ExactNumbers.Read(xml);
        }

        internal string Text { get; }
        internal bool Busy { get; }
        internal ExactNumbers Exact { get; }
    }

    /// <summary>Where a table row stands between the window and the project.</summary>
    public enum RowState
    {
        /// <summary>The project holds the row.</summary>
        Written,
        /// <summary>Only the window holds the row.</summary>
        New,
        /// <summary>The insert waits.</summary>
        Adding,
        /// <summary>The delete waits.</summary>
        Deleting
    }

    /// <summary>What the page shows beside a row.</summary>
    public sealed class ShownRow
    {
        internal ShownRow(RowState state, string reason, string deleteReason)
        {
            State = state;
            Reason = reason;
            DeleteReason = deleteReason;
        }

        /// <summary>Whether the row is saved or waits.</summary>
        public RowState State { get; }

        /// <summary>Why the last insert or delete failed, if any.</summary>
        public string Reason { get; }

        /// <summary>Why Delete is off, or null.</summary>
        public string DeleteReason { get; }
    }

    /// <summary>What became of a typed text: in the project, on its way there, or refused.</summary>
    public enum CellState
    {
        /// <summary>The project holds what the cell shows.</summary>
        Written,

        /// <summary>The project does not hold it yet: it waits, as when Excel is busy.</summary>
        Waiting,

        /// <summary>The project does not take it. The cell keeps the text, with the reason and the project's own value beside it.</summary>
        Refused,
    }

    /// <summary>
    /// All that a window needs to show one cell and to open it (#2101). Its texts are <see cref="TableCells"/>' own, so every
    /// window shows a value in one way. Two cells are equal when all they say is the same.
    /// </summary>
    public sealed class ShownCell : IEquatable<ShownCell>
    {
        private ShownCell(int row, string header, string text, string opens, TextSide side, CellState state, ValueKind kind, string says, string reason, string held, TableMark mark, string copies = null)
        {
            Row = row;
            Header = header;
            Text = text;
            Opens = opens;
            Side = side;
            State = state;
            Kind = kind;
            Says = says;
            Reason = reason;
            Held = held;
            Mark = mark;
            Copies = copies ?? opens;
        }

        /// <summary>The row's id, which its table's session gave it.</summary>
        public int Row { get; }

        /// <summary>The column's header.</summary>
        public string Header { get; }

        /// <summary>The text the cell shows.</summary>
        public string Text { get; }

        /// <summary>The text it opens with. Where nothing can be typed it is the text it shows, with no separator between the thousands, for a copy.</summary>
        public string Opens { get; }

        /// <summary>
        /// What a copy gives: the text it opens with, and for a blank that shows a value, that value with no separator between the
        /// thousands (#1395).
        /// </summary>
        public string Copies { get; }

        /// <summary>The side its text stands on.</summary>
        public TextSide Side { get; }

        /// <summary>Whether the project holds it.</summary>
        public CellState State { get; }

        /// <summary>Where the value it shows comes from.</summary>
        public ValueKind Kind { get; }

        /// <summary>What a value that was not typed says besides itself, or null.</summary>
        public string Says { get; }

        /// <summary>Why the text was refused; null when it was not.</summary>
        public string Reason { get; }

        /// <summary>
        /// The project's own value beside a refused text, written as the cell would open with it. Null when nothing was refused, and
        /// for a clear that was refused: then the cell shows the project's value itself.
        /// </summary>
        public string Held { get; }

        /// <summary>What is wrong with its value, or null. A refusal's <see cref="Reason"/> is none of it: a cell can have both.</summary>
        public TableMark Mark { get; }

        /// <summary>A cell that shows a value the project holds, or one that waits to be written.</summary>
        /// <param name="cells">The table's cells.</param>
        /// <param name="id">The row's id.</param>
        /// <param name="header">The column's header, as the table has it.</param>
        /// <param name="row">The row, which a fallback reads.</param>
        /// <param name="value">The value: the project's, or the one that waits.</param>
        /// <param name="state">Written or waiting; refused for a clear that was, which leaves the value.</param>
        /// <param name="mark">What is wrong with the value, or null.</param>
        /// <param name="reason">Why the clear was refused, else null.</param>
        internal static ShownCell Of(TableCells cells, int id, string header, TableEditorRow row, CellValue value, CellState state, TableMark mark = null, string reason = null)
        {
            if ((state == CellState.Refused) != (reason != null)) throw new ArgumentOutOfRangeException(nameof(state), state, "A cell that was refused has a reason, and no other one has.");
            CellValue shown = value;
            ValueKind kind = cells.KindOf(header, row, false, ref shown, out BlankFallback fallback);
            string text = cells.Shown(header, shown);
            return new ShownCell(id, header, text, cells.WorkedOut(header) ? cells.Plain(header, shown) : cells.OpeningText(header, value), cells.SideOf(header, shown.Kind), state, kind,
                                 kind == ValueKind.Typed ? null : cells.DescriptionOf(header, fallback), reason, null, mark, kind == ValueKind.Typed ? null : cells.Plain(header, shown));
        }

        /// <summary>A cell whose typed text was refused.</summary>
        /// <param name="cells">The table's cells.</param>
        /// <param name="id">The row's id.</param>
        /// <param name="header">The column's header, as the table has it.</param>
        /// <param name="typed">The text, as it was typed.</param>
        /// <param name="reason">Why it was refused.</param>
        /// <param name="held">The project's own value.</param>
        /// <param name="mark">What is wrong with that value, or null.</param>
        /// <exception cref="ArgumentException"><paramref name="reason"/> has no words.</exception>
        internal static ShownCell Refused(TableCells cells, int id, string header, string typed, string reason, CellValue held, TableMark mark = null)
        {
            if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("A refused text has a reason.", nameof(reason));
            // Read by itself, and not beside the value held: the text stands still when the project's value changes.
            CellKind read = cells.Typed(typed, header, CellValue.Empty).Kind;
            return new ShownCell(id, header, typed, typed, cells.SideOf(header, read), CellState.Refused, ValueKind.Typed, null, reason,
                                 cells.OpeningText(header, held), mark);
        }

        /// <inheritdoc/>
        public bool Equals(ShownCell other) =>
            other != null && Row == other.Row && Header == other.Header && Text == other.Text && Opens == other.Opens && Copies == other.Copies && Side == other.Side && State == other.State &&
            Kind == other.Kind && Says == other.Says && Reason == other.Reason && Held == other.Held && Alike(Mark, other.Mark);

        internal static bool Alike(TableMark one, TableMark other) => one?.Severity == other?.Severity && one?.Text == other?.Text;

        /// <inheritdoc/>
        public override bool Equals(object obj) => Equals(obj as ShownCell);

        /// <inheritdoc/>
        public override int GetHashCode() => unchecked((Row * 397) ^ (Header.GetHashCode() * 31) ^ Text.GetHashCode());
    }

    /// <summary>The cell a user is typing in, and its text so far (<see cref="TableSession.Draft"/>).</summary>
    public sealed class OpenCell
    {
        internal OpenCell(int row, string header, string text)
        {
            Row = row;
            Header = header;
            Text = text;
        }

        /// <summary>The row's id.</summary>
        public int Row { get; }

        /// <summary>The column's header.</summary>
        public string Header { get; }

        /// <summary>The text as it was typed so far.</summary>
        public string Text { get; }
    }

    /// <summary>What changed in a table since a window was told last. A part is null, or empty, where nothing in it did.</summary>
    internal sealed class News
    {
        public List<ShownCell> Cells = new List<ShownCell>();
        public int[] Order;
        public List<KeyValuePair<int, TableMark>> Rows = new List<KeyValuePair<int, TableMark>>();
        public List<KeyValuePair<string, TableMark>> Headers = new List<KeyValuePair<string, TableMark>>();
        public TableProblem[] Problems;
        public bool Part;

        public readonly Dictionary<int, ShownRow> States = new Dictionary<int, ShownRow>();
        public bool AddChanged;
        public string AddReason;

        public bool Any => States.Count > 0 || AddChanged || Part || Cells.Count > 0 || Order != null || Rows.Count > 0 || Headers.Count > 0 || Problems != null;
    }

    /// <summary>
    /// What a table tells a window (#2101): the end of one edit, or that it waits; or a change that no edit of the window made,
    /// such as one in Excel. It gives only what changed, and an edit's own cells always.
    /// </summary>
    public sealed class TableAnswer
    {
        private TableAnswer(int? number, CellState? became, string reason, News news)
        {
            Number = number;
            Became = became;
            Reason = reason;
            // Copies: a window can read the answer later than the table goes on.
            Cells = news.Cells.ToArray();
            Order = news.Order?.ToArray();
            RowMarks = news.Rows.ToArray();
            HeaderMarks = news.Headers.ToArray();
            Problems = news.Problems?.ToArray();
            NewPart = news.Part;
            States = news.States;
            AddChanged = news.AddChanged;
            AddReason = news.AddReason;
        }

        /// <summary>New or changed rows, by id.</summary>
        public IReadOnlyDictionary<int, ShownRow> States { get; }

        /// <summary>Whether the availability of Add or its reason changed.</summary>
        public bool AddChanged { get; }

        /// <summary>Why Add is off, or null when available.</summary>
        public string AddReason { get; }

        /// <summary>The number of the edit it answers; null for a change that no edit of the window made.</summary>
        public int? Number { get; }

        /// <summary>What became of that edit; null where there is none. One that waits is answered again when it has ended.</summary>
        public CellState? Became { get; }

        /// <summary>Why the edit was refused, or null. It stands here too, since the edit's row can be gone.</summary>
        public string Reason { get; }

        /// <summary>The cells that changed, and the edit's own.</summary>
        public IReadOnlyList<ShownCell> Cells { get; }

        /// <summary>The ids of the rows that are shown, in their order, when that list changed; else null.</summary>
        public IReadOnlyList<int> Order { get; }

        /// <summary>The marks on whole rows that changed, by the row's id; null for one that went.</summary>
        public IReadOnlyList<KeyValuePair<int, TableMark>> RowMarks { get; }

        /// <summary>The marks on headers that changed; null for one that went.</summary>
        public IReadOnlyList<KeyValuePair<string, TableMark>> HeaderMarks { get; }

        /// <summary>All the problems that stand on no shown row and no column, when that list changed; else null.</summary>
        public IReadOnlyList<TableProblem> Problems { get; }

        /// <summary>Whether the product gives the table anew (<see cref="TableSession.Take"/>): its lists, words or columns can be others, though no cell changed.</summary>
        public bool NewPart { get; }

        /// <summary>The answer to an edit.</summary>
        /// <exception cref="ArgumentException">A refused edit has no reason, or another one has.</exception>
        internal static TableAnswer ToEdit(int number, CellState became, string reason, News news)
        {
            if (became == CellState.Refused ? string.IsNullOrWhiteSpace(reason) : reason != null)
                throw new ArgumentException("A refused edit has a reason, and no other one has.", nameof(reason));
            return new TableAnswer(number, became, reason, news);
        }

        /// <summary>What changed with no edit of the window.</summary>
        /// <exception cref="ArgumentException">Nothing changed, so there is nothing to tell.</exception>
        internal static TableAnswer ToChange(News news) =>
            news.Any ? new TableAnswer(null, null, null, news) : throw new ArgumentException("Nothing changed.", nameof(news));
    }
}
