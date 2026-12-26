using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's grid of one table of a module (W-S7, #147; design-shell.md's component list, <c>TableEditor</c>). It is
    /// Windows' own <see cref="DataGridView"/>, customised and never rebuilt (D16): Windows draws its cells, headers, focus,
    /// scrollbars and drop-down lists; the editor sets their colours from <see cref="TableEditorColours"/> and draws only
    /// the loading skeleton (W-S5's approved exception, Oxygen rule <c>app-window-loading-skeleton</c>) and the flat ×
    /// (Oxygen rule <c>app-window-table-delete-flat</c>, decision 0036).
    /// <para>
    /// This file is the read view, the first of W-S7's four parts: it shows a read of the table. The × raises
    /// <see cref="DeleteRequested"/>, and the window sends it on; the editor never writes to Excel. Typing, paste and the
    /// row menu are the input part (TableEditor.Input.cs); what Excel answers and the read's findings, the answers part
    /// (TableEditor.Answers.cs); what a screen reader hears, the access part (#147 -7838374561).
    /// </para>
    /// <para>The owner's decisions on #147 it keeps: rows 28 px high; headers in words, the description in their tooltip;
    /// derived values read-only and in italics; one × per row, frozen right after the key (the owner's «(a) After the key,
    /// fixed», #147 -7768873517); numbers in the column's format, right-aligned, and text left-aligned, as Excel's
    /// General; left to right only (#566).</para>
    /// </summary>
    public partial class TableEditor : DataGridView
    {
        /// <summary>A row's height, and the header row's, in logical pixels at 100 %: concept v26's (#1698).</summary>
        public const int RowHeight = 34;

        /// <summary>The size of the values' text, in logical pixels: concept v26's (#1698).</summary>
        private const int TextSize = 13;

        /// <summary>The size of the headers' text, in logical pixels: concept v26's (#1698).</summary>
        private const int HeaderTextSize = 12;

        /// <summary>
        /// The space each side of a value and of its header, in logical pixels: with the 3 Windows leaves by a text, concept
        /// v26's 8 (#1698). A contrast theme takes none, as it keeps Windows' lines between the columns.
        /// </summary>
        private const int CellSide = 5;

        /// <summary>The headers' typeface: v26's weight is 500, which Segoe UI lacks, and semibold is its next one up.</summary>
        private const string HeaderTypeface = SceneRenderer.LabelTypeface + " Semibold";

        /// <summary>The width of the delete column, in logical pixels.</summary>
        private const int GlyphColumnWidth = 32;

        /// <summary>
        /// The least width of a table's column, whatever its header and values, in pixels at every DPI (W-S7 part 1b; #1471
        /// would scale it).
        /// </summary>
        private const int LeastWidth = 40;

        /// <summary>
        /// The most a column weighs when the columns share the grid's width (<see cref="FitColumn"/>). Windows refuses weights
        /// that add up to more than 65,535 over all the columns (DataGridViewColumnCollection.Add's documented exceptions); at
        /// 1,000 at most, 65 columns stay within it. The number is this session's own (#1377 task 3).
        /// </summary>
        private const float MostWeight = 1000f;

        /// <summary>
        /// The width of the left column (<see cref="ShowsRowMarks"/>), in logical pixels: concept v26's on Piles (#1698
        /// -7980521223). It holds the current-row arrow and the star. A row's own glyph stands in the row's first cell
        /// (<see cref="GlyphOf"/>), as Windows draws none in a header this narrow (#984: 35 px at least).
        /// </summary>
        private const int RowHeaderWidth = 34;

        /// <summary>The delete button's text (#147: «one × per row»).</summary>
        private const string DeleteText = "×";

        private const string DeleteColumnName = "mbi.delete";

        /// <summary>The flat ×'s block: Supabase's tiny button, 26 px high (packages/ui/src/lib/constants.ts@86c813ec:61), rounded-md.</summary>
        private const int FlatBlock = 26;

        /// <summary>Tailwind 4.2's rounded-md, 0.375rem (Supabase pins tailwindcss ^4.2.4 and does not override it).</summary>
        private const int RoundedMd = 6;

        private readonly TableSchema _schema;
        private readonly List<TableEditorRow> _rows = new List<TableEditorRow>();
        private readonly Dictionary<TableEditorRow, DataGridViewRow> _gridRowOf = new Dictionary<TableEditorRow, DataGridViewRow>();
        // The rows of the read the window's filter keeps off the grid (RowFilter), by object: each the same row as long as the
        // read holds it, with its values, its waits and Excel's refusals, so that the filter showing it again brings it back
        // as it was, and a late answer still finds it.
        private readonly HashSet<TableEditorRow> _hidden = new HashSet<TableEditorRow>();
        private readonly Dictionary<string, DerivedColumn> _derived = new Dictionary<string, DerivedColumn>(TableHeaders.Comparer);
        private readonly Dictionary<string, BlankFallback> _fallbacks = new Dictionary<string, BlankFallback>(TableHeaders.Comparer);
        // The table's columns a page fills itself (SetFilled): read-only, in the derived look.
        private readonly HashSet<string> _filled = new HashSet<string>(TableHeaders.Comparer);
        // The columns a module gives a list of values to pick from at runtime (SetList), by header.
        private readonly Dictionary<string, PickList> _lists = new Dictionary<string, PickList>(TableHeaders.Comparer);
        // Whether a read was shown (Bind): a column becomes a list column only before.
        private bool _bound;
        private TableEditorColours _colours;

        // The choice cells' combo box editor, which Windows makes once and reuses; held to give it the theme's face (#974).
        private ComboBox _choiceEditor;
        private TableEditorWords _words = new TableEditorWords();
        private NumberFormatInfo _numbers = CultureInfo.CurrentCulture.NumberFormat;
        private Font _italic;
        private Font _text;
        private Font _headerText;
        private int _deleteHoverRow = -1;
        private int _deletePressedRow = -1;
        private bool _loading;
        private int _dpi = DpiScale.Default;

        /// <summary>Creates an editor for one table, with no rows, in the window's colours.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="schema"/> or <paramref name="colours"/> is null.</exception>
        public TableEditor(TableSchema schema, TableEditorColours colours)
        {
            _schema = schema ?? throw new ArgumentNullException(nameof(schema));
            _colours = colours ?? throw new ArgumentNullException(nameof(colours));

            DoubleBuffered = true;
            AutoGenerateColumns = false;
            // No frame of its own: the page around the grid draws its edges, and Windows' FixedSingle is a black line in
            // every pack (#976).
            BorderStyle = BorderStyle.None;
            // Rows come from a read; the page's own button adds one ("Add pile", #147 stage 3), never Windows' new-row
            // line (#147 item 9).
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToOrderColumns = false;
            AllowUserToResizeRows = false;
            // The row header selects its row (#147 item 11); a click in a cell selects cells.
            SelectionMode = Keyed ? DataGridViewSelectionMode.RowHeaderSelect : DataGridViewSelectionMode.CellSelect;
            MultiSelect = true;
            RightToLeft = RightToLeft.No;
            // No column at the left unless the page asks for one (ShowsRowMarks): the owner's answer 1 on #1698 (-7980693728).
            RowHeadersVisible = false;
            RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
            // The header row is as high as a row (#976): Windows' own sizing gives it the text's height only, thinner than the
            // rows under it. ApplySizes sets it at the window's DPI.
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            ShowCellToolTips = true;
            // Rows and their headers that say the row's key to a screen reader (#147 N11).
            RowTemplate = new TableGridRow { HeaderCell = new TableRowHeaderCell() };

            foreach (ColumnSpec spec in schema.Columns) Columns.Add(DataColumn(spec));
            Columns.Add(NewDeleteColumn());
            PlaceDelete();
            SetUpInput();
            // Record row 10 (#1377): the current cell's selection shows while the row menu is open, and goes when it closes.
            RowMenu.Opened += (s, e) => InvalidateCurrentRow();
            RowMenu.Closed += (s, e) => InvalidateCurrentRow();
            ApplyColours();
            // Sized at 96 until the window passes its DPI (ApplyDpi); the rows need no handle, the header row takes its height with one.
            ApplyText();
            ApplySizes();
        }

        /// <summary>The table the editor is bound to.</summary>
        public TableSchema Schema => _schema;

        /// <summary>The rows shown, in the grid's order.</summary>
        public IReadOnlyList<TableEditorRow> EditorRows => _rows.AsReadOnly();

        /// <summary>The column of each row's ×: the one place its identity is decided.</summary>
        public DataGridViewColumn DeleteColumn => Columns[DeleteColumnName];

        /// <summary>Whether the skeleton covers the grid while the table is read.</summary>
        public bool IsLoading => _loading;

        /// <summary>The colours. Setting them while the grid is shown redraws it in the new theme (#147 item 15).</summary>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public TableEditorColours Colours
        {
            get => _colours;
            set
            {
                _colours = value ?? throw new ArgumentNullException(nameof(value));
                ApplyColours();
                // A waiting cell keeps room for its frame under a contrast theme only (#147 S4): each waiting cell's own padding
                // and every column's room follow a switch into or out of the theme.
                foreach (DataGridViewCell cell in _pending.ToList()) if (cell.DataGridView == this) PadCell(cell);
                foreach (DataGridViewColumn column in Columns) RoomForColumn(column, takeBack: false);
                if (IsHandleCreated)
                {
                    AskForNativeParts();
                    // A light pack's headers are Windows' themed ones, wider than a dark pack's flat ones: the columns are
                    // laid out again, or a header fitted in one pack is cut in the other (#976).
                    FitColumns();
                }
                Invalidate();
            }
        }

        /// <summary>The words the editor says.</summary>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public TableEditorWords Words
        {
            get => _words;
            set
            {
                _words = value ?? throw new ArgumentNullException(nameof(value));
                ApplyTips();
                Invalidate();
            }
        }

        /// <summary>The separators numbers are shown with: Excel's. Defaults to the current culture's.</summary>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public NumberFormatInfo NumberFormat
        {
            get => _numbers;
            set
            {
                _numbers = value ?? throw new ArgumentNullException(nameof(value));
                Invalidate();
            }
        }

        /// <summary>
        /// The host's seam for the dark look of Windows' own parts of the grid (<c>NativeControlThemeApi</c>), or <c>null</c>
        /// to leave them in Windows' default. Set it before the grid's handle is made, or the next theme change applies it.
        /// </summary>
        public IControlThemeApi ThemeApi { get; set; }

        /// <summary>Raised when the user asks to delete a row the table allows to be deleted.</summary>
        public event EventHandler<RowDeleteEventArgs> DeleteRequested;

        // ---------------------------------------------------------------------------------------------------------------
        // Setting the grid up

        /// <summary>Sets a column's description, the header's tooltip: the same words as Excel's input message.</summary>
        /// <exception cref="ArgumentException">The editor has no such column.</exception>
        public void SetTip(string header, ColumnTip tip)
        {
            DataGridViewColumn column = ColumnOf(header) ?? throw new ArgumentException("The table has no column '" + header + "'.", nameof(header));
            column.ToolTipText = tip?.Text ?? string.Empty;
        }

        /// <summary>Adds a column the window derives, right after the table's column it follows.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="derived"/> is null.</exception>
        /// <exception cref="ArgumentException">The editor has a column of that header, or the table lacks the one it follows.</exception>
        public void AddDerived(DerivedColumn derived)
        {
            if (derived == null) throw new ArgumentNullException(nameof(derived));
            if (_schema.FindColumn(derived.Header) != null || _derived.ContainsKey(derived.Header))
                throw new ArgumentException("The editor already has a column '" + derived.Header + "'.", nameof(derived));
            DataGridViewColumn after = _schema.FindColumn(derived.After) == null ? null : ColumnOf(derived.After);
            if (after == null) throw new ArgumentException("The table has no column '" + derived.After + "'.", nameof(derived));

            DataGridViewTextBoxColumn column = TextColumn(derived.Header);
            ShowHeader(column, derived.Unit, derived.Numeric);
            column.ReadOnly = true;
            column.ToolTipText = derived.Tip?.Text ?? string.Empty;
            int before = _derived.Values.Count(d => TableHeaders.Comparer.Equals(d.After, derived.After));
            Columns.Insert(after.Index + 1 + before, column);
            _derived.Add(derived.Header, derived);
            PlaceDelete();
            Recompute();
            ApplyTips();
        }

        /// <summary>Sets the italic value a blank cell of a table's column shows.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="fallback"/> is null.</exception>
        /// <exception cref="ArgumentException">The table has no such column.</exception>
        public void SetFallback(BlankFallback fallback)
        {
            if (fallback == null) throw new ArgumentNullException(nameof(fallback));
            ColumnSpec spec = _schema.FindColumn(fallback.Header) ?? throw new ArgumentException("The table has no column '" + fallback.Header + "'.", nameof(fallback));
            _fallbacks[spec.Header] = fallback;
            ApplyTips();
            Invalidate();
        }

        /// <summary>
        /// Gives a table's column a list of values to pick from (#1301 part c): Windows' drop-down, as a choice column has, with
        /// the items in their order, one repeated (ordinal, case ignored) kept once at its first place. The first call makes the
        /// column a list column, before the first read only (<see cref="Bind"/>); a later call replaces the items, closing an
        /// open list first so it never shows the old ones. A value picked is the text typed (<see cref="Typed"/>): "16" in a
        /// number column is 16. A value no item holds, as one typed in Excel, shows as it is and carries a warning on its cell,
        /// the words <paramref name="offList"/> gives for its shown text (<see cref="MarkOffList()"/>); an empty list marks
        /// nothing.
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null, or an item is.</exception>
        /// <exception cref="ArgumentException">The table has no such column, or it is a choice column.</exception>
        /// <exception cref="InvalidOperationException">The column is not a list column yet, and a read was shown.</exception>
        public void SetList(string header, IReadOnlyList<string> items, Func<string, string> offList)
        {
            if (header == null) throw new ArgumentNullException(nameof(header));
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (offList == null) throw new ArgumentNullException(nameof(offList));
            if (items.Any(i => i == null)) throw new ArgumentNullException(nameof(items), "A list holds no null item.");
            ColumnSpec spec = _schema.FindColumn(header) ?? throw new ArgumentException("The table has no column '" + header + "'.", nameof(header));
            if (spec.Type == ColumnType.Choice) throw new ArgumentException("The column '" + spec.Header + "' is a choice column: its list is the schema's.", nameof(header));

            List<string> kept = items.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            DataGridViewComboBoxColumn column;
            if (!_lists.ContainsKey(spec.Header))
            {
                if (_bound) throw new InvalidOperationException("The column '" + spec.Header + "' becomes a list column before the first read only.");
                DataGridViewColumn old = Columns[spec.Header];
                column = ChoiceColumn(spec.Header);
                ShowHeader(column, spec);
                // Its least width and its share of the grid's width before its width, which Windows keeps at least as wide
                // (FitColumn).
                column.MinimumWidth = old.MinimumWidth;
                column.FillWeight = old.FillWeight;
                column.AutoSizeMode = old.AutoSizeMode;
                column.Width = old.Width;
                column.ReadOnly = old.ReadOnly;
                column.Visible = old.Visible;
                column.ToolTipText = old.ToolTipText;
                int index = old.Index;
                // The × is frozen after the keys (PlaceDelete): unfrozen first, the new column goes in at the old one's index,
                // and the whole order on screen is laid out again.
                foreach (DataGridViewColumn each in Columns) each.Frozen = false;
                Columns.RemoveAt(index);
                Columns.Insert(index, column);
                PlaceDelete();
                old.Dispose();
            }
            else
            {
                EndEditing();
                column = (DataGridViewComboBoxColumn)Columns[spec.Header];
            }
            column.Items.Clear();
            column.Items.AddRange(kept.Cast<object>().ToArray());
            _lists[spec.Header] = new PickList(kept, offList);
            MarkOffList();
            ApplyTips();
            Invalidate();
        }

        /// <summary>A list column's items and the words for a value none of them holds (<see cref="SetList"/>).</summary>
        private sealed class PickList
        {
            public PickList(IReadOnlyList<string> items, Func<string, string> offList)
            {
                Items = items;
                OffList = offList;
            }

            public IReadOnlyList<string> Items { get; }
            public Func<string, string> OffList { get; }
        }

        /// <summary>
        /// Marks the table's column of <paramref name="header"/> as one the page fills itself when it adds a row: read-only, in
        /// italics as a derived column is, and a paste over it is refused with <see cref="TableEditorWords.PasteOverDerived"/>.
        /// A read still gives its values. A table that cannot be changed now and can again keeps the column read-only
        /// (<see cref="SetReadOnly"/>).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="header"/> is null.</exception>
        /// <exception cref="ArgumentException">The table has no such column: a column the window derives is not one of the table's.</exception>
        public void SetFilled(string header)
        {
            if (header == null) throw new ArgumentNullException(nameof(header));
            ColumnSpec spec = _schema.FindColumn(header) ?? throw new ArgumentException("The table has no column '" + header + "'.", nameof(header));
            _filled.Add(spec.Header);
            Columns[spec.Header].ReadOnly = true;
            Invalidate();
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Reading

        /// <summary>
        /// Which rows of a read the grid shows (<see cref="TableView.ShowOnly"/>): one whose values, under the schema's
        /// headers, the filter refuses is kept off the grid at each read (<see cref="Bind"/>), as the same row with what waits
        /// on it. <c>null</c> shows every row.
        /// </summary>
        internal Func<IReadOnlyDictionary<string, CellValue>, bool> RowFilter { get; set; }

        /// <summary>Covers the grid with the skeleton while the table is read; the column headers stay.</summary>
        public void BeginLoading()
        {
            ClearRows();
            _loading = true;
            ScrollBars = ScrollBars.None;
            Invalidate();
        }

        /// <summary>
        /// Shows a read of the table: its rows in the read's order, then the rows added in the window that Excel does not hold
        /// yet, and each problem the read found on its row, its cell or its column's header (the rest in
        /// <see cref="TableProblems"/>, as one on a row the filter hides is). A row the window's filter refuses
        /// (<see cref="RowFilter"/>) is kept off the grid as the same row, with what waits on it: shown again, it shows its
        /// waiting cells and Excel's refusals, which are listed (<see cref="TableProblems"/>) while it is hidden. A read
        /// keeps the current cell on the same row and the scroll position, and keeps what the user is typing there, Windows'
        /// editor open with the same text and selection, and a stage-1 refusal's glyph with it (design 3.6.6, #147 item 13).
        /// A read while edits wait keeps them (#147 N1, O5): each row it finds again, shown or hidden, by key, then a row
        /// added in the window by the key its values make, then, where both keys are blank, by sheet row (#147 S1), keeps its
        /// waiting cells with the values the window sent, its wait to be deleted, and Excel's refusals (#147 S5); the same
        /// <see cref="TableEditorRow"/> goes on, so a late answer still finds it.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
        /// <exception cref="ArgumentException">The read is of another table.</exception>
        public void Bind(TableSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (!string.Equals(snapshot.TableId, _schema.TableId, StringComparison.Ordinal))
                throw new ArgumentException("The read is of '" + snapshot.TableId + "', not '" + _schema.TableId + "'.", nameof(snapshot));

            Kept kept = Keep();
            Waits waits = KeepWaits();
            _bound = true;
            bool was = _rebinding;
            _rebinding = true;
            try
            {
                EndEditing();
                // The rows the grid showed and those the filter keeps off it: the read finds both again.
                List<TableEditorRow> before = _rows.Concat(_hidden).ToList();
                ClearRows();
                _loading = false;
                ScrollBars = ScrollBars.Both;
                foreach (KeyValuePair<RowSnapshot, TableEditorRow> pair in MatchRead(snapshot, before))
                {
                    var values = new Dictionary<string, CellValue>(TableHeaders.Comparer);
                    foreach (ColumnSpec spec in _schema.Columns) values[spec.Header] = pair.Key[spec.Header];
                    if (RowFilter != null && !RowFilter(values))
                    {
                        // A row the window added stays the window's, and shown, until Excel's answer makes it the table's: the loop
                        // below puts it back. Any other row the filter refuses is kept off the grid.
                        if (pair.Value == null || !pair.Value.IsNew) HideRow(pair.Key, pair.Value, values, waits);
                        continue;
                    }
                    TableEditorRow row = pair.Value;
                    if (row == null) row = new TableEditorRow(pair.Key.Key ?? string.Empty, pair.Key.SheetRow, values);
                    else Refresh(row, pair.Key, values, waits);
                    AddRow(row, -1);
                }
                // Rows added in the window that the read does not hold yet stay at the end, waiting.
                foreach (TableEditorRow row in before.Where(r => r.IsNew && !_gridRowOf.ContainsKey(r))) AddRow(row, -1);
                RestoreWaits(waits);
                ShowProblems(snapshot.Problems);
                MarkOffList();
                ShowModuleMarks();
                foreach (DataGridViewRow gridRow in Rows) RowChanged(gridRow);
                Recompute();
                ApplyTips();
                FitColumns();
                Restore(kept);
            }
            finally
            {
                _rebinding = was;
            }
            // The «*» row stays last, or a blank one follows the row it was (#1285 rule 6).
            KeepNewRowLine();
        }

        /// <summary>
        /// A row of the read the window's filter refuses (<see cref="RowFilter"/>): kept off the grid for the next read to
        /// find again as a shown one is (<see cref="MatchRead"/>), with the read's values and its waits (<see cref="Refresh"/>).
        /// A problem the read found on it is then the table's own (<see cref="ShowProblems"/>), on no cell.
        /// </summary>
        private void HideRow(RowSnapshot read, TableEditorRow row, Dictionary<string, CellValue> values, Waits waits)
        {
            if (row == null) row = new TableEditorRow(read.Key ?? string.Empty, read.SheetRow, values);
            else Refresh(row, read, values, waits);
            _hidden.Add(row);
        }

        /// <summary>
        /// The row the table holds under this key, shown or kept off the grid by the window's filter (<see cref="RowFilter"/>),
        /// or <c>null</c>.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
        public TableEditorRow FindRow(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            TableEditorRow row = _rows.FirstOrDefault(r => r.Key.Length > 0 && TableReading.KeyComparer.Equals(r.Key, key));
            return row ?? _hidden.FirstOrDefault(r => r.Key.Length > 0 && TableReading.KeyComparer.Equals(r.Key, key));
        }

        /// <summary>
        /// The format of a number whose column gives none: its decimals, up to ten, and no grouping (#1395). A module that
        /// writes such numbers into text, such as a span «0–10000», writes them in it, so the text reads as the cells do.
        /// </summary>
        public const string GeneralNumberFormat = TableNumbers.General;

        /// <summary>
        /// The format of a whole number a module gives its column, such as a length in mm: no decimals, and no grouping, as
        /// <see cref="GeneralNumberFormat"/> (#1395). A module that writes such numbers into text writes them in it, so the
        /// text reads as the cells beside it do.
        /// </summary>
        public const string WholeNumberFormat = TableNumbers.Whole;

        /// <summary>A value as the cell shows it: a number in the column's format with Excel's separators, else as Excel shows it.</summary>
        public string Shown(CellValue value, string numberFormat)
        {
            switch (value.Kind)
            {
                case CellKind.Number:
                    return value.Number.ToString(string.IsNullOrEmpty(numberFormat) ? GeneralNumberFormat : numberFormat, _numbers);
                case CellKind.Empty:
                    return string.Empty;
                default:
                    return value.ToString();
            }
        }

        /// <summary>
        /// Why a row's × is off, or <c>null</c> when the row can be deleted: a table that cannot be changed now, a table of
        /// one row, or a row already waiting to be deleted.
        /// </summary>
        internal string DeleteOffReason(int rowIndex)
        {
            if (_readOnlyReason != null) return _readOnlyReason;
            if (!Keyed) return _words.OneRowRule;
            TableEditorRow row = TableRowAt(rowIndex);
            return row != null && row.Pending == RowPending.Deleted ? _words.AlreadyDeleting : null;
        }

        /// <summary>
        /// Where a value of this kind sits in its cell, and in the editor that opens on it: a number to the right, TRUE,
        /// FALSE and an error in the middle, as Excel shows them, and the rest to the left.
        /// </summary>
        internal static DataGridViewContentAlignment AlignmentOf(CellKind kind) =>
            kind == CellKind.Number ? DataGridViewContentAlignment.MiddleRight
            : kind == CellKind.Boolean || kind == CellKind.Error ? DataGridViewContentAlignment.MiddleCenter
            : DataGridViewContentAlignment.MiddleLeft;

        /// <summary>
        /// Where a value of a table column sits in its cell and in its editor: on the side the column's table definition sets
        /// (<see cref="ColumnSpec.Side"/>), else as its kind says (<see cref="AlignmentOf(CellKind)"/>). A column the table does
        /// not hold, <paramref name="spec"/> <c>null</c>, goes by kind.
        /// </summary>
        private static DataGridViewContentAlignment AlignmentOf(ColumnSpec spec, CellKind kind) =>
            spec?.Side == ColumnSide.Left ? DataGridViewContentAlignment.MiddleLeft
            : spec?.Side == ColumnSide.Right ? DataGridViewContentAlignment.MiddleRight
            : AlignmentOf(kind);

        /// <summary>The ×'s words: "Delete row" and the row's key (#147 item 3).</summary>
        internal string DeleteName(int rowIndex)
        {
            string key = ShownKey(rowIndex);
            return string.IsNullOrEmpty(key) ? _words.DeleteRow : _words.DeleteRow + " " + key;
        }

        /// <summary>Runs the editor's formatting for a cell Windows does not format through <see cref="OnCellFormatting"/>.</summary>
        internal DataGridViewCellFormattingEventArgs FormatCell(int columnIndex, int rowIndex, object value, DataGridViewCellStyle style)
        {
            var e = new DataGridViewCellFormattingEventArgs(columnIndex, rowIndex, value, typeof(string), style);
            OnCellFormatting(e);
            if (!e.FormattingApplied) e.Value = value is CellValue ? Shown((CellValue)value, FormatOf(Columns[columnIndex].Name)) : value?.ToString();
            return e;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Windows' events

        /// <inheritdoc />
        protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
        {
            base.OnCellFormatting(e);
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.RowIndex >= Rows.Count) return;
            DataGridViewColumn column = Columns[e.ColumnIndex];
            TableEditorRow row = TableRowAt(e.RowIndex);
            bool current = CurrentRowShownAt(e.RowIndex);
            if (current) e.CellStyle.BackColor = _colours.CurrentRow.Value;
            if (row == null || column.Name == DeleteColumnName) return;

            CellValue value = e.Value is CellValue ? (CellValue)e.Value : CellValue.Empty;
            ValueKind kind = KindOf(column.Name, row, ref value, out _);

            e.Value = Shown(value, FormatOf(column.Name));
            e.FormattingApplied = true;
            e.CellStyle.Alignment = AlignmentOf(_schema.FindColumn(column.Name), value.Kind);
            // A value the table does not hold looks as its kind says (#1377 Q1 A, -7954919905): a derived one italic in
            // muted-foreground, on the right in a numeric derived column; an inherited one italic in tertiary-foreground,
            // with «↓» where it is drawn. The kind rides on the style to the cell, which adds the mark
            // (TableCellWords.Shown). A row's role colour, set after (FormatAnswers), wins on the text: the italics and the
            // mark still tell the kind.
            e.CellStyle.Tag = kind;
            ValueLook look = _colours.LookOf(kind);
            if (look.Italic)
            {
                e.CellStyle.ForeColor = current && kind == ValueKind.Inherited ? _colours.CurrentRowInherited : look.Text;
                e.CellStyle.Font = Italic();
            }
            DerivedColumn derived;
            if (kind == ValueKind.Derived && _derived.TryGetValue(column.Name, out derived) && derived.Numeric)
                e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            FormatAnswers(e, row, look.Italic);
            // Record row 10 (#1377): the current cell's own selection is not drawn while the grid has neither the focus nor
            // its menu open (Studio hides only the active cell's ring, grid.css@86c813ec:42-45). Any other selected cell, such
            // as the rest of a Shift+arrow block, and a row selected whole keep the selection's look, as DataGridView draws them
            // with or without the focus (stage 5's re-check, reviewer B; round 3). In a pack the current cell takes no fill
            // even then: its ring shows it (#1887).
            if (SelectionUnfilledAt(e.RowIndex, e.ColumnIndex))
            {
                e.CellStyle.SelectionBackColor = e.CellStyle.BackColor;
                e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
            }
        }

        /// <summary>The words after an inherited value, where it is drawn or measured (#1377 Q1 A).</summary>
        internal const string InheritedMark = " \u2193";

        /// <summary>
        /// Where the value of the cell at <paramref name="columnIndex"/>, <paramref name="rowIndex"/> comes from: typed,
        /// derived or inherited (#1377 Q1 A); <see cref="ValueKind.Typed"/> outside the table's cells.
        /// </summary>
        internal ValueKind ValueKindAt(int columnIndex, int rowIndex) => KindAt(columnIndex, rowIndex, out _);

        /// <summary><see cref="ValueKindAt"/>, with the fallback whose value the cell shows, or <c>null</c>.</summary>
        private ValueKind KindAt(int columnIndex, int rowIndex, out BlankFallback shown) =>
            ValueShownAt(columnIndex, rowIndex, out shown, out _);

        /// <summary>
        /// The value the cell at <paramref name="columnIndex"/>, <paramref name="rowIndex"/> shows, as the one decider finds it
        /// (<see cref="KindOf"/>): what it holds, or the value of the fallback that fills its blank; empty outside the table's
        /// cells. A record's box reads its kind from it (#1556), never the words the value is drawn as.
        /// </summary>
        internal CellValue ShownValueAt(int columnIndex, int rowIndex)
        {
            ValueShownAt(columnIndex, rowIndex, out _, out CellValue value);
            return value;
        }

        /// <summary>
        /// The value a cell shows (<see cref="ShownValueAt"/>), with where it comes from (<see cref="ValueKindAt"/>) and the
        /// fallback whose value it is, or <c>null</c>.
        /// </summary>
        private ValueKind ValueShownAt(int columnIndex, int rowIndex, out BlankFallback shown, out CellValue value)
        {
            shown = null;
            value = CellValue.Empty;
            if (rowIndex < 0 || columnIndex < 0 || rowIndex >= Rows.Count || columnIndex >= Columns.Count) return ValueKind.Typed;
            DataGridViewColumn column = Columns[columnIndex];
            TableEditorRow row = TableRowAt(rowIndex);
            if (row == null || column.Name == DeleteColumnName) return ValueKind.Typed;
            object raw = Rows[rowIndex].Cells[columnIndex].Value;
            value = raw is CellValue ? (CellValue)raw : CellValue.Empty;
            return KindOf(column.Name, row, ref value, out shown);
        }

        /// <summary>
        /// The one place that decides what a cell of <paramref name="row"/> in the column <paramref name="columnName"/>
        /// shows and where it comes from: a blank cell with a fallback shows the fallback's value, of the fallback's kind,
        /// and <paramref name="shown"/> is that fallback; a derived column and a column the page fills hold derived values;
        /// any other value is typed.
        /// </summary>
        private ValueKind KindOf(string columnName, TableEditorRow row, ref CellValue value, out BlankFallback shown)
        {
            shown = null;
            BlankFallback fallback;
            // The «*» row shows no fallback: it is blank until it takes a value (#1285 rule 6).
            if (value.IsBlank && _fallbacks.TryGetValue(columnName, out fallback) && !ReferenceEquals(row, NewRowLine))
            {
                CellValue fallen = fallback.Value(row);
                if (!fallen.IsBlank)
                {
                    value = fallen;
                    shown = fallback;
                    return fallback.Kind == FallbackKind.Derived ? ValueKind.Derived : ValueKind.Inherited;
                }
            }
            return WorkedOut(columnName) ? ValueKind.Derived : ValueKind.Typed;
        }

        // A column whose values the window works out, so none is typed: a derived column, or one the page fills (#986).
        private bool WorkedOut(string column) => _derived.ContainsKey(column) || _filled.Contains(column);

        // A column whose cells can show a kind of value other than typed (KindOf): one worked out, or one whose blanks show
        // a fallback. The legend's count reads only these (KindsShown).
        private bool ShowsKinds(string column) => WorkedOut(column) || _fallbacks.ContainsKey(column);

        /// <summary>
        /// Which kinds of value other than typed the grid shows (#1377 Q1 A), for the page's legend
        /// (<see cref="TableView.MakeLegend"/>): an inherited one, a derived one, or both. A blank shows none, and only the
        /// columns that can show one are read; it stops once it has found both.
        /// </summary>
        internal void KindsShown(out bool inherited, out bool derived)
        {
            inherited = derived = false;
            foreach (DataGridViewColumn column in Columns)
            {
                if (!column.Visible || column.Name == DeleteColumnName) continue;
                if (!ShowsKinds(column.Name)) continue;
                for (int r = 0; r < Rows.Count; r++)
                {
                    TableEditorRow row = TableRowAt(r);
                    if (row == null || !Rows[r].Visible) continue;
                    object raw = Rows[r].Cells[column.Index].Value;
                    CellValue value = raw is CellValue ? (CellValue)raw : CellValue.Empty;
                    ValueKind kind = KindOf(column.Name, row, ref value, out _);
                    if (value.IsBlank) continue;
                    inherited |= kind == ValueKind.Inherited;
                    derived |= kind == ValueKind.Derived;
                    if (inherited && derived) return;
                }
            }
        }

        /// <summary>Whether the current cell's selection is drawn: while the grid holds the focus or its row menu is open (record row 10).</summary>
        internal bool SelectionShown => ContainsFocus || RowMenu.Visible;

        /// <summary>
        /// Whether the cell is selected but drawn as if it were not (record row 10): the current cell, its row not selected
        /// whole, while the selection is not shown. Its look and its answers' frame (PaintAnswers) both ask here.
        /// </summary>
        private bool SelectionHiddenAt(int rowIndex, int columnIndex) =>
            rowIndex == CurrentCellAddress.Y && columnIndex == CurrentCellAddress.X
            && (Rows.GetRowState(rowIndex) & DataGridViewElementStates.Selected) == 0 && !SelectionShown;

        /// <summary>
        /// Whether the current row is shaded only while the grid shows its selection (<see cref="SelectionShown"/>), as each of
        /// several tables on one page is: one row there is the current one, not one a table. Otherwise it always is, as
        /// concept v26's Pile types shades its row (#1698).
        /// </summary>
        internal bool ShadesOnlyWithTheKeys
        {
            get => _shadesOnlyWithTheKeys;
            set
            {
                _shadesOnlyWithTheKeys = value;
                InvalidateCurrentRow();
            }
        }

        private bool _shadesOnlyWithTheKeys;

        /// <summary>Whether the row is drawn as the current one: shaded, with the bar at its left. Never in a contrast theme.</summary>
        internal bool CurrentRowShownAt(int rowIndex) =>
            rowIndex >= 0 && rowIndex == CurrentCellAddress.Y && _colours.CurrentRow.HasValue && (SelectionShown || !_shadesOnlyWithTheKeys);

        /// <summary>Draws the current row again, as its shade and its cell's selection show or go (record row 10, #1698).</summary>
        private void InvalidateCurrentRow()
        {
            if (_manySelected) Invalidate(); // the cells round the current one draw its side too
            else if (CurrentCell != null) InvalidateRow(CurrentCell.RowIndex);
        }

        /// <inheritdoc />
        protected override void OnCurrentCellChanged(EventArgs e)
        {
            base.OnCurrentCellChanged(e);
            // Within one row Windows draws the two cells alone, and the new row's words run over others too (#1698).
            if (IsNewRowLineAt(CurrentCellAddress.Y)) InvalidateCurrentRow();
        }

        /// <inheritdoc />
        protected override void OnScroll(ScrollEventArgs e)
        {
            base.OnScroll(e);
            // Windows moves the pixels of the columns that scroll, and the new row's words, which start in the key, with them (#1698).
            TableEditorRow star = NewRowLine;
            if (e.ScrollOrientation == ScrollOrientation.HorizontalScroll && star != null) InvalidateRow(GridRowOf(star).Index);
        }

        /// <inheritdoc />
        protected override void OnRowEnter(DataGridViewCellEventArgs e)
        {
            base.OnRowEnter(e);
            if (e.RowIndex >= 0 && e.RowIndex < Rows.Count) InvalidateRow(e.RowIndex);
        }

        /// <inheritdoc />
        protected override void OnRowLeave(DataGridViewCellEventArgs e)
        {
            base.OnRowLeave(e);
            if (e.RowIndex >= 0 && e.RowIndex < Rows.Count) InvalidateRow(e.RowIndex);
        }

        /// <inheritdoc />
        protected override void OnCellContentClick(DataGridViewCellEventArgs e)
        {
            base.OnCellContentClick(e);
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || Columns[e.ColumnIndex].Name != DeleteColumnName) return;
            TableEditorRow row = TableRowAt(e.RowIndex);
            if (row != null && row != NewRowLine) RequestDelete(new[] { row });
        }

        /// <summary>
        /// A cell's own tooltip, or <c>null</c> to keep Windows': the × says what it does, or why it is off (#147 item 3); a
        /// waiting cell says it waits for Excel; a row waiting to be deleted says it takes no change (#147 N10); an italic
        /// value says where it comes from (#147 item 24).
        /// </summary>
        internal string ToolTipOf(int columnIndex, int rowIndex)
        {
            TableEditorRow row = TableRowAt(rowIndex);
            if (Columns[columnIndex].Name == DeleteColumnName)
                return row != null && row == NewRowLine ? null : DeleteOffReason(rowIndex) ?? DeleteName(rowIndex);
            if (row != null && _pending.Contains(Rows[rowIndex].Cells[columnIndex])) return _words.Waiting;
            if (row != null && row.Pending == RowPending.Deleted) return _words.DeletingRowLocked;
            return ItalicDescription(columnIndex, rowIndex);
        }

        /// <summary>
        /// Puts each cell's own tooltip on the cell (<see cref="ToolTipOf"/>). WinForms asks for a cell's tooltip through <see cref="DataGridView.CellToolTipTextNeeded"/> only when
        /// the grid has a <see cref="DataGridView.DataSource"/> or <see cref="DataGridView.VirtualMode"/> is on, and this
        /// grid has neither, so the words are set on the cells (#849's gate, MUST-1).
        /// </summary>
        private void ApplyTips()
        {
            foreach (DataGridViewRow row in Rows)
            {
                foreach (DataGridViewCell cell in row.Cells) cell.ToolTipText = ToolTipOf(cell.ColumnIndex, row.Index) ?? string.Empty;
            }
        }

        /// <inheritdoc />
        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            base.OnCellPainting(e);
            if (e.RowIndex < 0)
            {
                // A pack that draws the headers itself parts them from the rows with an edge (#147 item 29), drawn by the
                // helper the record's headers use too (#1074).
                _colours.PaintHeaderEdge(e);
                return;
            }
            if (e.ColumnIndex < 0)
            {
                if (CurrentRowShownAt(e.RowIndex)) e.CellStyle.BackColor = _colours.CurrentRow.Value;
                if (IsNewRowLineAt(e.RowIndex)) e.CellStyle.ForeColor = NewRowColour(e.RowIndex);
                // No arrow: the bar on the first cell is the current row's one mark (#1887). A contrast theme has no bar.
                if (HighContrast) return;
                e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentBackground);
                e.Handled = true;
                return;
            }
            PaintCell(e);
            if (Columns[e.ColumnIndex] == Columns.GetFirstColumn(DataGridViewElementStates.Visible)) PaintCurrentBar(e);
            PaintSelectionRing(e);
        }

        /// <summary>
        /// The bar at the current row's left, over what the cell draws, as concept v26's (v26.html:75). A row whose edge says
        /// that something is wrong with it, or waits, keeps that edge alone (#1698 -7980521223).
        /// </summary>
        private void PaintCurrentBar(DataGridViewCellPaintingEventArgs e)
        {
            if (!CurrentRowShownAt(e.RowIndex)) return;
            if (!e.Handled) e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
            e.Handled = true;
            TableEditorRow row = TableRowAt(e.RowIndex);
            if (row != null && RoleOf(row).HasValue) return;
            using (var bar = new SolidBrush(_colours.CurrentRowBar))
                e.Graphics.FillRectangle(bar, e.CellBounds.X, e.CellBounds.Y, Scaled(CurrentBarWidth), e.CellBounds.Height - 1);
        }

        // Concept v26's bar, at 96 DPI (v26.html:75).
        private const int CurrentBarWidth = 3;

        private void PaintCell(DataGridViewCellPaintingEventArgs e)
        {
            if (IsNewRowLineAt(e.RowIndex)) PaintNewRow(e);
            else if (Columns[e.ColumnIndex].Name == DeleteColumnName) PaintDelete(e);
            else if (ShowCellErrors && !string.IsNullOrEmpty(e.ErrorText))
            {
                PaintGlyph(e);
                PaintAnswers(e, paintCell: false);
            }
            else PaintAnswers(e, paintCell: true);
        }

        /// <summary>
        /// The ×'s state on a row: turned off, pressed, under the pointer or normal. The editor tracks the pointer itself; a
        /// gallery may show a state without one.
        /// </summary>
        /// <param name="rowIndex">The row's index in the grid.</param>
        protected virtual PushButtonState DeleteState(int rowIndex)
        {
            if (DeleteOffReason(rowIndex) != null) return PushButtonState.Disabled;
            if (rowIndex == _deletePressedRow) return PushButtonState.Pressed;
            return rowIndex == _deleteHoverRow ? PushButtonState.Hot : PushButtonState.Normal;
        }

        /// <inheritdoc />
        protected override void OnCellMouseEnter(DataGridViewCellEventArgs e)
        {
            base.OnCellMouseEnter(e);
            if (IsDelete(e.ColumnIndex, e.RowIndex)) TrackDelete(e.RowIndex, _deletePressedRow);
        }

        /// <inheritdoc />
        protected override void OnCellMouseLeave(DataGridViewCellEventArgs e)
        {
            base.OnCellMouseLeave(e);
            if (IsDelete(e.ColumnIndex, e.RowIndex)) TrackDelete(-1, -1);
        }

        /// <inheritdoc />
        protected override void OnCellMouseDown(DataGridViewCellMouseEventArgs e)
        {
            base.OnCellMouseDown(e);
            if (e.Button == MouseButtons.Left && IsDelete(e.ColumnIndex, e.RowIndex)) TrackDelete(e.RowIndex, e.RowIndex);
        }

        /// <inheritdoc />
        protected override void OnCellMouseUp(DataGridViewCellMouseEventArgs e)
        {
            base.OnCellMouseUp(e);
            TrackDelete(_deleteHoverRow, -1);
            MenuOnMouseUp(e);
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_loading) PaintSkeleton(e.Graphics);
            Rectangle corner = ScrollCorner();
            if (!corner.IsEmpty)
                using (var fill = new SolidBrush(_colours.Background)) e.Graphics.FillRectangle(fill, corner);
        }

        /// <summary>
        /// Sizes the grid for the window's DPI, as every part of the window is sized (design-shell 4.3): the window passes
        /// its DPI in, since .NET Framework's <see cref="Control.DeviceDpi"/> stays 96 in Excel and
        /// <see cref="Graphics.DpiX"/> gives the system's DPI on every monitor. Until then the grid is drawn at 96.
        /// </summary>
        /// <param name="dpi">The window's DPI; zero or less means 96.</param>
        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            ApplyText();
            ApplySizes();
            if (IsHandleCreated) FitColumns();
            Invalidate();
        }

        /// <summary>
        /// The text at the window's DPI, in pixels (design-shell 4.3 rule 4): a point-sized font resolves against the system's
        /// DPI, not the window's. The typeface is the window's, asked for by name as its other parts ask: the font a control
        /// inherits from WinForms is not the window's (#1698). The fonts made for the last DPI are disposed.
        /// </summary>
        private void ApplyText()
        {
            var made = new Font(SceneRenderer.LabelTypeface, Scaled(TextSize), FontStyle.Regular, GraphicsUnit.Pixel);
            // A font equal to the one held is dropped instead, as TopRow's, TableView's and PageArea's are: WinForms'
            // Control.Font keeps its font when it is given an equal one, so the grid and its menu would draw with the old one
            // once it was disposed (#1366).
            if (made.Equals(_text))
            {
                made.Dispose();
                return;
            }
            // The headers' first: the new text font lays the columns out by both (OnFontChanged).
            Font oldHeader = _headerText;
            _headerText = new Font(HeaderTypeface, Scaled(HeaderTextSize), FontStyle.Regular, GraphicsUnit.Pixel);
            ColumnHeadersDefaultCellStyle.Font = _headerText;
            oldHeader?.Dispose();
            Font old = _text;
            _text = made;
            Font = _text;
            _menu.Font = _text;
            old?.Dispose();
        }

        /// <inheritdoc />
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ColumnHeadersHeight = RowTemplate.Height;
            AskForNativeParts();
            FitColumns();
        }

        /// <inheritdoc />
        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            _italic?.Dispose();
            _italic = null;
            DisposeAnswerFonts();
            if (IsHandleCreated) FitColumns();
        }

        /// <summary>
        /// Shares the grid's new width among its filling columns by their weights, as <see cref="FitColumn"/> sets them.
        /// Windows shares a change of width by the shares it used last. After a layout too narrow for the columns, which leaves
        /// each at its least width, it gives every column the same pixels of the wider grid that follows: its fill divides the
        /// gain by each column's weight over the weight it used last, and that is 1 for every column here. A weight set anew
        /// makes it share the whole width by weight again (DataGridView.AdjustFillingColumns; #1665's gate, the UI lane's read).
        /// </summary>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            SizeKeyColumns();
            DataGridViewColumn filling = Columns.Cast<DataGridViewColumn>()
                                                .FirstOrDefault(c => c.Visible && c.InheritedAutoSizeMode == DataGridViewAutoSizeColumnMode.Fill);
            if (filling == null) return;
            float weight = filling.FillWeight;
            filling.FillWeight = weight / 2;
            filling.FillWeight = weight;
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // WinForms clears the columns as the grid goes, and lays its open editor out against a column already gone:
                // a window closed while the user types would throw. The typing is cancelled first, never sent.
                if (IsHandleCreated) EndEditing();
                _italic?.Dispose();
                DisposeAnswerFonts();
                DisposeSigns();
                _text?.Dispose();
                _headerText?.Dispose();
                _menu.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// Whether the editor draws in a Windows contrast theme's colours (#147 N4): no pack colour, no flat ×, no dark
        /// native parts; the × is Windows' own push button. The window decides it, as it decides its own theme, and passes it
        /// in through <see cref="Colours"/> (<see cref="TableEditorColours.For"/>): one signal source (design-shell 4.5; the
        /// owner's answer on #147, 2026-12-19).
        /// </summary>
        private bool HighContrast => _colours.IsContrast;

        // ---------------------------------------------------------------------------------------------------------------
        // The inside

        private bool Keyed => _schema.KeyHeaders.Count > 0;

        /// <summary>
        /// Whether a table with keys shows a column at its left, with the current row's arrow and the star: concept v26 has one
        /// on Piles alone (#1698 -7980693728). A click there selects the whole row. False by default.
        /// </summary>
        internal bool ShowsRowMarks
        {
            get => RowHeadersVisible;
            set
            {
                bool shown = value && Keyed;
                if (RowHeadersVisible == shown) return;
                RowHeadersVisible = shown;
                ApplySizes();
                SizeKeyColumns();
                Invalidate();
            }
        }

        /// <summary>Where the user was when a read came, to be found again on the new rows.</summary>
        private sealed class Kept
        {
            public TableEditorRow Row;
            public string Key;
            public int SheetRow;
            public string Column;
            public int FirstRow = -1;
            public int FirstColumn = -1;
            public string Text;
            public int SelectionStart;
            public int SelectionLength;
            public bool Typed;
        }

        private Kept Keep()
        {
            var kept = new Kept();
            if (Rows.Count > 0)
            {
                kept.FirstRow = FirstDisplayedScrollingRowIndex;
                kept.FirstColumn = FirstDisplayedScrollingColumnIndex;
            }
            TableEditorRow row = CurrentCell == null ? null : TableRowAt(CurrentCell.RowIndex);
            if (row == null) return kept;
            kept.Row = row;
            kept.Key = row.Key;
            kept.SheetRow = row.SheetRow;
            kept.Column = Columns[CurrentCell.ColumnIndex].Name;
            if (IsCurrentCellInEditMode && EditingControl != null)
            {
                kept.Text = EditingControl.Text;
                var box = EditingControl as TextBox;
                if (box != null)
                {
                    kept.SelectionStart = box.SelectionStart;
                    kept.SelectionLength = box.SelectionLength;
                }
                if (EditingControl is TableChoiceBox choice)
                {
                    kept.Typed = choice.Typed;
                    kept.SelectionStart = choice.SelectionStart;
                    kept.SelectionLength = choice.SelectionLength;
                }
            }
            return kept;
        }

        /// <summary>
        /// The row the user was on, after a read: the same row when the read found it again (<see cref="MatchRead"/>), else
        /// the row under its key, or, for a row with a blank key, the row on its sheet row (#147 N8).
        /// </summary>
        private void Restore(Kept kept)
        {
            if (kept.FirstRow >= 0 && kept.FirstRow < Rows.Count) FirstDisplayedScrollingRowIndex = kept.FirstRow;
            if (kept.FirstColumn >= 0 && kept.FirstColumn < Columns.Count && Columns[kept.FirstColumn].Visible
                && !Columns[kept.FirstColumn].Frozen && HasScrollingRoom())
                FirstDisplayedScrollingColumnIndex = kept.FirstColumn;
            if (kept.Column == null) return;

            TableEditorRow row = _gridRowOf.ContainsKey(kept.Row) ? kept.Row
                               : kept.Row.IsNew ? null
                               : kept.Key.Length > 0 ? FindRow(kept.Key)
                               : _rows.FirstOrDefault(r => r.Key.Length == 0 && !r.IsNew && r.SheetRow == kept.SheetRow);
            DataGridViewColumn column = Columns[kept.Column];
            // The row under the key may be one the filter hides: the current cell cannot go there.
            DataGridViewRow back;
            if (row == null || column == null || !_gridRowOf.TryGetValue(row, out back)) return;
            CurrentCell = back.Cells[column.Index];
            if (kept.Text == null || !BeginEdit(false) || EditingControl == null) return;
            EditingControl.Text = kept.Text;
            NotifyCurrentCellDirty(true);
            var box = EditingControl as TextBox;
            if (box != null) box.Select(kept.SelectionStart, kept.SelectionLength);
            if (EditingControl is TableChoiceBox choice)
            {
                choice.Select(kept.SelectionStart, kept.SelectionLength);
                choice.Typed = kept.Typed;
            }
        }

        /// <summary>
        /// What an italic cell says besides its value: its derived column's words, or those of the fallback it shows, as
        /// the one decider finds it (<see cref="KindAt"/>).
        /// </summary>
        private string ItalicDescription(int columnIndex, int rowIndex)
        {
            DerivedColumn derived;
            if (_derived.TryGetValue(Columns[columnIndex].Name, out derived)) return derived.Description;
            BlankFallback shown;
            KindAt(columnIndex, rowIndex, out shown);
            return shown?.Description;
        }

        private bool IsDelete(int columnIndex, int rowIndex) =>
            rowIndex >= 0 && columnIndex >= 0 && Columns[columnIndex].Name == DeleteColumnName;

        /// <summary>Logical pixels at the window's DPI (<see cref="ApplyDpi"/>), rounded as the window rounds them.</summary>
        private int Scaled(int logical) => DpiScale.ToPixels(logical, _dpi);

        private Font Italic() => _italic ?? (_italic = new Font(Font, FontStyle.Italic));

        private void TrackDelete(int hover, int pressed)
        {
            if (hover == _deleteHoverRow && pressed == _deletePressedRow) return;
            int[] changed = { _deleteHoverRow, _deletePressedRow, hover, pressed };
            _deleteHoverRow = hover;
            _deletePressedRow = pressed;
            DataGridViewColumn delete = Columns[DeleteColumnName];
            foreach (int rowIndex in changed.Where(r => r >= 0 && r < Rows.Count).Distinct()) InvalidateCell(delete.Index, rowIndex);
        }

        /// <summary>
        /// The × in its state; the selection's ring shows it is the current cell (#1887): a 26-px block, rounded-md, in
        /// the pack's colours under the pointer or pressed. Under a contrast theme, Windows' push button
        /// (<c>ButtonRenderer</c>), the cell less 1 px each side, so 29 × 25 at 100 % (#147 item 27).
        /// </summary>
        private void PaintDelete(DataGridViewCellPaintingEventArgs e)
        {
            e.PaintBackground(e.ClipBounds, !HighContrast && SelectionFillsAt(e.RowIndex, e.ColumnIndex));
            e.Handled = true;
            PushButtonState state = DeleteState(e.RowIndex);
            bool focused = ContainsFocus && CurrentCell != null && CurrentCell.RowIndex == e.RowIndex && CurrentCell.ColumnIndex == e.ColumnIndex;
            var cell = new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1);

            if (HighContrast)
            {
                ButtonRenderer.DrawButton(e.Graphics, Rectangle.Inflate(cell, -Scaled(1), -Scaled(1)), DeleteText, Font, focused, state);
                return;
            }

            int side = Math.Min(Scaled(FlatBlock), Math.Min(cell.Width, cell.Height));
            var block = new Rectangle(cell.X + (cell.Width - side) / 2, cell.Y + (cell.Height - side) / 2, side, side);
            if (state == PushButtonState.Hot || state == PushButtonState.Pressed)
            {
                using (var fill = new SolidBrush(state == PushButtonState.Pressed ? _colours.DeletePressed : _colours.DeleteHover))
                using (GraphicsPath path = SkeletonBlock.Rounded(block, Scaled(RoundedMd)))
                {
                    SmoothingMode before = e.Graphics.SmoothingMode;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.SmoothingMode = before;
                }
            }
            Color mark = state == PushButtonState.Disabled ? _colours.DeleteOff : _colours.DeleteFore;
            TextRenderer.DrawText(e.Graphics, DeleteText, Font, block, mark,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        /// <summary>
        /// Asks Windows for the theme's look of its own parts of the grid, through the host's <see cref="ThemeApi"/>: in a
        /// dark pack, Explorer's dark theme for the grid's scrollbars (the square between them is the editor's own to fill,
        /// <see cref="ScrollCorner"/>); otherwise Windows' default again. Without a host's seam the parts keep Windows' default.
        /// </summary>
        private void AskForNativeParts()
        {
            if (ThemeApi == null || !IsHandleCreated) return;
            bool dark = DarkNativeLook;
            ThemeApi.SetDarkParts(Handle, dark);
            foreach (Control child in Controls)
            {
                if (child is ScrollBar) ThemeApi.SetDarkParts(child.Handle, dark);
            }
            if (_choiceEditor != null && _choiceEditor.IsHandleCreated) ThemeApi.SetDarkField(_choiceEditor.Handle, dark);
        }

        /// <summary>
        /// Asks Windows for the theme's face of the choice cell's combo box (#974), as <see cref="AskForNativeParts"/> does
        /// for the grid's own parts: Windows reuses one editor for every choice cell, so it is asked each time it opens, and
        /// again when Windows makes its handle anew.
        /// </summary>
        private void AskForNativeField(ComboBox editor)
        {
            if (editor != _choiceEditor)
            {
                if (_choiceEditor != null) _choiceEditor.HandleCreated -= OnChoiceEditorHandleCreated;
                _choiceEditor = editor;
                editor.HandleCreated += OnChoiceEditorHandleCreated;
            }
            if (ThemeApi != null && editor.IsHandleCreated) ThemeApi.SetDarkField(editor.Handle, DarkNativeLook);
        }

        /// <summary>Whether Windows' own parts and fields are asked for their dark look: in a dark pack, never a contrast theme.</summary>
        internal bool DarkNativeLook => _colours.Dark && !HighContrast;

        /// <summary>
        /// The square where the grid's two scrollbars meet (#914), or <see cref="Rectangle.Empty"/> when the editor paints
        /// nothing there. Windows gives the scrollbars the dark look the editor asks for (<see cref="AskForNativeParts"/>), but
        /// the square between them is the grid's own, and it stayed light in a dark pack: there the editor fills it with the
        /// pack's background (D16: where Windows has nothing to ask for, the pack's own colour). A light pack, a contrast
        /// theme or a grid with fewer than two scrollbars shown paints nothing new.
        /// </summary>
        internal Rectangle ScrollCorner() =>
            DarkNativeLook && VerticalScrollBar.Visible && HorizontalScrollBar.Visible
                ? new Rectangle(VerticalScrollBar.Left, HorizontalScrollBar.Top, VerticalScrollBar.Width, HorizontalScrollBar.Height)
                : Rectangle.Empty;

        private void OnChoiceEditorHandleCreated(object sender, EventArgs e) => AskForNativeField((ComboBox)sender);

        /// <summary>
        /// The colours: the pack's, or, under a Windows contrast theme, Windows' own (#147 N4), from the one helper the record uses too (<see cref="TableEditorColours.ApplyTo"/>,
        /// #1074); then the row menu's.
        /// </summary>
        private void ApplyColours()
        {
            _colours.ApplyTo(this);
            ApplySides();
            ApplyMenuColours();
        }

        /// <summary>The space each side of a value at the window's DPI, which its glyph's room comes on top of.</summary>
        private int Side => HighContrast ? 0 : Scaled(CellSide);

        private void ApplySides()
        {
            var sides = new Padding(Side, 0, Side, 0);
            DefaultCellStyle.Padding = sides;
            ColumnHeadersDefaultCellStyle.Padding = sides;
            // A row header and the × take the grid's padding while their own is empty: Windows' glyph then has no room, and a
            // press near the ×'s side asks for no delete. 1 px is the least that counts as their own.
            RowHeadersDefaultCellStyle.Padding = Side > 0 ? new Padding(0, 0, 1, 0) : Padding.Empty;
            Columns[DeleteColumnName].DefaultCellStyle.Padding = Side > 0 ? new Padding(0, 0, 0, 1) : Padding.Empty;
        }

        private void ApplySizes()
        {
            ApplySides();
            RowTemplate.Height = Scaled(RowHeight);
            foreach (DataGridViewRow row in Rows) row.Height = RowTemplate.Height;
            // Only with a handle: setting the header height makes WinForms create the grid's handle (OnColumnHeadersHeightChanged
            // asks where the pointer is), and a grid whose handle is made in its constructor, before it has a parent, never takes
            // its host's layout and draws an empty client area (#984's red CI). OnHandleCreated sets it.
            if (IsHandleCreated) ColumnHeadersHeight = RowTemplate.Height;
            if (RowHeadersVisible) RowHeadersWidth = Scaled(RowHeaderWidth);
            Columns[DeleteColumnName].Width = Scaled(GlyphColumnWidth);
        }

        /// <summary>A column of the table: a drop-down for a choice column (#147 item 10; map row 7), else a text column.</summary>
        private static DataGridViewColumn DataColumn(ColumnSpec spec)
        {
            DataGridViewColumn column;
            if (spec.Type == ColumnType.Choice)
            {
                DataGridViewComboBoxColumn choice = ChoiceColumn(spec.Header);
                choice.Items.AddRange(spec.Choices.Cast<object>().ToArray());
                column = choice;
            }
            else column = TextColumn(spec.Header);
            ShowHeader(column, spec);
            return column;
        }

        /// <summary>
        /// A table column's header (<see cref="ShowHeader(DataGridViewColumn, string, bool)"/>), on the side a value of its kind
        /// takes (<see cref="AlignmentOf(ColumnSpec, CellKind)"/>): the side its table definition sets, else a number column's,
        /// and a whole number column's, on the right.
        /// </summary>
        private static void ShowHeader(DataGridViewColumn column, ColumnSpec spec) =>
            ShowHeader(column, spec.Unit,
                       AlignmentOf(spec, HoldsNumbers(spec) ? CellKind.Number : CellKind.Text) == DataGridViewContentAlignment.MiddleRight);

        /// <summary>
        /// Whether a column holds numbers, whole or not: its header stands on the right (record row 9), and its blank cell's
        /// editor lines its text up there (#147 O3), unless its table definition sets its side (<see cref="ColumnSpec.Side"/>).
        /// </summary>
        private static bool HoldsNumbers(ColumnSpec spec) => spec.Type == ColumnType.Number || spec.Type == ColumnType.Integer;

        /// <summary>
        /// A column's header (#1377 task 3; record rows 8 and 9): its words, then its unit in brackets, "Length (mm)", and a
        /// number column's on the right over its values, as Supabase's table sets its Amount header
        /// (apps/design-system/registry/default/example/table-demo.tsx@86c813ec:76). The unit is the schema's
        /// (<see cref="ColumnSpec.Unit"/>) or the derived column's, never read from the words (#310 answer 2). Only the window
        /// shows it: the column keeps its words as its name, and Excel's own headers stay words, so no workbook column is
        /// renamed. A header <paramref name="right"/> stands on the right; any other takes the headers' own side, the left.
        /// </summary>
        private static void ShowHeader(DataGridViewColumn column, string unit, bool right)
        {
            column.HeaderText = string.IsNullOrWhiteSpace(unit) ? column.Name : column.Name + " (" + unit + ")";
            column.HeaderCell.Style.Alignment = right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.NotSet;
        }

        /// <summary>Windows' drop-down column, its list empty: a choice column's, or a list column's (<see cref="SetList"/>).</summary>
        private static DataGridViewComboBoxColumn ChoiceColumn(string header)
        {
            return new DataGridViewComboBoxColumn
            {
                CellTemplate = new TableChoiceCell(),
                HeaderCell = new TableColumnHeaderCell(),
                Name = header,
                HeaderText = header,
                ValueType = typeof(object),
                SortMode = DataGridViewColumnSortMode.NotSortable,
                // Windows' combo box cell: its arrow on the current cell only, so the other cells read as text (WCT: "in
                // display mode it looks like text"), and F4 or Alt+Down opens the list (DGV-K).
                DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox,
                DisplayStyleForCurrentCellOnly = true,
                FlatStyle = FlatStyle.Standard,
                MinimumWidth = LeastWidth,
            };
        }

        private static DataGridViewTextBoxColumn TextColumn(string header)
        {
            return new DataGridViewTextBoxColumn
            {
                CellTemplate = new TableTextCell(),
                HeaderCell = new TableColumnHeaderCell(),
                Name = header,
                HeaderText = header,
                ValueType = typeof(object),
                SortMode = DataGridViewColumnSortMode.NotSortable,
                MinimumWidth = LeastWidth,
            };
        }

        private static DataGridViewButtonColumn NewDeleteColumn()
        {
            return new DataGridViewButtonColumn
            {
                CellTemplate = new TableDeleteCell(),
                HeaderCell = new TableColumnHeaderCell(),
                Name = DeleteColumnName,
                HeaderText = string.Empty,
                Text = DeleteText,
                UseColumnTextForButtonValue = true,
                FlatStyle = FlatStyle.Standard,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                Resizable = DataGridViewTriState.False,
                ReadOnly = true,
                Width = GlyphColumnWidth,
                MinimumWidth = 20,
            };
        }

        private DataGridViewColumn ColumnOf(string header)
        {
            if (header == null) return null;
            ColumnSpec spec = _schema.FindColumn(header);
            string name = spec != null ? spec.Header : _derived.Keys.FirstOrDefault(k => TableHeaders.Comparer.Equals(k, header.Trim()));
            return name == null ? null : Columns[name];
        }

        private string FormatOf(string columnName)
        {
            DerivedColumn derived;
            if (_derived.TryGetValue(columnName, out derived)) return derived.NumberFormat;
            return _schema.FindColumn(columnName)?.NumberFormat;
        }

        private TableEditorRow TableRowAt(int rowIndex) => rowIndex >= 0 && rowIndex < Rows.Count ? Rows[rowIndex].Tag as TableEditorRow : null;

        /// <summary>Shows a row at <paramref name="position"/> in the grid, or after the last row when it is -1.</summary>
        private void AddRow(TableEditorRow row, int position)
        {
            int index = position < 0 || position >= Rows.Count ? Rows.Count : position;
            Rows.Insert(index, 1);
            _rows.Insert(index, row);
            DataGridViewRow gridRow = Rows[index];
            gridRow.Tag = row;
            gridRow.Height = RowTemplate.Height;
            _gridRowOf[row] = gridRow;
            foreach (ColumnSpec spec in _schema.Columns) gridRow.Cells[spec.Header].Value = row[spec.Header];
            LockIfDeleting(gridRow);
        }

        /// <summary>
        /// Lays the columns out on screen in the collection's order, a derived column right after the column it follows,
        /// and the × last, at the row's end as in concept v26 (the owner's answer 3 on #1698, -7980693728, in place of #147
        /// -7768873517's «(a) After the key, fixed»). The key columns start pinned. The whole order is set each
        /// time: a column inserted after the × was moved puts its index and its place on screen apart (#147 third review).
        /// </summary>
        private void PlaceDelete()
        {
            DataGridViewColumn delete = Columns[DeleteColumnName];
            List<DataGridViewColumn> order = Columns.Cast<DataGridViewColumn>().Where(c => c != delete).OrderBy(c => c.Index).ToList();
            DataGridViewColumn lastKey = _schema.KeyHeaders.Select(h => Columns[_schema.FindColumn(h).Header])
                                                .OrderBy(c => order.IndexOf(c)).LastOrDefault();
            order.Add(delete);
            foreach (DataGridViewColumn column in order) column.Frozen = false;
            for (int i = 0; i < order.Count; i++) order[i].DisplayIndex = i;
            // Freezing a column freezes every column before it on screen.
            _lastKey = lastKey;
            if (lastKey != null && _keysPinned) lastKey.Frozen = true;
        }

        /// <summary>
        /// Takes every row out, shown or hidden by the window's filter, with what stands on the cells: the refusal, the waits
        /// and the read's findings. Excel's refusals stand on the rows, for a read to find again (<see cref="RestoreWaits"/>).
        /// </summary>
        private void ClearRows()
        {
            ClearRefusal();
            Rows.Clear();
            _rows.Clear();
            _hidden.Clear();
            _hiddenWaits.Clear();
            _gridRowOf.Clear();
            _rowKind.Clear();
            _pending.Clear();
            _findings.Clear();
            _offList.Clear();
            _rowFindings.Clear();
            _tableProblems.Clear();
            _columnFindings.Clear();
            // The module's marks go with the rows; ShowModuleMarks puts them on the rows a read keeps (Bind).
            _moduleCells.Clear();
            _moduleRows.Clear();
            RefreshHeaders();
        }

        /// <summary>
        /// Computes every derived column again from the rows as the window holds them. The «*» row's derived cells stay
        /// blank: it is blank until it takes a value (#1285 rule 6).
        /// </summary>
        /// <exception cref="InvalidOperationException">A derived column gave no value for each row.</exception>
        private void Recompute()
        {
            if (_derived.Count == 0 || _rows.Count == 0) return;
            IReadOnlyList<TableEditorRow> rows = _rows.AsReadOnly();
            TableEditorRow star = NewRowLine;
            foreach (DerivedColumn derived in _derived.Values)
            {
                IReadOnlyList<CellValue> values = derived.Values(rows);
                if (values == null || values.Count != rows.Count)
                    throw new InvalidOperationException("The derived column '" + derived.Header + "' gave no value for each row.");
                int column = Columns[derived.Header].Index;
                for (int i = 0; i < rows.Count; i++)
                    _gridRowOf[rows[i]].Cells[column].Value = ReferenceEquals(rows[i], star) ? CellValue.Empty : values[i];
            }
        }

        /// <summary>
        /// Computes every derived column again from the rows as the window holds them, and fits those columns alone to their new values:
        /// for a column whose values follow something outside its table, which changed while the table did not (#1378 part 2,
        /// the study's row 18). A change to the table itself binds it again, which computes them already. Does nothing before
        /// the first <see cref="Bind"/>, while the skeleton covers the grid (<see cref="BeginLoading"/>), or with no derived
        /// column.
        /// </summary>
        /// <exception cref="InvalidOperationException">A derived column gave no value for each row.</exception>
        public void RecomputeDerived()
        {
            if (!_bound || _loading || _derived.Count == 0) return;
            Recompute();
            if (!IsHandleCreated) return;
            // Only the derived columns took new values, so only they are fitted again: one fitted to narrower values would cut
            // the new ones, such as «1 error · 1 warning» where the cell was empty. Every other column keeps its weight, one a
            // drag gave it included, as FitColumn leaves the fill while a column widens; and a large table is not measured
            // whole at each change (#1607's gate).
            List<DataGridViewColumn> derived = _derived.Values.Select(d => Columns[d.Header]).ToList();
            foreach (DataGridViewColumn column in derived) FitColumn(column);
            foreach (DataGridViewCell cell in GlyphCells().Where(c => derived.Contains(c.OwningColumn))) RefreshCell(cell);
        }

        /// <summary>
        /// Lays every column out (<see cref="FitColumn"/>); then a cell with a glyph gets its room again (#147 S2): Windows'
        /// own sizing does not count the glyph's padding.
        /// </summary>
        private void FitColumns()
        {
            foreach (DataGridViewColumn column in Columns) FitColumn(column);
            foreach (DataGridViewCell cell in GlyphCells()) RefreshCell(cell);
        }

        /// <summary>The widest Windows lets a column be, in pixels (DataGridViewBand's own limit): it throws on a wider one.</summary>
        internal const int MostWidth = 65536;

        // Whether this thread has measured a text yet (DiscardFirstMeasure).
        [ThreadStatic]
        private static bool _hasMeasured;

        /// <summary>
        /// Throws a thread's first text measure away (#1731): Windows' DrawTextEx can answer it with a garbage width, and say
        /// it succeeded, while other threads make the process's first ones. Called before a column is laid out by its text.
        /// </summary>
        internal static void DiscardFirstMeasure(Font font)
        {
            if (_hasMeasured) return;
            TextRenderer.MeasureText("0", font);
            _hasMeasured = true;
        }

        /// <summary>
        /// Lays a column out: its glyph room again, a room kept for a glyph gone taken back (#147 round 7), then its width (#1377
        /// task 3, record row 13). Its least width is its header's and its widest value's. A column the grid scrolls fills the
        /// grid's width with the others, as Supabase's table does (`w-full`, packages/ui/src/components/shadcn/ui/table.tsx@86c813ec:18):
        /// each takes a share of the room in proportion to its least width, as the approved mock does (#1377 stage 4, round 2),
        /// and never less than that width. The grid scrolls beyond that point. The × keeps its own width.
        /// The key columns together take at most 30% of the available width (#1850).
        /// The column leaves the fill while it is laid out: a filling column given a least width wider than it is
        /// takes the room from the filling columns after it, as a drag does, and Windows lowers their weights for good, so a
        /// recompute that fits the derived columns alone would leave the others narrower each time (#1665's gate).
        /// <para>No column is laid out wider than Windows takes (<see cref="MostWidth"/>): a text of some thousands of
        /// characters is.</para>
        /// </summary>
        private void FitColumn(DataGridViewColumn column)
        {
            if (column.Name == DeleteColumnName) return;
            DiscardFirstMeasure(Font);
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            RoomForColumn(column, takeBack: true);
            DataGridViewAutoSizeColumnMode measured = _rows.Count == 0 ? DataGridViewAutoSizeColumnMode.ColumnHeader : DataGridViewAutoSizeColumnMode.AllCells;
            int least = Math.Min(MostWidth, Math.Max(LeastWidth, column.GetPreferredWidth(measured, true)));
            if (InKeyBand(column))
            {
                _keyWidths[column.Name] = least;
                SizeKeyColumns();
                return;
            }
            column.MinimumWidth = least;
            column.FillWeight = Math.Min(least, MostWeight);
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        /// <summary>
        /// The width the grid needs to show its columns without scrolling (#1377 task 3): each filling column's least width
        /// (<see cref="FitColumn"/>), each other column's width, and the row headers'.
        /// </summary>
        internal int ColumnsNeed()
        {
            int need = RowHeadersVisible ? RowHeadersWidth : 0;
            foreach (DataGridViewColumn column in Columns)
            {
                if (!column.Visible) continue;
                need += column.InheritedAutoSizeMode == DataGridViewAutoSizeColumnMode.Fill ? column.MinimumWidth : column.Width;
            }
            return need;
        }

        /// <summary>
        /// The skeleton (W-S5, #181; for the grid, #147 issuecomment-7748702806): one block in each column of each row that
        /// fits, under the headers, as the record draws its own (<see cref="SkeletonBlock"/>, #1074).
        /// </summary>
        private void PaintSkeleton(Graphics graphics)
        {
            int top = ColumnHeadersVisible ? ColumnHeadersHeight : 0;
            int height = RowTemplate.Height;
            // The rows to come stand on the card, not on the page the grid shows without them (#1698).
            int rows = Math.Max(0, (ClientSize.Height - top) / height);
            using (var ground = new SolidBrush(_colours.Background)) graphics.FillRectangle(ground, 0, top, ClientSize.Width, rows * height);
            for (int y = top; y + height <= ClientSize.Height; y += height)
            {
                foreach (DataGridViewColumn column in Columns)
                {
                    if (!column.Visible || column.Name == DeleteColumnName) continue;
                    Rectangle header = GetColumnDisplayRectangle(column.Index, true);
                    Rectangle? block = SkeletonBlock.In(header.X, header.Width, y, height, _dpi);
                    if (block.HasValue) SkeletonBlock.Fill(graphics, _colours.Skeleton, block.Value, _dpi);
                }
            }
        }
    }
}
