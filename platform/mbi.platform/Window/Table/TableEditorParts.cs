using System;
using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>How the delete button is drawn (W-S7; the owner chooses between the two).</summary>
    public enum DeleteLook
    {
        /// <summary>Windows' own push button, drawn by <c>ButtonRenderer</c> in the theme's states (D16).</summary>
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

    /// <summary>How grave a finding is. Both show on Windows' error glyph (#147); the row's colours and the words differ.</summary>
    public enum FindingKind
    {
        /// <summary>An error: the words start "Error:".</summary>
        Error,

        /// <summary>A warning: the words start "Warning:".</summary>
        Warning,
    }

    /// <summary>
    /// The words the editor says: on a tooltip, to a screen reader, or in a menu. The window sets them; until the window's
    /// words for the grid are written (#296, paused), each one the product does not produce yet says so, as
    /// <see cref="Pending"/>, rather than borrow a sentence (#147 item 18).
    /// </summary>
    public sealed class TableEditorWords
    {
        /// <summary>The placeholder of a sentence the window's words (#296) will write.</summary>
        public const string Pending = "[words pending #296]";

        /// <summary>A finding that is an error starts with this (#147 item 4).</summary>
        public string ErrorPrefix { get; set; } = "Error:";

        /// <summary>A finding that is a warning starts with this (#147 item 4).</summary>
        public string WarningPrefix { get; set; } = "Warning:";

        /// <summary>The delete button's name, before the row's key, and the row menu's item (Supabase's «Delete row»).</summary>
        public string DeleteRow { get; set; } = "Delete row";

        /// <summary>The row menu's item that selects the row in Excel (design 3.15, the grid's own actions).</summary>
        public string ShowInSheet { get; set; } = "Show in sheet";

        /// <summary>A cell waiting for Excel (design 3.6.4 step 5: the status bar says "waiting for Excel").</summary>
        public string Waiting { get; set; } = "Waiting for Excel";

        /// <summary>Why a table of one row keeps its row: the turned-off ×'s tooltip.</summary>
        public string OneRowRule { get; set; } = Pending;

        /// <summary>Why the × of a row already waiting to be deleted is off.</summary>
        public string AlreadyDeleting { get; set; } = Pending;

        /// <summary>Why nothing can be changed while the workbook cannot keep a write (D-S4).</summary>
        public string ReadOnly { get; set; } = Pending;

        /// <summary>A paste wider than the columns left of the current one.</summary>
        public string PastePastLastColumn { get; set; } = Pending;

        /// <summary>A row added in the window and waiting for Excel, to a screen reader.</summary>
        public string AddedRow { get; set; } = Pending;

        /// <summary>A row deleted in the window and waiting for Excel, to a screen reader.</summary>
        public string DeletedRow { get; set; } = Pending;

        /// <summary>A batch that Excel took only in part (#555's PartlyWritten).</summary>
        public string PartlyWritten { get; set; } = Pending;

        /// <summary>Why a row waiting to be deleted takes no edit, paste or clear (#147 N10).</summary>
        public string DeletingRowLocked { get; set; } = Pending;

        /// <summary>The delete column's header, to a screen reader: the header shows no words (#147 N13).</summary>
        public string DeleteColumn { get; set; } = "Delete";

        /// <summary>A row's name to a screen reader while its key is blank, such as a row just added (#147 N11).</summary>
        public string UnnamedRow { get; set; } = Pending;
    }

    /// <summary>Where the delete column stands (W-S7 N7; the owner chooses).</summary>
    public enum DeletePlace
    {
        /// <summary>After the last column, scrolled with the rows: out of view at a narrow page until the grid is scrolled.</summary>
        Trailing,

        /// <summary>Right after the key columns, frozen with them, so it stays in view at every width.</summary>
        AfterKey,
    }

    /// <summary>
    /// The colours of one kind of row (W-S7 round 3, #147 items 5-8): its cells' background and text, and the edge on its
    /// leading cell, or none. A deleted row is always struck through, and a row with a finding always carries Windows'
    /// error glyph, so no kind of row is told apart by colour alone.
    /// </summary>
    public sealed class RowRole
    {
        /// <summary>Creates a row's colours; each opaque.</summary>
        public RowRole(System.Drawing.Color back, System.Drawing.Color fore, System.Drawing.Color? edge)
        {
            if (back.A != 255 || fore.A != 255 || (edge.HasValue && edge.Value.A != 255))
                throw new ArgumentException("A row's colours are opaque; lay a translucent token over the background first.");
            Back = back;
            Fore = fore;
            Edge = edge;
        }

        /// <summary>The cells' background.</summary>
        public System.Drawing.Color Back { get; }

        /// <summary>The cells' text, and a deleted row's strikethrough.</summary>
        public System.Drawing.Color Fore { get; }

        /// <summary>The edge on the row's leading cell, or <c>null</c> for none.</summary>
        public System.Drawing.Color? Edge { get; }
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
        /// <param name="description">What a screen reader says of each of its values besides the value, or <c>null</c>.</param>
        /// <param name="refusal">What a paste that reaches it says, or <c>null</c>.</param>
        public DerivedColumn(string header, string after, Func<IReadOnlyList<TableEditorRow>, IReadOnlyList<CellValue>> values,
                             string numberFormat = null, ColumnTip tip = null, string description = null, string refusal = null)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A derived column needs a header.", nameof(header));
            if (string.IsNullOrWhiteSpace(after)) throw new ArgumentException("A derived column follows one of the table's columns.", nameof(after));
            Header = header.Trim();
            After = after;
            Values = values ?? throw new ArgumentNullException(nameof(values));
            NumberFormat = numberFormat;
            Tip = tip;
            Description = description;
            Refusal = refusal;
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

        /// <summary>The accessible description of each of its cells (#147 item 24), or <c>null</c>.</summary>
        public string Description { get; }

        /// <summary>What a paste that reaches the column says, or <c>null</c>.</summary>
        public string Refusal { get; }
    }

    /// <summary>
    /// The value a blank cell of an editable column shows in italics, such as the cover a type takes from Preferences
    /// (W-S7, #147). The cell stays editable; typing replaces the italic value, and the table still holds the blank.
    /// </summary>
    public sealed class BlankFallback
    {
        /// <summary>Creates a fallback for the table's column <paramref name="header"/>.</summary>
        /// <param name="header">The column's header.</param>
        /// <param name="value">The value a blank cell of a row shows.</param>
        /// <param name="description">What a screen reader says of an italic value besides the value (#147 item 24).</param>
        public BlankFallback(string header, Func<TableEditorRow, CellValue> value, string description)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A fallback names its column.", nameof(header));
            if (string.IsNullOrWhiteSpace(description)) throw new ArgumentException("An italic value is described in words.", nameof(description));
            Header = header;
            Value = value ?? throw new ArgumentNullException(nameof(value));
            Description = description;
        }

        /// <summary>The column's header.</summary>
        public string Header { get; }

        /// <summary>The value a blank cell of a row shows, or an empty value to show nothing.</summary>
        public Func<TableEditorRow, CellValue> Value { get; }

        /// <summary>The accessible description of an italic value.</summary>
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

        /// <summary>The key the table holds the row under, "" when it has none; "" for a row added in the window.</summary>
        public string Key { get; internal set; }

        /// <summary>The row's number on the sheet, or 0 for a row added in the window that Excel does not hold yet.</summary>
        public int SheetRow { get; internal set; }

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

        /// <summary>The values, by header.</summary>
        public IReadOnlyDictionary<string, CellValue> Values => _values;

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

    /// <summary>
    /// One gesture that changed several cells, and perhaps added rows: a paste, or Delete over a selection (design 3.9:
    /// one gesture is one batch, one undo step). The editor writes nothing; the window sends it as one batch.
    /// </summary>
    public sealed class EditsCommittedEventArgs : EventArgs
    {
        internal EditsCommittedEventArgs(IReadOnlyList<CellEditedEventArgs> edits, IReadOnlyList<TableEditorRow> inserted)
        {
            Edits = edits;
            Inserted = inserted;
        }

        /// <summary>The values set in rows the grid already showed.</summary>
        public IReadOnlyList<CellEditedEventArgs> Edits { get; }

        /// <summary>
        /// The rows a paste added below the last row, in order, with their values (stage 3 row 28: a paste past the last
        /// row inserts rows, as Excel's table grows under a write).
        /// </summary>
        public IReadOnlyList<TableEditorRow> Inserted { get; }
    }

    /// <summary>A request to delete rows: by the ×, the row header's menu, or Delete on selected rows. The editor deletes nothing.</summary>
    public sealed class RowDeleteEventArgs : EventArgs
    {
        internal RowDeleteEventArgs(IReadOnlyList<TableEditorRow> rows) => Rows = rows;

        /// <summary>The first row.</summary>
        public TableEditorRow Row => Rows[0];

        /// <summary>Every row, in the grid's order.</summary>
        public IReadOnlyList<TableEditorRow> Rows { get; }
    }

    /// <summary>A row the user asked to see in the sheet, from the row header's menu.</summary>
    public sealed class RowEventArgs : EventArgs
    {
        internal RowEventArgs(TableEditorRow row) => Row = row;

        /// <summary>The row.</summary>
        public TableEditorRow Row { get; }
    }

    /// <summary>
    /// A paste the editor refused whole (stage 3 row 28): it reached a column the user does not type, or a value failed
    /// stage 1. It names the first cell that refused it.
    /// </summary>
    public sealed class PasteRefusedEventArgs : EventArgs
    {
        internal PasteRefusedEventArgs(string header, TableEditorRow row, int line, string message)
        {
            Header = header;
            Row = row;
            Line = line;
            Message = message;
        }

        /// <summary>The header of the first cell that refused the paste.</summary>
        public string Header { get; }

        /// <summary>That cell's row, or <c>null</c> when it is a row the paste would have added.</summary>
        public TableEditorRow Row { get; }

        /// <summary>The line of the pasted block it came from, counted from 1.</summary>
        public int Line { get; }

        /// <summary>Why, in words.</summary>
        public string Message { get; }
    }
}
