using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.window.pages;

namespace mbi.platform.window
{
    /// <summary>The side of its cell a value or a header stands on.</summary>
    public enum TextSide
    {
        /// <summary>On the left.</summary>
        Left,

        /// <summary>In the middle.</summary>
        Middle,

        /// <summary>On the right.</summary>
        Right,
    }

    /// <summary>
    /// What a table's cells show, the text each opens with, its unit, its side and its list, for every window (#2097): the
    /// table's columns with the product's additions to them, and no rows.
    /// </summary>
    public sealed class TableCells
    {
        private readonly TableSchema _schema;
        private readonly Dictionary<string, DerivedColumn> _derived = new Dictionary<string, DerivedColumn>(TableHeaders.Comparer);
        private readonly Dictionary<string, BlankFallback> _fallbacks = new Dictionary<string, BlankFallback>(TableHeaders.Comparer);
        // The table's columns the page fills itself.
        private readonly HashSet<string> _filled = new HashSet<string>(TableHeaders.Comparer);
        // The columns that offer a list, each item once.
        private readonly Dictionary<string, PickList> _lists = new Dictionary<string, PickList>(TableHeaders.Comparer);
        private NumberFormatInfo _numbers;

        /// <summary>Creates the rules of a table's cells, with nothing added to its columns.</summary>
        /// <param name="schema">The table's columns.</param>
        /// <param name="numbers">The user's separators.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public TableCells(TableSchema schema, NumberFormatInfo numbers)
        {
            _schema = schema ?? throw new ArgumentNullException(nameof(schema));
            Numbers = numbers;
        }

        /// <summary>Creates the rules of a page's table, with all its product adds.</summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public TableCells(TablePart part, NumberFormatInfo numbers)
            : this((part ?? throw new ArgumentNullException(nameof(part))).Schema, numbers)
        {
            foreach (DerivedColumn derived in part.Derived) Add(derived);
            foreach (BlankFallback fallback in part.Fallbacks) Set(fallback);
            foreach (string header in part.Filled) Fill(header);
            foreach (PickList list in part.Lists) Set(list);
        }

        /// <summary>The separators numbers are shown and read with: the user's.</summary>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public NumberFormatInfo Numbers
        {
            get => _numbers;
            set => _numbers = value ?? throw new ArgumentNullException(nameof(value));
        }

        // ---- The product's additions ----

        /// <summary>The worked-out columns, in the order they were added.</summary>
        public IReadOnlyCollection<DerivedColumn> Derived => _derived.Values;

        /// <summary>The columns that offer a list the product gave, not the table's own choice columns.</summary>
        public IReadOnlyCollection<string> Listed => _lists.Keys;

        /// <summary>Adds a worked-out column.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="derived"/> is null.</exception>
        /// <exception cref="ArgumentException">There is a column of that header, or the table lacks the one it follows.</exception>
        public void Add(DerivedColumn derived)
        {
            if (derived == null) throw new ArgumentNullException(nameof(derived));
            if (_schema.FindColumn(derived.Header) != null || _derived.ContainsKey(derived.Header))
                throw new ArgumentException("The editor already has a column '" + derived.Header + "'.", nameof(derived));
            if (_schema.FindColumn(derived.After) == null) throw new ArgumentException("The table has no column '" + derived.After + "'.", nameof(derived));
            _derived.Add(derived.Header, derived);
        }

        /// <summary>Sets what a blank cell of a table's column shows, in place of what it had.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="fallback"/> is null.</exception>
        /// <exception cref="ArgumentException">The table has no such column.</exception>
        public void Set(BlankFallback fallback)
        {
            if (fallback == null) throw new ArgumentNullException(nameof(fallback));
            _fallbacks[Need(fallback.Header, nameof(fallback)).Header] = fallback;
        }

        /// <summary>Marks a table's column as one the page fills itself: its values look worked out.</summary>
        /// <returns>The column's header, as the table has it.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="header"/> is null.</exception>
        /// <exception cref="ArgumentException">The table has no such column.</exception>
        public string Fill(string header)
        {
            string name = Need(header ?? throw new ArgumentNullException(nameof(header)), nameof(header)).Header;
            _filled.Add(name);
            return name;
        }

        /// <summary>Gives a table's column a list to pick from, in place of the one it had; an item repeated (letter case ignored) is kept at its first place.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="list"/> is null.</exception>
        /// <exception cref="ArgumentException">The table has no such column, or it is a choice column, whose list is the table's.</exception>
        public void Set(PickList list)
        {
            if (list == null) throw new ArgumentNullException(nameof(list));
            ColumnSpec spec = Need(list.Header, nameof(list));
            if (spec.Type == ColumnType.Choice) throw new ArgumentException("The column '" + spec.Header + "' is a choice column: its list is the schema's.", nameof(list));
            _lists[spec.Header] = new PickList(spec.Header, list.Items.Distinct(StringComparer.OrdinalIgnoreCase), list.OffList);
        }

