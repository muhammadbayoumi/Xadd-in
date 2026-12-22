using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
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
        /// <summary>A row's height, in logical pixels at 100 % (#147).</summary>
        public const int RowHeight = 28;

        /// <summary>The width of the delete column, in logical pixels.</summary>
        private const int GlyphColumnWidth = 32;

        /// <summary>
        /// The width of the row headers, in logical pixels. Windows keeps a strip for the current-row arrow and draws the
        /// row's error glyph (the owner's mark for an error or a warning, #147 -7748702806) only when the rest holds it:
        /// measured at 96 dpi, 39 with the light pack's raised header and 35 with the dark pack's single border (#984).
        /// </summary>
        private const int RowHeaderWidth = 40;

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
        private float _textPoints;
        private FontFamily _textFamily;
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
            // A table of one row has no row to pick, so it shows no row header (#147 item 17).
            // #1377's mock: no row header at all unless Q3 B is drawn.
            RowHeadersVisible = Keyed && (!GridLookMock.On || GridLookMock.RowHeader);
            if (GridLookMock.On && GridLookMock.RowLinesOnly) CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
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
            // #1377's mock: the selection shows while the row menu is open, and goes when it closes.
            RowMenu.Opened += (s, e) => Invalidate();
            RowMenu.Closed += (s, e) => Invalidate();
            ApplyColours();
            // Sized at 96 until the window passes its DPI (ApplyDpi); the rows need no handle, the header row takes its height with one.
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
            column.HeaderText = HeaderWords(derived.Header, derived.Unit);
            AlignHeader(column, derived.Numeric);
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
                // #1377's mock: the list column keeps the header's words and their alignment, «Bar (mm)» on the right.
                HeaderLook(column, spec);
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

        /// <summary>A value as the cell shows it: a number in the column's format with Excel's separators, else as Excel shows it.</summary>
        public string Shown(CellValue value, string numberFormat)
        {
            switch (value.Kind)
            {
                case CellKind.Number:
                    return value.Number.ToString(string.IsNullOrEmpty(numberFormat) ? "0.##########" : numberFormat, _numbers);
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
            // #1377's mock, round 3: the «*» row is no row of the table yet, so its × is off, for UI Automation, its tooltip
            // and the row menu too. Main has no such case: its × there is live.
            if (GridLookMock.On && row != null && ReferenceEquals(row, NewRowLine)) return TableEditorWords.Pending;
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
            if (row == null || column.Name == DeleteColumnName) return;

            CellValue value = e.Value is CellValue ? (CellValue)e.Value : CellValue.Empty;
            bool derived = _derived.ContainsKey(column.Name);
            bool filled = _filled.Contains(column.Name);
            bool inherited = false;
            // A derived column and a column the page fills show in italics.
            bool italic = derived || filled;
            BlankFallback fallback;
            // The «*» row shows no fallback: it is blank until it takes a value (#1285 rule 6).
            if (value.IsBlank && _fallbacks.TryGetValue(column.Name, out fallback) && !ReferenceEquals(row, NewRowLine))
            {
                CellValue shown = fallback.Value(row);
                if (!shown.IsBlank)
                {
                    value = shown;
                    italic = true;
                    // #1377's mock, round 3: a value worked out from another table (Pile count's count) is derived, not
                    // inherited.
                    if (fallback.Kind == FallbackKind.Derived) derived = true;
                    else inherited = true;
                }
            }

            e.Value = Shown(value, FormatOf(column.Name));
            e.FormattingApplied = true;
            e.CellStyle.Alignment = AlignmentOf(value.Kind);
            // #1377's mock, Q1 A and B: a derived value and a page-filled one (which Excel's table holds, SetFilled) are
            // italic, in muted; an inherited one is italic in tertiary with v26's «↓» (A, round 3), or upright in tertiary
            // with the «↓» (B), which alone then sets it apart from a typed value. The arrow is part of the value's words,
            // which Windows draws, so it is no owner-drawn exception (profile §3); a build keeps it there, and gives copying
            // and UI Automation's value the value alone (stage 5's re-check, reviewer A N2).
            if (GridLookMock.NewValues)
            {
                if (filled || derived)
                {
                    e.CellStyle.ForeColor = _colours.MutedText;
                    DerivedColumn spec;
                    if (_derived.TryGetValue(column.Name, out spec) && spec.Numeric) e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                else if (inherited)
                {
                    e.CellStyle.ForeColor = _colours.TertiaryText;
                    e.Value = e.Value + " \u2193";
                    if (GridLookMock.Values == 'B') italic = false;
                }
            }
            if (italic) e.CellStyle.Font = Italic();
            FormatAnswers(e, row, italic);
            // #1377's mock, record row 10: the current cell's own selection is not drawn while the grid has neither the focus
            // nor its menu open (Studio hides only the active cell's ring, grid.css@86c813ec:42-45). Any other selected cell,
            // such as the rest of a Shift+arrow block, keeps Windows' highlight, where Studio is silent (D16; stage 5's
            // re-check, reviewer B). Round 3: a row selected whole keeps it too, as DataGridView draws it with or without the
            // focus. Studio keeps bg-200 there (grid.css@86c813ec:190-192), Supabase's card (compat.css@86c813ec:23), which
            // measures 1.02 to 1.15:1 on the background in the four packs, under WCAG 1.4.11's 3:1, so it does not ship
            // (Oxygen decisions/0008).
            if (GridLookMock.On && GridLookMock.SelectionWithFocus && !SelectionShown
                && e.RowIndex == CurrentCellAddress.Y && e.ColumnIndex == CurrentCellAddress.X
                && (Rows.GetRowState(e.RowIndex) & DataGridViewElementStates.Selected) == 0)
            {
                e.CellStyle.SelectionBackColor = e.CellStyle.BackColor;
                e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
            }
        }

        /// <summary>#1377's mock: whether the selection is drawn, while the grid holds the focus or its row menu is open.</summary>
        internal bool SelectionShown => ContainsFocus || RowMenu.Visible;

        /// <summary>#1377's mock: a header's words, with its unit after them where Q2 A is drawn.</summary>
        private static string HeaderWords(string header, string unit) =>
            GridLookMock.On && GridLookMock.Units && !string.IsNullOrEmpty(unit) ? header + " (" + unit + ")" : header;

        /// <summary>#1377's mock, record row 9: a number column's header on the right, over its values.</summary>
        private static void AlignHeader(DataGridViewColumn column, bool number)
        {
            if (GridLookMock.On && GridLookMock.NumberHeadersRight && number)
                column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        /// <summary>#1377's mock: the words the «*» row shows across it, «* New zone», from the page's Add.</summary>
        internal string NewRowWords { get; set; }

        /// <summary>
        /// #1377's mock, round 2 (#1423): a table the window only shows, such as Bar schedule, as a results table: no ×, no «*»
        /// row, and no typing. Today such a grid draws the × column and takes typing that is written nowhere. Round 3: read-only
        /// with a reason, as a read-only workbook's table is, so a refused paste or Delete says why.
        /// </summary>
        public void ShowAsResultsMock()
        {
            if (!GridLookMock.On || !GridLookMock.ResultsTable) return;
            NewRowLineOn = false;
            Columns[DeleteColumnName].Visible = false;
            SetReadOnly(TableEditorWords.Pending);
            FitColumns();
        }

        /// <summary>
        /// #1377's mock, round 3: the kinds of value the grid shows on its rows now, for the page's legend. Derived: a derived
        /// column's value (a result's too), a page-filled column's, or a fallback worked out from another table; inherited: a
        /// fallback taken from another table. The «*» row and a blank value show none.
        /// </summary>
        internal void KindsShown(out bool inherited, out bool derived)
        {
            inherited = false;
            derived = false;
            TableEditorRow star = NewRowLine;
            foreach (TableEditorRow row in _rows)
            {
                DataGridViewRow gridRow;
                if (ReferenceEquals(row, star) || !_gridRowOf.TryGetValue(row, out gridRow)) continue;
                foreach (DataGridViewColumn column in Columns)
                {
                    if (!column.Visible || column.Name == DeleteColumnName) continue;
                    object held = gridRow.Cells[column.Index].Value;
                    CellValue value = held is CellValue ? (CellValue)held : CellValue.Empty;
                    BlankFallback fallback;
                    if (_derived.ContainsKey(column.Name) || _filled.Contains(column.Name)) derived |= !value.IsBlank;
                    else if (value.IsBlank && _fallbacks.TryGetValue(column.Name, out fallback) && !fallback.Value(row).IsBlank)
                    {
                        if (fallback.Kind == FallbackKind.Derived) derived = true;
                        else inherited = true;
                    }
                    if (inherited && derived) return;
                }
            }
        }

        /// <inheritdoc />
        protected override void OnCellContentClick(DataGridViewCellEventArgs e)
        {
            base.OnCellContentClick(e);
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || Columns[e.ColumnIndex].Name != DeleteColumnName) return;
            TableEditorRow row = TableRowAt(e.RowIndex);
            // #1377's mock, Q4: the «*» row's × is off (DeleteOffReason), so RequestDelete says why, as every off × does
            // (stage 5's re-check, reviewer B).
            if (row != null) RequestDelete(new[] { row });
        }

        /// <summary>
        /// A cell's own tooltip, or <c>null</c> to keep Windows': the × says what it does, or why it is off (#147 item 3); a
        /// waiting cell says it waits for Excel; a row waiting to be deleted says it takes no change (#147 N10); an italic
        /// value says where it comes from (#147 item 24).
        /// </summary>
        internal string ToolTipOf(int columnIndex, int rowIndex)
        {
            if (Columns[columnIndex].Name == DeleteColumnName) return DeleteOffReason(rowIndex) ?? DeleteName(rowIndex);
            TableEditorRow row = TableRowAt(rowIndex);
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
                // A pack that draws the headers itself parts them from the rows with an edge (#147 item 29).
                if (_colours.HeaderEdge.HasValue && !HighContrast)
                {
                    e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
                    using (var line = new SolidBrush(_colours.HeaderEdge.Value))
                        e.Graphics.FillRectangle(line, e.CellBounds.X, e.CellBounds.Bottom - 1, e.CellBounds.Width, 1);
                    e.Handled = true;
                }
                return;
            }
            if (e.ColumnIndex < 0) return;
            // #1377's mock, Q4: the «*» row at rest is one blank line under its words, with no line between its cells and
            // no ×; RowPostPaint writes the words over it.
            if (PlaceholderShown(e.RowIndex))
            {
                // Round 2: the row's fill alone, since PaintBackground also paints each cell's border, whose lines crossed the
                // words; only the line under the row is kept.
                using (var back = new SolidBrush(e.CellStyle.BackColor)) e.Graphics.FillRectangle(back, e.CellBounds);
                using (var line = new SolidBrush(_colours.GridLine))
                    e.Graphics.FillRectangle(line, e.CellBounds.X, e.CellBounds.Bottom - 1, e.CellBounds.Width, 1);
                e.Handled = true;
                return;
            }
            if (Columns[e.ColumnIndex].Name == DeleteColumnName) PaintDelete(e);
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

        /// <summary>
        /// #1377's mock, Q4: whether a row is the «*» row with none of its cells current, so it shows its words: «* New zone»
        /// across it (A), or the «*» alone in its first cell (B). Today's grid keeps the «*» in the row header instead.
        /// </summary>
        private bool PlaceholderShown(int rowIndex)
        {
            if (!GridLookMock.On || (GridLookMock.RowHeader && GridLookMock.Star == 'B')) return false;
            TableEditorRow star = NewRowLine;
            if (star == null || TableRowAt(rowIndex) != star) return false;
            return CurrentCell == null || CurrentCell.RowIndex != rowIndex;
        }

        /// <inheritdoc />
        protected override void OnRowPostPaint(DataGridViewRowPostPaintEventArgs e)
        {
            base.OnRowPostPaint(e);
            if (!PlaceholderShown(e.RowIndex)) return;
            DataGridViewColumn first = Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            if (first == null) return;
            Rectangle cell = GetCellDisplayRectangle(first.Index, e.RowIndex, false);
            string words = GridLookMock.Star == 'B' || string.IsNullOrEmpty(NewRowWords) ? NewRowMark : NewRowMark + " " + NewRowWords;
            // Round 3: the words where Windows' text cell writes a value, so they line up with the values above them: inside
            // the cell's borders and its style's padding, then the text cell's own margins, in the flags it draws with
            // (DataGridViewTextBoxCell.PaintPrivate and DataGridViewUtilities.ComputeTextFormatFlagsForCellStyleAlignment,
            // .NET Framework 4.8). Round 2 started them Scaled(4) in from the cell's edge, 6 px right of the values at 150 %.
            DataGridViewCell under = Rows.SharedRow(e.RowIndex).Cells[first.Index];
            Padding padding = under.GetInheritedStyle(null, e.RowIndex, false).Padding;
            // The borders as the row paints them (DataGridViewRow.PaintCells and the grid's SingleVerticalBorderAdded and
            // SingleHorizontalBorderAdded): a left line on the first column only where no row header is shown.
            bool single = AdvancedCellBorderStyle.All == DataGridViewAdvancedCellBorderStyle.Single;
            DataGridViewAdvancedBorderStyle border = under.AdjustCellBorderStyle(
                AdvancedCellBorderStyle, new DataGridViewAdvancedBorderStyle(),
                !RowHeadersVisible && (single || CellBorderStyle == DataGridViewCellBorderStyle.SingleVertical),
                !ColumnHeadersVisible && (single || CellBorderStyle == DataGridViewCellBorderStyle.SingleHorizontal),
                true, e.RowIndex == FirstDisplayedScrollingRowIndex);
            int left = cell.X + BorderWidth(border.Left) + padding.Left + TextCellMarginLeft;
            int top = cell.Y + BorderWidth(border.Top) + padding.Top + TextCellMarginTop;
            int bottom = cell.Bottom - BorderWidth(border.Bottom) - padding.Bottom - TextCellMarginBottom;
            var at = new Rectangle(left, top, Math.Max(0, ClientSize.Width - left), Math.Max(0, bottom - top));
            TextRenderer.DrawText(e.Graphics, words, Font, at, _colours.TertiaryText,
                                  TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix
                                  | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.EndEllipsis);
        }

        // #1377's mock, round 3: DataGridViewTextBoxCell's text margins, in device pixels at every DPI as Windows applies them
        // (its horizontalTextMarginLeft, verticalTextMarginTopWithoutWrapping and verticalTextMarginBottom).
        private const int TextCellMarginLeft = 0;
        private const int TextCellMarginTop = 2;
        private const int TextCellMarginBottom = 1;

        // A cell border's width as DataGridViewCell.BorderWidths gives it: none, one pixel, or two for a double one.
        private static int BorderWidth(DataGridViewAdvancedCellBorderStyle style) =>
            style == DataGridViewAdvancedCellBorderStyle.None ? 0
            : style == DataGridViewAdvancedCellBorderStyle.InsetDouble || style == DataGridViewAdvancedCellBorderStyle.OutsetDouble ? 2 : 1;

        /// <inheritdoc />
        protected override void OnCurrentCellChanged(EventArgs e)
        {
            base.OnCurrentCellChanged(e);
            // #1377's mock: the «*» row's words go while one of its cells is current, and come back after.
            TableEditorRow star = NewRowLine;
            if (GridLookMock.On && star != null && GridRowOf(star) != null) InvalidateRow(GridRowOf(star).Index);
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
        /// The text at the window's DPI by pixel size, pt x dpi / 72 (design-shell 4.3 rule 4): a point-sized font resolves
        /// against the system's DPI, not the window's. The size and family are the window's text, read once from the font
        /// the editor inherits before it sets its own; the font made for the last DPI is disposed.
        /// </summary>
        private void ApplyText()
        {
            if (_textFamily == null)
            {
                _textPoints = Font.SizeInPoints;
                _textFamily = Font.FontFamily;
            }
            var made = new Font(_textFamily, _textPoints * _dpi / 72f, FontStyle.Regular, GraphicsUnit.Pixel);
            // A font equal to the one held is dropped instead, as TopRow's, TableView's and PageArea's are: WinForms'
            // Control.Font keeps its font when it is given an equal one, so the grid and its menu would draw with the old one
            // once it was disposed (#1366).
            if (made.Equals(_text))
            {
                made.Dispose();
                return;
            }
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
                _text?.Dispose();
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
            if (kept.FirstColumn >= 0 && kept.FirstColumn < Columns.Count && Columns[kept.FirstColumn].Visible && !Columns[kept.FirstColumn].Frozen)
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
        }

        /// <summary>What an italic cell says besides its value: its derived column's words, or its fallback's.</summary>
        private string ItalicDescription(int columnIndex, int rowIndex)
        {
            string name = Columns[columnIndex].Name;
            DerivedColumn derived;
            if (_derived.TryGetValue(name, out derived)) return derived.Description;
            BlankFallback fallback;
            TableEditorRow row = TableRowAt(rowIndex);
            if (row == null || !_fallbacks.TryGetValue(name, out fallback) || !row[name].IsBlank || ReferenceEquals(row, NewRowLine)) return null;
            return fallback.Value(row).IsBlank ? null : fallback.Description;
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
        /// The × in its state, with the focus cue when it is the current cell (#147 item 19): a 26-px block, rounded-md, in
        /// the pack's colours under the pointer or pressed. Under a contrast theme, Windows' push button
        /// (<c>ButtonRenderer</c>), the cell less 1 px each side, so 29 × 25 at 100 % (#147 item 27).
        /// </summary>
        private void PaintDelete(DataGridViewCellPaintingEventArgs e)
        {
            e.PaintBackground(e.ClipBounds, false);
            e.Handled = true;
            PushButtonState state = DeleteState(e.RowIndex);
            bool focused = ContainsFocus && CurrentCell != null && CurrentCell.RowIndex == e.RowIndex && CurrentCell.ColumnIndex == e.ColumnIndex;
            var cell = new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1);
            // #1377's mock, Q4: the «*» row has no × under either option. Round 3: while its cell is current, the focus cue
            // alone, where the flat × draws it.
            if (GridLookMock.On && NewRowLine != null && ReferenceEquals(TableRowAt(e.RowIndex), NewRowLine))
            {
                int edge = Math.Min(Scaled(FlatBlock), Math.Min(cell.Width, cell.Height));
                var at = new Rectangle(cell.X + (cell.Width - edge) / 2, cell.Y + (cell.Height - edge) / 2, edge, edge);
                if (focused) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(at, -Scaled(2), -Scaled(2)), _colours.DeleteOff, e.CellStyle.BackColor);
                return;
            }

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
                using (GraphicsPath path = Rounded(block, Scaled(RoundedMd)))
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
            if (focused) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(block, -Scaled(2), -Scaled(2)), mark, e.CellStyle.BackColor);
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
        /// The colours: the pack's, or, under a Windows contrast theme, Windows' own (#147 N4). Selection is Windows'
        /// highlight in every theme, set here so it is not left to chance: Clay defines no role for a selection, and D16
        /// keeps selection and focus native (class T, #147 N3).
        /// </summary>
        private void ApplyColours()
        {
            Color back = _colours.Background;
            BackgroundColor = back;
            GridColor = _colours.GridLine;
            DefaultCellStyle.BackColor = back;
            DefaultCellStyle.ForeColor = _colours.Foreground;
            DefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
            DefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
            DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            RowsDefaultCellStyle.BackColor = back;

            // A light pack leaves the headers to Windows; a pack that colours them draws them flat in its colours; a
            // contrast theme draws them flat in Windows' own. A selected row's header keeps its colours (#147 N3).
            Color? headerBack = _colours.HeaderBack;
            Color? headerFore = _colours.HeaderFore;
            EnableHeadersVisualStyles = !headerBack.HasValue;
            foreach (DataGridViewCellStyle style in new[] { ColumnHeadersDefaultCellStyle, RowHeadersDefaultCellStyle })
            {
                style.BackColor = headerBack ?? SystemColors.Control;
                style.ForeColor = headerFore ?? SystemColors.WindowText;
                style.SelectionBackColor = headerBack ?? SystemColors.Control;
                style.SelectionForeColor = headerFore ?? SystemColors.WindowText;
            }
            ColumnHeadersBorderStyle = headerBack.HasValue ? DataGridViewHeaderBorderStyle.Single : DataGridViewHeaderBorderStyle.Raised;
            RowHeadersBorderStyle = headerBack.HasValue ? DataGridViewHeaderBorderStyle.Single : DataGridViewHeaderBorderStyle.Raised;
            ApplyMenuColours();
        }

        private void ApplySizes()
        {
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
            if (spec.Type != ColumnType.Choice)
            {
                DataGridViewTextBoxColumn text = TextColumn(spec.Header);
                HeaderLook(text, spec);
                return text;
            }
            DataGridViewComboBoxColumn column = ChoiceColumn(spec.Header);
            HeaderLook(column, spec);
            column.Items.AddRange(spec.Choices.Cast<object>().ToArray());
            return column;
        }

        /// <summary>#1377's mock: Q2's unit after a table column's header, and row 9's number header on the right.</summary>
        private static void HeaderLook(DataGridViewColumn column, ColumnSpec spec)
        {
            column.HeaderText = HeaderWords(spec.Header, spec.Unit);
            AlignHeader(column, spec.Type == ColumnType.Number || spec.Type == ColumnType.Integer);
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
                MinimumWidth = 40,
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
                MinimumWidth = 40,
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
        /// and the × frozen right after the key columns, so it stays in view at every width (the owner's «(a) After the
        /// key, fixed», #147 -7768873517); a table without keys keeps it last. The whole order is set each time: a column
        /// inserted after the × was moved puts its index and its place on screen apart (#147 third review).
        /// </summary>
        private void PlaceDelete()
        {
            DataGridViewColumn delete = Columns[DeleteColumnName];
            List<DataGridViewColumn> order = Columns.Cast<DataGridViewColumn>().Where(c => c != delete).OrderBy(c => c.Index).ToList();
            DataGridViewColumn lastKey = _schema.KeyHeaders.Select(h => Columns[_schema.FindColumn(h).Header])
                                                .OrderBy(c => order.IndexOf(c)).LastOrDefault();
            order.Insert(lastKey != null ? order.IndexOf(lastKey) + 1 : order.Count, delete);
            foreach (DataGridViewColumn column in order) column.Frozen = false;
            for (int i = 0; i < order.Count; i++) order[i].DisplayIndex = i;
            // Freezing a column freezes every column before it on screen.
            if (lastKey != null) delete.Frozen = true;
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
            foreach (DataGridViewColumn column in Columns) column.HeaderCell.ErrorText = string.Empty;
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
        /// Each column as wide as its header and its widest value; the delete column stays narrow. A column's glyph room is
        /// laid out again first, a room kept for a glyph gone taken back (#147 round 7); then a cell with a glyph gets its
        /// room again (#147 S2): Windows' own sizing does not count the glyph's padding.
        /// </summary>
        private void FitColumns()
        {
            bool fill = GridLookMock.On && GridLookMock.Fill;
            foreach (DataGridViewColumn column in Columns)
            {
                if (column.Name == DeleteColumnName) continue;
                // #1377's mock: measured again as today, then filled.
                if (column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill)
                {
                    column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    column.MinimumWidth = 40;
                }
                RoomForColumn(column, takeBack: true);
                AutoResizeColumn(column.Index, _rows.Count == 0 ? DataGridViewAutoSizeColumnMode.ColumnHeader : DataGridViewAutoSizeColumnMode.AllCells);
            }
            foreach (DataGridViewCell cell in GlyphCells()) RefreshCell(cell);
            // #1377's mock, round 2: with no row header, Windows draws a border left of the first column's header that its
            // measure leaves out (it measures every header as if none were first), so a header as wide as its words was cut to
            // «Ty…». The first column keeps that border's room.
            DataGridViewColumn firstShown = Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            if (GridLookMock.On && firstShown != null && firstShown.HeaderCell is TableColumnHeaderCell head)
                firstShown.Width = Math.Max(firstShown.Width,
                                            firstShown.GetPreferredWidth(DataGridViewAutoSizeColumnMode.ColumnHeader, true) + head.FirstColumnExtra());
            if (!fill) return;
            // #1377's mock, record row 13: every column that scrolls fills the width left, each kept at least as wide as its
            // header and its widest value, in proportion to it; the frozen key and × keep their widths.
            foreach (DataGridViewColumn column in Columns)
            {
                if (column.Name == DeleteColumnName || column.Frozen || !column.Visible) continue;
                int width = column.Width;
                column.MinimumWidth = Math.Max(2, width);
                column.FillWeight = Math.Max(1, width);
                column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
        }

        /// <summary>#1377's mock: the width every column needs, a filled one at its least (TableView's height counts a scroll bar by it).</summary>
        internal int ColumnsNeed()
        {
            int sum = RowHeadersVisible ? RowHeadersWidth : 0;
            foreach (DataGridViewColumn column in Columns)
            {
                if (!column.Visible) continue;
                sum += column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill ? column.MinimumWidth : column.Width;
            }
            return sum;
        }

        /// <summary>
        /// The skeleton (W-S5, #181; for the grid, #147 issuecomment-7748702806): one block in each column of each row that
        /// fits, under the headers, in Supabase's skeleton colour (bg-muted), 16 px high (h-4, the skeleton's own example,
        /// apps/design-system/registry/default/example/skeleton-demo.tsx@86c813ec:8), rounded-md (skeleton.tsx@86c813ec:4,
        /// 6 px in Tailwind 4.2), 8 px in from the column's edge (p-2, Grid.tsx@86c813ec:288).
        /// </summary>
        private void PaintSkeleton(Graphics graphics)
        {
            int top = ColumnHeadersVisible ? ColumnHeadersHeight : 0;
            int height = RowTemplate.Height;
            int inset = Scaled(8);
            int bar = Scaled(16);
            int radius = Scaled(RoundedMd);

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(_colours.Skeleton))
            {
                for (int y = top; y + height <= ClientSize.Height; y += height)
                {
                    foreach (DataGridViewColumn column in Columns)
                    {
                        if (!column.Visible || column.Name == DeleteColumnName) continue;
                        Rectangle header = GetColumnDisplayRectangle(column.Index, true);
                        if (header.Width <= inset * 2) continue;
                        var block = new Rectangle(header.X + inset, y + (height - bar) / 2, Math.Max(bar, (header.Width - inset * 2) * 3 / 4), bar);
                        using (GraphicsPath path = Rounded(block, radius)) graphics.FillPath(fill, path);
                    }
                }
            }
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
