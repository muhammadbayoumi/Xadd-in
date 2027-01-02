using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.window.pages;

namespace mbi.platform.window
{
    /// <summary>
    /// The input part of the editor, W-S7's second (#147 -7838374561): typing in a cell, checked by the platform's stage 1
    /// (<see cref="TableReading.CheckCell"/>) before it leaves the cell; paste, one batch, its lines past the last row
    /// inserted (#147 stage 3 row 28); clearing cells with Delete or Ctrl+0; the row menu; rows the window adds
    /// (<see cref="InsertRow"/>); and the focus rules (#147 item 19). The editor never writes to Excel: a committed value
    /// raises <see cref="CellEdited"/>, a paste or a cleared selection <see cref="EditsCommitted"/>, a delete
    /// <see cref="DeleteRequested"/>, and the window sends them on. What Excel answers is the answers part.
    /// </summary>
    public partial class TableEditor
    {
        /// <summary>
        /// The room Windows' error glyph takes at a cell's trailing side, in logical pixels: its 12-px icon and the margins
        /// DataGridView leaves around it. While a cell of a column shows a glyph, the whole column keeps this much padding,
        /// so the glyph covers no digit and every value of the column ends at the same x (#147 S2, S8).
        /// </summary>
        private const int GlyphRoom = 20;

        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private readonly ToolStripMenuItem _menuDelete = new ToolStripMenuItem();
        private readonly ToolStripMenuItem _menuShow = new ToolStripMenuItem();
        private readonly ToolStripMenuItem _menuPin = new ToolStripMenuItem();
        private TableEditorRow _menuRow;
        private CellValue _editBefore;
        private bool _leaving;
        private bool _rebinding;
        private DataGridViewCell _refusal;
        private string _refusalText;

        /// <summary>
        /// Raised when the user commits a value in one cell that passed stage 1, or clears one cell. It is raised inside
        /// Windows' move to the next cell: a handler that reads the table again must not call <see cref="Bind"/> before it
        /// returns, or the current cell goes back to the edited one and the user's Enter or Tab is lost (#979). The window
        /// sends the edit and binds the read that follows from its own turn of the message loop.
        /// </summary>
        public event EventHandler<CellEditedEventArgs> CellEdited;

        /// <summary>Raised once for a gesture that changed several cells or added rows: a paste, or Delete over a selection.</summary>
        public event EventHandler<EditsCommittedEventArgs> EditsCommitted;

        /// <summary>Raised when the user asks, from the row menu, to see a row in the sheet.</summary>
        public event EventHandler<RowEventArgs> ShowInSheetRequested;

        /// <summary>Raised when a paste is refused whole; it names the first cell that refused it.</summary>
        public event EventHandler<PasteRefusedEventArgs> PasteRefused;

        /// <summary>The row menu: Windows' context menu in the pack's popover colours.</summary>
        public ContextMenuStrip RowMenu => _menu;

        private void SetUpInput()
        {
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            // No image margin: the items carry no icon, and the window's own menu sets none either (PageArea, #932 gate).
            _menu.ShowImageMargin = false;
            _menuDelete.Click += (s, e) => { if (_menuRow != null) RequestDelete(new[] { _menuRow }); };
            _menuShow.Click += (s, e) => { if (_menuRow != null) ShowInSheetRequested?.Invoke(this, new RowEventArgs(_menuRow)); };
            _menu.Items.Add(_menuDelete);
            _menu.Items.Add(_menuShow);
            if (Keyed)
            {
                _menuPin.Click += (s, e) => ToggleKeyPin();
                _menu.Items.Add(_menuPin);
            }
        }

        /// <summary>The row menu in the pack's popover colours, or, under a contrast theme, Windows' own menu.</summary>
        private void ApplyMenuColours()
        {
            _menu.Renderer = HighContrast ? (ToolStripRenderer)new ToolStripSystemRenderer() : new TableMenuRenderer(_colours);
            _menu.BackColor = _colours.MenuBack;
            _menu.ForeColor = _colours.MenuFore;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Rows the window adds, paste and typing

        /// <summary>
        /// Adds a row the window made, for the page's own button ("Add pile", #147 stage 3), at <paramref name="position"/>
        /// in the grid or after the last row; the current cell moves to its first cell. It is the window's until Excel holds
        /// it: its key is "" and its sheet row 0 (<see cref="TableEditorRow.IsNew"/>).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
        /// <exception cref="ArgumentException">A value names no column of the table.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is not a place in the grid.</exception>
        /// <exception cref="InvalidOperationException">The table is still being read, or cannot be changed now (<see cref="SetReadOnly"/>).</exception>
        public TableEditorRow InsertRow(IReadOnlyDictionary<string, CellValue> values, int position = -1)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (_loading) throw new InvalidOperationException("The table is still being read.");
            if (_readOnlyReason != null) throw new InvalidOperationException("The table cannot be changed now.");
            if (position < -1 || position > _rows.Count) throw new ArgumentOutOfRangeException(nameof(position));
            TableEditorRow row = NewRow(values);
            EndEditing();
            AddRow(row, position);
            Recompute();
            ApplyTips();
            DataGridViewColumn first = Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            if (first != null) CurrentCell = _gridRowOf[row].Cells[first.Index];
            return row;
        }

        /// <summary>
        /// The last row shown that holds a value, one the window added and Excel does not hold yet included; null for none.
        /// The «*» row is blank, so it is never the last.
        /// </summary>
        internal TableEditorRow LastRowWithValues() => _rows.LastOrDefault(row => row.Values.Values.Any(value => !value.IsBlank));

