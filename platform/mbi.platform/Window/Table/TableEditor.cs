using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's editable grid, bound to one table of a module (W-S7, #147; design-shell.md's component list,
    /// <c>TableEditor</c>). It is Windows' own <see cref="DataGridView"/>, customised and never rebuilt (D16): Windows draws
    /// its cells, headers, focus, scrollbars, editor and error glyphs; the editor sets their colours from
    /// <see cref="TableEditorColours"/> and draws only the loading skeleton (W-S5's approved exception), a delete button
    /// that a rule turns off or that is drawn flat (<see cref="DeleteLook"/>), and a waiting row's edge
    /// (<see cref="RowMark"/>).
    /// <para>
    /// It never writes to Excel. A committed value raises <see cref="CellEdited"/>, a delete press <see cref="DeleteRequested"/>,
    /// and the window sends them on; what Excel answers comes back as <see cref="SetPending"/>, <see cref="SetRowPending"/>,
    /// <see cref="ShowConflict"/> and <see cref="SetFinding"/>. A value is checked before it leaves the cell by the platform's
    /// stage 1, <see cref="TableReading.CheckCell"/>: a refused value keeps the cell's editor open with its message.
    /// </para>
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

        /// <summary>The width of a waiting row's edge on its first cell, in logical pixels (grid.css@86c813ec:67, 88).</summary>
        private const int RowEdgeWidth = 2;

        /// <summary>The delete button's text (#147: «one × per row»).</summary>
        private const string DeleteText = "×";

        private const string DeleteColumnName = "mbi.delete";

        /// <summary>The room Windows' error glyph takes at a cell's trailing side, in logical pixels.</summary>
        private const int GlyphRoom = 20;

        private readonly TableSchema _schema;
        private readonly TableEditorColours _colours;
        private readonly List<TableEditorRow> _rows = new List<TableEditorRow>();
        private readonly Dictionary<string, ColumnTip> _tips = new Dictionary<string, ColumnTip>(TableHeaders.Comparer);
        private readonly Dictionary<string, DerivedColumn> _derived = new Dictionary<string, DerivedColumn>(TableHeaders.Comparer);
        private readonly Dictionary<string, BlankFallback> _fallbacks = new Dictionary<string, BlankFallback>(TableHeaders.Comparer);
        private readonly HashSet<DataGridViewCell> _pending = new HashSet<DataGridViewCell>();
        private readonly Dictionary<DataGridViewCell, string> _findings = new Dictionary<DataGridViewCell, string>();
        private readonly List<TableProblem> _tableProblems = new List<TableProblem>();
        private NumberFormatInfo _numbers = CultureInfo.CurrentCulture.NumberFormat;
        private Font _italic;
        private Font _struck;
        private Font _italicStruck;
        private int _deleteHoverRow = -1;
        private int _deletePressedRow = -1;
        private CellValue _editBefore;
        private bool _loading;
        private string _oneRowRule;
        private float _scale;
        private string _rowTextBeforeRefusal;

        /// <summary>Creates an editor for one table, with no rows, in the window's colours.</summary>
        public TableEditor(TableSchema schema, TableEditorColours colours)
        {
            _schema = schema ?? throw new ArgumentNullException(nameof(schema));
            _colours = colours ?? throw new ArgumentNullException(nameof(colours));

            DoubleBuffered = true;
            AutoGenerateColumns = false;
            AllowUserToAddRows = schema.KeyHeaders.Count > 0;
            AllowUserToDeleteRows = false;
            AllowUserToOrderColumns = false;
            AllowUserToResizeRows = false;
            SelectionMode = DataGridViewSelectionMode.CellSelect;
            MultiSelect = true;
            RightToLeft = RightToLeft.No;
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            ShowCellToolTips = true;

            ApplyColours();
            foreach (ColumnSpec spec in schema.Columns) Columns.Add(DataColumn(spec.Header));
            Columns.Add(DeleteColumn());
        }

        /// <summary>The table the editor is bound to.</summary>
        public TableSchema Schema => _schema;

        /// <summary>The rows shown, in the read's order and then the rows added in the window.</summary>
        public IReadOnlyList<TableEditorRow> EditorRows => _rows.AsReadOnly();

        /// <summary>The problems of the whole table from the last read, which no row or column of the grid can show.</summary>
        public IReadOnlyList<TableProblem> TableProblems => _tableProblems.AsReadOnly();

        /// <summary>Whether the skeleton covers the grid while the table is read.</summary>
        public bool IsLoading => _loading;

        /// <summary>How a row waiting for Excel is marked.</summary>
        public RowMark RowMark { get; set; } = RowMark.Tint;

        /// <summary>How the delete button is drawn.</summary>
        public DeleteLook DeleteLook { get; set; } = DeleteLook.Native;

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

        /// <summary>
        /// The words a table of one row gives for keeping it, the tooltip of its turned-off delete button; <c>null</c> for
        /// none. Only a table without key columns turns its delete button off.
        /// </summary>
        public string OneRowRule
        {
            get => _oneRowRule;
            set
            {
                _oneRowRule = value;
                Invalidate();
            }
        }

        /// <summary>Raised when the user commits a value that passed stage 1.</summary>
        public event EventHandler<CellEditedEventArgs> CellEdited;

        /// <summary>Raised when the user presses a row's delete button and the table allows it.</summary>
        public event EventHandler<RowDeleteEventArgs> DeleteRequested;

        /// <summary>Raised when a paste reaches a column the user does not type; nothing of it is applied.</summary>
        public event EventHandler<PasteRefusedEventArgs> PasteRefused;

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

            DataGridViewTextBoxColumn column = DataColumn(derived.Header);
            column.ReadOnly = true;
            column.ToolTipText = derived.Tip?.Text ?? string.Empty;
            Columns.Insert(after.Index + 1 + _derived.Values.Count(d => TableHeaders.Comparer.Equals(d.After, derived.After)), column);
            _derived.Add(derived.Header, derived);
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

        /// <summary>Covers the grid with the skeleton while the table is read; the column headers stay.</summary>
        public void BeginLoading()
        {
            EndEditing();
            ClearRows();
            _loading = true;
            AllowUserToAddRows = false;
            ScrollBars = ScrollBars.None;
            Invalidate();
        }

        /// <summary>
        /// Shows a read of the table: its rows in the read's order, and each problem the read found on its row, its cell
        /// or its column's header. The table's own problems are kept in <see cref="TableProblems"/>.
        /// </summary>
        public void Bind(TableSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (!string.Equals(snapshot.TableId, _schema.TableId, StringComparison.Ordinal))
                throw new ArgumentException("The read is of '" + snapshot.TableId + "', not '" + _schema.TableId + "'.", nameof(snapshot));

            EndEditing();
            ClearRows();
            _loading = false;
            ScrollBars = ScrollBars.Both;
            AllowUserToAddRows = _schema.KeyHeaders.Count > 0;

            foreach (RowSnapshot read in snapshot.Rows)
            {
                var values = new Dictionary<string, CellValue>(TableHeaders.Comparer);
                foreach (ColumnSpec spec in _schema.Columns) values[spec.Header] = read[spec.Header];
                AddRow(new TableEditorRow(read.Key, read.SheetRow, values));
            }

            foreach (TableProblem problem in snapshot.Problems)
            {
                if (problem.Key != null)
                {
                    TableEditorRow row = _rows.FirstOrDefault(r => r.SheetRow == problem.SheetRow);
                    if (row != null) SetFinding(row, problem.Header, problem.Message);
                }
                else if (problem.Header != null && ColumnOf(problem.Header) != null)
                {
                    DataGridViewColumnHeaderCell header = ColumnOf(problem.Header).HeaderCell;
                    if (string.IsNullOrEmpty(header.ErrorText)) header.ErrorText = problem.Message;
                }
                else
                {
                    _tableProblems.Add(problem);
                }
            }

            Recompute();
            FitColumns();
        }

        /// <summary>
        /// Adds a row the window made, such as one pasted below the last row, after the rows shown. It is the window's
        /// until Excel holds it: the caller marks it with <see cref="SetRowPending"/> once it sends it.
        /// </summary>
        public TableEditorRow AddNewRow(IReadOnlyDictionary<string, CellValue> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (_loading) throw new InvalidOperationException("The table is still being read.");
            var held = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                ColumnSpec spec = _schema.FindColumn(value.Key) ?? throw new ArgumentException("The table has no column '" + value.Key + "'.", nameof(values));
                held[spec.Header] = value.Value;
            }
            var row = new TableEditorRow(string.Empty, 0, held);
            AddRow(row);
            Recompute();
            return row;
        }

        /// <summary>The row the read gave this key, or <c>null</c>.</summary>
        public TableEditorRow FindRow(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            return _rows.FirstOrDefault(r => !r.IsNew && TableReading.KeyComparer.Equals(r.Key, key));
        }

        /// <summary>Marks a cell as waiting for Excel, or clears the mark.</summary>
        public void SetPending(TableEditorRow row, string header, bool pending)
        {
            DataGridViewCell cell = CellOf(row, header);
            if (pending) _pending.Add(cell);
            else _pending.Remove(cell);
            InvalidateCell(cell);
        }

        /// <summary>Marks what a row waits for Excel to do.</summary>
        public void SetRowPending(TableEditorRow row, RowPending pending)
        {
            DataGridViewRow gridRow = GridRowOf(row);
            row.Pending = pending;
            InvalidateRow(gridRow.Index);
        }

        /// <summary>
        /// Shows a finding on a cell, or on its row when <paramref name="header"/> is <c>null</c>, on Windows' error glyph
        /// with the message as its text: errors and warnings alike (#147). A cell or row keeps its first finding.
        /// </summary>
        public void SetFinding(TableEditorRow row, string header, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A finding needs its message.", nameof(message));
            if (header == null)
            {
                DataGridViewRow gridRow = GridRowOf(row);
                if (string.IsNullOrEmpty(gridRow.ErrorText)) gridRow.ErrorText = message;
                return;
            }

            DataGridViewCell cell = CellOf(row, header);
            if (_findings.ContainsKey(cell)) return;
            _findings.Add(cell, message);
            cell.ErrorText = message;
            RoomForGlyph(cell.OwningColumn);
        }

        /// <summary>Clears every finding of the rows, the cells and the headers.</summary>
        public void ClearFindings()
        {
            foreach (DataGridViewRow gridRow in Rows) gridRow.ErrorText = string.Empty;
            foreach (DataGridViewCell cell in _findings.Keys) cell.ErrorText = string.Empty;
            foreach (DataGridViewColumn column in Columns) column.HeaderCell.ErrorText = string.Empty;
            _findings.Clear();
        }

        /// <summary>
        /// Shows a cell whose write Excel refused because the cell no longer held what the window saw: Excel's value is
        /// shown again in it, and the message on the error glyph.
        /// </summary>
        public void ShowConflict(TableEditorRow row, string header, CellValue excelValue, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A conflict needs its message.", nameof(message));
            DataGridViewCell cell = CellOf(row, header);
            row.Set(header, excelValue);
            cell.Value = excelValue;
            _pending.Remove(cell);
            _findings[cell] = message;
            cell.ErrorText = message;
            Recompute();
            RoomForGlyph(cell.OwningColumn);
        }

        /// <summary>
        /// Pastes a block of tab-separated lines at the current cell, as Excel's clipboard gives it. A block that reaches a
        /// derived column or the delete column is refused whole, as is one with a value stage 1 refuses; otherwise every
        /// value is applied and raises <see cref="CellEdited"/>. Returns whether it was applied.
        /// </summary>
        public bool PasteText(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (CurrentCell == null || _loading) return false;

            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            int count = lines.Length > 1 && lines[lines.Length - 1].Length == 0 ? lines.Length - 1 : lines.Length;
            List<string[]> block = lines.Take(count).Select(l => l.Split('\t')).ToList();
            int width = block.Max(l => l.Length);

            List<DataGridViewColumn> visible = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
            int first = visible.IndexOf(Columns[CurrentCell.ColumnIndex]);
            List<DataGridViewColumn> targets = visible.Skip(first).Take(width).ToList();
            var rows = new List<DataGridViewRow>();
            for (int i = CurrentCell.RowIndex; i < Rows.Count && rows.Count < block.Count; i++)
            {
                if (!Rows[i].IsNewRow) rows.Add(Rows[i]);
            }

            List<DataGridViewColumn> closed = targets.Where(c => c.Name == DeleteColumnName || _derived.ContainsKey(c.Name)).ToList();
            if (targets.Count < width || rows.Count < block.Count || closed.Count > 0)
            {
                foreach (DataGridViewColumn column in closed.Where(c => _derived.ContainsKey(c.Name)))
                {
                    string words = _derived[column.Name].Tip?.Text;
                    if (words == null) continue;
                    foreach (DataGridViewRow gridRow in rows) gridRow.Cells[column.Index].ErrorText = words;
                    RoomForGlyph(column);
                }
                PasteRefused?.Invoke(this, new PasteRefusedEventArgs(closed.Select(c => c.Name).ToList().AsReadOnly()));
                return false;
            }

            var edits = new List<CellEditedEventArgs>();
            for (int r = 0; r < block.Count; r++)
            {
                var row = (TableEditorRow)rows[r].Tag;
                for (int c = 0; c < block[r].Length; c++)
                {
                    string header = _schema.FindColumn(targets[c].Name).Header;
                    CellValue value = Typed(block[r][c]);
                    TableProblem refused = TableReading.CheckCell(_schema, header, value, row.Key, row.SheetRow);
                    if (refused != null)
                    {
                        rows[r].Cells[targets[c].Index].ErrorText = refused.Message;
                        return false;
                    }
                    edits.Add(new CellEditedEventArgs(row, header, row[header], value));
                }
            }

            foreach (CellEditedEventArgs edit in edits)
            {
                edit.Row.Set(edit.Header, edit.After);
                CellOf(edit.Row, edit.Header).Value = edit.After;
            }
            Recompute();
            foreach (CellEditedEventArgs edit in edits) CellEdited?.Invoke(this, edit);
            return true;
        }

        /// <summary>The value a typed text stands for, as Excel's General takes it: a number, TRUE or FALSE, or the text.</summary>
        public CellValue Typed(string text)
        {
            if (text == null || text.Trim().Length == 0) return CellValue.Empty;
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

        /// <inheritdoc />
        protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
        {
            base.OnCellFormatting(e);
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || Rows[e.RowIndex].IsNewRow) return;
            DataGridViewColumn column = Columns[e.ColumnIndex];
            var row = Rows[e.RowIndex].Tag as TableEditorRow;
            if (row == null) return;

            if (row.Pending == RowPending.Added) e.CellStyle.BackColor = _colours.AddedRowBack;
            else if (row.Pending == RowPending.Deleted) e.CellStyle.BackColor = _colours.DeletedRowBack;
            if (column.Name == DeleteColumnName) return;
            bool marked = RowMark == RowMark.TintAndText && row.Pending != RowPending.None;
            if (marked) e.CellStyle.ForeColor = row.Pending == RowPending.Added ? _colours.AddedRowFore : _colours.DeletedRowFore;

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
            bool struck = marked && row.Pending == RowPending.Deleted;
            if (italic || struck) e.CellStyle.Font = italic && struck ? ItalicStruck() : italic ? Italic() : Struck();

            if (_pending.Contains(Rows[e.RowIndex].Cells[e.ColumnIndex]))
            {
                e.CellStyle.BackColor = _colours.PendingCellBack;
                e.CellStyle.ForeColor = _colours.PendingCellFore;
            }
        }

        /// <inheritdoc />
        protected override void OnCellParsing(DataGridViewCellParsingEventArgs e)
        {
            base.OnCellParsing(e);
            if (e.ColumnIndex < 0 || Columns[e.ColumnIndex].Name == DeleteColumnName) return;
            e.Value = Typed(e.Value as string);
            e.ParsingApplied = true;
        }

        /// <inheritdoc />
        protected override void OnCellBeginEdit(DataGridViewCellCancelEventArgs e)
        {
            base.OnCellBeginEdit(e);
            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            _editBefore = cell.Value is CellValue ? (CellValue)cell.Value : CellValue.Empty;
        }

        /// <inheritdoc />
        protected override void OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs e)
        {
            base.OnEditingControlShowing(e);
            // A blank cell with a fallback shows its italic value; the editor opens empty, so typing replaces it and a
            // press of Enter keeps the blank.
            if (_editBefore.IsBlank) e.Control.Text = string.Empty;
            e.Control.Font = Font;
        }

        /// <summary>Stage 1: a value the platform's rules refuse keeps the editor open, with the message on the glyph.</summary>
        protected override void OnCellValidating(DataGridViewCellValidatingEventArgs e)
        {
            base.OnCellValidating(e);
            if (!IsCurrentCellInEditMode || e.RowIndex < 0 || Rows[e.RowIndex].IsNewRow) return;
            ColumnSpec spec = _schema.FindColumn(Columns[e.ColumnIndex].Name);
            if (spec == null) return;

            var row = (TableEditorRow)Rows[e.RowIndex].Tag;
            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            TableProblem refused = TableReading.CheckCell(_schema, spec.Header, Typed(e.FormattedValue as string), row.Key, row.SheetRow);
            DataGridViewRow gridRow = Rows[e.RowIndex];
            if (refused != null)
            {
                // Windows' editor covers the cell's own glyph while it is open, so the row's glyph carries the message too.
                if (_rowTextBeforeRefusal == null) _rowTextBeforeRefusal = gridRow.ErrorText ?? string.Empty;
                cell.ErrorText = refused.Message;
                gridRow.ErrorText = refused.Message;
                RoomForGlyph(cell.OwningColumn);
                e.Cancel = true;
                return;
            }

            string finding;
            cell.ErrorText = _findings.TryGetValue(cell, out finding) ? finding : string.Empty;
            if (_rowTextBeforeRefusal != null)
            {
                gridRow.ErrorText = _rowTextBeforeRefusal;
                _rowTextBeforeRefusal = null;
            }
        }

        /// <inheritdoc />
        protected override void OnCellEndEdit(DataGridViewCellEventArgs e)
        {
            base.OnCellEndEdit(e);
            if (e.RowIndex < 0 || Rows[e.RowIndex].IsNewRow) return;
            ColumnSpec spec = _schema.FindColumn(Columns[e.ColumnIndex].Name);
            var row = Rows[e.RowIndex].Tag as TableEditorRow;
            if (spec == null || row == null) return;

            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            CellValue after = cell.Value is CellValue ? (CellValue)cell.Value : CellValue.Empty;
            if (after == _editBefore) return;

            // EndEdit commits without validating, as when the window closes the editor itself: a value stage 1 refuses never
            // leaves the cell, which takes its value back and shows why.
            TableProblem refused = TableReading.CheckCell(_schema, spec.Header, after, row.Key, row.SheetRow);
            if (refused != null)
            {
                cell.Value = _editBefore;
                cell.ErrorText = refused.Message;
                return;
            }
            row.Set(spec.Header, after);
            Recompute();
            CellEdited?.Invoke(this, new CellEditedEventArgs(row, spec.Header, _editBefore, after));
        }

        /// <inheritdoc />
        protected override void OnUserAddedRow(DataGridViewRowEventArgs e)
        {
            base.OnUserAddedRow(e);
            // The row Windows turned from the new-row line into a row: it is the window's until Excel holds it.
            DataGridViewRow added = Rows[e.Row.Index - 1];
            var row = new TableEditorRow(string.Empty, 0, new Dictionary<string, CellValue>(TableHeaders.Comparer));
            added.Tag = row;
            _rows.Add(row);
        }

        /// <inheritdoc />
        protected override void OnCellContentClick(DataGridViewCellEventArgs e)
        {
            base.OnCellContentClick(e);
            if (e.RowIndex < 0 || Columns[e.ColumnIndex].Name != DeleteColumnName || Rows[e.RowIndex].IsNewRow) return;
            var row = Rows[e.RowIndex].Tag as TableEditorRow;
            if (row == null || !CanDelete) return;
            DeleteRequested?.Invoke(this, new RowDeleteEventArgs(row));
        }

        /// <inheritdoc />
        protected override void OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs e)
        {
            base.OnCellToolTipTextNeeded(e);
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && Columns[e.ColumnIndex].Name == DeleteColumnName && !CanDelete)
                e.ToolTipText = _oneRowRule ?? string.Empty;
        }

        /// <inheritdoc />
        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            base.OnCellPainting(e);
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            DataGridViewRow gridRow = Rows[e.RowIndex];

            if (Columns[e.ColumnIndex].Name == DeleteColumnName)
            {
                if (DeleteLook == DeleteLook.Flat) PaintFlatDelete(e, gridRow);
                else if (gridRow.IsNewRow || !CanDelete) PaintNativeDeleteOff(e, gridRow);
                return;
            }

            var row = gridRow.Tag as TableEditorRow;
            if (RowMark == RowMark.TintAndText && row != null && row.Pending != RowPending.None && e.ColumnIndex == FirstDataColumn())
            {
                // Supabase's grid gives the row's first cell «a stronger left border» (grid.css@86c813ec:66-69, 87-90).
                e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
                using (var edge = new SolidBrush(row.Pending == RowPending.Added ? _colours.AddedRowEdge : _colours.DeletedRowEdge))
                {
                    e.Graphics.FillRectangle(edge, e.CellBounds.X, e.CellBounds.Y, Scaled(RowEdgeWidth), e.CellBounds.Height - 1);
                }
                e.Handled = true;
            }
        }

        /// <summary>
        /// The delete button's state on a row: pressed, under the pointer, turned off or normal. The editor tracks the pointer
        /// itself; a gallery may show a state without one.
        /// </summary>
        /// <param name="rowIndex">The row's index in the grid.</param>
        protected virtual PushButtonState DeleteState(int rowIndex)
        {
            if (Rows[rowIndex].IsNewRow || !CanDelete) return PushButtonState.Disabled;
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
            if (_colours.Dark) AskForDarkNativeParts();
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
            if (IsHandleCreated) FitColumns();
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _italic?.Dispose();
                _struck?.Dispose();
                _italicStruck?.Dispose();
            }
            base.Dispose(disposing);
        }

        private bool CanDelete => _schema.KeyHeaders.Count > 0;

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

        /// <summary>Windows' button cell, drawn off: the new-row line has nothing to delete, and a table of one row keeps its row.</summary>
        private void PaintNativeDeleteOff(DataGridViewCellPaintingEventArgs e, DataGridViewRow gridRow)
        {
            e.PaintBackground(e.ClipBounds, false);
            if (!gridRow.IsNewRow)
            {
                Rectangle button = Rectangle.Inflate(e.CellBounds, -Scaled(2), -Scaled(2));
                button.Height -= 1;
                ButtonRenderer.DrawButton(e.Graphics, button, DeleteText, Font, false, PushButtonState.Disabled);
            }
            e.Handled = true;
        }

        /// <summary>A flat × on the row's background; under the pointer or pressed, a rounded block in the theme's colours.</summary>
        private void PaintFlatDelete(DataGridViewCellPaintingEventArgs e, DataGridViewRow gridRow)
        {
            e.PaintBackground(e.ClipBounds, false);
            e.Handled = true;
            if (gridRow.IsNewRow) return;

            PushButtonState state = DeleteState(e.RowIndex);
            Rectangle block = Rectangle.Inflate(e.CellBounds, -Scaled(4), -Scaled(4));
            block.Height -= 1;
            if (state == PushButtonState.Hot || state == PushButtonState.Pressed)
            {
                using (var fill = new SolidBrush(state == PushButtonState.Pressed ? _colours.DeletePressed : _colours.DeleteHover))
                using (GraphicsPath path = Rounded(block, Scaled(4)))
                {
                    SmoothingMode before = e.Graphics.SmoothingMode;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.SmoothingMode = before;
                }
            }
            Color mark = state == PushButtonState.Disabled ? _colours.DeleteOff : _colours.DeleteFore;
            TextRenderer.DrawText(e.Graphics, DeleteText, Font, e.CellBounds, mark,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        /// <summary>
        /// Asks Windows for the dark look of its own parts of the grid: the grid's scrollbars, its corner and its editor
        /// (<c>SetWindowTheme(hwnd, "DarkMode_Explorer", null)</c>, the theme Explorer's dark mode uses).
        /// </summary>
        private void AskForDarkNativeParts()
        {
            SetWindowTheme(Handle, "DarkMode_Explorer", null);
            foreach (Control child in Controls)
            {
                if (child is ScrollBar) SetWindowTheme(child.Handle, "DarkMode_Explorer", null);
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        private void ApplyColours()
        {
            BackgroundColor = _colours.Background;
            GridColor = _colours.GridLine;
            DefaultCellStyle.BackColor = _colours.Background;
            DefaultCellStyle.ForeColor = _colours.Foreground;
            DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            RowsDefaultCellStyle.BackColor = _colours.Background;

            // Light themes leave the headers to Windows; a theme that colours them draws them flat in its colours.
            EnableHeadersVisualStyles = !_colours.HeaderBack.HasValue;
            if (_colours.HeaderBack.HasValue)
            {
                foreach (DataGridViewCellStyle style in new[] { ColumnHeadersDefaultCellStyle, RowHeadersDefaultCellStyle })
                {
                    style.BackColor = _colours.HeaderBack.Value;
                    style.ForeColor = _colours.HeaderFore.Value;
                    style.SelectionBackColor = _colours.HeaderBack.Value;
                    style.SelectionForeColor = _colours.HeaderFore.Value;
                }
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
                RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            }
        }

        private void ApplySizes()
        {
            RowTemplate.Height = Scaled(RowHeight);
            foreach (DataGridViewRow row in Rows) row.Height = RowTemplate.Height;
            RowHeadersWidth = Scaled(GlyphColumnWidth);
            DataGridViewColumn delete = Columns[DeleteColumnName];
            if (delete != null) delete.Width = Scaled(GlyphColumnWidth);
        }

        private DataGridViewTextBoxColumn DataColumn(string header)
        {
            return new DataGridViewTextBoxColumn
            {
                Name = header,
                HeaderText = header,
                ValueType = typeof(object),
                SortMode = DataGridViewColumnSortMode.NotSortable,
                MinimumWidth = 40,
            };
        }

        private DataGridViewButtonColumn DeleteColumn()
        {
            return new DataGridViewButtonColumn
            {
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

        private DataGridViewRow GridRowOf(TableEditorRow row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            foreach (DataGridViewRow gridRow in Rows)
            {
                if (ReferenceEquals(gridRow.Tag, row)) return gridRow;
            }
            throw new ArgumentException("The row is not one the editor shows.", nameof(row));
        }

        private DataGridViewCell CellOf(TableEditorRow row, string header)
        {
            DataGridViewColumn column = ColumnOf(header) ?? throw new ArgumentException("The editor has no column '" + header + "'.", nameof(header));
            return GridRowOf(row).Cells[column.Index];
        }

        private void AddRow(TableEditorRow row)
        {
            _rows.Add(row);
            int index = Rows.Add();
            DataGridViewRow gridRow = Rows[index];
            gridRow.Tag = row;
            foreach (ColumnSpec spec in _schema.Columns) gridRow.Cells[spec.Header].Value = row[spec.Header];
        }

        private void ClearRows()
        {
            Rows.Clear();
            _rows.Clear();
            _pending.Clear();
            _findings.Clear();
            _tableProblems.Clear();
            _rowTextBeforeRefusal = null;
            foreach (DataGridViewColumn column in Columns) column.HeaderCell.ErrorText = string.Empty;
        }

        private void EndEditing()
        {
            if (IsCurrentCellInEditMode) CancelEdit();
            if (IsCurrentCellInEditMode) EndEdit();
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
                for (int i = 0; i < rows.Count; i++) GridRowOf(rows[i]).Cells[derived.Header].Value = values[i];
            }
        }

        /// <summary>
        /// Widens a column so Windows' error glyph, drawn at a cell's trailing side, does not cover the end of its value.
        /// </summary>
        private void RoomForGlyph(DataGridViewColumn column)
        {
            int wanted = column.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, true) + Scaled(GlyphRoom);
            if (column.Width < wanted) column.Width = wanted;
        }

        /// <summary>Each column as wide as its header and its widest value; the delete column stays narrow.</summary>
        private void FitColumns()
        {
            foreach (DataGridViewColumn column in Columns)
            {
                if (column.Name == DeleteColumnName) continue;
                AutoResizeColumn(column.Index, _rows.Count == 0 ? DataGridViewAutoSizeColumnMode.ColumnHeader : DataGridViewAutoSizeColumnMode.AllCells);
                if (Rows.Cast<DataGridViewRow>().Any(r => !string.IsNullOrEmpty(r.Cells[column.Index].ErrorText))) RoomForGlyph(column);
            }
        }

        /// <summary>
        /// The skeleton (W-S5, #181; for the grid, #147 issuecomment-7748702806): one block in each column of each row that
        /// fits, under the headers, in Supabase's skeleton colour, rounded as its <c>rounded-md</c>.
        /// </summary>
        private void PaintSkeleton(Graphics graphics)
        {
            int top = ColumnHeadersVisible ? ColumnHeadersHeight : 0;
            int height = RowTemplate.Height;
            int inset = Scaled(8);
            int bar = Scaled(10);
            int radius = Scaled(4);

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