        private ColumnSpec Need(string header, string name) =>
            _schema.FindColumn(header) ?? throw new ArgumentException("The table has no column '" + header + "'.", name);

        /// <summary>The worked-out column of this header, or null.</summary>
        public DerivedColumn DerivedOf(string header) => _derived.TryGetValue(header, out DerivedColumn derived) ? derived : null;

        /// <summary>Whether nothing is typed in a column, as its values are worked out: a derived one, or one the page fills (#986).</summary>
        public bool WorkedOut(string header) => _derived.ContainsKey(header) || _filled.Contains(header);

        /// <summary>Whether a column's cells can show a value that was not typed: one worked out, or one whose blanks show a fallback.</summary>
        public bool ShowsKinds(string header) => WorkedOut(header) || _fallbacks.ContainsKey(header);

        // ---- What a cell shows ----

        /// <summary>
        /// Decides what a cell shows and where it comes from: a blank one with a fallback shows the fallback's value, of its kind;
        /// a derived column and one the page fills hold worked-out values; any other value is typed.
        /// </summary>
        /// <param name="header">The column.</param>
        /// <param name="row">The row, which a fallback reads.</param>
        /// <param name="newRowLine">Whether it is the empty last row, which shows no fallback until it takes a value (#1285 rule 6).</param>
        /// <param name="value">The value the cell holds, and then the one it shows.</param>
        /// <param name="shown">The fallback whose value it shows, or null.</param>
        public ValueKind KindOf(string header, TableEditorRow row, bool newRowLine, ref CellValue value, out BlankFallback shown)
        {
            shown = null;
            if (value.IsBlank && !newRowLine && _fallbacks.TryGetValue(header, out BlankFallback fallback))
            {
                CellValue fallen = fallback.Value(row);
                if (!fallen.IsBlank)
                {
                    value = fallen;
                    shown = fallback;
                    return fallback.Kind == FallbackKind.Derived ? ValueKind.Derived : ValueKind.Inherited;
                }
            }
            return WorkedOut(header) ? ValueKind.Derived : ValueKind.Typed;
        }

        /// <summary>What a value that was not typed says of itself besides its text: its derived column's words, or the fallback's it shows; else null.</summary>
        public string DescriptionOf(string header, BlankFallback shown) => DerivedOf(header) is DerivedColumn derived ? derived.Description : shown?.Description;

        /// <summary>A column's number format, the table's own or the worked-out one's, or null.</summary>
        public string FormatOf(string header) => DerivedOf(header) is DerivedColumn derived ? derived.NumberFormat : _schema.FindColumn(header)?.NumberFormat;

        /// <summary>
        /// A value as a column's cell shows it. Only a column of numbers has a separator between the thousands (#1395): in any
        /// other a number can be a date or a name, such as a pile marked 12000 in an Excel sheet.
        /// </summary>
        public string Shown(string header, CellValue value) =>
            DateText(header, value) ?? Shown(value, Counts(header) ? FormatOf(header) : TableNumbers.Plain(FormatOf(header)));

        private string DateText(string header, CellValue value) =>
            value.Kind == CellKind.Number && _schema.FindColumn(header)?.HoldsDates == true
                ? ColumnSpec.NumberAsText(value.Number, asDate: true) : null;

        private bool Counts(string header) => DerivedOf(header) is DerivedColumn derived ? derived.Numeric : HoldsNumbers(header);

        /// <summary>A value as a cell shows it: a number in the format, or in <see cref="TableNumbers.General"/>, with the user's separators; else as Excel shows it.</summary>
        public string Shown(CellValue value, string numberFormat)
        {
            switch (value.Kind)
            {
                case CellKind.Number:
                    string format = string.IsNullOrEmpty(numberFormat) ? TableNumbers.General : numberFormat;
                    string text = value.Number.ToString(format, _numbers);
                    // One that shows as zero has no minus sign: .NET Framework gives none, and .NET gives "-0.000".
                    return value.Number < 0 && !text.Any(c => c >= '1' && c <= '9') ? 0d.ToString(format, _numbers) : text;
                case CellKind.Empty:
                    return string.Empty;
                default:
                    return value.ToString();
            }
        }

        /// <summary>A value as <see cref="Shown(string, CellValue)"/> writes it, with no separator between the thousands: what a copy gives.</summary>
        public string Plain(string header, CellValue value) =>
            DateText(header, value) ?? Shown(value, TableNumbers.Plain(FormatOf(header)));

        /// <summary>A column's header as the window shows it: its words, and its unit in brackets, "Length (mm)" (#1377 task 3).</summary>
        public string HeaderText(string header)
        {
            string unit = DerivedOf(header) is DerivedColumn derived ? derived.Unit : _schema.FindColumn(header)?.Unit;
            return string.IsNullOrWhiteSpace(unit) ? header : header + " (" + unit + ")";
        }

