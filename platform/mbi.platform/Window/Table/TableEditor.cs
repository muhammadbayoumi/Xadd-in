using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.Automation;
using System.Windows.Forms.VisualStyles;
using Microsoft.Win32;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's editable grid, bound to one table of a module (W-S7, #147; design-shell.md's component list,
    /// <c>TableEditor</c>). It is Windows' own <see cref="DataGridView"/>, customised and never rebuilt (D16): Windows draws
    /// its cells, headers, focus, scrollbars, editor, drop-down lists, menu and error glyphs; the editor sets their colours
    /// from <see cref="TableEditorColours"/> and draws only the loading skeleton (W-S5's approved exception), the delete
    /// button (Windows' push button through <c>ButtonRenderer</c>, or flat: <see cref="DeleteLook"/>), and a row's edge.
    /// <para>
    /// It never writes to Excel. A committed value raises <see cref="CellEdited"/>, a paste or a cleared selection
    /// <see cref="EditsCommitted"/>, a delete <see cref="DeleteRequested"/>, and the window sends them on; what Excel answers
    /// comes back as <see cref="SetPending"/>, <see cref="SetRowPending"/>, <see cref="EndPending"/>,
    /// <see cref="EndRowPending"/>, <see cref="Rekey"/>, <see cref="ShowConflict"/>, <see cref="ShowRefusedDelete"/>,
    /// <see cref="ShowPartlyWritten"/> and <see cref="SetFinding"/>. An answer for a row the grid no longer shows, such as
    /// one a re-read replaced, is ignored and returns <c>false</c>. A value is checked before it leaves the cell by the
    /// platform's stage 1, <see cref="TableReading.CheckCell"/>.
    /// </para>
    /// <para>What only colour, italics or a glyph would show is also in words: on the cell's tooltip, in its accessible
    /// description, and, for a refusal, a conflict and waiting, as a UI Automation notification (#147 items 4 and 24).</para>
    /// <para>The owner's decisions on #147 it keeps: rows 28 px high; headers in words, the description in their tooltip;
    /// derived values read-only and in italics; errors and warnings on Windows' error glyph; one × per row; numbers in the
    /// column's format, right-aligned, and text left-aligned, as Excel's General; left to right only (#566).</para>
    /// </summary>
    public class TableEditor : DataGridView
    {
        /// <summary>A row's height, in logical pixels at 100 % (#147).</summary>
        public const int RowHeight = 28;

        /// <summary>The width of the delete column and of the row headers, which hold the error glyph, in logical pixels.</summary>
        private const int GlyphColumnWidth = 32;

        /// <summary>The width of a row's edge on its leading cell, in logical pixels (grid.css@86c813ec:67, 88: 2px).</summary>
        private const int RowEdgeWidth = 2;

        /// <summary>The delete button's text (#147: «one × per row»).</summary>
        private const string DeleteText = "×";

        private const string DeleteColumnName = "mbi.delete";

        /// <summary>
        /// The room Windows' error glyph takes at a cell's trailing side, in logical pixels: its 12-px icon and the margins
        /// DataGridView leaves around it. While a cell of a column shows a glyph, the whole column keeps this much padding,
        /// so the glyph covers no digit and every value of the column ends at the same x (#147 S2, S8).
        /// </summary>
        private const int GlyphRoom = 20;

        /// <summary>
        /// Under a contrast theme, the waiting cell's frame: 2 px wide, 2 px in from the grid lines (#147 S4, the session's
        /// own shape: N), so the Window gap parts it from the 1-px WindowText grid.
        /// </summary>
        private const int ContrastFrameWidth = 2;

        /// <summary>The gap between a waiting cell's contrast-theme frame and the grid lines, in logical pixels (#147 S4).</summary>
        private const int ContrastFrameGap = 2;

        /// <summary>The flat ×'s block: Supabase's tiny button, 26 px high (packages/ui/src/lib/constants.ts@86c813ec:61), rounded-md.</summary>
        private const int FlatBlock = 26;

        /// <summary>Tailwind 4.2's rounded-md, 0.375rem (Supabase pins tailwindcss ^4.2.4 and does not override it).</summary>
        private const int RoundedMd = 6;

        private readonly TableSchema _schema;
        private readonly List<TableEditorRow> _rows = new List<TableEditorRow>();
        private readonly Dictionary<TableEditorRow, DataGridViewRow> _gridRowOf = new Dictionary<TableEditorRow, DataGridViewRow>();
        private readonly Dictionary<TableEditorRow, FindingKind?> _rowKind = new Dictionary<TableEditorRow, FindingKind?>();
        private readonly Dictionary<string, ColumnTip> _tips = new Dictionary<string, ColumnTip>(TableHeaders.Comparer);
        private readonly Dictionary<string, DerivedColumn> _derived = new Dictionary<string, DerivedColumn>(TableHeaders.Comparer);
        private readonly Dictionary<string, BlankFallback> _fallbacks = new Dictionary<string, BlankFallback>(TableHeaders.Comparer);
        private readonly HashSet<DataGridViewCell> _pending = new HashSet<DataGridViewCell>();
        // A choice column a glyph or a frame widened: its width before, and the width it was given (#147 round 8).
        private readonly Dictionary<DataGridViewColumn, KeyValuePair<int, int>> _choiceWidths = new Dictionary<DataGridViewColumn, KeyValuePair<int, int>>();
        private readonly Dictionary<DataGridViewCell, Finding> _findings = new Dictionary<DataGridViewCell, Finding>();
        private readonly Dictionary<TableEditorRow, Finding> _rowFindings = new Dictionary<TableEditorRow, Finding>();

        /// <summary>
        /// Excel's answers that refused a change (<see cref="ShowConflict"/>, <see cref="ShowRefusedDelete"/>), by row and
        /// header (<see cref="RowAnswer"/> for the row's own): kept apart from a read's findings, so a re-read keeps them on
        /// the rows it finds again, until the user's next edit of that cell or row (#147 S5).
        /// </summary>
        private readonly Dictionary<TableEditorRow, Dictionary<string, Finding>> _answers = new Dictionary<TableEditorRow, Dictionary<string, Finding>>();

        /// <summary>The header an answer about a whole row is kept under: no column has an empty header.</summary>
        private const string RowAnswer = "";

        private readonly List<TableProblem> _tableProblems = new List<TableProblem>();
        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private readonly ToolStripMenuItem _menuDelete = new ToolStripMenuItem();
        private readonly ToolStripMenuItem _menuShow = new ToolStripMenuItem();
        private TableEditorColours _colours;
        private TableEditorWords _words = new TableEditorWords();
        private NumberFormatInfo _numbers = CultureInfo.CurrentCulture.NumberFormat;
        private Font _italic;
        private Font _struck;
        private Font _italicStruck;
        private int _deleteHoverRow = -1;
        private int _deletePressedRow = -1;
        private CellValue _editBefore;
        private bool _loading;
        private bool _leaving;
        private bool _rebinding;
        private string _readOnlyReason;
        private float _scale;
        private DataGridViewCell _refusal;
        private string _refusalText;
        private TableEditorRow _menuRow;
        private DeletePlace _deletePlace = DeletePlace.Trailing;
        private bool? _systemHighContrast;

        /// <summary>Creates an editor for one table, with no rows, in the window's colours.</summary>
        public TableEditor(TableSchema schema, TableEditorColours colours)
        {
            _schema = schema ?? throw new ArgumentNullException(nameof(schema));
            _colours = colours ?? throw new ArgumentNullException(nameof(colours));

            DoubleBuffered = true;
            AutoGenerateColumns = false;
            // Rows are added by the page's own button ("Add pile", #147 stage 3) through InsertRow, never by Windows'
            // new-row line (#147 item 9).
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToOrderColumns = false;
            AllowUserToResizeRows = false;
            // The row header selects its row, for Delete and the row menu (#147 item 11); a click in a cell selects cells.
            SelectionMode = Keyed ? DataGridViewSelectionMode.RowHeaderSelect : DataGridViewSelectionMode.CellSelect;
            MultiSelect = true;
            RightToLeft = RightToLeft.No;
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            // A table of one row has no row to pick, so it shows no row header (#147 item 17).
            RowHeadersVisible = Keyed;
            RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            ShowCellToolTips = true;

            RowTemplate = new TableGridRow { HeaderCell = new TableRowHeaderCell() };
            foreach (ColumnSpec spec in schema.Columns) Columns.Add(DataColumn(spec));
            Columns.Add(DeleteColumn());
            foreach (DataGridViewColumn column in Columns) column.HeaderCell = new TableColumnHeaderCell { Value = column.HeaderText };

            // The key columns stay in view as the grid scrolls, so a row is always named (#147 item 11; map row 14).
            int lastKey = schema.KeyHeaders.Select(h => Columns[schema.FindColumn(h).Header].Index).DefaultIfEmpty(-1).Max();
            if (lastKey >= 0) Columns[lastKey].Frozen = true;

            _menuDelete.Click += (s, e) => { if (_menuRow != null) RequestDelete(new[] { _menuRow }); };
            _menuShow.Click += (s, e) => { if (_menuRow != null) ShowInSheetRequested?.Invoke(this, new RowEventArgs(_menuRow)); };
            _menu.Items.Add(_menuDelete);
            _menu.Items.Add(_menuShow);

            ApplyColours();
        }

        /// <summary>The table the editor is bound to.</summary>
        public TableSchema Schema => _schema;

        /// <summary>The rows shown, in the grid's order.</summary>
        public IReadOnlyList<TableEditorRow> EditorRows => _rows.AsReadOnly();

        /// <summary>The problems of the whole table from the last read, which no row or column of the grid can show.</summary>
        public IReadOnlyList<TableProblem> TableProblems => _tableProblems.AsReadOnly();

        /// <summary>Whether the skeleton covers the grid while the table is read.</summary>
        public bool IsLoading => _loading;

        /// <summary>How the delete button is drawn.</summary>
        public DeleteLook DeleteLook { get; set; } = DeleteLook.Native;

        /// <summary>
        /// Where the delete column stands (#147 N7, the owner's choice): after the last column, or frozen right after the key
        /// columns, so it stays in view at every width. A table without keys keeps it last.
        /// </summary>
        public DeletePlace DeletePlace
        {
            get => _deletePlace;
            set
            {
                _deletePlace = value;
                PlaceDelete();
            }
        }

        /// <summary>The row menu, for a picture of it open.</summary>
        public ContextMenuStrip RowMenu => _menu;

        /// <summary>The last words the editor announced to UI Automation, or <c>null</c>.</summary>
        public string LastAnnouncement { get; private set; }

        /// <summary>Whether Windows took the last announcement (<see cref="AccessibleObject.RaiseAutomationNotification"/>).</summary>
        public bool LastAnnouncementRaised { get; private set; }

        /// <summary>The colours. Setting them while the grid is shown redraws it in the new theme (#147 item 15).</summary>
        public TableEditorColours Colours
        {
            get => _colours;
            set
            {
                _colours = value ?? throw new ArgumentNullException(nameof(value));
                ApplyColours();
                if (IsHandleCreated) AskForNativeParts();
                Invalidate();
            }
        }

        /// <summary>The words the editor says.</summary>
        public TableEditorWords Words
        {
            get => _words;
            set
            {
                _words = value ?? throw new ArgumentNullException(nameof(value));
                Invalidate();
            }
        }

        /// <summary>The separators numbers are shown and typed with: Excel's. Defaults to the current culture's.</summary>
        public NumberFormatInfo NumberFormat
        {
            get => _numbers;
            set
            {
                _numbers = value ?? throw new ArgumentNullException(nameof(value));
                Invalidate();
            }
        }

        /// <summary>Why the table cannot be changed now, such as a workbook that cannot keep a write (D-S4); <c>null</c> when it can.</summary>
        public string ReadOnlyReason => _readOnlyReason;

        /// <summary>Raised when the user commits a value in one cell that passed stage 1.</summary>
        public event EventHandler<CellEditedEventArgs> CellEdited;

        /// <summary>Raised once for a gesture that changed several cells or added rows: a paste, or Delete over a selection.</summary>
        public event EventHandler<EditsCommittedEventArgs> EditsCommitted;

        /// <summary>Raised when the user asks to delete rows the table allows to be deleted.</summary>
        public event EventHandler<RowDeleteEventArgs> DeleteRequested;

        /// <summary>Raised when the user asks to see a row in the sheet.</summary>
        public event EventHandler<RowEventArgs> ShowInSheetRequested;

        /// <summary>Raised when a paste is refused whole; it names the first cell that refused it.</summary>
        public event EventHandler<PasteRefusedEventArgs> PasteRefused;

        // ---------------------------------------------------------------------------------------------------------------
        // Setting the grid up

        /// <summary>Sets a column's description, the header's tooltip: the same words as Excel's input message.</summary>
        public void SetTip(string header, ColumnTip tip)
        {
            DataGridViewColumn column = ColumnOf(header) ?? throw new ArgumentException("The table has no column '" + header + "'.", nameof(header));
            if (tip == null) _tips.Remove(header);
            else _tips[header] = tip;
            column.ToolTipText = tip?.Text ?? string.Empty;
        }

        /// <summary>Adds a column the window derives; before the first <see cref="Bind"/>.</summary>
        public void AddDerived(DerivedColumn derived)
        {
            if (derived == null) throw new ArgumentNullException(nameof(derived));
            if (_schema.FindColumn(derived.Header) != null || _derived.ContainsKey(derived.Header))
                throw new ArgumentException("The editor already has a column '" + derived.Header + "'.", nameof(derived));
            DataGridViewColumn after = _schema.FindColumn(derived.After) == null ? null : ColumnOf(derived.After);
            if (after == null) throw new ArgumentException("The table has no column '" + derived.After + "'.", nameof(derived));

            DataGridViewTextBoxColumn column = TextColumn(derived.Header);
            column.HeaderCell = new TableColumnHeaderCell { Value = derived.Header };
            column.ReadOnly = true;
            column.ToolTipText = derived.Tip?.Text ?? string.Empty;
            int before = _derived.Values.Count(d => TableHeaders.Comparer.Equals(d.After, derived.After));
            Columns.Insert(after.Index + 1 + before, column);
            _derived.Add(derived.Header, derived);
            PlaceDelete();
            Recompute();
        }

        /// <summary>Sets the italic value a blank cell of a table's column shows.</summary>
        public void SetFallback(BlankFallback fallback)
        {
            if (fallback == null) throw new ArgumentNullException(nameof(fallback));
            if (_schema.FindColumn(fallback.Header) == null)
                throw new ArgumentException("The table has no column '" + fallback.Header + "'.", nameof(fallback));
            _fallbacks[_schema.FindColumn(fallback.Header).Header] = fallback;
            Invalidate();
        }

        /// <summary>
        /// Stops or allows every change: <paramref name="reason"/> says why the table cannot be changed now, such as a
        /// workbook that cannot keep a write (D-S4), and is every turned-off ×'s tooltip; <c>null</c> allows changes again.
        /// </summary>
        public void SetReadOnly(string reason)
        {
            EndEditing();
            _readOnlyReason = reason;
            ReadOnly = reason != null;
            if (reason == null)
            {
                foreach (DataGridViewColumn column in Columns) column.ReadOnly = _derived.ContainsKey(column.Name);
            }
            Invalidate();
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Reading

        /// <summary>Covers the grid with the skeleton while the table is read; the column headers stay.</summary>
        public void BeginLoading()
        {
            EndEditing();
            ClearRows();
            _loading = true;
            ScrollBars = ScrollBars.None;
            Invalidate();
        }

        /// <summary>
        /// Shows a read of the table: its rows in the read's order, then the rows added in the window that Excel does not
        /// hold yet, and each problem the read found on its row, its cell or its column's header. The table's own problems
        /// are kept in <see cref="TableProblems"/>. A read while the user types keeps the editor open, with the typed text,
        /// on the same row found by its key, and keeps the current cell and the scroll position (design 3.6.6, #147 item 13).
        /// A read while edits wait keeps them (#147 N1, O5): each row the read finds again, by key, then, where both keys
        /// are blank, by sheet row (#147 S1), keeps its waiting cells with the values the window sent, its wait to be
        /// deleted, a refusal's glyph and Excel's refusing answers (#147 S5); a row added in the window that the read now
        /// holds under its key is shown once, as the table's.
        /// </summary>
        public void Bind(TableSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (!string.Equals(snapshot.TableId, _schema.TableId, StringComparison.Ordinal))
                throw new ArgumentException("The read is of '" + snapshot.TableId + "', not '" + _schema.TableId + "'.", nameof(snapshot));

            Kept kept = Keep();
            Waits waits = KeepWaits();
            _rebinding = true;
            try
            {
                EndEditing();
                List<TableEditorRow> before = _rows.ToList();
                ClearRows();
                _loading = false;
                ScrollBars = ScrollBars.Both;

                foreach (KeyValuePair<RowSnapshot, TableEditorRow> pair in MatchRead(snapshot, before))
                {
                    RowSnapshot read = pair.Key;
                    TableEditorRow row = pair.Value;
                    var values = new Dictionary<string, CellValue>(TableHeaders.Comparer);
                    foreach (ColumnSpec spec in _schema.Columns) values[spec.Header] = read[spec.Header];
                    if (row == null)
                    {
                        row = new TableEditorRow(read.Key, read.SheetRow, values);
                    }
                    else
                    {
                        // The same row, found again (#147 N1): the read's values, but a cell still waiting for Excel keeps
                        // the value the window sent, and a row the read now holds is no longer waiting to be added.
                        List<string> waiting;
                        waits.Cells.TryGetValue(row, out waiting);
                        foreach (KeyValuePair<string, CellValue> value in values)
                        {
                            if (waiting == null || !waiting.Contains(value.Key, TableHeaders.Comparer)) row.Set(value.Key, value.Value);
                        }
                        row.Key = read.Key;
                        row.SheetRow = read.SheetRow;
                        if (row.Pending == RowPending.Added) row.Pending = RowPending.None;
                    }
                    AddRow(row, -1);
                }
                // Rows added in the window that the read does not hold yet stay at the end, waiting.
                foreach (TableEditorRow row in before.Where(r => r.IsNew && !_gridRowOf.ContainsKey(r))) AddRow(row, -1);
                RestoreWaits(waits);

                foreach (TableProblem problem in snapshot.Problems)
                {
                    FindingKind kind = problem.Kind == TableProblemKind.MissingOptionalHeader ? FindingKind.Warning : FindingKind.Error;
                    if (problem.Key != null)
                    {
                        TableEditorRow row = _rows.FirstOrDefault(r => r.SheetRow == problem.SheetRow);
                        if (row != null) SetFindingCore(row, problem.Header, kind, problem.Message, announce: false);
                    }
                    else if (problem.Header != null && ColumnOf(problem.Header) != null)
                    {
                        DataGridViewColumnHeaderCell header = ColumnOf(problem.Header).HeaderCell;
                        if (string.IsNullOrEmpty(header.ErrorText)) header.ErrorText = Prefixed(kind, problem.Message);
                    }
                    else
                    {
                        _tableProblems.Add(problem);
                    }
                }

                Recompute();
                FitColumns();
                Restore(kept);
            }
            finally
            {
                _rebinding = false;
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Rows the window adds, and the answers Excel gives

        /// <summary>
        /// Adds a row the window made, for the page's own button ("Add pile", #147 stage 3), at <paramref name="position"/>
        /// in the grid or after the last row; the current cell moves to its first cell. It is the window's until Excel holds
        /// it: the caller marks it with <see cref="SetRowPending"/> once it sends it.
        /// </summary>
        public TableEditorRow InsertRow(IReadOnlyDictionary<string, CellValue> values, int position = -1)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (_loading) throw new InvalidOperationException("The table is still being read.");
            if (_readOnlyReason != null) throw new InvalidOperationException("The table cannot be changed now.");
            if (position < -1 || position > _rows.Count) throw new ArgumentOutOfRangeException(nameof(position));
            EndEditing();
            TableEditorRow row = NewRow(values);
            AddRow(row, position);
            Recompute();
            DataGridViewRow gridRow = _gridRowOf[row];
            DataGridViewColumn first = Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            if (first != null) CurrentCell = gridRow.Cells[first.Index];
            return row;
        }

        /// <summary>The row the table holds under this key, or <c>null</c>.</summary>
        public TableEditorRow FindRow(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            return _rows.FirstOrDefault(r => !r.IsNew && TableReading.KeyComparer.Equals(r.Key, key));
        }

        /// <summary>Marks a cell as waiting for Excel, or clears the mark. The first wait is announced.</summary>
        public bool SetPending(TableEditorRow row, string header, bool pending)
        {
            DataGridViewCell cell = ShownCell(row, header);
            if (cell == null) return false;
            bool waitedBefore = Waiting;
            if (pending) _pending.Add(cell);
            else _pending.Remove(cell);
            Pad(cell);
            InvalidateCell(cell);
            if (pending && !waitedBefore) Announce(_words.Waiting);
            return true;
        }

        /// <summary>Marks what a row waits for Excel to do. The first wait is announced.</summary>
        public bool SetRowPending(TableEditorRow row, RowPending pending)
        {
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return false;
            bool waitedBefore = Waiting;
            // An edit open on a row the window now deletes is cancelled, never sent (#147, third review).
            if (pending == RowPending.Deleted && IsCurrentCellInEditMode && CurrentCell.RowIndex == gridRow.Index) EndEditing();
            row.Pending = pending;
            LockIfDeleting(gridRow);
            InvalidateRow(gridRow.Index);
            if (pending != RowPending.None && !waitedBefore) Announce(_words.Waiting);
            return true;
        }

        /// <summary>A waiting cell was written: its mark ends (#555's PendingEnded, for one cell).</summary>
        public bool EndPending(TableEditorRow row, string header) => SetPending(row, header, false);

        /// <summary>
        /// A waiting row was done: an added row is now the table's, on <paramref name="sheetRow"/>, under the key its values
        /// make; a deleted row leaves the grid (#555's PendingEnded, for one row).
        /// </summary>
        public bool EndRowPending(TableEditorRow row, int sheetRow)
        {
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return false;
            if (row.Pending == RowPending.Deleted)
            {
                RemoveRow(row);
                Recompute();
                return true;
            }
            if (row.Pending == RowPending.Added)
            {
                if (sheetRow < 1) throw new ArgumentOutOfRangeException(nameof(sheetRow), "A row the table holds has a sheet row.");
                row.SheetRow = sheetRow;
                row.Key = TableReading.KeyOf(_schema, row.Values);
            }
            row.Pending = RowPending.None;
            LockIfDeleting(gridRow);
            InvalidateRow(gridRow.Index);
            return true;
        }

        /// <summary>
        /// A row whose key a batch changed, such as a zone renumbered after one was inserted above it (#555's Rekeyed): its
        /// key cells take <paramref name="values"/>, and it is known by the new key and sheet row from now on.
        /// </summary>
        public bool Rekey(TableEditorRow row, IReadOnlyDictionary<string, CellValue> values, int sheetRow)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return false;
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                ColumnSpec spec = _schema.FindColumn(value.Key) ?? throw new ArgumentException("The table has no column '" + value.Key + "'.", nameof(values));
                row.Set(spec.Header, value.Value);
                gridRow.Cells[spec.Header].Value = value.Value;
            }
            row.Key = TableReading.KeyOf(_schema, row.Values);
            row.SheetRow = sheetRow;
            Recompute();
            InvalidateRow(gridRow.Index);
            return true;
        }

        /// <summary>
        /// Shows a finding on a cell, or on its row when <paramref name="header"/> is <c>null</c>, on Windows' error glyph
        /// with its words, "Error:" or "Warning:" first: errors and warnings alike (#147). A cell or row keeps its first
        /// finding; the row's glyph mirrors its first cell's when the row has none of its own (#147 item 11).
        /// </summary>
        public bool SetFinding(TableEditorRow row, string header, FindingKind kind, string message) => SetFindingCore(row, header, kind, message, announce: false);

        /// <summary>Clears every finding of the rows, the cells and the headers.</summary>
        public void ClearFindings()
        {
            var cells = _findings.Keys.Concat(AnswerCells()).ToList();
            _findings.Clear();
            _rowFindings.Clear();
            _answers.Clear();
            foreach (DataGridViewCell cell in cells) RefreshCell(cell);
            foreach (DataGridViewRow gridRow in Rows) RefreshRowGlyph(gridRow);
            foreach (DataGridViewColumn column in Columns) column.HeaderCell.ErrorText = string.Empty;
        }

        /// <summary>
        /// Shows a cell whose write Excel refused because the cell no longer held what the window saw: Excel's value is
        /// shown again in it, and the message on the error glyph, as an error. It is announced.
        /// </summary>
        public bool ShowConflict(TableEditorRow row, string header, CellValue excelValue, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A conflict needs its message.", nameof(message));
            DataGridViewCell cell = ShownCell(row, header);
            if (cell == null) return false;
            row.Set(header, excelValue);
            cell.Value = excelValue;
            _pending.Remove(cell);
            var answer = new Finding(FindingKind.Error, Prefixed(FindingKind.Error, message));
            SetAnswer(row, Columns[cell.ColumnIndex].Name, answer);
            RefreshCell(cell);
            RefreshRowGlyph(cell.OwningRow);
            Recompute();
            Announce(answer.Text);
            return true;
        }

        /// <summary>
        /// A delete Excel refused: the row is no longer waiting, and carries the refusal as an error. It is announced. Like a
        /// conflict, it stays across a re-read until the user's next edit of the row (#147 S5).
        /// </summary>
        public bool ShowRefusedDelete(TableEditorRow row, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A refusal needs its message.", nameof(message));
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return false;
            row.Pending = RowPending.None;
            LockIfDeleting(gridRow);
            var answer = new Finding(FindingKind.Error, Prefixed(FindingKind.Error, message));
            SetAnswer(row, RowAnswer, answer);
            RefreshRowGlyph(gridRow);
            InvalidateRow(gridRow.Index);
            Announce(answer.Text);
            return true;
        }

        /// <summary>
        /// A batch Excel took only in part (#555's PartlyWritten): the parts it wrote are already ended with
        /// <see cref="EndPending"/> and <see cref="EndRowPending"/>, the part it refused shown with <see cref="ShowConflict"/>
        /// or <see cref="ShowRefusedDelete"/>; this says so once, in words.
        /// </summary>
        public void ShowPartlyWritten() => Announce(Prefixed(FindingKind.Error, _words.PartlyWritten));

        // ---------------------------------------------------------------------------------------------------------------
        // Paste and typing

        /// <summary>
        /// Pastes a block of tab-separated lines at the current cell, as Excel's clipboard gives it, as one batch (stage 3
        /// row 28). Lines past the last row become rows inserted at the end. A block that reaches a derived column or the
        /// delete column, runs past the last column, or holds a value stage 1 refuses is refused whole: nothing is applied,
        /// the first cell that refused it shows why and is announced, and <see cref="PasteRefused"/> names it. Otherwise
        /// <see cref="EditsCommitted"/> is raised once. Returns whether it was applied.
        /// </summary>
        public bool PasteText(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (CurrentCell == null || _loading || _readOnlyReason != null) return false;
            ClearRefusal();

            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            int count = lines.Length > 1 && lines[lines.Length - 1].Length == 0 ? lines.Length - 1 : lines.Length;
            List<string[]> block = lines.Take(count).Select(l => l.Split('\t')).ToList();
            int width = block.Max(l => l.Length);
            int startRow = CurrentCell.RowIndex;

            // The delete column is no place to paste, wherever it stands (#147 N7): a block runs over the table's columns.
            List<DataGridViewColumn> visible = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.Name != DeleteColumnName).OrderBy(c => c.DisplayIndex).ToList();
            List<DataGridViewColumn> targets = visible.Skip(visible.IndexOf(Columns[CurrentCell.ColumnIndex])).Take(width).ToList();

            DataGridViewColumn closed = targets.FirstOrDefault(c => !IsTyped(c));
            if (closed != null)
            {
                DerivedColumn derived;
                string words = _derived.TryGetValue(closed.Name, out derived) && derived.Refusal != null ? derived.Refusal : TableEditorWords.Pending;
                return RefusePaste(Rows[startRow].Cells[closed.Index], closed.Name, TableRowAt(startRow), 1, words);
            }
            if (targets.Count < width)
            {
                DataGridViewColumn last = targets[targets.Count - 1];
                return RefusePaste(Rows[startRow].Cells[last.Index], last.Name, TableRowAt(startRow), 1, _words.PastePastLastColumn);
            }

            var edits = new List<CellEditedEventArgs>();
            var insertedValues = new List<Dictionary<string, CellValue>>();
            for (int r = 0; r < block.Count; r++)
            {
                int gridIndex = startRow + r;
                TableEditorRow row = gridIndex < Rows.Count ? TableRowAt(gridIndex) : null;
                if (row != null && row.Pending == RowPending.Deleted)
                    return RefusePaste(Rows[gridIndex].Cells[targets[0].Index], targets[0].Name, row, r + 1, _words.DeletingRowLocked);
                Dictionary<string, CellValue> inserted = row == null ? new Dictionary<string, CellValue>(TableHeaders.Comparer) : null;
                for (int c = 0; c < block[r].Length; c++)
                {
                    ColumnSpec spec = _schema.FindColumn(targets[c].Name);
                    CellValue value = Typed(block[r][c], spec);
                    // An inserted row is checked only on the values it is given; its key is judged with the whole batch (#555).
                    TableProblem refused = row == null && value.IsBlank ? null : TableReading.CheckCell(_schema, spec.Header, value, row?.Key ?? string.Empty, row?.SheetRow ?? 0);
                    if (refused != null)
                    {
                        DataGridViewCell at = row == null ? null : Rows[gridIndex].Cells[targets[c].Index];
                        return RefusePaste(at, spec.Header, row, r + 1, refused.Message);
                    }
                    if (row != null) edits.Add(new CellEditedEventArgs(row, spec.Header, row[spec.Header], value));
                    else inserted[spec.Header] = value;
                }
                if (inserted != null) insertedValues.Add(inserted);
            }

            foreach (CellEditedEventArgs edit in edits)
            {
                edit.Row.Set(edit.Header, edit.After);
                CellOf(edit.Row, edit.Header).Value = edit.After;
                EndAnswers(edit.Row, edit.Header);
            }
            var insertedRows = new List<TableEditorRow>();
            foreach (Dictionary<string, CellValue> values in insertedValues)
            {
                TableEditorRow row = NewRow(values);
                AddRow(row, -1);
                insertedRows.Add(row);
            }
            Recompute();
            EditsCommitted?.Invoke(this, new EditsCommittedEventArgs(edits.AsReadOnly(), insertedRows.AsReadOnly()));
            return true;
        }

        /// <summary>
        /// The value a typed text stands for. In a text column it stays text, as typed (#147 item 28: a mark such as "12"
        /// keeps its kind); elsewhere as Excel's General takes it: a number, TRUE or FALSE, or the text.
        /// </summary>
        public CellValue Typed(string text, ColumnSpec spec = null)
        {
            if (text == null || text.Trim().Length == 0) return CellValue.Empty;
            if (spec != null && spec.Type == ColumnType.Text) return CellValue.FromText(text);
            double number;
            if (double.TryParse(text.Trim(), NumberStyles.Float | NumberStyles.AllowThousands, _numbers, out number)
                && !double.IsNaN(number) && !double.IsInfinity(number))
                return CellValue.FromNumber(number);
            if (string.Equals(text.Trim(), "TRUE", StringComparison.OrdinalIgnoreCase)) return CellValue.FromBoolean(true);
            if (string.Equals(text.Trim(), "FALSE", StringComparison.OrdinalIgnoreCase)) return CellValue.FromBoolean(false);
            return CellValue.FromText(text);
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

        // ---------------------------------------------------------------------------------------------------------------
        // What the cells say in words

        /// <summary>
        /// A cell's accessible description: everything the grid shows of it only by colour, italics or a glyph — its finding
        /// or refusal, that it waits for Excel, that its row was added or deleted and waits, that its value is inherited or
        /// derived (#147 items 4 and 24).
        /// </summary>
        internal string DescribeCell(DataGridViewCell cell)
        {
            if (cell == null || cell.RowIndex < 0 || cell.ColumnIndex < 0) return null;
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(cell.ErrorText)) parts.Add(cell.ErrorText);
            if (_pending.Contains(cell)) parts.Add(_words.Waiting);
            TableEditorRow row = TableRowAt(cell.RowIndex);
            if (row != null && row.Pending == RowPending.Added) parts.Add(_words.AddedRow);
            if (row != null && row.Pending == RowPending.Deleted)
            {
                parts.Add(_words.DeletedRow);
                parts.Add(_words.DeletingRowLocked);
            }
            string italic = ItalicDescription(cell);
            if (italic != null) parts.Add(italic);
            return parts.Count == 0 ? null : string.Join(" ", parts);
        }

        /// <summary>The delete button's accessible name: "Delete row" and the row's key (#147 item 3).</summary>
        internal string DeleteName(int rowIndex)
        {
            TableEditorRow row = TableRowAt(rowIndex);
            string key = row == null || !Keyed ? string.Empty : TableReading.DisplayKey(TableReading.KeyOf(_schema, row.Values));
            return key.Length == 0 ? _words.DeleteRow : _words.DeleteRow + " " + key;
        }

        /// <summary>
        /// A row's name to a screen reader: its key as Excel shows it, for the row and its header (#147 N11), where Windows
        /// says "Row" and a zero-based index; <c>null</c> for a table without keys, whose one row needs no name.
        /// </summary>
        internal string RowName(int rowIndex)
        {
            if (!Keyed) return null;
            TableEditorRow row = TableRowAt(rowIndex);
            if (row == null) return null;
            string key = TableReading.DisplayKey(TableReading.KeyOf(_schema, row.Values));
            return key.Length == 0 ? _words.UnnamedRow : key;
        }

        /// <summary>A cell's name to a screen reader: its column's header and its row's key, "Easting, A-02" (#147 N11).</summary>
        internal string CellName(int columnIndex, int rowIndex)
        {
            if (columnIndex < 0 || columnIndex >= Columns.Count || rowIndex < 0) return null;
            string row = RowName(rowIndex);
            string header = Columns[columnIndex].HeaderText;
            return row == null ? header : header + ", " + row;
        }

        /// <summary>A column header's name to a screen reader where its words do not say it: the delete column's (#147 N13).</summary>
        internal string ColumnHeaderName(int columnIndex) =>
            columnIndex >= 0 && columnIndex < Columns.Count && Columns[columnIndex].Name == DeleteColumnName ? _words.DeleteColumn : null;

        /// <summary>Why a row's delete is off, or <c>null</c> when the row can be deleted.</summary>
        internal string DeleteOffReason(int rowIndex)
        {
            if (_readOnlyReason != null) return _readOnlyReason;
            if (!Keyed) return _words.OneRowRule;
            TableEditorRow row = TableRowAt(rowIndex);
            if (row == null) return string.Empty;
            if (row.Pending == RowPending.Deleted) return _words.AlreadyDeleting;
            return null;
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
            var row = Rows[e.RowIndex].Tag as TableEditorRow;
            if (row == null) return;

            bool system = HighContrast;
            RowRole role = system ? null : RoleOf(row);
            if (role != null)
            {
                e.CellStyle.BackColor = role.Back;
                e.CellStyle.ForeColor = role.Fore;
            }
            if (column.Name == DeleteColumnName) return;

            CellValue value = e.Value is CellValue ? (CellValue)e.Value : CellValue.Empty;
            string format = FormatOf(column.Name);
            bool italic = _derived.ContainsKey(column.Name);

            BlankFallback fallback;
            if (value.IsBlank && _fallbacks.TryGetValue(column.Name, out fallback))
            {
                CellValue shown = fallback.Value(row);
                if (!shown.IsBlank)
                {
                    value = shown;
                    italic = true;
                }
            }

            e.Value = Shown(value, format);
            e.FormattingApplied = true;
            e.CellStyle.Alignment = value.Kind == CellKind.Number ? DataGridViewContentAlignment.MiddleRight
                                  : value.Kind == CellKind.Boolean || value.Kind == CellKind.Error ? DataGridViewContentAlignment.MiddleCenter
                                  : DataGridViewContentAlignment.MiddleLeft;
            bool struck = row.Pending == RowPending.Deleted;
            if (italic || struck) e.CellStyle.Font = italic && struck ? ItalicStruck() : italic ? Italic() : Struck();

            if (!system && _pending.Contains(Rows[e.RowIndex].Cells[e.ColumnIndex]))
            {
                // Selected, a waiting cell keeps its fill and text, and the selection is its frame (#147 N3, OnCellPainting).
                e.CellStyle.BackColor = e.CellStyle.SelectionBackColor = _colours.PendingCellBack;
                e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = _colours.PendingCellFore;
            }
        }

        /// <inheritdoc />
        protected override void OnCellParsing(DataGridViewCellParsingEventArgs e)
        {
            base.OnCellParsing(e);
            if (e.ColumnIndex < 0 || Columns[e.ColumnIndex].Name == DeleteColumnName) return;
            e.Value = Typed(e.Value as string, _schema.FindColumn(Columns[e.ColumnIndex].Name));
            e.ParsingApplied = true;
        }

        /// <inheritdoc />
        protected override void OnCellBeginEdit(DataGridViewCellCancelEventArgs e)
        {
            base.OnCellBeginEdit(e);
            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            if (_refusal != null && _refusal != cell) ClearRefusal();
            _editBefore = cell.Value is CellValue ? (CellValue)cell.Value : CellValue.Empty;
        }

        /// <inheritdoc />
        protected override void OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs e)
        {
            base.OnEditingControlShowing(e);
            // A blank cell with a fallback shows its italic value; the editor opens empty, so typing replaces it and a
            // press of Enter keeps the blank.
            if (_editBefore.IsBlank && e.Control is TextBox) e.Control.Text = string.Empty;
            e.Control.Font = Font;
            // The editor lines its text up as the cell shows the value: a number column's to the right (#147 O3). Windows
            // reuses one editor for every cell, so each cell sets it.
            var box = e.Control as TextBox;
            if (box != null && CurrentCell != null)
            {
                ColumnSpec spec = _schema.FindColumn(Columns[CurrentCell.ColumnIndex].Name);
                bool number = _editBefore.Kind == CellKind.Number
                              || (_editBefore.IsBlank && spec != null && (spec.Type == ColumnType.Number || spec.Type == ColumnType.Integer));
                box.TextAlign = number ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            }
            if (e.Control is ComboBox && _colours.Dark && e.Control.IsHandleCreated) SetWindowTheme(e.Control.Handle, "DarkMode_CFD", null);
        }

        /// <summary>
        /// Stage 1: a value the platform's rules refuse keeps the editor open, with the message on the glyph and announced;
        /// Escape takes the value and the glyph back (#147 item 1). Focus leaving the grid is never held (#147 item 19): the
        /// cell then takes its value back and keeps the glyph that says why.
        /// </summary>
        protected override void OnCellValidating(DataGridViewCellValidatingEventArgs e)
        {
            base.OnCellValidating(e);
            if (_rebinding || !IsCurrentCellInEditMode || e.RowIndex < 0) return;
            ColumnSpec spec = _schema.FindColumn(Columns[e.ColumnIndex].Name);
            TableEditorRow row = TableRowAt(e.RowIndex);
            if (spec == null || row == null) return;

            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            TableProblem refused = TableReading.CheckCell(_schema, spec.Header, Typed(e.FormattedValue as string, spec), row.Key, row.SheetRow);
            if (refused == null)
            {
                if (_refusal == cell) ClearRefusal();
                return;
            }

            bool announced = _refusal == cell && _refusalText == Prefixed(FindingKind.Error, refused.Message);
            ShowRefusal(cell, refused.Message);
            if (!announced) Announce(_refusalText);
            if (!_leaving) e.Cancel = true;
        }

        /// <inheritdoc />
        protected override void OnCellEndEdit(DataGridViewCellEventArgs e)
        {
            base.OnCellEndEdit(e);
            if (_rebinding || e.RowIndex < 0) return;
            ColumnSpec spec = _schema.FindColumn(Columns[e.ColumnIndex].Name);
            TableEditorRow row = TableRowAt(e.RowIndex);
            if (spec == null || row == null) return;

            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            CellValue after = cell.Value is CellValue ? (CellValue)cell.Value : CellValue.Empty;
            if (after == _editBefore)
            {
                // Escape, or a value typed back: nothing leaves the cell, and a refusal it showed goes with it.
                if (_refusal == cell && !_leaving) ClearRefusal();
                return;
            }

            // EndEdit commits without validating, as when the window closes the editor itself or focus leaves: a value
            // stage 1 refuses never leaves the cell, which takes its value back and shows why.
            TableProblem refused = TableReading.CheckCell(_schema, spec.Header, after, row.Key, row.SheetRow);
            if (refused != null)
            {
                cell.Value = _editBefore;
                ShowRefusal(cell, refused.Message);
                return;
            }
            row.Set(spec.Header, after);
            EndAnswers(row, spec.Header);
            Recompute();
            CellEdited?.Invoke(this, new CellEditedEventArgs(row, spec.Header, _editBefore, after));
        }

        /// <inheritdoc />
        protected override void OnLeave(EventArgs e)
        {
            _leaving = true;
            base.OnLeave(e);
        }

        /// <inheritdoc />
        protected override void OnValidated(EventArgs e)
        {
            base.OnValidated(e);
            _leaving = false;
        }

        /// <inheritdoc />
        protected override void OnEnter(EventArgs e)
        {
            _leaving = false;
            base.OnEnter(e);
        }

        /// <inheritdoc />
        protected override void OnCellContentClick(DataGridViewCellEventArgs e)
        {
            base.OnCellContentClick(e);
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || Columns[e.ColumnIndex].Name != DeleteColumnName) return;
            TableEditorRow row = TableRowAt(e.RowIndex);
            if (row != null) RequestDelete(new[] { row });
        }

        /// <inheritdoc />
        protected override void OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs e)
        {
            base.OnCellToolTipTextNeeded(e);
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (Columns[e.ColumnIndex].Name == DeleteColumnName)
            {
                // The × says what it does, or why it is off (#147 item 3).
                e.ToolTipText = DeleteOffReason(e.RowIndex) ?? DeleteName(e.RowIndex);
                return;
            }
            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            TableEditorRow row = TableRowAt(e.RowIndex);
            if (_pending.Contains(cell)) e.ToolTipText = _words.Waiting;
            else if (row != null && row.Pending == RowPending.Deleted) e.ToolTipText = _words.DeletingRowLocked;
            else e.ToolTipText = ItalicDescription(cell) ?? e.ToolTipText;
        }

        /// <inheritdoc />
        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            base.OnCellPainting(e);
            if (e.RowIndex < 0)
            {
                // A theme that draws the headers itself separates them from the rows with an edge (#147 item 29).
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

            if (Columns[e.ColumnIndex].Name == DeleteColumnName)
            {
                PaintDelete(e);
                return;
            }

            var row = Rows[e.RowIndex].Tag as TableEditorRow;
            if (row == null) return;
            bool system = HighContrast;
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            Color? edge = system ? (row.Pending == RowPending.Added ? SystemColors.WindowText : (Color?)null) : RoleOf(row)?.Edge;
            Color rowBack = system ? SystemColors.Window : RoleOf(row)?.Back ?? _colours.Background;
            bool waiting = _pending.Contains(Rows[e.RowIndex].Cells[e.ColumnIndex]);
            bool leading = e.ColumnIndex == FirstDataColumn();
            bool glyph = ShowCellErrors && !string.IsNullOrEmpty(e.ErrorText);
            if (!(edge.HasValue && leading) && !(waiting && (selected || system)) && !glyph) return;

            PaintParts(e);
            e.Handled = true;
            Rectangle cell = new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1);
            if (waiting && (selected || system))
            {
                // A selected waiting cell keeps its fill, and the selection is a 2-px frame in Windows' highlight, or in
                // its text colour where the highlight is under 3:1 on the fill (#147 N3). Under a contrast theme the
                // waiting cell has no fill, and its mark is a 2-px frame in WindowText (HighlightText selected), set 2 px
                // in from the grid lines, so it never merges with the 1-px WindowText grid (#147 S4).
                Color frame = system ? (selected ? SystemColors.HighlightText : SystemColors.WindowText) : SelectionFrame();
                Rectangle at = system ? Rectangle.Inflate(cell, -Scaled(ContrastFrameGap), -Scaled(ContrastFrameGap)) : cell;
                int width = Scaled(system ? ContrastFrameWidth : 2);
                using (var pen = new Pen(frame, width) { Alignment = PenAlignment.Inset })
                    e.Graphics.DrawRectangle(pen, at.X, at.Y, at.Width - 1, at.Height - 1);
            }
            if (edge.HasValue && leading)
            {
                // Supabase's grid gives a marked row's first cell «a stronger left border» (grid.css@86c813ec:66-69, 87-90).
                // Selected, the edge keeps a gutter in the row's own colour beside it, so it is seen against the colour it
                // was measured on, never against Windows' highlight (#147 N3).
                int w = Scaled(RowEdgeWidth);
                if (selected)
                {
                    using (var gutter = new SolidBrush(rowBack)) e.Graphics.FillRectangle(gutter, cell.X, cell.Y, w * 2, cell.Height);
                }
                using (var brush = new SolidBrush(edge.Value)) e.Graphics.FillRectangle(brush, cell.X, cell.Y, w, cell.Height);
            }
        }

        /// <summary>
        /// Paints a cell, its error glyph in the room its column's padding keeps at the trailing side (#147 item 12, S2,
        /// S8), a choice cell's in the room its own padding keeps (#147 round 8). Windows draws the glyph at the trailing end of the padded content, over the text's last digit; so the text
        /// is drawn inside the padding, and the glyph again with <see cref="GlyphPadding"/>, in the room the padding kept.
        /// The current choice cell shows Windows' drop-down arrow at that end: it is drawn in one pass with
        /// <see cref="GlyphPadding"/>, so Windows lays out its text, its glyph and its arrow side by side (#147 S7).
        /// </summary>
        private void PaintParts(DataGridViewCellPaintingEventArgs e)
        {
            if (!ShowCellErrors || string.IsNullOrEmpty(e.ErrorText))
            {
                e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
                return;
            }
            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            bool arrow = cell is TableChoiceCell choice && choice.ShowsDropDown(e.RowIndex);
            if (!arrow) e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ErrorIcon);
            Padding padding = e.CellStyle.Padding;
            e.CellStyle.Padding = GlyphPadding(cell, padding);
            try
            {
                e.Paint(e.ClipBounds, arrow ? DataGridViewPaintParts.All : DataGridViewPaintParts.ErrorIcon);
            }
            finally
            {
                e.CellStyle.Padding = padding;
            }
        }

        /// <summary>
        /// The padding Windows lays a cell's error glyph out with: the cell's own, its trailing side only the contrast
        /// theme's frame, so the glyph stands in the room the column keeps (#147 S2, S8).
        /// </summary>
        private Padding GlyphPadding(DataGridViewCell cell, Padding padding)
        {
            int frame = HighContrast && _pending.Contains(cell) ? Scaled(ContrastFrameGap + ContrastFrameWidth + 1) : 0;
            return new Padding(padding.Left, padding.Top, frame, padding.Bottom);
        }

        /// <summary>
        /// The style a cell's error glyph is laid out with, for its hit test (#147 S6): Windows shows the glyph's tooltip
        /// over <see cref="DataGridViewCell.ErrorIconBounds"/>, which it measures from this style, so the tooltip stands
        /// where <see cref="PaintParts"/> draws the glyph.
        /// </summary>
        internal DataGridViewCellStyle GlyphStyle(DataGridViewCell cell, DataGridViewCellStyle style)
        {
            var glyph = new DataGridViewCellStyle(style);
            glyph.Padding = GlyphPadding(cell, style.Padding);
            return glyph;
        }

        /// <summary>The frame a selected waiting cell takes: Windows' highlight, or its text colour where the highlight is under 3:1 on the fill.</summary>
        internal Color SelectionFrame() =>
            TableEditorColours.ContrastRatio(SystemColors.Highlight, _colours.PendingCellBack) >= 3.0 ? SystemColors.Highlight : SystemColors.HighlightText;

        /// <summary>
        /// The delete button's state on a row: pressed, under the pointer, turned off or normal. The editor tracks the pointer
        /// itself; a gallery may show a state without one.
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
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && Columns[e.ColumnIndex].Name == DeleteColumnName) TrackDelete(e.RowIndex, _deletePressedRow);
        }

        /// <inheritdoc />
        protected override void OnCellMouseLeave(DataGridViewCellEventArgs e)
        {
            base.OnCellMouseLeave(e);
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && Columns[e.ColumnIndex].Name == DeleteColumnName) TrackDelete(-1, -1);
        }

        /// <inheritdoc />
        protected override void OnCellMouseDown(DataGridViewCellMouseEventArgs e)
        {
            base.OnCellMouseDown(e);
            if (e.Button == MouseButtons.Left && e.RowIndex >= 0 && e.ColumnIndex >= 0 && Columns[e.ColumnIndex].Name == DeleteColumnName)
                TrackDelete(e.RowIndex, e.RowIndex);
        }

        /// <inheritdoc />
        protected override void OnCellMouseUp(DataGridViewCellMouseEventArgs e)
        {
            base.OnCellMouseUp(e);
            TrackDelete(_deleteHoverRow, -1);
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && Keyed)
            {
                if (e.ColumnIndex < 0 && !Rows[e.RowIndex].Selected)
                {
                    ClearSelection();
                    Rows[e.RowIndex].Selected = true;
                }
                Rectangle at = GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                ShowRowMenu(e.RowIndex, new Point(at.X + e.X, at.Y + e.Y));
            }
        }

        /// <summary>
        /// The keys the grid defines beyond Windows' (#147 item 19): Delete over selected rows asks to delete them, and over
        /// cells clears them as one batch; Ctrl+0 clears the current cell; the Apps key and Shift+F10 open the row menu.
        /// </summary>
        protected override bool ProcessDataGridViewKey(KeyEventArgs e)
        {
            if (IsCurrentCellInEditMode || _loading) return base.ProcessDataGridViewKey(e);
            switch (e.KeyData)
            {
                case Keys.Delete:
                    if (SelectedRows.Count > 0)
                    {
                        RequestDelete(SelectedRows.Cast<DataGridViewRow>().OrderBy(r => r.Index).Select(r => TableRowAt(r.Index)).Where(r => r != null).ToList());
                    }
                    else
                    {
                        ClearCells(SelectedCells.Cast<DataGridViewCell>().ToList());
                    }
                    return true;
                case Keys.Control | Keys.D0:
                case Keys.Control | Keys.NumPad0:
                    if (CurrentCell != null) ClearCells(new[] { CurrentCell });
                    return true;
                case Keys.Apps:
                case Keys.Shift | Keys.F10:
                    if (CurrentCell != null && Keyed)
                    {
                        Rectangle at = GetCellDisplayRectangle(-1, CurrentCell.RowIndex, false);
                        ShowRowMenu(CurrentCell.RowIndex, new Point(at.Right, at.Top + at.Height / 2));
                    }
                    return true;
                default:
                    return base.ProcessDataGridViewKey(e);
            }
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_loading) PaintSkeleton(e.Graphics);
        }

        /// <inheritdoc />
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.V) && !IsCurrentCellInEditMode)
            {
                if (Clipboard.ContainsText()) PasteText(Clipboard.GetText());
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <inheritdoc />
        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            _scale = 0f;
            ApplySizes();
            FitColumns();
        }

        /// <inheritdoc />
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            AskForNativeParts();
            ApplySizes();
            FitColumns();
        }

        /// <inheritdoc />
        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            _italic?.Dispose();
            _struck?.Dispose();
            _italicStruck?.Dispose();
            _italic = _struck = _italicStruck = null;
            _menu.Font = Font;
            if (IsHandleCreated) FitColumns();
        }

        /// <inheritdoc />
        protected override void OnHandleDestroyed(EventArgs e)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            base.OnHandleDestroyed(e);
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                _italic?.Dispose();
                _struck?.Dispose();
                _italicStruck?.Dispose();
                _menu.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The inside

        private bool Keyed => _schema.KeyHeaders.Count > 0;

        private bool Waiting => _pending.Count > 0 || _rows.Any(r => r.Pending != RowPending.None);

        /// <summary>A finding as the glyph shows it: its kind and its words, "Error:" or "Warning:" first.</summary>
        private sealed class Finding
        {
            public Finding(FindingKind kind, string text)
            {
                Kind = kind;
                Text = text;
            }

            public FindingKind Kind { get; }

            public string Text { get; }
        }

        /// <summary>Where the user was when a read came, to be found again on the new rows.</summary>
        private sealed class Kept
        {
            public TableEditorRow Row;
            public string Key;
            public int SheetRow;
            public string Column;
            public string Text;
            public int SelectionStart;
            public int SelectionLength;
            public int FirstRow = -1;
            public int FirstColumn = -1;
        }

        private Kept Keep()
        {
            var kept = new Kept();
            if (Rows.Count > 0)
            {
                kept.FirstRow = FirstDisplayedScrollingRowIndex;
                kept.FirstColumn = FirstDisplayedScrollingColumnIndex;
            }
            if (CurrentCell == null) return kept;
            kept.Row = TableRowAt(CurrentCell.RowIndex);
            kept.Key = kept.Row?.Key;
            kept.SheetRow = kept.Row?.SheetRow ?? 0;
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
        /// The row the user was on, after a read: the same row when the read found it again (<see cref="MatchRead"/>),
        /// else the row under its key, else, for a row with a blank key, the row on its sheet row (#147 N8).
        /// </summary>
        private void Restore(Kept kept)
        {
            if (kept.FirstRow >= 0 && kept.FirstRow < Rows.Count) FirstDisplayedScrollingRowIndex = kept.FirstRow;
            if (kept.FirstColumn >= 0 && kept.FirstColumn < Columns.Count && Columns[kept.FirstColumn].Visible && !Columns[kept.FirstColumn].Frozen)
                FirstDisplayedScrollingColumnIndex = kept.FirstColumn;
            if (kept.Row == null || kept.Column == null) return;

            TableEditorRow row = _gridRowOf.ContainsKey(kept.Row) ? kept.Row
                               : kept.Row.IsNew ? null
                               : kept.Key.Length > 0 ? FindRow(kept.Key)
                               : _rows.FirstOrDefault(r => !r.IsNew && r.SheetRow == kept.SheetRow);
            DataGridViewColumn column = Columns[kept.Column];
            if (row == null || column == null) return;
            CurrentCell = _gridRowOf[row].Cells[column.Index];
            if (kept.Text == null) return;

            BeginEdit(false);
            if (EditingControl == null) return;
            EditingControl.Text = kept.Text;
            NotifyCurrentCellDirty(true);
            var box = EditingControl as TextBox;
            if (box != null) box.Select(kept.SelectionStart, kept.SelectionLength);
        }

        /// <summary>What waits in the grid when a read comes, by row and header, to be shown again on the new rows (#147 N1, O5).</summary>
        private sealed class Waits
        {
            public readonly Dictionary<TableEditorRow, List<string>> Cells = new Dictionary<TableEditorRow, List<string>>();
            public TableEditorRow RefusalRow;
            public string RefusalHeader;
            public string RefusalText;
        }

        private Waits KeepWaits()
        {
            var waits = new Waits();
            foreach (DataGridViewCell cell in _pending)
            {
                var row = cell.OwningRow?.Tag as TableEditorRow;
                if (row == null) continue;
                List<string> headers;
                if (!waits.Cells.TryGetValue(row, out headers)) waits.Cells[row] = headers = new List<string>();
                headers.Add(Columns[cell.ColumnIndex].Name);
            }
            if (_refusal != null && _refusal.OwningRow?.Tag is TableEditorRow)
            {
                waits.RefusalRow = (TableEditorRow)_refusal.OwningRow.Tag;
                waits.RefusalHeader = Columns[_refusal.ColumnIndex].Name;
                waits.RefusalText = _refusalText;
            }
            return waits;
        }

        /// <summary>
        /// The waiting cells, the refusal glyph and Excel's refusing answers (#147 S5), on the rows the read found again; a
        /// row it did not find loses them.
        /// </summary>
        private void RestoreWaits(Waits waits)
        {
            foreach (TableEditorRow gone in _answers.Keys.Where(r => !_gridRowOf.ContainsKey(r)).ToList()) _answers.Remove(gone);
            foreach (KeyValuePair<TableEditorRow, Dictionary<string, Finding>> answers in _answers)
            {
                foreach (string header in answers.Value.Keys.Where(h => h != RowAnswer)) RefreshCell(CellOf(answers.Key, header));
                RefreshRowGlyph(_gridRowOf[answers.Key]);
            }
            foreach (KeyValuePair<TableEditorRow, List<string>> row in waits.Cells)
            {
                if (!_gridRowOf.ContainsKey(row.Key)) continue;
                foreach (string header in row.Value)
                {
                    DataGridViewCell cell = CellOf(row.Key, header);
                    _pending.Add(cell);
                    Pad(cell);
                }
            }
            if (waits.RefusalRow != null && _gridRowOf.ContainsKey(waits.RefusalRow))
            {
                DataGridViewCell cell = CellOf(waits.RefusalRow, waits.RefusalHeader);
                _refusal = cell;
                _refusalText = waits.RefusalText;
                RefreshCell(cell);
                RefreshRowGlyph(cell.OwningRow);
            }
        }

        /// <summary>
        /// Pairs each row of a read with the row the grid showed it as, or with <c>null</c> for a row the grid did not show
        /// (#147 N1): first by key; then a row the read holds under a key the window added it with, which is no longer
        /// waiting to be added, so it is never shown twice; then, for a read row whose key is blank, a row on the same sheet
        /// row whose key was blank too. A read row under another key than the row the grid showed on its sheet row is a new
        /// row, such as a pile deleted in Excel and another typed into its row (#147 S1): the old row's waits go with it,
        /// and a late answer for it returns <c>false</c>. The same <see cref="TableEditorRow"/> goes on, so what it waits
        /// for and an answer from Excel for it still find it.
        /// </summary>
        private List<KeyValuePair<RowSnapshot, TableEditorRow>> MatchRead(TableSnapshot snapshot, List<TableEditorRow> before)
        {
            var claimed = new HashSet<TableEditorRow>();
            var match = new TableEditorRow[snapshot.Rows.Count];

            var byKey = new Dictionary<string, TableEditorRow>(TableReading.KeyComparer);
            foreach (TableEditorRow row in before.Where(r => !r.IsNew && r.Key.Length > 0))
            {
                if (!byKey.ContainsKey(row.Key)) byKey.Add(row.Key, row);
            }
            var addedByKey = new Dictionary<string, TableEditorRow>(TableReading.KeyComparer);
            foreach (TableEditorRow row in before.Where(r => r.IsNew))
            {
                string key = TableReading.KeyOf(_schema, row.Values);
                if (key.Length > 0 && !addedByKey.ContainsKey(key)) addedByKey.Add(key, row);
            }

            for (int i = 0; i < match.Length; i++)
            {
                string key = snapshot.Rows[i].Key ?? string.Empty;
                TableEditorRow row;
                if (key.Length > 0 && byKey.TryGetValue(key, out row) && claimed.Add(row)) match[i] = row;
            }
            for (int i = 0; i < match.Length; i++)
            {
                string key = snapshot.Rows[i].Key ?? string.Empty;
                TableEditorRow row;
                if (match[i] == null && key.Length > 0 && addedByKey.TryGetValue(key, out row) && claimed.Add(row)) match[i] = row;
            }
            var bySheetRow = new Dictionary<int, TableEditorRow>();
            foreach (TableEditorRow row in before.Where(r => !r.IsNew && r.Key.Length == 0 && !claimed.Contains(r)))
            {
                if (!bySheetRow.ContainsKey(row.SheetRow)) bySheetRow.Add(row.SheetRow, row);
            }
            for (int i = 0; i < match.Length; i++)
            {
                TableEditorRow row;
                if (match[i] == null && string.IsNullOrEmpty(snapshot.Rows[i].Key)
                    && bySheetRow.TryGetValue(snapshot.Rows[i].SheetRow, out row) && claimed.Add(row)) match[i] = row;
            }
            return snapshot.Rows.Select((read, i) => new KeyValuePair<RowSnapshot, TableEditorRow>(read, match[i])).ToList();
        }

        private bool SetFindingCore(TableEditorRow row, string header, FindingKind kind, string message, bool announce)
        {
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A finding needs its message.", nameof(message));
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return false;
            var finding = new Finding(kind, Prefixed(kind, message));
            if (header == null)
            {
                if (!_rowFindings.ContainsKey(row)) _rowFindings[row] = finding;
            }
            else
            {
                DataGridViewCell cell = CellOf(row, header);
                if (_findings.ContainsKey(cell)) return true;
                _findings.Add(cell, finding);
                RefreshCell(cell);
            }
            RefreshRowGlyph(gridRow);
            InvalidateRow(gridRow.Index);
            if (announce) Announce(finding.Text);
            return true;
        }

        private string Prefixed(FindingKind kind, string message) =>
            (kind == FindingKind.Error ? _words.ErrorPrefix : _words.WarningPrefix) + " " + message;

        /// <summary>
        /// Says <paramref name="text"/> to UI Automation as a notification, which Narrator reads without moving focus
        /// (<see cref="AccessibleObject.RaiseAutomationNotification"/>, .NET Framework 4.8 on Windows 10 1709 and later).
        /// </summary>
        private void Announce(string text)
        {
            LastAnnouncement = text;
            LastAnnouncementRaised = IsHandleCreated && AccessibilityObject.RaiseAutomationNotification(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text);
        }

        private void ShowRefusal(DataGridViewCell cell, string message)
        {
            if (_refusal != null && _refusal != cell) ClearRefusal();
            _refusal = cell;
            _refusalText = Prefixed(FindingKind.Error, message);
            RefreshCell(cell);
            RefreshRowGlyph(cell.OwningRow);
        }

        private void ClearRefusal()
        {
            if (_refusal == null) return;
            DataGridViewCell cell = _refusal;
            _refusal = null;
            _refusalText = null;
            if (cell.DataGridView != this) return;
            RefreshCell(cell);
            RefreshRowGlyph(cell.OwningRow);
        }

        private bool RefusePaste(DataGridViewCell cell, string header, TableEditorRow row, int line, string message)
        {
            if (cell != null) ShowRefusal(cell, message);
            Announce(Prefixed(FindingKind.Error, message));
            PasteRefused?.Invoke(this, new PasteRefusedEventArgs(header, row, line, message));
            return false;
        }

        /// <summary>
        /// A cell's glyph: its refusal, else Excel's answer, else its finding; a cell with one keeps room for the glyph
        /// (#147 item 12).
        /// </summary>
        private void RefreshCell(DataGridViewCell cell)
        {
            Finding finding = AnswerOf(cell) ?? FindingOf(cell);
            string text = cell == _refusal ? _refusalText : finding?.Text ?? string.Empty;
            cell.ErrorText = text;
            Pad(cell);
        }

        /// <summary>
        /// A cell's padding: its column keeps room for the glyph at the trailing side once any of its cells has one (#147
        /// item 12, S8, round 7), and, under a contrast theme, a waiting cell keeps room each side for its inset frame (#147
        /// S4), its column the frame's trailing width as well, so the framed value ends with the rest; the column widens
        /// when the cell no longer fits. A choice cell keeps its glyph's room itself (#147 round 8): see
        /// <see cref="IsChoice"/>.
        /// </summary>
        private void Pad(DataGridViewCell cell)
        {
            if (cell.DataGridView != this) return;
            RoomForColumn(cell.OwningColumn, takeBack: false);
            PadCell(cell);
        }

        private void PadCell(DataGridViewCell cell)
        {
            bool glyph = !string.IsNullOrEmpty(cell.ErrorText);
            int frame = FrameOf(cell);
            if (IsChoice(cell.OwningColumn))
            {
                if (glyph || frame > 0) cell.Style.Padding = new Padding(frame, 0, frame + (glyph ? Scaled(GlyphRoom) : 0), 0);
                else if (cell.HasStyle) cell.Style.Padding = Padding.Empty;
            }
            else if (frame > 0) cell.Style.Padding = new Padding(frame, 0, Math.Max(frame, ColumnRoom(cell.OwningColumn)), 0);
            else if (cell.HasStyle) cell.Style.Padding = Padding.Empty;
            if (glyph || frame > 0) RoomForGlyph(cell);
        }

        /// <summary>
        /// Whether a column holds choices (#147 round 8). A choice column never takes the column room: S8's room lines up
        /// right-aligned values, and a choice is left-aligned; and on the current choice cell Windows lays its drop-down
        /// arrow and its editing control out inside the padding, so a room kept after the last glyph went stood the arrow
        /// 20 px in from the cell's edge. Its cells keep their glyph's room each, as before S8, and the column gives back
        /// the width a glyph or a frame took once none is left (<see cref="ChoiceWidthBack"/>).
        /// </summary>
        private static bool IsChoice(DataGridViewColumn column) => column?.CellTemplate is TableChoiceCell;

        /// <summary>
        /// Gives a choice column back the width its glyphs and frames took, once none of its cells has one, unless the
        /// column was resized since (#147 round 8). True when the width changed.
        /// </summary>
        private bool ChoiceWidthBack(DataGridViewColumn column)
        {
            KeyValuePair<int, int> widths;
            if (!_choiceWidths.TryGetValue(column, out widths)) return false;
            for (int i = 0; i < Rows.Count; i++)
            {
                DataGridViewCell cell = Rows[i].Cells[column.Index];
                if (!string.IsNullOrEmpty(cell.ErrorText) || FrameOf(cell) > 0) return false;
            }
            _choiceWidths.Remove(column);
            if (column.Width != widths.Value) return false;
            column.Width = widths.Key;
            return true;
        }

        /// <summary>The room each side a waiting cell keeps for its inset frame under a contrast theme (#147 S4), else none.</summary>
        private int FrameOf(DataGridViewCell cell) => HighContrast && _pending.Contains(cell) ? Scaled(ContrastFrameGap + ContrastFrameWidth + 1) : 0;

        /// <summary>
        /// The trailing room a column keeps (#147 S8): <see cref="GlyphRoom"/> once one of its cells had a glyph, and the
        /// contrast theme's frame once one was framed.
        /// </summary>
        private static int ColumnRoom(DataGridViewColumn column) => column.HasDefaultCellStyle ? column.DefaultCellStyle.Padding.Right : 0;

        /// <summary>
        /// Gives a column the glyph's room while any of its cells shows a glyph (#147 S8), and, under a contrast theme, the
        /// frame's trailing width while one of its cells is framed (#147 round 7), so a value with a glyph or a frame ends
        /// where the rest of its column ends; the column widens to its widest cell with the room. The room is kept when the
        /// last glyph or frame goes, so no value moves and the column keeps its width (#147 round 7); only where the column
        /// is laid out again, <see cref="FitColumns"/> and <see cref="ClearRows"/>, is it taken back. The column's framed
        /// cells take the new room. A choice column takes no room: it gives back the width its glyphs took instead
        /// (<see cref="IsChoice"/>, #147 round 8). True when the room changed.
        /// </summary>
        private bool RoomForColumn(DataGridViewColumn column, bool takeBack)
        {
            if (column == null || column.Name == DeleteColumnName) return false;
            if (IsChoice(column)) return ChoiceWidthBack(column);
            bool glyph = false;
            int frame = 0;
            for (int i = 0; i < Rows.Count; i++)
            {
                DataGridViewCell cell = Rows[i].Cells[column.Index];
                glyph |= !string.IsNullOrEmpty(cell.ErrorText);
                frame = Math.Max(frame, FrameOf(cell));
            }
            int room = (glyph ? Scaled(GlyphRoom) : 0) + frame;
            int kept = ColumnRoom(column);
            if (kept == room || (kept > room && !takeBack)) return false;
            column.DefaultCellStyle.Padding = room > 0 ? new Padding(0, 0, room, 0) : Padding.Empty;
            if (room > kept && IsHandleCreated)
            {
                int wanted = column.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, true);
                if (column.Width < wanted) column.Width = wanted;
            }
            foreach (DataGridViewCell framed in _pending.Where(c => c.DataGridView == this && c.OwningColumn == column).ToList()) PadCell(framed);
            return true;
        }

        /// <summary>
        /// The row header's glyph: the row's refusal, its own finding, or its first cell's finding (#147 item 11); and the
        /// row's kind for its colours.
        /// </summary>
        private void RefreshRowGlyph(DataGridViewRow gridRow)
        {
            var row = gridRow?.Tag as TableEditorRow;
            if (row == null) return;
            Finding own;
            _rowFindings.TryGetValue(row, out own);
            own = AnswerOf(row, RowAnswer) ?? own;
            List<Finding> cells = gridRow.Cells.Cast<DataGridViewCell>().OrderBy(c => Columns[c.ColumnIndex].DisplayIndex)
                                         .Select(c => AnswerOf(c) ?? FindingOf(c))
                                         .Where(f => f != null).ToList();
            bool refused = _refusal != null && _refusal.OwningRow == gridRow;
            if (RowHeadersVisible) gridRow.ErrorText = refused ? _refusalText : own?.Text ?? cells.FirstOrDefault()?.Text ?? string.Empty;

            IEnumerable<Finding> all = cells.Concat(own == null ? Enumerable.Empty<Finding>() : new[] { own });
            _rowKind[row] = all.Any(f => f.Kind == FindingKind.Error) ? FindingKind.Error
                          : all.Any(f => f.Kind == FindingKind.Warning) ? FindingKind.Warning : (FindingKind?)null;
        }

        private Finding FindingOf(DataGridViewCell cell)
        {
            Finding finding;
            return _findings.TryGetValue(cell, out finding) ? finding : null;
        }

        private Finding AnswerOf(DataGridViewCell cell)
        {
            var row = cell.OwningRow?.Tag as TableEditorRow;
            return row == null || cell.ColumnIndex < 0 ? null : AnswerOf(row, Columns[cell.ColumnIndex].Name);
        }

        private Finding AnswerOf(TableEditorRow row, string header)
        {
            Dictionary<string, Finding> answers;
            Finding answer;
            return _answers.TryGetValue(row, out answers) && answers.TryGetValue(header, out answer) ? answer : null;
        }

        private void SetAnswer(TableEditorRow row, string header, Finding answer)
        {
            Dictionary<string, Finding> answers;
            if (!_answers.TryGetValue(row, out answers)) _answers[row] = answers = new Dictionary<string, Finding>(TableHeaders.Comparer);
            answers[header] = answer;
        }

        /// <summary>The cells an answer of Excel's stands on.</summary>
        private IEnumerable<DataGridViewCell> AnswerCells() =>
            _answers.Where(a => _gridRowOf.ContainsKey(a.Key))
                    .SelectMany(a => a.Value.Keys.Where(h => h != RowAnswer).Select(h => CellOf(a.Key, h)));

        /// <summary>
        /// The user changed a cell of the row, or asked to delete it (<paramref name="header"/> <c>null</c>): Excel's answer on
        /// that cell and the row's own answer have been acted on, so their glyphs go (#147 S5).
        /// </summary>
        private void EndAnswers(TableEditorRow row, string header)
        {
            Dictionary<string, Finding> answers;
            if (!_answers.TryGetValue(row, out answers)) return;
            bool cell = header != null && answers.Remove(header);
            bool own = answers.Remove(RowAnswer);
            if (answers.Count == 0) _answers.Remove(row);
            if (!cell && !own) return;
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return;
            if (cell) RefreshCell(CellOf(row, header));
            RefreshRowGlyph(gridRow);
            InvalidateRow(gridRow.Index);
        }

        /// <summary>A row's colours: waiting to be added or deleted first, then its gravest finding; <c>null</c> for none.</summary>
        private RowRole RoleOf(TableEditorRow row)
        {
            if (row.Pending == RowPending.Added) return _colours.Added;
            if (row.Pending == RowPending.Deleted) return _colours.Deleted;
            FindingKind? kind;
            if (!_rowKind.TryGetValue(row, out kind) || kind == null) return null;
            return kind == FindingKind.Error ? _colours.Error : _colours.Warning;
        }

        private string ItalicDescription(DataGridViewCell cell)
        {
            DerivedColumn derived;
            string name = Columns[cell.ColumnIndex].Name;
            if (_derived.TryGetValue(name, out derived)) return derived.Description;
            BlankFallback fallback;
            TableEditorRow row = TableRowAt(cell.RowIndex);
            if (row == null || !_fallbacks.TryGetValue(name, out fallback) || !row[name].IsBlank) return null;
            return fallback.Value(row).IsBlank ? null : fallback.Description;
        }

        private bool IsTyped(DataGridViewColumn column) => column.Name != DeleteColumnName && !_derived.ContainsKey(column.Name);

        private void RequestDelete(IReadOnlyList<TableEditorRow> rows)
        {
            var allowed = new List<TableEditorRow>();
            string reason = null;
            foreach (TableEditorRow row in rows)
            {
                DataGridViewRow gridRow = GridRowOf(row);
                if (gridRow == null) continue;
                string off = DeleteOffReason(gridRow.Index);
                if (off == null) allowed.Add(row);
                else if (reason == null) reason = off;
            }
            foreach (TableEditorRow row in allowed) EndAnswers(row, null);
            if (allowed.Count > 0) DeleteRequested?.Invoke(this, new RowDeleteEventArgs(allowed.AsReadOnly()));
            else if (!string.IsNullOrEmpty(reason)) Announce(reason);
        }

        /// <summary>Delete over cells, or Ctrl+0: the typed cells among them become blank, as one batch checked by stage 1.</summary>
        private void ClearCells(IReadOnlyList<DataGridViewCell> cells)
        {
            if (_readOnlyReason != null)
            {
                Announce(_readOnlyReason);
                return;
            }
            ClearRefusal();
            var edits = new List<CellEditedEventArgs>();
            foreach (DataGridViewCell cell in cells.OrderBy(c => c.RowIndex).ThenBy(c => Columns[c.ColumnIndex].DisplayIndex))
            {
                if (!IsTyped(Columns[cell.ColumnIndex])) continue;
                TableEditorRow row = TableRowAt(cell.RowIndex);
                ColumnSpec spec = _schema.FindColumn(Columns[cell.ColumnIndex].Name);
                if (row == null || spec == null || row[spec.Header].IsBlank) continue;
                if (row.Pending == RowPending.Deleted)
                {
                    // A row waiting to be deleted is not changed: the whole clear is refused, and says why on the cell's
                    // glyph, "Error:" first, as a paste over it is (#147 N10, third review).
                    ShowRefusal(cell, _words.DeletingRowLocked);
                    Announce(_refusalText);
                    return;
                }
                TableProblem refused = TableReading.CheckCell(_schema, spec.Header, CellValue.Empty, row.Key, row.SheetRow);
                if (refused != null)
                {
                    ShowRefusal(cell, refused.Message);
                    Announce(_refusalText);
                    return;
                }
                edits.Add(new CellEditedEventArgs(row, spec.Header, row[spec.Header], CellValue.Empty));
            }
            if (edits.Count == 0) return;
            foreach (CellEditedEventArgs edit in edits)
            {
                edit.Row.Set(edit.Header, CellValue.Empty);
                CellOf(edit.Row, edit.Header).Value = CellValue.Empty;
                EndAnswers(edit.Row, edit.Header);
            }
            Recompute();
            if (edits.Count == 1) CellEdited?.Invoke(this, edits[0]);
            else EditsCommitted?.Invoke(this, new EditsCommittedEventArgs(edits.AsReadOnly(), new TableEditorRow[0]));
        }

        private void ShowRowMenu(int rowIndex, Point at)
        {
            _menuRow = TableRowAt(rowIndex);
            if (_menuRow == null) return;
            _menuDelete.Text = _words.DeleteRow;
            _menuDelete.Enabled = DeleteOffReason(rowIndex) == null;
            _menuDelete.ToolTipText = DeleteOffReason(rowIndex) ?? string.Empty;
            _menuShow.Text = _words.ShowInSheet;
            _menuShow.Enabled = !_menuRow.IsNew;
            _menu.Show(this, at);
        }

        /// <summary>Opens the row menu on a row's header, as the Apps key does: for a picture of it open.</summary>
        public void OpenRowMenu(int rowIndex)
        {
            Rectangle at = GetCellDisplayRectangle(-1, rowIndex, false);
            ShowRowMenu(rowIndex, new Point(at.Right, at.Top + at.Height / 2));
        }

        /// <summary>
        /// Logical pixels at the screen's scale. .NET Framework's <see cref="Control.DeviceDpi"/> reads 96 unless the
        /// process opts into its high-DPI changes, which Excel's does not, so the scale is read from the screen, as
        /// DialogTheme.Scale reads it.
        /// </summary>
        private int Scaled(int logical)
        {
            if (_scale == 0f)
            {
                using (Graphics screen = Graphics.FromHwnd(IsHandleCreated ? Handle : IntPtr.Zero)) _scale = screen.DpiX / 96f;
            }
            return (int)Math.Round(logical * _scale);
        }

        private Font Italic() => _italic ?? (_italic = new Font(Font, FontStyle.Italic));

        private Font Struck() => _struck ?? (_struck = new Font(Font, FontStyle.Strikeout));

        private Font ItalicStruck() => _italicStruck ?? (_italicStruck = new Font(Font, FontStyle.Italic | FontStyle.Strikeout));

        private int FirstDataColumn()
        {
            DataGridViewColumn first = Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            return first?.Index ?? -1;
        }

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
        /// The delete button in its state, with the focus cue when it is the current cell (#147 item 19). Native: Windows'
        /// push button (<c>ButtonRenderer</c>), the cell less 1 px each side, so 29 × 25 at 100 % (#147 item 27). Flat: a
        /// 26-px block, rounded-md, under the pointer or pressed.
        /// </summary>
        private void PaintDelete(DataGridViewCellPaintingEventArgs e)
        {
            e.PaintBackground(e.ClipBounds, false);
            e.Handled = true;
            PushButtonState state = DeleteState(e.RowIndex);
            bool focused = ContainsFocus && CurrentCell != null && CurrentCell.RowIndex == e.RowIndex && CurrentCell.ColumnIndex == e.ColumnIndex;
            Rectangle cell = new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1);

            if (DeleteLook == DeleteLook.Native || HighContrast)
            {
                Rectangle button = Rectangle.Inflate(cell, -Scaled(1), -Scaled(1));
                ButtonRenderer.DrawButton(e.Graphics, button, DeleteText, Font, focused, state);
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
        /// Asks Windows for the theme's look of its own parts of the grid: in dark, Explorer's dark theme for the grid's
        /// scrollbars and corner (<c>SetWindowTheme(hwnd, "DarkMode_Explorer", null)</c>, the class name Explorer's dark mode
        /// uses, which Windows does not document: N); in light, Windows' default again.
        /// </summary>
        private void AskForNativeParts()
        {
            string theme = _colours.Dark && !HighContrast ? "DarkMode_Explorer" : null;
            SetWindowTheme(Handle, theme, null);
            foreach (Control child in Controls)
            {
                if (child is ScrollBar) SetWindowTheme(child.Handle, theme, null);
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        /// <summary>
        /// The colours: the theme's, or, under a Windows contrast theme, Windows' own (#147 N4). Selection is Windows'
        /// highlight in every theme, set here so it is not left to chance: Clay defines no role for a selection (Oxygen's
        /// tokens at d242716c hold none), and D16 keeps selection and focus native (class T, #147 N3).
        /// </summary>
        private void ApplyColours()
        {
            bool system = HighContrast;
            Color back = system ? SystemColors.Window : _colours.Background;
            BackgroundColor = back;
            GridColor = system ? SystemColors.WindowText : _colours.GridLine;
            DefaultCellStyle.BackColor = back;
            DefaultCellStyle.ForeColor = system ? SystemColors.WindowText : _colours.Foreground;
            DefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
            DefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
            DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            RowsDefaultCellStyle.BackColor = back;

            // Light themes leave the headers to Windows; a theme that colours them draws them flat in its colours; a
            // contrast theme draws them flat in Windows' own. A selected row's header keeps its colours, so its glyph keeps
            // the contrast it was measured at (#147 N3).
            Color? headerBack = system ? SystemColors.Control : _colours.HeaderBack;
            Color? headerFore = system ? SystemColors.ControlText : _colours.HeaderFore;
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

            foreach (DataGridViewCell cell in _pending.ToList()) Pad(cell);

            _menu.Renderer = system ? (ToolStripRenderer)new ToolStripSystemRenderer() : new TableMenuRenderer(_colours);
            _menu.BackColor = system ? SystemColors.Menu : _colours.MenuBack;
            _menu.ForeColor = system ? SystemColors.MenuText : _colours.MenuFore;
            _italic?.Dispose();
            _italic = null;
        }

        /// <summary>
        /// Whether Windows shows a contrast theme (#147 N4). The editor then takes <see cref="SystemColors"/> only: no tint,
        /// no role colour, no waiting fill, no flat ×, no dark native parts. What those carry stays in shapes drawn in
        /// Windows' colours: the strike-through, the italics, the error glyph, a 2-px edge on a row waiting to be added and a
        /// 1-px frame on a waiting cell, in WindowText. A gallery may show the path without a contrast theme.
        /// </summary>
        protected virtual bool HighContrast => _systemHighContrast ?? (_systemHighContrast = SystemInformation.HighContrast).Value;

        /// <summary>A contrast theme turned on or off, or Windows' colours changed, while the grid is open.</summary>
        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.Accessibility && e.Category != UserPreferenceCategory.Color) return;
            _systemHighContrast = null;
            if (!IsHandleCreated || IsDisposed) return;
            BeginInvoke((Action)(() =>
            {
                // Read once and kept, since each cell's paint asks for it; read again when Windows says it changed.
                _systemHighContrast = SystemInformation.HighContrast;
                ApplyColours();
                AskForNativeParts();
                Invalidate();
            }));
        }

        private void ApplySizes()
        {
            RowTemplate.Height = Scaled(RowHeight);
            foreach (DataGridViewRow row in Rows) row.Height = RowTemplate.Height;
            RowHeadersWidth = Scaled(GlyphColumnWidth);
            DataGridViewColumn delete = Columns[DeleteColumnName];
            if (delete != null) delete.Width = Scaled(GlyphColumnWidth);
            foreach (DataGridViewCell cell in _findings.Keys.Concat(AnswerCells()).ToList()) RefreshCell(cell);
        }

        /// <summary>A column of the table: a drop-down for a choice column (#147 item 10; map row 7), else a text column.</summary>
        private DataGridViewColumn DataColumn(ColumnSpec spec)
        {
            if (spec.Type != ColumnType.Choice) return TextColumn(spec.Header);
            var column = new DataGridViewComboBoxColumn
            {
                CellTemplate = new TableChoiceCell(),
                Name = spec.Header,
                HeaderText = spec.Header,
                ValueType = typeof(object),
                SortMode = DataGridViewColumnSortMode.NotSortable,
                // Windows' combo box cell: its arrow on the current cell only, so the other cells read as text (WCT: "in
                // display mode it looks like text"), and F4 or Alt+Down opens the list (DGV-K).
                DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox,
                DisplayStyleForCurrentCellOnly = true,
                FlatStyle = FlatStyle.Standard,
                MinimumWidth = 40,
            };
            column.Items.AddRange(spec.Choices.Cast<object>().ToArray());
            return column;
        }

        private static DataGridViewTextBoxColumn TextColumn(string header)
        {
            return new DataGridViewTextBoxColumn
            {
                CellTemplate = new TableTextCell(),
                Name = header,
                HeaderText = header,
                ValueType = typeof(object),
                SortMode = DataGridViewColumnSortMode.NotSortable,
                MinimumWidth = 40,
            };
        }

        private static DataGridViewButtonColumn DeleteColumn()
        {
            return new DataGridViewButtonColumn
            {
                CellTemplate = new TableDeleteCell(),
                Name = DeleteColumnName,
                HeaderText = string.Empty,
                Text = DeleteText,
                UseColumnTextForButtonValue = true,
                FlatStyle = FlatStyle.Standard,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                Resizable = DataGridViewTriState.False,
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

        /// <summary>The grid's row of an editor row, or <c>null</c> when the grid no longer shows it (#147 item 2b), in O(1).</summary>
        private DataGridViewRow GridRowOf(TableEditorRow row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            DataGridViewRow gridRow;
            return _gridRowOf.TryGetValue(row, out gridRow) ? gridRow : null;
        }

        private DataGridViewCell ShownCell(TableEditorRow row, string header)
        {
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return null;
            DataGridViewColumn column = ColumnOf(header) ?? throw new ArgumentException("The editor has no column '" + header + "'.", nameof(header));
            return gridRow.Cells[column.Index];
        }

        private DataGridViewCell CellOf(TableEditorRow row, string header) =>
            ShownCell(row, header) ?? throw new ArgumentException("The row is not one the editor shows.", nameof(row));

        private TableEditorRow NewRow(IReadOnlyDictionary<string, CellValue> values)
        {
            var held = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                ColumnSpec spec = _schema.FindColumn(value.Key) ?? throw new ArgumentException("The table has no column '" + value.Key + "'.", nameof(values));
                held[spec.Header] = value.Value;
            }
            return new TableEditorRow(string.Empty, 0, held);
        }

        private void AddRow(TableEditorRow row, int position)
        {
            int index = position < 0 || position >= Rows.Count ? Rows.Count : position;
            Rows.Insert(index, 1);
            _rows.Insert(index, row);
            DataGridViewRow gridRow = Rows[index];
            gridRow.Tag = row;
            gridRow.Height = RowTemplate.Height;
            _gridRowOf[row] = gridRow;
            LockIfDeleting(gridRow);
            foreach (ColumnSpec spec in _schema.Columns) gridRow.Cells[spec.Header].Value = row[spec.Header];
        }

        private void RemoveRow(TableEditorRow row)
        {
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return;
            foreach (DataGridViewCell cell in gridRow.Cells)
            {
                _pending.Remove(cell);
                _findings.Remove(cell);
                if (_refusal == cell) ClearRefusal();
            }
            _rowFindings.Remove(row);
            _answers.Remove(row);
            _rowKind.Remove(row);
            _gridRowOf.Remove(row);
            _rows.Remove(row);
            Rows.Remove(gridRow);
            foreach (DataGridViewColumn column in Columns) RoomForColumn(column, takeBack: false);
        }

        /// <summary>A row waiting to be deleted takes no edit, paste or clear (#147 N10); its words say why.</summary>
        private static void LockIfDeleting(DataGridViewRow gridRow)
        {
            var row = gridRow.Tag as TableEditorRow;
            gridRow.ReadOnly = row != null && row.Pending == RowPending.Deleted;
        }

        /// <summary>
        /// Lays the columns out on screen in the collection's order, a derived column right after the column it follows,
        /// and the delete column where <see cref="DeletePlace"/> says; the key columns frozen in either place. The whole
        /// order is set each time: a column inserted after the × was moved puts its index and its place on screen apart
        /// (#147 third review: From and To stood before Length when the × was placed first).
        /// </summary>
        private void PlaceDelete()
        {
            DataGridViewColumn delete = Columns[DeleteColumnName];
            List<DataGridViewColumn> order = Columns.Cast<DataGridViewColumn>().Where(c => c != delete).OrderBy(c => c.Index).ToList();
            DataGridViewColumn lastKey = _schema.KeyHeaders.Select(h => Columns[_schema.FindColumn(h).Header])
                                                .OrderBy(c => order.IndexOf(c)).LastOrDefault();
            bool afterKey = _deletePlace == DeletePlace.AfterKey && lastKey != null;
            order.Insert(afterKey ? order.IndexOf(lastKey) + 1 : order.Count, delete);
            foreach (DataGridViewColumn column in order) column.Frozen = false;
            for (int i = 0; i < order.Count; i++) order[i].DisplayIndex = i;
            // Freezing a column freezes every column before it on screen.
            if (afterKey) delete.Frozen = true;
            else if (lastKey != null) lastKey.Frozen = true;
        }

        private void ClearRows()
        {
            _refusal = null;
            _refusalText = null;
            Rows.Clear();
            _rows.Clear();
            _gridRowOf.Clear();
            _rowKind.Clear();
            _pending.Clear();
            _findings.Clear();
            _rowFindings.Clear();
            _tableProblems.Clear();
            _choiceWidths.Clear();
            foreach (DataGridViewColumn column in Columns)
            {
                column.HeaderCell.ErrorText = string.Empty;
                RoomForColumn(column, takeBack: true);
            }
        }

        private void EndEditing()
        {
            if (!IsCurrentCellInEditMode) return;
            bool was = _rebinding;
            _rebinding = true;
            try
            {
                CancelEdit();
                EndEdit();
            }
            finally
            {
                _rebinding = was;
            }
            ClearRefusal();
        }

        /// <summary>Computes every derived column again from the rows as the window holds them.</summary>
        private void Recompute()
        {
            if (_derived.Count == 0 || _rows.Count == 0) return;
            IReadOnlyList<TableEditorRow> rows = _rows.AsReadOnly();
            foreach (DerivedColumn derived in _derived.Values)
            {
                IReadOnlyList<CellValue> values = derived.Values(rows);
                if (values == null || values.Count != rows.Count)
                    throw new InvalidOperationException("The derived column '" + derived.Header + "' gave no value for each row.");
                int column = Columns[derived.Header].Index;
                for (int i = 0; i < rows.Count; i++) _gridRowOf[rows[i]].Cells[column].Value = values[i];
            }
        }

        /// <summary>
        /// Widens a cell's column when the cell with its glyph's room, or its contrast-theme frame's, no longer fits: one
        /// cell measured (#147 item 26). A choice column remembers the width it had, to give it back (#147 round 8).
        /// </summary>
        private void RoomForGlyph(DataGridViewCell cell)
        {
            if (!IsHandleCreated) return;
            int wanted = cell.PreferredSize.Width;
            DataGridViewColumn column = cell.OwningColumn;
            if (column.Width >= wanted) return;
            if (IsChoice(column))
            {
                KeyValuePair<int, int> widths;
                int before = _choiceWidths.TryGetValue(column, out widths) ? widths.Key : column.Width;
                _choiceWidths[column] = new KeyValuePair<int, int>(before, wanted);
            }
            column.Width = wanted;
        }

        /// <summary>
        /// Each column as wide as its header and its widest value; the delete column stays narrow. A column's room is laid
        /// out again first: what its glyphs and frames need now, a room kept for one gone is taken back (#147 round 7). Then
        /// each cell with a glyph gets its room again (#147 S2): Windows' own sizing does not count the glyph's padding.
        /// </summary>
        private void FitColumns()
        {
            _choiceWidths.Clear();
            foreach (DataGridViewColumn column in Columns)
            {
                if (column.Name == DeleteColumnName) continue;
                RoomForColumn(column, takeBack: true);
                AutoResizeColumn(column.Index, _rows.Count == 0 ? DataGridViewAutoSizeColumnMode.ColumnHeader : DataGridViewAutoSizeColumnMode.AllCells);
            }
            foreach (DataGridViewCell cell in GlyphCells()) RoomForGlyph(cell);
            if (HighContrast) foreach (DataGridViewCell cell in _pending.ToList()) RoomForGlyph(cell);
        }

        /// <summary>The cells that show a glyph: a refusal, an answer of Excel's or a finding.</summary>
        private IEnumerable<DataGridViewCell> GlyphCells()
        {
            IEnumerable<DataGridViewCell> cells = _findings.Keys.Concat(AnswerCells());
            if (_refusal != null && _refusal.DataGridView == this) cells = cells.Concat(new[] { _refusal });
            return cells.Distinct().ToList();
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
            using (var fill = new SolidBrush(HighContrast ? SystemColors.GrayText : _colours.Skeleton))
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
