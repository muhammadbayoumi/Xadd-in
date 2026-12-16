using System;
using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>How a row waiting for Excel is marked (W-S7, #147; the owner chooses between the two).</summary>
    public enum RowMark
    {
        /// <summary>The row's background only: the owner's #147 colours.</summary>
        Tint,

        /// <summary>
        /// The background, and also the text and a 2-px edge on the first cell, as Supabase's grid marks them: an added row's
        /// text in the link colour, a deleted row's in the destructive colour and struck through
        /// (<c>apps/studio/styles/grid.css@86c813ec:53-91</c>).
        /// </summary>
        TintAndText,
    }

    /// <summary>How the delete button is drawn (W-S7; the owner chooses between the two).</summary>
    public enum DeleteLook
    {
        /// <summary>Windows' own button cell (D16).</summary>
        Native,

        /// <summary>A flat × in the cell, in the theme's colours, with its own hover and pressed backgrounds.</summary>
        Flat,
    }

    /// <summary>What a row waits for Excel to do.</summary>
    public enum RowPending
    {
        /// <summary>Nothing.</summary>
        None,

        /// <summary>The row was added in the window and is not in the table yet.</summary>
        Added,

        /// <summary>The row was deleted in the window and is still in the table.</summary>
        Deleted,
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
        public DerivedColumn(string header, string after, Func<IReadOnlyList<TableEditorRow>, IReadOnlyList<CellValue>> values,
                             string numberFormat = null, ColumnTip tip = null)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A derived column needs a header.", nameof(header));
            if (string.IsNullOrWhiteSpace(after)) throw new ArgumentException("A derived column follows one of the table's columns.", nameof(after));
            Header = header.Trim();
            After = after;
            Values = values ?? throw new ArgumentNullException(nameof(values));
            NumberFormat = numberFormat;
            Tip = tip;
        }

        /// <summary>The header.</summary>
        public string Header { get; }

        /// <summary>The header of the table's column it follows.</summary>
        public string After { get; }

        /// <summary>Computes one value for each row, in the rows' order.</summary>
        public Func<IReadOnlyList<TableEditorRow>, IReadOnlyList<CellValue>> Values { get; }

        /// <summary>The number format of its numbers, or <c>null</c>.</summary>
        public string NumberFormat { get; }

        /// <summary>Its description, or <c>null</c>.</summary>
        public ColumnTip Tip { get; }
    }

    /// <summary>
    /// The value a blank cell of an editable column shows in italics, such as the cover a type takes from Preferences
    /// (W-S7, #147). The cell stays editable; typing replaces the italic value, and the table still holds the blank.
    /// </summary>
    public sealed class BlankFallback
    {
        /// <summary>Creates a fallback for the table's column <paramref name="header"/>.</summary>
        public BlankFallback(string header, Func<TableEditorRow, CellValue> value)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A fallback names its column.", nameof(header));
            Header = header;
            Value = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>The column's header.</summary>
        public string Header { get; }

        /// <summary>The value a blank cell of a row shows, or an empty value to show nothing.</summary>
        public Func<TableEditorRow, CellValue> Value { get; }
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

        /// <summary>The key the read gave the row, "" when it has none; "" for a row added in the window.</summary>
        public string Key { get; }

        /// <summary>The row's number on the sheet when it was read, or 0 for a row added in the window.</summary>
        public int SheetRow { get; }

        /// <summary>Whether the row was added in the window and is not in the table yet.</summary>
        public bool IsNew => SheetRow == 0;

        /// <summary>What the row waits for Excel to do.</summary>
        public RowPending Pending { get; internal set; }

        /// <summary>The value under one of the table's headers, matched trimmed and ignoring case; empty when there is none.</summary>
        public CellValue this[string header]
        {
            get
            {
                if (header == null) throw new ArgumentNullException(nameof(header));
                CellValue value;
                return _values.TryGetValue(TableHeaders.Normalize(header), out value) ? value : CellValue.Empty;
            }
        }

        internal void Set(string header, CellValue value) => _values[TableHeaders.Normalize(header)] = value;
    }

    /// <summary>A value the user committed in one cell, for the window to send to Excel. The editor writes nothing.</summary>
    public sealed class CellEditedEventArgs : EventArgs
    {
        internal CellEditedEventArgs(TableEditorRow row, string header, CellValue before, CellValue after)
        {
            Row = row;
            Header = header;
            Before = before;
            After = after;
        }

        /// <summary>The row.</summary>
        public TableEditorRow Row { get; }

        /// <summary>The column's header, as the schema spells it.</summary>
        public string Header { get; }

        /// <summary>The value the window held before: what Excel is expected to hold.</summary>
        public CellValue Before { get; }

        /// <summary>The value the user typed or pasted.</summary>
        public CellValue After { get; }
    }

    /// <summary>A press of a row's delete button. The editor deletes nothing.</summary>
    public sealed class RowDeleteEventArgs : EventArgs
    {
        internal RowDeleteEventArgs(TableEditorRow row) => Row = row;

        /// <summary>The row.</summary>
        public TableEditorRow Row { get; }
    }

    /// <summary>A paste the editor refused because it reached a column the user does not type.</summary>
    public sealed class PasteRefusedEventArgs : EventArgs
    {
        internal PasteRefusedEventArgs(IReadOnlyList<string> headers) => Headers = headers;

        /// <summary>The headers of the read-only columns the paste reached.</summary>
        public IReadOnlyList<string> Headers { get; }
    }
}
