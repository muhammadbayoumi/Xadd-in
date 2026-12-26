using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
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
        private ShownCell(int row, string header, string text, string opens, TextSide side, CellState state, ValueKind kind, string says, string reason, string held)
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
        }

        /// <summary>The row's id, which its table's session gave it.</summary>
        public int Row { get; }

        /// <summary>The column's header.</summary>
        public string Header { get; }

        /// <summary>The text the cell shows.</summary>
        public string Text { get; }

        /// <summary>The text it opens with. Where nothing can be typed it is the text it shows.</summary>
        public string Opens { get; }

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

        /// <summary>The project's own value beside a refused text, written as the cell would open with it; null when nothing was refused.</summary>
        public string Held { get; }

        /// <summary>A cell that shows a value the project holds, or one that waits to be written.</summary>
        /// <param name="cells">The table's cells.</param>
        /// <param name="id">The row's id.</param>
        /// <param name="header">The column's header, as the table has it.</param>
        /// <param name="row">The row, which a fallback reads.</param>
        /// <param name="value">The value: the project's, or the one that waits.</param>
        /// <param name="state">Written or waiting.</param>
        internal static ShownCell Of(TableCells cells, int id, string header, TableEditorRow row, CellValue value, CellState state)
        {
            if (state == CellState.Refused) throw new ArgumentOutOfRangeException(nameof(state), state, "A refused cell keeps its text, and not a value.");
            CellValue shown = value;
            ValueKind kind = cells.KindOf(header, row, false, ref shown, out BlankFallback fallback);
            string text = cells.Shown(header, shown);
            return new ShownCell(id, header, text, cells.WorkedOut(header) ? text : cells.OpeningText(header, value), cells.SideOf(header, shown.Kind), state, kind,
                                 kind == ValueKind.Typed ? null : cells.DescriptionOf(header, fallback), null, null);
        }

        /// <summary>A cell whose typed text was refused.</summary>
        /// <param name="cells">The table's cells.</param>
        /// <param name="id">The row's id.</param>
        /// <param name="header">The column's header, as the table has it.</param>
        /// <param name="typed">The text, as it was typed.</param>
        /// <param name="reason">Why it was refused.</param>
        /// <param name="held">The project's own value.</param>
        /// <exception cref="ArgumentException"><paramref name="reason"/> has no words.</exception>
        internal static ShownCell Refused(TableCells cells, int id, string header, string typed, string reason, CellValue held)
        {
            if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("A refused text has a reason.", nameof(reason));
            // Read by itself, and not beside the value held: the text stands still when the project's value changes.
            CellKind read = cells.Typed(typed, header, CellValue.Empty).Kind;
            return new ShownCell(id, header, typed, typed, cells.SideOf(header, read), CellState.Refused, ValueKind.Typed, null, reason,
                                 cells.OpeningText(header, held));
        }

        /// <inheritdoc/>
        public bool Equals(ShownCell other) =>
            other != null && Row == other.Row && Header == other.Header && Text == other.Text && Opens == other.Opens && Side == other.Side && State == other.State &&
            Kind == other.Kind && Says == other.Says && Reason == other.Reason && Held == other.Held;

        /// <inheritdoc/>
        public override bool Equals(object obj) => Equals(obj as ShownCell);

        /// <inheritdoc/>
        public override int GetHashCode() => unchecked((Row * 397) ^ (Header.GetHashCode() * 31) ^ Text.GetHashCode());
    }

    /// <summary>
    /// What a table tells a window (#2101): the end of one edit, or that it waits; or a change that no edit of the window made,
    /// such as one in Excel. It gives only what changed, and an edit's own cells always.
    /// </summary>
    public sealed class TableAnswer
    {
        private TableAnswer(int? number, CellState? became, string reason, IEnumerable<ShownCell> cells, IEnumerable<int> order)
        {
            Number = number;
            Became = became;
            Reason = reason;
            // Copies: a window can read the answer later than the table goes on.
            Cells = (cells ?? throw new ArgumentNullException(nameof(cells))).ToArray();
            Order = order?.ToArray();
        }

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

        /// <summary>The answer to an edit.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="cells"/> is null.</exception>
        /// <exception cref="ArgumentException">A refused edit has no reason, or another one has.</exception>
        internal static TableAnswer ToEdit(int number, CellState became, string reason, IEnumerable<ShownCell> cells, IEnumerable<int> order)
        {
            if (became == CellState.Refused ? string.IsNullOrWhiteSpace(reason) : reason != null)
                throw new ArgumentException("A refused edit has a reason, and no other one has.", nameof(reason));
            return new TableAnswer(number, became, reason, cells, order);
        }

        /// <summary>What changed with no edit of the window.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="cells"/> is null.</exception>
        /// <exception cref="ArgumentException">Nothing changed, so there is nothing to tell.</exception>
        internal static TableAnswer ToChange(IEnumerable<ShownCell> cells, IEnumerable<int> order)
        {
            var answer = new TableAnswer(null, null, null, cells, order);
            if (answer.Cells.Count == 0 && answer.Order == null) throw new ArgumentException("Nothing changed.", nameof(cells));
            return answer;
        }
    }
}
