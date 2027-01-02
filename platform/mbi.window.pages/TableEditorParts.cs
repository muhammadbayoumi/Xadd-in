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

        /// <summary>Names the table of an undo or redo that the current page cannot show.</summary>
        public string ChangeElsewhere { get; set; } = "The change was in {0}, which this page does not show.";

        /// <summary>A refusal starts with this, on the cell's glyph (#147 item 4).</summary>
        public string ErrorPrefix { get; set; } = "Error:";

        /// <summary>
        /// An error of the row as a whole starts with this, and a warning with <see cref="RowWarningPrefix"/>: it shows on the
        /// row's first cell, and is not about that cell's value (#1698).
        /// </summary>
        public string RowErrorPrefix { get; set; } = "Row error:";

        /// <summary>A warning of the row as a whole starts with this (<see cref="RowErrorPrefix"/>).</summary>
        public string RowWarningPrefix { get; set; } = "Row warning:";

        /// <summary>The delete button's name, before the row's key, and the row menu's item (Supabase's «Delete row»).</summary>
        public string DeleteRow { get; set; } = "Delete row";

        /// <summary>The row menu's item that selects the row in Excel (design 3.15, the grid's own actions).</summary>
        public string ShowInSheet { get; set; } = "Show in sheet";

        /// <summary>The action before the names of the columns to keep in view while scrolling.</summary>
        public string Pin { get; set; } = "Pin";

        /// <summary>The action before the names of the columns to scroll with the others.</summary>
        public string Unpin { get; set; } = "Unpin";

        /// <summary>Why a table of one row keeps its row: the turned-off ×'s tooltip.</summary>
        public string OneRowRule { get; set; } = "This table always has one row, so it can't be deleted.";

        /// <summary>A paste with more rows than there are, in a table that takes no new ones.</summary>
        public string PastePastLastRow { get; set; } = "You copied more rows than there are from here to the last one. Copy fewer, or start further up.";

        /// <summary>A paste wider than the columns from the current one to the last.</summary>
        public string PastePastLastColumn { get; set; } = "You copied more columns than there are from here to {0}, the last one. Copy fewer, or start further left.";

        /// <summary>A paste that reaches a column the window derives, when the column says nothing of its own.</summary>
        public string PasteOverDerived { get; set; } = "{0} is worked out, so nothing can be pasted in it. Paste the columns on each side of it separately.";

        /// <summary>When the paste could use only Excel's displayed numbers.</summary>
        public string PasteAsShown { get; set; } = "The numbers were pasted as Excel shows them, so decimals it does not show are missing. " +
            "To keep them, show all the rows and columns you are copying, then copy again.";

        /// <summary>When the paste left out a heading row copied from Excel.</summary>
        public string PasteWithoutHeadings { get; set; } = "The heading row was not pasted.";

        /// <summary>A paste Windows refused because another program holds the clipboard.</summary>
        public string ClipboardBusy { get; set; } = "Another program is using the clipboard, so nothing was pasted. Try again.";

        /// <summary>A finding that is a warning starts with this, on its glyph (#147 item 4).</summary>
        public string WarningPrefix { get; set; } = "Warning:";

        /// <summary>A cell waiting for Excel, on its tooltip (design 3.6.4 step 5: «waiting for Excel»).</summary>
        public string Waiting { get; set; } = "Waiting for Excel";

        /// <summary>Why the × of a row already waiting to be deleted is off.</summary>
        public string AlreadyDeleting { get; set; } = "This row is already being deleted.";

        /// <summary>Why a row waiting to be deleted takes no edit, paste or clear (#147 N10).</summary>
        public string DeletingRowLocked { get; set; } = "This row is being deleted, so it takes no changes.";

        /// <summary>A batch Excel took only in part (#555's PartlyWritten), said once (#147 item 4).</summary>
        public string PartlyWritten { get; set; } = "Only part of the change was saved. What is marked was not.";

        /// <summary>A row added in the window and waiting for Excel, to a screen reader (#147 item 24).</summary>
        public string AddedRow { get; set; } = "New, not saved yet";

        /// <summary>A row deleted in the window and waiting for Excel, to a screen reader (#147 item 24).</summary>
        public string DeletedRow { get; set; } = "Being deleted";

        /// <summary>The delete column's header, to a screen reader: the header shows no words (#147 N13).</summary>
        public string DeleteColumn { get; set; } = "Delete";

        /// <summary>A row's name to a screen reader while its key is blank, such as a row just added (#147 N11).</summary>
        public string UnnamedRow { get; set; } = "Row without a name";
    }

    /// <summary>What a row shown in the editor waits for Excel to do (#555: a batch written, waiting, or refused).</summary>
    public enum RowPending
    {
        /// <summary>Nothing.</summary>
        None,

        /// <summary>The row was added in the window and Excel does not hold it yet.</summary>
        Added,

        /// <summary>The row was deleted in the window and Excel still holds it.</summary>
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
        /// <param name="refusal">What a paste that reaches it says, or <c>null</c> for the editor's words.</param>
        /// <param name="numeric">Whether its values are numbers, or spans of them, set on the right (#1377 Q1 A).</param>
        /// <param name="unit">
        /// The unit its header shows after its words in the window only, such as "mm" (#1377 Q2 A), or <c>null</c>; as
        /// <see cref="ColumnSpec.Unit"/>, never part of <paramref name="header"/>.
        /// </param>
        /// <exception cref="ArgumentException">The header or the column it follows is blank.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
        public DerivedColumn(string header, string after, Func<IReadOnlyList<TableEditorRow>, IReadOnlyList<CellValue>> values,
                             string numberFormat = null, ColumnTip tip = null, string description = null, string refusal = null,
                             bool numeric = false, string unit = null)
        {
            Numeric = numeric;
            Unit = unit;
            Refusal = refusal;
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

        /// <summary>What a paste that reaches the column says, or <c>null</c>.</summary>
        public string Refusal { get; }

        /// <summary>Whether its values are numbers, or spans of them, set on the right (#1377 Q1 A).</summary>
        public bool Numeric { get; }

        /// <summary>The unit its header shows after its words in the window only, or <c>null</c> (#1377 Q2 A).</summary>
        public string Unit { get; }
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
        /// <param name="kind">Where the value comes from: another table's value as it is (the default), or one worked out
        /// from another table, drawn as a derived column's values are (#1377 Q1 A).</param>
        /// <exception cref="ArgumentException">The header or the description is blank.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
        public BlankFallback(string header, Func<TableEditorRow, CellValue> value, string description,
                             FallbackKind kind = FallbackKind.Inherited)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A fallback names its column.", nameof(header));
            if (string.IsNullOrWhiteSpace(description)) throw new ArgumentException("An italic value is described in words.", nameof(description));
            Header = TableHeaders.Normalize(header);
            Value = value ?? throw new ArgumentNullException(nameof(value));
            Description = description;
            Kind = kind;
        }

        /// <summary>Whether the value is another table's, as it is, or worked out from another table (#1377 Q1 A).</summary>
        public FallbackKind Kind { get; }

        /// <summary>The column's header, normalised as <see cref="TableHeaders"/> says.</summary>
        public string Header { get; }

        /// <summary>The value a blank cell of a row shows, or an empty value to show nothing.</summary>
        public Func<TableEditorRow, CellValue> Value { get; }

        /// <summary>What an italic value says besides the value.</summary>
        public string Description { get; }
    }

    /// <summary>
    /// Where a blank cell's fallback comes from (#1377 Q1 A, -7954919905). An inherited value is another table's value
    /// the row takes as it is, such as the cover Settings gives a type: italic, tertiary-foreground, with «↓». A
    /// derived one is worked out from another table, such as a type's piles counted on Piles, and looks as a derived
    /// column's values do: italic, muted-foreground.
    /// </summary>
    public enum FallbackKind
    {
        /// <summary>Another table's value, taken as it is.</summary>
        Inherited,

        /// <summary>A value worked out from another table.</summary>
        Derived,
    }

    /// <summary>
    /// Where the value a cell shows comes from, which decides its look (#1377 Q1 A, -7954919905): typed into the table,
    /// upright in foreground; derived (a derived column, a column the page fills, a derived fallback), italic in
    /// muted-foreground; or inherited (another table's value a blank cell shows), italic in tertiary-foreground, with
    /// «↓». <see cref="TableCells.KindOf"/> decides it.
    /// </summary>
    public enum ValueKind
    {
        /// <summary>A value the table holds, or a blank one.</summary>
        Typed,

        /// <summary>A value worked out from the table or from another one.</summary>
        Derived,

        /// <summary>Another table's value, which a blank cell shows until a value is typed over it.</summary>
        Inherited,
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

        // A row begun by Add in a filtered desktop table stays with its choice until the project accepts it.
        internal string DraftChoice { get; set; }
        internal bool ImmediateCopy { get; set; }

        /// <summary>What the row waits for Excel to do; the window marks it (<c>TableEditor.SetRowPending</c>).</summary>
        public RowPending Pending { get; internal set; }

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

        /// <summary>The row of the read it was last read from, or null for one no read held yet.</summary>
        internal RowSnapshot Read { get; private set; }

        /// <summary>Where the project holds an added row while the rest of its step waits, or null.</summary>
        internal RowRef Placed { get; set; }

        // Keep the row itself so that a rename or deletion before the first name is seen.
        internal TableEditorRow CopiedFrom { get; set; }

        /// <summary>The columns of that read.</summary>
        internal IReadOnlyList<string> ReadHeaders { get; private set; }

        internal void ReadFrom(RowSnapshot read, IReadOnlyList<string> headers)
        {
            Read = read;
            ReadHeaders = headers;
        }

        internal void Set(string header, CellValue value) => _values[TableHeaders.Normalize(header)] = value;
    }

    /// <summary>
    /// A request to delete rows: by the ×, the row header's menu, or Delete on selected rows. The editor deletes nothing:
    /// the window sends it on.
    /// </summary>
    public sealed class RowDeleteEventArgs : EventArgs
    {
        internal RowDeleteEventArgs(IReadOnlyList<TableEditorRow> rows) => Rows = rows;

        /// <summary>The first row.</summary>
        public TableEditorRow Row => Rows[0];

        /// <summary>Every row, in the grid's order.</summary>
        public IReadOnlyList<TableEditorRow> Rows { get; }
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

        /// <summary>The value the user typed, pasted or cleared to.</summary>
        public CellValue After { get; }
    }

    /// <summary>
    /// One gesture that changed several cells, and perhaps added rows: a paste, or Delete over a selection (design 3.9:
    /// one gesture is one batch, one undo step). The editor writes nothing; the window sends it as one batch.
    /// </summary>
    public sealed class EditsCommittedEventArgs : EventArgs
    {
        internal EditsCommittedEventArgs(string name, IReadOnlyList<CellEditedEventArgs> edits, IReadOnlyList<TableEditorRow> inserted)
        {
            Name = name;
            Edits = edits;
            Inserted = inserted;
        }

        /// <summary>The name of the step in the undo history.</summary>
        public string Name { get; }

        /// <summary>The values set in rows the grid already showed, in the grid's order.</summary>
        public IReadOnlyList<CellEditedEventArgs> Edits { get; }

        /// <summary>
        /// The rows a paste added below the last row, in order, with their values (#147 stage 3 row 28: a paste past the
        /// last row inserts rows, as Excel's table grows under a write).
        /// </summary>
        public IReadOnlyList<TableEditorRow> Inserted { get; }
    }

    /// <summary>A row the user asked to see in the sheet, from the row header's menu.</summary>
    public sealed class RowEventArgs : EventArgs
    {
        internal RowEventArgs(TableEditorRow row) => Row = row;

        /// <summary>The row.</summary>
        public TableEditorRow Row { get; }
    }

    /// <summary>
    /// A paste the editor refused whole (#147 stage 3 row 28): it reached a column the user does not type, ran past the
    /// last column, or a value failed stage 1. It names the first cell that refused it.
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

        /// <summary>
        /// Why, in words, without a prefix. The cell's glyph shows it with "Error:" first (<see cref="TableEditorWords.ErrorPrefix"/>);
        /// a window that shows it elsewhere puts that prefix first too.
        /// </summary>
        public string Message { get; }
    }
}