        // ---- Sides ----

        /// <summary>Whether a column of the table holds numbers, whole or not.</summary>
        public bool HoldsNumbers(string header) =>
            _schema.FindColumn(header) is ColumnSpec spec && (spec.Type == ColumnType.Number || spec.Type == ColumnType.Integer);

        /// <summary>Where a value of this kind stands: a number on the right, TRUE, FALSE and an error in the middle, as Excel shows them, the rest on the left.</summary>
        public static TextSide SideOf(CellKind kind) =>
            kind == CellKind.Number ? TextSide.Right : kind == CellKind.Boolean || kind == CellKind.Error ? TextSide.Middle : TextSide.Left;

        /// <summary>
        /// Where a value stands in a column: on the side its table definition sets (<see cref="ColumnSpec.Side"/>), on the right in a
        /// numeric worked-out column, else by its kind.
        /// </summary>
        public TextSide SideOf(string header, CellKind kind)
        {
            if (DerivedOf(header) is DerivedColumn derived) return derived.Numeric ? TextSide.Right : SideOf(kind);
            ColumnSide side = _schema.FindColumn(header)?.Side ?? ColumnSide.ByKind;
            return side == ColumnSide.Left ? TextSide.Left : side == ColumnSide.Right ? TextSide.Right : SideOf(kind);
        }

        /// <summary>Whether a column's header stands on the right, over its numbers (record row 9).</summary>
        public bool HeaderOnTheRight(string header) =>
            SideOf(header, HoldsNumbers(header) ? CellKind.Number : CellKind.Text) == TextSide.Right;

        // ---- Lists ----

        /// <summary>What a column offers to pick from: its list's items, or its choices as the table defines them; none for any other.</summary>
        public IReadOnlyList<string> ItemsOf(string header) =>
            _lists.TryGetValue(header, out PickList list) ? list.Items
            : _schema.FindColumn(header) is ColumnSpec spec && spec.Type == ColumnType.Choice ? spec.Choices : new string[0];

        /// <summary>
        /// The words for a value that no item of its column's list holds, matched by the text the cell shows (trimmed, case
        /// ignored); null for a blank, for a value on the list, and where the list is empty or says nothing.
        /// </summary>
        public string OffListWords(string header, CellValue value)
        {
            if (value.IsBlank || !_lists.TryGetValue(header, out PickList list) || list.Items.Count == 0 || list.OffList == null) return null;
            string shown = Shown(header, value);
            return list.Items.Contains(shown.Trim(), StringComparer.OrdinalIgnoreCase) ? null : list.OffList(shown);
        }

        // ---- Typing ----

        /// <summary>
        /// The text a cell opens with. A date opens as shown, another number to the fifteen digits Excel keeps of a typed
        /// one. A blank opens empty, a text of spaces alone too. Any other value opens as shown.
        /// </summary>
        public string OpeningText(string header, CellValue value) =>
            value.Kind == CellKind.Number ? DateText(header, value) ?? value.Number.ToString("G15", _numbers)
                : value.IsBlank ? string.Empty : Shown(header, value);

        /// <summary>
        /// The value a typed text stands for. In a text column it stays text, as typed (#147 item 28: a mark such as "12"
        /// keeps its kind); elsewhere as Excel's General takes it, with the user's separators (<see cref="TypedNumber"/>): a number,
        /// TRUE or FALSE, or the text. Blank text is an empty cell.
        /// </summary>
        public CellValue Typed(string text, ColumnSpec spec)
        {
            if (text == null || text.Trim().Length == 0) return CellValue.Empty;
            if (spec != null && spec.Type == ColumnType.Text) return CellValue.FromText(text);
            string trimmed = text.Trim();
            if (TypedNumber.TryRead(trimmed, _numbers, out double number)) return CellValue.FromNumber(number);
            if (string.Equals(trimmed, "TRUE", StringComparison.OrdinalIgnoreCase)) return CellValue.FromBoolean(true);
            if (string.Equals(trimmed, "FALSE", StringComparison.OrdinalIgnoreCase)) return CellValue.FromBoolean(false);
            return CellValue.FromText(text);
        }

        /// <summary>
        /// The value of a text typed in a cell that held <paramref name="held"/>: that very value where the text is the one a number or
        /// an error opened with, so one typed back is no edit, also one of more than fifteen digits. A held text is read anew: a
        /// number stored as text becomes the number once it is typed.
        /// </summary>
        public CellValue Typed(string text, string header, CellValue held) =>
            (held.Kind == CellKind.Number || held.Kind == CellKind.Error) && string.Equals(text, OpeningText(header, held), StringComparison.Ordinal)
                ? held : Typed(text, _schema.FindColumn(header));
    }
}