        /// <summary>
        /// Writes into a row the window added the values a page gives it (<see cref="TableEdits.Attach"/>): into the row and its
        /// cells, raising no <see cref="CellEdited"/> and no <see cref="EditsCommitted"/>, as the values go to Excel with the
        /// row's own insert. The row then holds what was sent, so nothing more is set on it once the insert is written.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> or <paramref name="values"/> is null.</exception>
        /// <exception cref="ArgumentException">A value names no column of the table.</exception>
        internal void FillRow(TableEditorRow row, IReadOnlyDictionary<string, CellValue> values)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            if (values == null) throw new ArgumentNullException(nameof(values));
            // Every column is found before any value is written: a value that names none leaves the row as it was.
            var writes = new List<KeyValuePair<int, CellValue>>();
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                ColumnSpec spec = _schema.FindColumn(value.Key) ?? throw new ArgumentException("The table has no column '" + value.Key + "'.", nameof(values));
                writes.Add(new KeyValuePair<int, CellValue>(Columns[spec.Header].Index, value.Value));
            }
            // What the page filled belongs to the choice of now, also where the row is refused and stands on.
            if (row.DraftChoice == null) row.DraftChoice = DraftChoice;
            DataGridViewRow gridRow = GridRowOf(row);
            foreach (KeyValuePair<int, CellValue> write in writes)
            {
                row.Set(Columns[write.Key].Name, write.Value);
                gridRow.Cells[write.Key].Value = write.Value;
            }
            // The row's derived cells and its tooltips, the ×'s key included, follow its values as they do after a typed one.
            Recompute();
            RowChanged(gridRow);
        }

        /// <summary>
        /// Pastes tab-separated lines over the selection or at the current cell as one batch (#147
        /// stage 3 row 28). Lines past the last row become rows inserted at the end. A block that reaches a derived column or
        /// one the page fills (<see cref="SetFilled"/>), runs past the last column, reaches a row waiting to be deleted
        /// (#147 N10), or holds a value stage 1 refuses, or a paste into a table that cannot be changed now
        /// (<see cref="SetReadOnly"/>), is refused whole: nothing is applied,
        /// the first cell that refused it shows why on its glyph, and <see cref="PasteRefused"/> names it. Otherwise
        /// <see cref="EditsCommitted"/> is raised once, with the cells it changed; a block that changes nothing raises
        /// nothing. Returns whether it was applied.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
        public bool PasteText(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            return Paste(TablePaste.ClipboardBlock(text), null, WholeRowColumns(text));
        }

        // Windows copies the visible rectangle, leaving holes where a cell was not selected.
        private DataObject WithExactCells(DataObject copy)
        {
            if (copy == null || SelectedCells.Count == 0) return copy;
            var selected = SelectedCells.Cast<DataGridViewCell>().Where(c => c.Visible).ToList();
            if (selected.Count == 0) return copy;
            int top = selected.Min(c => c.RowIndex), bottom = selected.Max(c => c.RowIndex);
            int left = selected.Min(c => c.OwningColumn.DisplayIndex), right = selected.Max(c => c.OwningColumn.DisplayIndex);
            var rows = Rows.Cast<DataGridViewRow>().Where(r => r.Index >= top && r.Index <= bottom && r.Visible).ToList();
            var columns = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.DisplayIndex >= left && c.DisplayIndex <= right)
                .OrderBy(c => c.DisplayIndex).ToList();
            return WithExactNumbers(copy, (r, c) =>
            {
                if (r >= rows.Count || c >= columns.Count || !rows[r].Cells[columns[c].Index].Selected) return CellValue.Empty;
                return CopyValue(TableRowAt(rows[r].Index), columns[c].Name);
            });
        }

        private CellValue CopyValue(TableEditorRow row, string header)
        {
            if (row == null || header == DeleteColumnName) return CellValue.Empty;
            CellValue value = row[header];
            _cells.KindOf(header, row, row == NewRowLine, ref value, out _);
            return value;
        }

        private DataObject WithExactNumbers(DataObject copy, Func<int, int, CellValue> valueAt)
        {
            string text = copy.GetText();
            if (string.IsNullOrEmpty(text)) return copy;
            try
            {
                string xml = ExactNumbers.Write(TablePaste.ClipboardBlock(text), NumberFormat, valueAt);
                if (xml != null) copy.SetData(ExcelClipboard.ExactNumbersFormat, false,
                    new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml)));
            }
            catch (ArgumentException) { /* A character XML cannot hold leaves the original text available. */ }
            return copy;
        }

        internal NumberFormatInfo PasteNumbers { get; set; }

        // What a paste reads, which a test sets so that the user's clipboard is left alone.
        internal Func<string> ReadCopiedText { get; set; } = ExcelClipboard.ReadText;
        internal Func<string> ReadCopiedNumbers { get; set; } = ExcelClipboard.ReadStream;

        // Translate a pasted number into the open box's signs. Further typing and validation keep their original format.
        internal string OpenCellPaste(string text, string header)
        {
            if (PasteNumbers == null || header == null || !_cells.HoldsNumbers(header)) return text;
            if (TypedNumber.TryRead(text, PasteNumbers, out double number)) return number.ToString("R", NumberFormat);
            // Never let a number refused by the new signs become a different number under the old ones.
            return TypedNumber.TryRead(text, NumberFormat, out _) ? null : text;
        }

        // Why OpenCellPaste refused a text: the words a closed cell gives for it.
        internal string OpenCellRefusal(string text, string header) =>
            TableReading.CheckCell(_schema, header, CellValue.FromText(text.Trim()), string.Empty, 0).Message;

        private bool PasteIntoBox(CopiedText copied)
        {
            string header = CurrentCell.OwningColumn.Name;
            if (!_cells.HoldsNumbers(header)) return false;
            List<string[]> block = ClipboardBlock(copied.Text);
            // As in Settings' rows: the first row whole, so no cell copied is dropped unseen.
            string shown = TableRecord.Pasted(copied.Text, false), text = shown;
            NumberFormatInfo source = copied.Exact?.SourceFormat(NumberFormat);
            if (block[0].Length == 1 && source != null && copied.Exact.Matches(block) && copied.Exact.Count > 0 &&
                copied.Exact[0].Row == 0 && copied.Exact[0].Column == 0 &&
                TablePaste.Agrees(copied.Exact[0].Value.Number, text, source))
                text = copied.Exact[0].Value.Number.ToString("R", NumberFormat);
            else text = OpenCellPaste(text, header);
            if (text == null)
                return RefusePaste(CurrentCell, header, TableRowAt(CurrentCell.RowIndex), 1, OpenCellRefusal(shown, header));
            ClearRefusal();
            if (EditingControl is TextBox box) box.Paste(text);
            else if (EditingControl is TableChoiceBox choice) choice.SelectedText = text;
            else return false;
            return true;
        }

        // The edit box handles Ctrl+V and its own menu before the grid sees them. Follow its native
        // window, including the editable field inside a list, while Windows reuses the control.
        private sealed class NumberPaste : NativeWindow
        {
            private readonly TableEditor _editor;

            internal NumberPaste(TableEditor editor, Control box)
            {
                _editor = editor;
                box.HandleCreated += (s, e) => Attach(box);
                box.HandleDestroyed += (s, e) => ReleaseHandle();
                if (box.IsHandleCreated) Attach(box);
            }

            private void Attach(Control box)
            {
                IntPtr handle = box is TableChoiceBox choice ? choice.ComboWindow(true) : box.Handle;
                if (handle != IntPtr.Zero) AssignHandle(handle);
            }

            protected override void WndProc(ref Message m)
            {
                const int WmPaste = 0x0302, WmKeyDown = 0x0100;
                bool shiftInsert = m.Msg == WmKeyDown && (Keys)(int)(long)m.WParam == Keys.Insert && ModifierKeys == Keys.Shift;
                if ((m.Msg == WmPaste || shiftInsert) && _editor.IsCurrentCellInEditMode &&
                    _editor.CurrentCell != null && _editor._cells.HoldsNumbers(_editor.CurrentCell.OwningColumn.Name))
                {
                    _editor.PasteFromClipboard(_editor.ReadCopiedText, _editor.ReadCopiedNumbers);
                    return;
                }
                base.WndProc(ref m);
            }
        }

        private readonly HashSet<Control> _pasteBoxes = new HashSet<Control>();

        // The columns that a text of whole rows was copied with in this table, or null for any other text.
        private string[] WholeRowColumns(string text) => _wholeRows.Table == _schema.TableId && _wholeRows.Text == text ? _wholeRows.Columns : null;

        private bool Paste(List<string[]> block, ExactNumbers exact, string[] whole = null)
        {
            if (CurrentCell == null || _loading || IsCurrentCellInEditMode) return false;
            bool fill = block == null;
            if (!fill) SetPasteWarning(null);
            ClearRefusal();
            if (_readOnlyReason != null)
            {
                DataGridViewCell at = CurrentCell;
                return RefusePaste(at, Columns[at.ColumnIndex].Name, TableRowAt(at.RowIndex), 1, _readOnlyReason);
            }

            var visible = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.Name != DeleteColumnName)
                .OrderBy(c => c.DisplayIndex).Select(c => c.Name).ToList();
            var selection = SelectedCells.Cast<DataGridViewCell>()
                .Where(c => c.OwningColumn.Visible && c.OwningColumn.Name != DeleteColumnName).ToList();
            TableEditorRow star = NewRowLine;
            // A selection ending on the star still has a source row. Removing the star must not
            // turn it into a request to overwrite that source with the row above.
            bool includesStar = star != null && selection.Any(c => TableRowAt(c.RowIndex) == star);
            if (includesStar && (fill || selection.Any(c => TableRowAt(c.RowIndex) != star)))
                selection.RemoveAll(c => TableRowAt(c.RowIndex) == star);
            if (selection.Count == 0) return false;

            var indices = selection.Select(c => c.RowIndex).Distinct().OrderBy(r => r).ToList();
            var headers = visible.Intersect(selection.Select(c => c.OwningColumn.Name)).ToList();
            int top = indices[0], left = visible.IndexOf(headers[0]);
            int height = indices.Count, width = headers.Count;
            bool rectangle = selection.Count == height * width && indices.Last() == top + height - 1
                && visible.IndexOf(headers.Last()) == left + width - 1;
            // Only single values and Fill down follow a disjoint selection. Larger blocks start at the cursor.
            bool apart = !rectangle && (fill || (block.Count == 1 && block[0].Length == 1));
            if (!rectangle && !apart)
            {
                top = CurrentCell.RowIndex;
                left = visible.IndexOf(CurrentCell.OwningColumn.Name);
                if (left < 0) return false;
                height = width = 1;
            }

            TableEditorRow source = null;
            if (fill)
            {
                if (height == 1 && (top == 0 || includesStar)) return false;
                source = TableRowAt(height == 1 ? top - 1 : top);
                if (height > 1)
                {
                    if (apart)
                    {
                        headers.RemoveAll(header => !Rows[top].Cells[header].Selected);
                        width = headers.Count;
                    }
                    indices.RemoveAt(0);
                    top = indices[0];
                    height--;
                }
            }

            var start = Rows[top].Cells[visible[left]];
            Func<TableEditorRow, string, bool> selected = null;
            if (apart) selected = (row, header) => GridRowOf(row ?? star).Cells[header].Selected;
            // The star is a place to insert, even when the copied line is entirely blank.
            var targets = apart ? indices.Select(TableRowAt) : _rows.Skip(top).Take(Math.Max(height, block?.Count ?? 0));
            var columns = apart ? headers : visible.Skip(left).ToList();
            int[] fields = null;
            if (whole != null && left == 0 && !apart)
            {
                columns = TablePaste.PasteColumns(whole, out fields);
                if (columns.Count == 0) return false;
                width = columns.Count;
            }
            var plan = TablePaste.Plan(_schema, _cells, columns,
                targets.Where(row => row != star).ToList(),
                height, width, block, exact, _words, source, selected, Keyed, fields);
            if (plan.Refusal != null)
            {
                var refused = plan.Refusal;
                var at = refused.Row == null ? start : GridRowOf(refused.Row).Cells[refused.Header];
                return RefusePaste(at, refused.Header, refused.Row, refused.Line, refused.Message);
            }

            var edits = plan.Edits;
            var insertedValues = plan.Inserted;
            foreach (CellEditedEventArgs edit in edits) SetValue(edit.Row, edit.Header, edit.After);
            var insertedRows = new List<TableEditorRow>();
            foreach (Dictionary<string, CellValue> values in insertedValues)
            {
                TableEditorRow row = NewRow(values);
                AddRow(row, star == null ? -1 : GridRowOf(star).Index);
                insertedRows.Add(row);
            }
            string warning = plan.Warning(_words);
            if (warning != null)
            {
                var first = apart ? selection.Where(c => c.RowIndex == top).OrderBy(c => c.OwningColumn.DisplayIndex).First() : start;
                SetPasteWarning(new TableMarks.PasteWarning(TableRowAt(top), first.OwningColumn.Name, warning, _words));
            }
            if (edits.Count == 0 && insertedValues.Count == 0) return true;
            Recompute();
            ApplyTips();
            EditsCommitted?.Invoke(this, new EditsCommittedEventArgs(fill ? "Fill down" : "Paste", edits.AsReadOnly(), insertedRows.AsReadOnly()));
            return true;
        }

        /// <summary>
        /// The value a typed text stands for. In a text column it stays text, as typed (#147 item 28: a mark such as "12"
        /// keeps its kind); elsewhere as Excel's General takes it, with Excel's separators (<see cref="NumberFormat"/>,
        /// <see cref="TypedNumber"/>): a number, TRUE or FALSE, or the text. Blank text is an empty cell.
        /// </summary>
        public CellValue Typed(string text, ColumnSpec spec = null) => _cells.Typed(text, spec);

        internal static List<string[]> ClipboardBlock(string text) => TablePaste.ClipboardBlock(text);

        /// <summary>
        /// Ctrl+V: pastes the clipboard's text. Another program may hold the clipboard: Windows then refuses it, and the
        /// paste is refused on the current cell with the words for it, never thrown on Excel's UI thread (Rule 6, #932 gate).
        /// <paramref name="read"/> gives the text, or null when the clipboard holds none.
        /// </summary>
        internal bool PasteFromClipboard(Func<string> read, Func<string> readSpreadsheet = null)
        {
            // The × is no place to paste: nothing is read, as PasteText does nothing there (#979).
            if (CurrentCell == null || _loading || Columns[CurrentCell.ColumnIndex].Name == DeleteColumnName) return false;
            CopiedText copied = ExcelClipboard.Read(read, readSpreadsheet);
            if (copied.Busy)
            {
                DataGridViewCell at = CurrentCell;
                string header = Columns[at.ColumnIndex].Name;
                return RefusePaste(at, header, TableRowAt(at.RowIndex), 1, _words.ClipboardBusy);
            }
            if (string.IsNullOrEmpty(copied.Text)) return false;
            return IsCurrentCellInEditMode ? PasteIntoBox(copied)
                : Paste(TablePaste.ClipboardBlock(copied.Text), copied.Exact, WholeRowColumns(copied.Text));
        }

        /// <summary>Opens the row menu on a row's header, as the Apps key does.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="rowIndex"/> is not a row of the grid.</exception>
        public void OpenRowMenu(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= Rows.Count) throw new ArgumentOutOfRangeException(nameof(rowIndex));
            Rectangle at = GetCellDisplayRectangle(-1, rowIndex, false);
            ShowRowMenu(rowIndex, new Point(at.Right, at.Top + at.Height / 2));
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Windows' events: editing

        /// <inheritdoc />
        protected override void OnCellParsing(DataGridViewCellParsingEventArgs e)
        {
            base.OnCellParsing(e);
            if (e.ColumnIndex < 0 || Columns[e.ColumnIndex].Name == DeleteColumnName) return;
            // A text equal to the one the cell opened with is the value it held, whole.
            e.Value = _cells.Typed(e.Value as string, Columns[e.ColumnIndex].Name, _editBefore);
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
            // It opens with the whole number, where the cell shows it rounded (#2097); and empty on a blank cell that shows its
            // fallback's italic value, so typing replaces it and Enter keeps the blank.
            if (e.Control is TextBox && CurrentCell != null)
            {
                string opening = _cells.OpeningText(Columns[CurrentCell.ColumnIndex].Name, _editBefore);
                if (e.Control.Text != opening) e.Control.Text = opening;
            }
            e.Control.Font = Font;
            e.Control.GotFocus -= OnBoxFocusChanged;
            e.Control.GotFocus += OnBoxFocusChanged;
            e.Control.LostFocus -= OnBoxFocusChanged;
            e.Control.LostFocus += OnBoxFocusChanged;
            if (e.Control is TableChoiceBox choice) TakeText(choice);
            if ((e.Control is TextBox || e.Control is TableChoiceBox) && _pasteBoxes.Add(e.Control))
            {
                new NumberPaste(this, e.Control);
                e.Control.Disposed += (s, args) => _pasteBoxes.Remove((Control)s);
            }
            // The editor lines its text up as the cell shows the value: on its column's side (ColumnSpec.Side), else a number
            // column's to the right (#147 O3). Windows reuses one editor for every cell and applies this style to it after this
            // event, so each cell sets it here.
            if (!(e.Control is TextBox) || CurrentCell == null) return;
            string column = Columns[CurrentCell.ColumnIndex].Name;
            e.CellStyle.Alignment = AlignmentOf(_cells.SideOf(column, _editBefore.IsBlank && _cells.HoldsNumbers(column) ? CellKind.Number : _editBefore.Kind));
        }

        /// <summary>
        /// Lets a list cell's box take text (#1718). Windows opens it as a fixed list, where typing picks the nearest item and
        /// what matches none is dropped without a word: 28 stored 20. The text typed is the value, checked as any cell's is when
        /// the user leaves it: a schema's choice column refuses a value it lacks, and a list column marks it (<see cref="SetList"/>).
        /// The list still opens with F4, Alt+Down and the arrow.
        /// </summary>
        private void TakeText(TableChoiceBox choice)
        {
            choice.DropDownStyle = ComboBoxStyle.DropDown;
            // Windows reuses the box as the cursor moves between list cells.
            choice.MouseWheel -= WheelOverChoice;
            choice.MouseWheel += WheelOverChoice;
            // Nor is it completed to the first item that starts with it: "2" became 20.
            choice.AutoCompleteMode = AutoCompleteMode.None;
            AskForNativeField(choice);
            // The cell's own value, on the list or off it; a blank cell opens empty, as a text cell does.
            choice.Text = _cells.OpeningText(Columns[CurrentCell.ColumnIndex].Name, _editBefore);
        }

        // After Escape the box still has focus. A wheel turn there must not pick a value that Tab will store (#1937).
        private void WheelOverChoice(object sender, MouseEventArgs e)
        {
            var box = (TableChoiceBox)sender;
            if (box.DroppedDown) return;
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            Point at = PointToClient(box.PointToScreen(e.Location));
            OnMouseWheel(new HandledMouseEventArgs(e.Button, e.Clicks, at.X, at.Y, e.Delta));
        }

        /// <summary>
        /// Stage 1: a value the platform's rules refuse keeps the editor open, with the words on the glyph; Escape takes the
        /// value and the glyph back (#147 item 1). Focus leaving the grid is never held (#147 item 19): the cell then takes
        /// its value back and keeps the glyph that says why.
        /// </summary>
        protected override void OnCellValidating(DataGridViewCellValidatingEventArgs e)
        {
            base.OnCellValidating(e);
            if (_rebinding || !IsCurrentCellInEditMode || e.RowIndex < 0) return;
            ColumnSpec spec = _schema.FindColumn(Columns[e.ColumnIndex].Name);
            TableEditorRow row = TableRowAt(e.RowIndex);
            if (spec == null || row == null) return;

            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            TableProblem refused = TypedRefusal(e.RowIndex, e.ColumnIndex, e.FormattedValue);
            if (refused == null)
            {
                if (_refusal == cell) ClearRefusal();
                return;
            }
            ShowRefusal(cell, refused.Message, quietIfStanding: _leaving);
            if (!_leaving) e.Cancel = true;
        }

        // The stage-1 check a typed value meets as the grid validates it: the cell's refusal, or null when the value passes or
        // the cell is not one of the schema's. One check for OnCellValidating and Tab (#1401's gate, MUST-1).
        private TableProblem TypedRefusal(int rowIndex, int columnIndex, object formattedValue)
        {
            ColumnSpec spec = _schema.FindColumn(Columns[columnIndex].Name);
            TableEditorRow row = TableRowAt(rowIndex);
            if (spec == null || row == null) return null;
            CellValue typed = _cells.Typed(formattedValue as string, spec.Header, _editBefore);
            // An error in a text column that nobody changed is no typed value to refuse: the user goes on, and it stays.
            if (typed.Kind == CellKind.Error && spec.Type == ColumnType.Text) return null;
            return TableReading.CheckCell(_schema, spec.Header, typed, row.Key, row.SheetRow);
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
                ShowRefusal(cell, refused.Message, quietIfStanding: true);
                return;
            }
            row.Set(spec.Header, after);
            EndAnswers(row, spec.Header);
            Recompute();
            ApplyTips();
            CellEdited?.Invoke(this, new CellEditedEventArgs(row, spec.Header, _editBefore, after));
        }

        /// <inheritdoc />
        protected override void OnEnter(EventArgs e)
        {
            _leaving = false;
            base.OnEnter(e);
            InvalidateCurrentRow();
        }

        /// <inheritdoc />
        protected override void OnLeave(EventArgs e)
        {
            _leaving = true;
            base.OnLeave(e);
            InvalidateCurrentRow();
        }

        // As the window itself takes or loses the keys, such as to Excel, no Enter or Leave comes, and Windows draws the current
        // cell again alone: its row's shade goes with it.

        /// <inheritdoc />
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            InvalidateCurrentRow();
        }

        /// <inheritdoc />
        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            InvalidateCurrentRow();
        }

        // The box a cell is typed in has the keys in the grid's place. Windows keeps one for every cell of its kind.
        private void OnBoxFocusChanged(object sender, EventArgs e) => InvalidateCurrentRow();

        /// <inheritdoc />
        protected override void OnValidated(EventArgs e)
        {
            base.OnValidated(e);
            _leaving = false;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Windows' events: keys and the row menu

        /// <summary>
        /// The keys the grid defines beyond Windows' (#147 item 19): Delete over selected rows asks to delete them, and over
        /// cells clears them as one batch; Ctrl+0 clears the current cell; the Apps key and Shift+F10 open the row menu.
        /// </summary>
        protected override bool ProcessDataGridViewKey(KeyEventArgs e) => TellingMoves(() =>
        {
            bool taken = ProcessGridKey(e);
            if (e != null && (e.KeyCode == Keys.End || e.KeyData == (Keys.Control | Keys.Right) || e.KeyData == (Keys.Control | Keys.Shift | Keys.Right)))
                BackFromDelete(e.Shift);
            return taken;
        });

        /// <summary>
        /// End and Ctrl+Right go to the last column on screen, which is the × (#1698): there a typed value is lost and Space
        /// deletes the row. They stop at the cell before it, the row's last value, as they did while the × stood after the
        /// key; the arrow alone still goes on to the ×.
        /// </summary>
        private void BackFromDelete(bool extending)
        {
            if (!IsCurrentCellInEditMode && CurrentCell?.OwningColumn == DeleteColumn) ProcessLeftKey(extending ? Keys.Shift | Keys.Left : Keys.Left);
        }

        /// <summary>
        /// A key moved the cursor to another cell. A grid as high as its rows has nothing of its own to scroll, so the page that
        /// holds it brings the cell into view (<see cref="TableView"/>); a click is on a cell in view already.
        /// </summary>
        internal event EventHandler MovedByKey;

        private bool TellingMoves(Func<bool> key)
        {
            Point before = CurrentCellAddress;
            bool taken = key();
            if (!IsDisposed && CurrentCellAddress != before && CurrentCell != null) MovedByKey?.Invoke(this, EventArgs.Empty);
            return taken;
        }

        private bool ProcessGridKey(KeyEventArgs e)
        {
            if (e == null || IsCurrentCellInEditMode || _loading) return base.ProcessDataGridViewKey(e);
            switch (e.KeyData)
            {
                case Keys.Control | Keys.D:
                    Paste(null, null);
                    return true;
                case Keys.Delete:
                    if (SelectedRows.Count > 0)
                        RequestDelete(SelectedRows.Cast<DataGridViewRow>().OrderBy(r => r.Index).Select(r => TableRowAt(r.Index)).Where(r => r != null).ToList());
                    else
                        ClearCells(SelectedCells.Cast<DataGridViewCell>().ToList());
                    return true;
                case Keys.Control | Keys.D0:
                case Keys.Control | Keys.NumPad0:
                    if (CurrentCell != null) ClearCells(new[] { CurrentCell });
                    return true;
                case Keys.Apps:
                case Keys.Shift | Keys.F10:
                    if (CurrentCell != null && Keyed) OpenRowMenu(CurrentCell.RowIndex);
                    return true;
                case Keys.Tab:
                case Keys.Shift | Keys.Tab:
                    return TabToInputCell(e.KeyData == (Keys.Shift | Keys.Tab)) || base.ProcessDataGridViewKey(e);
                default:
                    return base.ProcessDataGridViewKey(e);
            }
        }

        /// <summary>Tab and Shift+Tab while a cell is edited: they come from the cell's editor, which hands them to the grid.</summary>
        protected override bool ProcessDialogKey(Keys keyData) => TellingMoves(() => ProcessGridDialogKey(keyData));

        private bool ProcessGridDialogKey(Keys keyData)
        {
            if (!_loading && (keyData == Keys.Tab || keyData == (Keys.Shift | Keys.Tab)) && TabToInputCell(keyData == (Keys.Shift | Keys.Tab)))
                return true;
            return base.ProcessDialogKey(keyData);
        }

        /// <summary>
        /// Tab and Shift+Tab move between the cells that take input (#1389; #1377 b): past the ×, the derived columns and the
        /// page-filled ones, which Windows' Tab stops on, so a value typed after Tab always lands in a cell that takes it.
        /// W-S7 chose Tab because it matches Excel (#147 -7747853481, row 30), and Excel's Tab on a protected sheet moves
        /// between unlocked cells only. A cell being edited meets the check Windows' Tab runs, then is committed; a value the
        /// check refuses keeps the cell. Past the last cell that takes input Tab goes on to the window's next control; a grid
        /// with no cell that takes input keeps Windows' Tab (false).
        /// </summary>
        private bool TabToInputCell(bool back)
        {
            // A grid with no cell that takes input (read-only) keeps Windows' Tab, as today.
            if (CurrentCell == null || !Rows.Cast<DataGridViewRow>().Any(r => r.Visible && r.Cells.Cast<DataGridViewCell>().Any(c => c.Visible && !c.ReadOnly)))
                return false;
            if (IsCurrentCellInEditMode)
            {
                // EndEdit commits without the check the grid's own Tab runs (OnCellValidating), so the check runs first: a
                // value it refuses keeps the cell and says why, and nothing moves (#1401's gate, MUST-1).
                DataGridViewCell editing = CurrentCell;
                TableProblem refused = TypedRefusal(editing.RowIndex, editing.ColumnIndex, editing.EditedFormattedValue);
                if (refused != null)
                {
                    ShowRefusal(editing, refused.Message, quietIfStanding: false);
                    return true;
                }
                // The words about the value it had: EndEdit leaves the cell before OnCellValidating can take them back (#1732).
                if (_refusal == editing) ClearRefusal();
                if (!EndEdit()) return true;
            }
            // The commit may have written the row (a new row's first value): the way on is read from the grid as it is now.
            DataGridViewCell next = CurrentCell == null ? null : NextInputCell(CurrentCell, back);
            if (next != null)
            {
                CurrentCell = next;
                return true;
            }
            // Past the last cell that takes input, or before the first: on to the window's next control, as Windows' Tab
            // leaves a grid at its last cell, never onto the cells after it that take none (#1401's gate, SHOULD-1).
            Form form = FindForm();
            return form != null && form.SelectNextControl(this, !back, true, true, true);
        }

        // The next cell that takes input, in reading order: along the row in display order, then the next visible row.
        private DataGridViewCell NextInputCell(DataGridViewCell from, bool back)
        {
            List<DataGridViewColumn> columns = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
            List<DataGridViewRow> rows = Rows.Cast<DataGridViewRow>().Where(r => r.Visible).ToList();
            int row = rows.IndexOf(from.OwningRow);
            int column = columns.IndexOf(from.OwningColumn);
            if (row < 0 || column < 0) return null;
            int step = back ? -1 : 1;
            while (true)
            {
                column += step;
                if (column < 0 || column >= columns.Count)
                {
                    row += step;
                    if (row < 0 || row >= rows.Count) return null;
                    column = back ? columns.Count - 1 : 0;
                }
                DataGridViewCell cell = rows[row].Cells[columns[column].Index];
                if (!cell.ReadOnly) return cell;
            }
        }

        /// <inheritdoc />
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.V) && !IsCurrentCellInEditMode)
            {
                PasteFromClipboard(ReadCopiedText, ReadCopiedNumbers);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>A header offers pinning even with no rows. A right click on a row opens its row menu.</summary>
        private void MenuOnMouseUp(DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || !Keyed) return;
            if (e.RowIndex < 0)
            {
                if (e.ColumnIndex < 0) return;
                _menuRow = null;
                PreparePinMenu(headerOnly: true);
                Rectangle header = GetCellDisplayRectangle(e.ColumnIndex, -1, false);
                _menu.Show(this, new Point(header.X + e.X, header.Y + e.Y));
                return;
            }
            if (e.ColumnIndex < 0 && !Rows[e.RowIndex].Selected)
            {
                ClearSelection();
                Rows[e.RowIndex].Selected = true;
            }
            Rectangle at = GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
            ShowRowMenu(e.RowIndex, new Point(at.X + e.X, at.Y + e.Y));
        }

        private void ShowRowMenu(int rowIndex, Point at)
        {
            if (PrepareMenu(rowIndex)) _menu.Show(this, at);
        }

        /// <summary>
        /// Sets the row menu's items for a row: "Delete row", off with the ×'s reason when the × is off, and "Show in sheet",
        /// off for a row Excel does not hold yet. False when the grid shows no such row.
        /// </summary>
        internal bool PrepareMenu(int rowIndex)
        {
            _menuRow = TableRowAt(rowIndex);
            if (_menuRow == null) return false;
            string off = DeleteOffReason(rowIndex);
            _menuDelete.Text = _words.DeleteRow;
            _menuDelete.Enabled = off == null;
            _menuDelete.ToolTipText = off ?? string.Empty;
            _menuShow.Text = _words.ShowInSheet;
            _menuShow.Enabled = !_menuRow.IsNew;
            PreparePinMenu(headerOnly: false);
            return true;
        }

        private void PreparePinMenu(bool headerOnly)
        {
            _menuDelete.Available = _menuShow.Available = !headerOnly;
            _menuPin.Text = (_keysPinned ? _words.Unpin : _words.Pin) + " " + KeyTitle.Replace("&", "&&");
        }

        private void ToggleKeyPin()
        {
            // Frozen applies to the whole leading band. Keep the same widths and selection in either mode.
            if (_lastKey == null) return;
            _keysPinned = !_keysPinned;
            if (_keysPinned) _lastKey.Frozen = true;
            else foreach (DataGridViewColumn column in Columns) column.Frozen = false;
            // Pinning takes space from the right edge. Bring a displaced current cell back into view.
            if (CurrentCell != null && !CurrentCell.Frozen && HasScrollingRoom()
                && GetCellDisplayRectangle(CurrentCell.ColumnIndex, CurrentCell.RowIndex, true).Width < CurrentCell.OwningColumn.Width)
                FirstDisplayedScrollingColumnIndex = CurrentCell.ColumnIndex;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The inside

        /// <summary>
        /// Whether a column takes input: the one rule Windows' editor, paste and clear all follow. The ×, a derived column
        /// and one the page fills (<see cref="SetFilled"/>) are read-only; nothing else decides it a second time.
        /// </summary>
        private bool IsTyped(DataGridViewColumn column) => !column.ReadOnly;

        /// <summary>
        /// Asks to delete the rows whose × is on; the rest stay. When none is on nothing is asked, and the first row's reason
        /// is said (#147 item 4), as the turned-off ×'s tooltip shows it.
        /// </summary>
        private void RequestDelete(IReadOnlyList<TableEditorRow> rows)
        {
            var allowed = new List<TableEditorRow>();
            string reason = null;
            foreach (TableEditorRow row in rows)
            {
                DataGridViewRow gridRow;
                if (!_gridRowOf.TryGetValue(row, out gridRow)) continue;
                string off = DeleteOffReason(gridRow.Index);
                if (off == null) allowed.Add(row);
                else if (reason == null) reason = off;
            }
            foreach (TableEditorRow row in allowed) EndAnswers(row, null);
            if (allowed.Count > 0) DeleteRequested?.Invoke(this, new RowDeleteEventArgs(allowed.AsReadOnly()));
            else Announce(reason);
        }

        /// <summary>
        /// Delete over cells, or Ctrl+0: the typed cells among them become blank, as one batch checked by stage 1. A cell of a
        /// row waiting to be deleted refuses the whole clear (#147 N10); a table that cannot be changed now clears nothing and
        /// says why (#147 item 4).
        /// </summary>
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
                if (cell.ColumnIndex < 0 || !IsTyped(Columns[cell.ColumnIndex])) continue;
                TableEditorRow row = TableRowAt(cell.RowIndex);
                ColumnSpec spec = _schema.FindColumn(Columns[cell.ColumnIndex].Name);
                if (row == null || spec == null || row[spec.Header].IsBlank) continue;
                if (row.Pending == RowPending.Deleted)
                {
                    ShowRefusal(cell, _words.DeletingRowLocked);
                    return;
                }
                TableProblem refused = TableReading.CheckCell(_schema, spec.Header, CellValue.Empty, row.Key, row.SheetRow);
                if (refused != null)
                {
                    ShowRefusal(cell, refused.Message);
                    return;
                }
                edits.Add(new CellEditedEventArgs(row, spec.Header, row[spec.Header], CellValue.Empty));
            }
            if (edits.Count == 0) return;
            foreach (CellEditedEventArgs edit in edits) SetValue(edit.Row, edit.Header, CellValue.Empty);
            Recompute();
            ApplyTips();
            if (edits.Count == 1) CellEdited?.Invoke(this, edits[0]);
            else EditsCommitted?.Invoke(this, new EditsCommittedEventArgs("Clear", edits.AsReadOnly(), new TableEditorRow[0]));
        }

        /// <summary>A value the user pasted or cleared: Excel's refusal of that cell has been acted on (#147 S5).</summary>
        private void SetValue(TableEditorRow row, string header, CellValue value)
        {
            row.Set(header, value);
            _gridRowOf[row].Cells[Columns[header].Index].Value = value;
            EndAnswers(row, header);
        }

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

        /// <summary>Closes Windows' editor without committing what it holds, as a read or an added row does.</summary>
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

        private bool RefusePaste(DataGridViewCell cell, string header, TableEditorRow row, int line, string message)
        {
            if (cell != null) ShowRefusal(cell, message);
            else Announce(Prefixed(Severity.Error, message));
            PasteRefused?.Invoke(this, new PasteRefusedEventArgs(header, row, line, message));
            return false;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The refusal's glyph: Windows' error glyph, the owner's «دائرة Windows» (#147 -7748702806)

        internal void SendCopy(TableEditorRow row)
        {
            row.ImmediateCopy = true;
            EditsCommitted?.Invoke(this, new EditsCommittedEventArgs("Add", new CellEditedEventArgs[0], new[] { row }));
        }

        /// <summary>Takes a refused copy away and says why. False where another choice hides it: the row stays then as any refused one, as its reason would stand on another choice's cell.</summary>
        internal bool RefuseCopy(TableEditorRow row, string words)
        {
            row.ImmediateCopy = false;
            if (_hidden.Contains(row)) return false;
            EndRowDeleted(row);
            if (CurrentCell != null) ShowRefusal(CurrentCell, words);
            else Announce(Prefixed(Severity.Error, words));
            return true;
        }

        /// <summary>
        /// Shows a stage-1 refusal on the cell's glyph, "Error:" first, and on its row header's: while Windows' editor covers
        /// the cell, the row header shows the glyph (#147 item 11). It stands over Excel's answer and the read's finding. It is
        /// said (#147 item 4), unless <paramref name="quietIfStanding"/> and the same refusal already stands on the cell:
        /// Windows checks the same typing again when focus leaves the grid or the editor closes, which the user did not ask.
        /// </summary>
        private void ShowRefusal(DataGridViewCell cell, string message, bool quietIfStanding = false)
        {
            if (_refusal != null && _refusal != cell) ClearRefusal();
            string text = Prefixed(Severity.Error, message);
            bool standing = _refusal == cell && _refusalText == text;
            _refusal = cell;
            _refusalText = text;
            RefreshCell(cell);
            RowChanged(cell.OwningRow);
            if (!(standing && quietIfStanding)) Announce(text);
        }

        /// <summary>Takes the refusal back: the cell and its row show what stands under it again.</summary>
        private void ClearRefusal()
        {
            if (_refusal == null) return;
            DataGridViewCell cell = _refusal;
            _refusal = null;
            _refusalText = null;
            if (cell.DataGridView != this) return;
            RefreshCell(cell);
            RowChanged(cell.OwningRow);
        }

        /// <summary>
        /// A cell's own padding. Under a contrast theme a waiting cell keeps room each side for its inset frame (#147 S4), its
        /// trailing side keeping its column's room too (<see cref="RoomForColumn"/>), so the framed value ends where the rest of the
        /// column ends. A choice cell keeps its glyph's room itself (#147 round 8), and its frame's: on the current choice cell
        /// Windows lays its drop-down arrow and its editing control out inside the padding, so a column's room would stand the
        /// arrow 20 px in. A cell with neither keeps none: its column keeps the glyph's room.
        /// </summary>
        private void PadCell(DataGridViewCell cell)
        {
            bool glyph = !string.IsNullOrEmpty(cell.ErrorText);
            int frame = FrameOf(cell);
            if (IsChoice(cell.OwningColumn))
            {
                if (glyph || frame > 0) cell.Style.Padding = new Padding(Side + frame, 0, Side + frame + (glyph ? Scaled(GlyphRoom) : 0), 0);
                else if (cell.HasStyle) cell.Style.Padding = Padding.Empty;
            }
            else if (frame > 0) cell.Style.Padding = new Padding(frame, 0, Math.Max(frame, ColumnRoom(cell.OwningColumn)), 0);
            else if (cell.HasStyle) cell.Style.Padding = Padding.Empty;
            if (glyph || frame > 0) RoomForGlyph(cell);
        }

        private static bool IsChoice(DataGridViewColumn column) => column?.CellTemplate is TableChoiceCell;

        /// <summary>
        /// The room a waiting cell keeps each side for its frame under a contrast theme (#147 S4), else none: the 2 px the frame
        /// stands in from the grid lines, its own 2 px, and 1 px between it and the value.
        /// </summary>
        private int FrameOf(DataGridViewCell cell) => HighContrast && _pending.Contains(cell) ? Scaled(ContrastFrameGap + ContrastFrameWidth + 1) : 0;

        /// <summary>
        /// The room a column keeps at its trailing side (#147 S8, S4): the glyph's once one of its cells had a glyph, and the
        /// frame's once one was framed.
        /// </summary>
        private static int ColumnRoom(DataGridViewColumn column) => column.HasDefaultCellStyle ? column.DefaultCellStyle.Padding.Right : 0;

        /// <summary>
        /// Gives a column the glyph's room while any of its cells shows a glyph (#147 S8), and, under a contrast theme, the frame's
        /// trailing width while one of them waits (#147 S4), so a value with a glyph or a frame ends where the rest of its column
        /// ends; the column widens to its widest cell with the room. The room is kept when the last glyph or frame goes, so no
        /// value moves and the column keeps its width (#147 round 7); only where the column is laid out again,
        /// <see cref="FitColumns"/>, is it taken back. A new room reaches the column's framed cells. A choice column takes no room
        /// (<see cref="PadCell"/>).
        /// </summary>
        private void RoomForColumn(DataGridViewColumn column, bool takeBack)
        {
            if (column == null || column.Name == DeleteColumnName || IsChoice(column)) return;
            bool glyph = false;
            int frame = 0;
            for (int i = 0; i < Rows.Count; i++)
            {
                DataGridViewCell cell = Rows[i].Cells[column.Index];
                glyph |= !string.IsNullOrEmpty(cell.ErrorText);
                frame = Math.Max(frame, FrameOf(cell));
            }
            int room = (glyph ? Scaled(GlyphRoom) : 0) + frame;
            if (room > 0) room += Side;
            int kept = ColumnRoom(column);
            if (kept == room || (kept > room && !takeBack)) return;
            column.DefaultCellStyle.Padding = room > 0 ? new Padding(Side, 0, room, 0) : Padding.Empty;
            if (room > kept && IsHandleCreated) Widen(column, column.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, true));
            foreach (DataGridViewCell framed in _pending.Where(c => c.DataGridView == this && c.OwningColumn == column).ToList()) PadCell(framed);
        }

        /// <summary>
        /// Widens a cell's column when the cell with its glyph's room, or its contrast theme's frame's, no longer fits; the width
        /// stays when the glyph or the frame goes.
        /// </summary>
        private void RoomForGlyph(DataGridViewCell cell)
        {
            if (IsHandleCreated) Widen(cell.OwningColumn, cell.PreferredSize.Width);
        }

        /// <summary>
        /// Widens a column to <paramref name="wanted"/> at least. A column that fills the grid's width (<see cref="FitColumn"/>)
        /// takes it as its least width: a width set on it is only a share of the grid's, which a narrower grid takes back, while
        /// Windows keeps every filling column at its least width or wider (#1377 task 3). It takes it out of the fill, so the
        /// filling columns after it keep their weights (<see cref="FitColumn"/>; #1665's gate).
        /// </summary>
        private void Widen(DataGridViewColumn column, int wanted)
        {
            wanted = Math.Min(MostWidth, wanted);
            if (InKeyBand(column))
            {
                if (wanted > KeyWidth(column))
                {
                    _keyWidths[column.Name] = wanted;
                    SizeKeyColumns();
                }
                return;
            }
            if (column.InheritedAutoSizeMode != DataGridViewAutoSizeColumnMode.Fill)
            {
                if (column.Width < wanted) column.Width = wanted;
                return;
            }
            if (column.MinimumWidth >= wanted) return;
            DataGridViewAutoSizeColumnMode own = column.AutoSizeMode;
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            column.MinimumWidth = wanted;
            column.AutoSizeMode = own;
        }

        /// <summary>
        /// Paints a cell with a glyph, the glyph in the room its column's padding keeps (#147 item 12, S2, S8), or a choice
        /// cell's own (#147 round 8). Windows draws the glyph at the trailing end of the padded content, over the text's last
        /// digit; so the text is drawn inside the padding, and the glyph again with <see cref="GlyphPadding"/>, in the room
        /// the padding kept. The current choice cell shows Windows' drop-down arrow at that end: it is drawn in one pass with
        /// <see cref="GlyphPadding"/>, so Windows lays out its text, its glyph and its arrow side by side (#147 S7).
        /// </summary>
        private void PaintGlyph(DataGridViewCellPaintingEventArgs e)
        {
            DataGridViewCell cell = Rows[e.RowIndex].Cells[e.ColumnIndex];
            var choice = cell as TableChoiceCell;
            bool arrow = choice != null && choice.ShowsDropDown(e.RowIndex);
            if (!HighContrast)
            {
                PaintGlyphInPack(e, cell, arrow);
                return;
            }
            if (!arrow) e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ErrorIcon);
            Padding padding = e.CellStyle.Padding;
            e.CellStyle.Padding = GlyphPadding(padding);
            try
            {
                e.Paint(e.ClipBounds, arrow ? DataGridViewPaintParts.All : DataGridViewPaintParts.ErrorIcon);
            }
            finally
            {
                e.CellStyle.Padding = padding;
            }
            e.Handled = true;
        }

        // The same layout with the kind's own sign: the cell without Windows' icon, then the sign where that icon would be.
        private void PaintGlyphInPack(DataGridViewCellPaintingEventArgs e, DataGridViewCell cell, bool arrow)
        {
            Padding padding = e.CellStyle.Padding;
            if (arrow) e.CellStyle.Padding = GlyphPadding(padding);
            try
            {
                e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ErrorIcon);
            }
            finally
            {
                e.CellStyle.Padding = padding;
            }
            PaintSign(e, cell);
            e.Handled = true;
        }

        /// <summary>The padding Windows lays a cell's glyph out with: the cell's own, its trailing side less the room it kept.</summary>
        private Padding GlyphPadding(Padding padding) => new Padding(padding.Left, padding.Top, Side, padding.Bottom);

        /// <summary>
        /// The style a cell's glyph is laid out with, for its hit test (#147 S6): Windows shows the glyph's tooltip over
        /// <see cref="DataGridViewCell.ErrorIconBounds"/>, which it measures from this style, so the tooltip stands where
        /// <see cref="PaintGlyph"/> draws the glyph.
        /// </summary>
        internal DataGridViewCellStyle GlyphStyle(DataGridViewCellStyle style) =>
            new DataGridViewCellStyle(style) { Padding = GlyphPadding(style.Padding) };
    }
}
