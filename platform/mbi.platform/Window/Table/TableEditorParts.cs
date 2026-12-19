using System;
using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>
    /// The words the editor says: on a tooltip, to a screen reader, or in a menu. The window sets them; until the window's
    /// words for the grid are written (#296, paused), each one the product does not produce yet says so, as
    /// <see cref="Pending"/>, rather than borrow a sentence (#147 item 18).
    /// </summary>
    public sealed class TableEditorWords
    {
        /// <summary>The placeholder of a sentence the window's words (#296) will write.</summary>
        public const string Pending = "[words pending #296]";

        /// <summary>The delete button's name, before the row's key (Supabase's «Delete row»).</summary>
        public string DeleteRow { get; set; } = "Delete row";

        /// <summary>Why a table of one row keeps its row: the turned-off ×'s tooltip.</summary>
        public string OneRowRule { get; set; } = Pending;
    }

    /// <summary>
    /// A column's description, the header's tooltip. The same words are Excel's input message for the column, so they keep
    /// its limits: a title of up to 32 characters and a message of up to 255 (W-S7, #147).
    /// </summary>
    public sealed class ColumnTip
    {
        /// <summary>The longest title Excel's input message takes.</summary>
        public const int TitleLimit = 32;

        /// <summary>The longest message Excel's input message takes.</summary>
        public const int TextLimit = 255;

        /// <summary>Creates a description within Excel's limits.</summary>
        /// <exception cref="ArgumentException">The title or the words are blank, or longer than Excel takes.</exception>
        public ColumnTip(string title, string text)
        {
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A tip needs a title.", nameof(title));
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("A tip needs its words.", nameof(text));
            if (title.Length > TitleLimit) throw new ArgumentException("Excel's input message takes a title of up to 32 characters.", nameof(title));
            if (text.Length > TextLimit) throw new ArgumentException("Excel's input message takes up to 255 characters.", nameof(text));
            Title = title;
            Text = text;
        }

        /// <summary>The title: the column's header.</summary>
        public string Title { get; }

        /// <summary>The words, units included.</summary>
        public string Text { get; }
    }

    /// <summary>
    /// A column the window shows and no table holds: read-only, in italics, its values computed from the rows each time
    /// they change (W-S7, #147: derived values live in the window only).
    /// </summary>
    public sealed class DerivedColumn
    {
        /// <summary>Creates a derived column shown after the table's column <paramref name="after"/>.</summary>
        /// <param name="header">The header, words only.</param>
        /// <param name="after">The header of the table's column it follows.</param>
        /// <param name="values">One value for each row, in the rows' order.</param>
        /// <param name="numberFormat">The number format of its numbers, or <c>null</c> for Excel's General.</param>
        /// <param name="tip">Its description, or <c>null</c>.</param>
        /// <param name="description">What a screen reader says of each of its values besides the value, or <c>null</c>.</param>
        /// <exception cref="ArgumentException">The header or the column it follows is blank.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
        public DerivedColumn(string header, string after, Func<IReadOnlyList<TableEditorRow>, IReadOnlyList<CellValue>> values,
                             string numberFormat = null, ColumnTip tip = null, string description = null)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A derived column needs a header.", nameof(header));
            if (string.IsNullOrWhiteSpace(after)) throw new ArgumentException("A derived column follows one of the table's columns.", nameof(after));
            Header = TableHeaders.Normalize(header);
            After = TableHeaders.Normalize(after);
            Values = values ?? throw new ArgumentNullException(nameof(values));
            NumberFormat = numberFormat;
            Tip = tip;
            Description = description;
        }

        /// <summary>The header.</summary>
        public string Header { get; }

        /// <summary>The header of the table's column it follows, normalised as <see cref="TableHeaders"/> says.</summary>
        public string After { get; }

        /// <summary>Computes one value for each row, in the rows' order.</summary>
        public Func<IReadOnlyList<TableEditorRow>, IReadOnlyList<CellValue>> Values { get; }

        /// <summary>The number format of its numbers, or <c>null</c>.</summary>
        public string NumberFormat { get; }

        /// <summary>Its description, or <c>null</c>.</summary>
        public ColumnTip Tip { get; }

        /// <summary>What each of its cells says besides its value, on its tooltip (#147 item 24), or <c>null</c>.</summary>
        public string Description { get; }
    }

    /// <summary>
    /// The value a blank cell of a table's column shows in italics, such as the cover a type takes from Preferences
    /// (W-S7, #147). The table still holds the blank.
    /// </summary>
    public sealed class BlankFallback
    {
        /// <summary>Creates a fallback for the table's column <paramref name="header"/>.</summary>
        /// <param name="header">The column's header.</param>
        /// <param name="value">The value a blank cell of a row shows.</param>
        /// <param name="description">What the italic value says besides the value, on its tooltip (#147 item 24).</param>
        /// <exception cref="ArgumentException">The header or the description is blank.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
        public BlankFallback(string header, Func<TableEditorRow, CellValue> value, string description)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A fallback names its column.", nameof(header));
            if (string.IsNullOrWhiteSpace(description)) throw new ArgumentException("An italic value is described in words.", nameof(description));
            Header = TableHeaders.Normalize(header);
            Value = value ?? throw new ArgumentNullException(nameof(value));
            Description = description;
        }

        /// <summary>The column's header, normalised as <see cref="TableHeaders"/> says.</summary>
        public string Header { get; }

        /// <summary>The value a blank cell of a row shows, or an empty value to show nothing.</summary>
        public Func<TableEditorRow, CellValue> Value { get; }

        /// <summary>What an italic value says besides the value.</summary>
        public string Description { get; }
    }

    /// <summary>One row the editor shows: where the table holds it, and its values as the window holds them now.</summary>
    public sealed class TableEditorRow
    {
        private readonly Dictionary<string, CellValue> _values;

        internal TableEditorRow(string key, int sheetRow, Dictionary<string, CellValue> values)
        {
            Key = key;
            SheetRow = sheetRow;
            _values = values;
        }

        /// <summary>The key the table holds the row under, "" when it has none.</summary>
        public string Key { get; internal set; }

        /// <summary>The row's number on the sheet.</summary>
        public int SheetRow { get; internal set; }

        /// <summary>The value under one of the table's headers, matched trimmed and ignoring case; empty when there is none.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="header"/> is null.</exception>
        public CellValue this[string header]
        {
            get
            {
                if (header == null) throw new ArgumentNullException(nameof(header));
                CellValue value;
                return _values.TryGetValue(TableHeaders.Normalize(header), out value) ? value : CellValue.Empty;
            }
        }

        /// <summary>The values, by header.</summary>
        public IReadOnlyDictionary<string, CellValue> Values => _values;
    }

    /// <summary>A request to delete rows, by the ×. The editor deletes nothing: the window sends it on.</summary>
    public sealed class RowDeleteEventArgs : EventArgs
    {
        internal RowDeleteEventArgs(IReadOnlyList<TableEditorRow> rows) => Rows = rows;

        /// <summary>The first row.</summary>
        public TableEditorRow Row => Rows[0];

        /// <summary>Every row, in the grid's order.</summary>
        public IReadOnlyList<TableEditorRow> Rows { get; }
    }
}
