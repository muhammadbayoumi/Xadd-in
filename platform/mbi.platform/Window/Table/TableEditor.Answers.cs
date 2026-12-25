using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.editing;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>
    /// The answers part of the editor, W-S7's third (#147 -7838374561): what the window shows while Excel takes an edit and
    /// after it answers (#555's Submit: written, waiting, refused). The window marks a cell or a row as waiting, ends the
    /// wait when Excel wrote it, follows a key Excel changed, and shows Excel's refusals and the read's findings on Windows'
    /// error glyph. A read keeps all of this on the rows it finds again (<see cref="Bind"/>). The editor still writes nothing.
    /// <para>An answer for a row the window's filter keeps off the grid (<see cref="TableView.ShowOnly"/>) reaches the row
    /// itself, which the editor holds with no cell to stand on: its wait ends, or its refusal is kept on it and listed
    /// (<see cref="TableProblems"/>) until the filter shows the row again. An answer for a row the editor no longer holds,
    /// such as one a read dropped, returns <c>false</c> and changes nothing: it came too late to matter.</para>
    /// </summary>
    public partial class TableEditor
    {
        /// <summary>The leading edge of a row with a role, in logical pixels (grid.css@86c813ec:66-69, «a stronger left border»).</summary>
        private const int RowEdgeWidth = 2;

        /// <summary>The width of the frame a waiting cell takes under a contrast theme, in logical pixels (#147 S4).</summary>
        private const int ContrastFrameWidth = 2;

        /// <summary>
        /// How far the contrast theme's frame stands in from the cell's grid lines, in logical pixels: on the cell's edge it
        /// merged with the 1-px WindowText grid (#147 S4).
        /// </summary>
        private const int ContrastFrameGap = 2;

        /// <summary>The header under which a row's own answer is kept, which no column can have.</summary>
        private const string RowAnswer = "\0row";

        /// <summary>
        /// The rule id of a refusal of Excel's that <see cref="TableProblems"/> lists for a row the window's filter hides: no
        /// kind of a read's problem names a refusal, so its kind is a rule that failed, under the window's own id.
        /// </summary>
        private const string RefusedRule = "edit.refused";

        private readonly HashSet<DataGridViewCell> _pending = new HashSet<DataGridViewCell>();
        // The cells that wait for Excel on the rows the window's filter hides, by row and header: such a row has no cell to
        // mark, and its wait shows on the cell once the row is shown again (RestoreWaits).
        private readonly Dictionary<TableEditorRow, HashSet<string>> _hiddenWaits = new Dictionary<TableEditorRow, HashSet<string>>();
        // The cell of a row the filter hides that refused a typed value (_refusal), by its column's header, with the words it
        // says: on the cell again once the row is shown (RestoreWaits), so a type left and come back to still says that the
        // value never went in (#1299 part c).
        private readonly Dictionary<TableEditorRow, KeyValuePair<string, string>> _hiddenRefusals = new Dictionary<TableEditorRow, KeyValuePair<string, string>>();
        private readonly Dictionary<DataGridViewCell, Mark> _findings = new Dictionary<DataGridViewCell, Mark>();
        // The cells of _findings whose mark is a list column's off-list warning (MarkOffList), not a finding someone set.
        private readonly HashSet<DataGridViewCell> _offList = new HashSet<DataGridViewCell>();
        private readonly Dictionary<TableEditorRow, Mark> _rowFindings = new Dictionary<TableEditorRow, Mark>();
        // The read's problems on a column's header, by column name: the first problem of each column (ShowProblems).
        private readonly Dictionary<string, Mark> _columnFindings = new Dictionary<string, Mark>(TableHeaders.Comparer);
        // The module's findings (#870 part 4): the set ShowFindings was given last, and the marks it gives on the rows the grid
        // shows, kept apart from the read's own so that each new set replaces only its own marks.
        private IReadOnlyList<Finding> _shown = new Finding[0];
        private readonly Dictionary<DataGridViewCell, Mark> _moduleCells = new Dictionary<DataGridViewCell, Mark>();
        private readonly Dictionary<TableEditorRow, Mark> _moduleRows = new Dictionary<TableEditorRow, Mark>();
        private readonly Dictionary<string, Mark> _moduleColumns = new Dictionary<string, Mark>(TableHeaders.Comparer);
        private readonly Dictionary<TableEditorRow, Dictionary<string, Mark>> _answers = new Dictionary<TableEditorRow, Dictionary<string, Mark>>();
        private readonly Dictionary<TableEditorRow, Severity> _rowKind = new Dictionary<TableEditorRow, Severity>();
        private readonly List<TableProblem> _tableProblems = new List<TableProblem>();
        private string _readOnlyReason;
        private Font _struck;
        private Font _italicStruck;

        /// <summary>Why the table cannot be changed now, such as a read-only workbook (D-S4, #171); <c>null</c> when it can.</summary>
        public string ReadOnlyReason => _readOnlyReason;

        /// <summary>
        /// The last read's problems that stand on no row and no column header of the grid, as one of a row the read no longer
        /// holds or of a row the window's filter hides (<see cref="TableView.ShowOnly"/>), and Excel's refusals that stand on
        /// a row the filter hides: the page shows them, each with its own message and its key. A refusal leaves the list once
        /// the filter shows its row: it is on its cell, or its row header, then.
        /// </summary>
        public IReadOnlyList<TableProblem> TableProblems =>
            _tableProblems.Concat(_answers.Where(a => _hidden.Contains(a.Key))
                                          .SelectMany(a => a.Value.Select(answer => RefusalOf(a.Key, answer)))).ToList();

        /// <summary>
        /// Excel's refusal of one the row's cells, or of its delete (<see cref="RowAnswer"/>), as <see cref="TableProblems"/>
        /// lists it for a row the window's filter hides.
        /// </summary>
        private TableProblem RefusalOf(TableEditorRow row, KeyValuePair<string, Mark> answer) =>
            new TableProblem(TableProblemKind.RuleFailed, RefusedRule, answer.Value.Message, answer.Key == RowAnswer ? null : answer.Key, row.Key, row.SheetRow);

        /// <summary>
        /// Stops or allows every change (D-S4, #171, option B: a read-only workbook is shown, never changed):
        /// <paramref name="reason"/> says why, and is every turned-off ×'s tooltip and a refused paste's words;
        /// <c>null</c> allows changes again. An open editor is closed without sending what it holds.
        /// </summary>
        public void SetReadOnly(string reason)
        {
            if (reason != null && reason.Trim().Length == 0) throw new ArgumentException("A read-only table says why.", nameof(reason));
            EndEditing();
            _readOnlyReason = reason;
            // The grid's ReadOnly sets every column's; turning it off leaves them set, so each column is put back.
            ReadOnly = reason != null;
            if (reason == null)
            {
                // The ×, a derived column and one the page fills stay read-only.
                foreach (DataGridViewColumn column in Columns)
                    column.ReadOnly = column.Name == DeleteColumnName || WorkedOut(column.Name);
                foreach (DataGridViewRow gridRow in Rows) LockIfDeleting(gridRow);
            }
            // A table that cannot be changed has no «*» row; one that can again has it back (#1285 rule 6).
            KeepNewRowLine();
            ApplyTips();
            Invalidate();
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Waits (#555: Waiting, PendingEnded)

        /// <summary>
        /// Marks a cell as waiting for Excel, or ends the mark. False when the editor no longer holds the row. A row the
        /// window's filter keeps off the grid (<see cref="RowFilter"/>) has no cell to mark: its wait is kept on the row, and
        /// its cell shows it once the row is shown again, or ends there. The first wait, when nothing waited before, is said
        /// once ("Waiting for Excel"). Under a contrast theme the cell keeps room for its frame while it waits (#147 S4), its
        /// column for the frame's trailing width.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        /// <exception cref="ArgumentException">The editor has no such column.</exception>
        public bool SetPending(TableEditorRow row, string header, bool pending)
        {
            DataGridViewCell cell = ShownCell(row, header);
            // A row the filter hides has no cell: its wait is kept by header (SetHiddenPending).
            if (cell == null) return SetHiddenPending(row, header, pending);
            bool waitedBefore = AnyWaiting;
            if (pending) _pending.Add(cell);
            else _pending.Remove(cell);
            RoomForColumn(cell.OwningColumn, takeBack: false);
            PadCell(cell);
            cell.ToolTipText = ToolTipOf(cell.ColumnIndex, cell.RowIndex) ?? string.Empty;
            InvalidateCell(cell);
            if (pending && !waitedBefore) Announce(_words.Waiting);
            return true;
        }

        /// <summary>
        /// A waiting cell was written: its mark ends (#555's PendingEnded, for one cell), on a row the window's filter hides
        /// as on a shown one. False when the editor no longer holds the row.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        /// <exception cref="ArgumentException">The editor has no such column.</exception>
        public bool EndPending(TableEditorRow row, string header) => SetPending(row, header, false);

        /// <summary>
        /// Marks what a row waits for Excel to do. A row waiting to be deleted is struck through and takes no edit, paste or
        /// clear (#147 N10); an edit open on it is closed without sending what it holds. A row the window's filter keeps off
        /// the grid (<see cref="RowFilter"/>) takes its wait on the row, and shows it once it is shown again. False when the
        /// editor no longer holds the row. The first wait, when nothing waited before, is said once, as <see cref="SetPending"/>'s is.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        public bool SetRowPending(TableEditorRow row, RowPending pending)
        {
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null && !_hidden.Contains(row)) return false;
            bool waitedBefore = AnyWaiting;
            if (gridRow != null && pending == RowPending.Deleted && IsCurrentCellInEditMode && CurrentCell.RowIndex == gridRow.Index) EndEditing();
            row.Pending = pending;
            if (gridRow != null) RowChanged(gridRow);
            if (pending != RowPending.None && !waitedBefore) Announce(_words.Waiting);
            return true;
        }

        /// <summary>
        /// A waiting row was done (#555's PendingEnded, for one row): a row waiting to be deleted leaves the grid, or the
        /// editor when the window's filter hides it; a row waiting to be added is now the table's, on
        /// <paramref name="sheetRow"/>, under the key its values make. False when the editor no longer holds the row.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">An added row is given no sheet row.</exception>
        public bool EndRowPending(TableEditorRow row, int sheetRow)
        {
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null && !_hidden.Contains(row)) return false;
            if (row.Pending == RowPending.Deleted)
            {
                if (gridRow == null) DropHidden(row);
                else RemoveRow(row);
                return true;
            }
            if (row.Pending == RowPending.Added)
            {
                if (sheetRow < 1) throw new ArgumentOutOfRangeException(nameof(sheetRow), "A row the table holds has a sheet row.");
                row.SheetRow = sheetRow;
                row.Key = TableReading.KeyOf(_schema, row.Values);
            }
            row.Pending = RowPending.None;
            if (gridRow != null) RowChanged(gridRow);
            return true;
        }

        /// <summary>
        /// A row added in the window is now the table's (#555's PendingEnded, for an insert): on <paramref name="at"/>'s sheet
        /// row, under the key Excel holds it by, which is the key of the values the insert sent, not one typed since. What it
        /// waited for ends; a row waiting to be deleted stays so. False when the editor no longer holds the row.
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The row is not one added in the window.</exception>
        public bool EndRowAdded(TableEditorRow row, RowRef at)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            if (at == null) throw new ArgumentNullException(nameof(at));
            if (!row.IsNew) throw new ArgumentException("The row is already the table's.", nameof(row));
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null && !_hidden.Contains(row)) return false;
            row.SheetRow = at.SheetRow;
            row.Key = at.Key;
            if (row.Pending == RowPending.Added) row.Pending = RowPending.None;
            if (gridRow != null) RowChanged(gridRow);
            return true;
        }

        /// <summary>
        /// A row leaves the editor: Excel deleted it, or it was added in the window and Excel never took it. A shown row
        /// leaves the grid; one the window's filter hides leaves with its wait and Excel's refusals. False when the editor no
        /// longer holds it.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        public bool EndRowDeleted(TableEditorRow row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            if (_hidden.Contains(row))
            {
                DropHidden(row);
                return true;
            }
            if (GridRowOf(row) == null) return false;
            RemoveRow(row);
            return true;
        }

        /// <summary>
        /// Rows whose key Excel changed (#555's Rekeyed, design 3.6.5), such as a zone renumbered after one was inserted above
        /// it: each row of this table held under an old key, shown or hidden by the window's filter (<see cref="RowFilter"/>),
        /// is known by its new key and sheet row from now on, so the read that follows finds it again with what it waits for.
        /// The rekeys of one comparison happen together, so a swap of two keys swaps them. The key cells' values come with
        /// that read. Returns how many rows it rekeyed.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="changes"/> is null.</exception>
        public int Rekey(IEnumerable<KeyChange> changes)
        {
            if (changes == null) throw new ArgumentNullException(nameof(changes));
            int rekeyed = 0;
            foreach (IGrouping<int, KeyChange> comparison in changes.Where(c => c != null && string.Equals(c.TableId, _schema.TableId, StringComparison.Ordinal))
                                                                    .GroupBy(c => c.Comparison))
            {
                // Every row is found under its old key before any key moves.
                var found = comparison.Select(c => new { Change = c, Row = string.IsNullOrEmpty(c.OldKey) ? null : FindRow(c.OldKey) })
                                      .Where(f => f.Row != null).ToList();
                foreach (var f in found)
                {
                    f.Row.Key = f.Change.NewKey ?? string.Empty;
                    f.Row.SheetRow = f.Change.SheetRow;
                    rekeyed++;
                }
            }
            // No tooltip changes: the ×'s words take the key from the row's values, which come with the next read.
            return rekeyed;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Findings and Excel's refusals, on Windows' error glyph (#147 item 4, the owner's «دائرة Windows»)

        /// <summary>
        /// Shows a finding on a cell, or on its row when <paramref name="header"/> is <c>null</c>, on Windows' error glyph,
        /// "Error:" or "Warning:" first. A cell or a row keeps its first finding; a row's own shows on its first cell, before
        /// that cell's (#1698). The row's text takes its gravest finding's colour. A list column's off-list warning gives way
        /// to a finding set on its cell (<see cref="SetList"/>).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        /// <exception cref="ArgumentException">The message is blank, or the editor has no such column.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="severity"/> is not an error or a warning.</exception>
        public bool SetFinding(TableEditorRow row, string header, Severity severity, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A finding needs its message.", nameof(message));
            if (severity != Severity.Error && severity != Severity.Warning)
                throw new ArgumentOutOfRangeException(nameof(severity), severity, "The grid shows errors and warnings.");
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return false;
            var mark = new Mark(severity, Prefixed(severity, message), message);
            if (header == null)
            {
                if (!_rowFindings.ContainsKey(row)) _rowFindings[row] = mark;
            }
            else
            {
                DataGridViewCell cell = ShownCell(row, header);
                if (_offList.Remove(cell)) _findings.Remove(cell);
                if (_findings.ContainsKey(cell)) return true;
                _findings.Add(cell, mark);
                RefreshCell(cell);
            }
            RowChanged(gridRow);
            return true;
        }

        /// <summary>
        /// Clears every finding of the rows, the cells and the column headers; Excel's refusals go with them. A list column's
        /// off-list warnings, which no finding set, are worked out again (<see cref="SetList"/>). A module's findings
        /// (<see cref="ShowFindings"/>) stay: only its next set replaces them.
        /// </summary>
        public void ClearFindings()
        {
            List<DataGridViewCell> cells = GlyphCells().ToList();
            _findings.Clear();
            _offList.Clear();
            _rowFindings.Clear();
            _answers.Clear();
            RefreshCells(cells);
            _columnFindings.Clear();
            MarkOffList();
            foreach (DataGridViewRow gridRow in Rows) RowChanged(gridRow);
            RefreshHeaders();
        }

        /// <summary>
        /// Shows a module's findings on the cells, rows and column headers of this table they name (#870 part 4), in place of
        /// the set shown before, whose marks go. A finding names its places by <see cref="TableEntities"/>' references: a
        /// cell or a row by its row's key (every row of the key, so every row with none for ""), a column by its header; a
        /// reference of another table, of the whole table, or of a row or column the grid does not show, marks nothing. A finding
        /// that names a cell and its row marks the cell alone where its column shows, so one mistake has one sign (#1887). An
        /// <see cref="Severity.Info"/> marks nothing either: the grid shows errors and warnings. Where findings meet on a place,
        /// with each other or with the read's own problem there, the gravest severity is shown and every message is listed;
        /// a list column's off-list warning gives way, as to <see cref="SetFinding"/>. Excel's refusal of a cell is shown
        /// before any. The set is shown again after each <see cref="Bind"/>, on the rows the read keeps.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="findings"/> is null.</exception>
        /// <exception cref="ArgumentException">A finding is null.</exception>
        public void ShowFindings(IReadOnlyList<Finding> findings)
        {
            if (findings == null) throw new ArgumentNullException(nameof(findings));
            if (findings.Any(f => f == null)) throw new ArgumentException("A findings set holds no null.", nameof(findings));
            _shown = findings.ToList();
            ShowModuleMarks();
        }

        // Works the module's marks out again from the set last shown, on the rows the grid shows now, and draws again every
        // place that had a mark or has one.
        private void ShowModuleMarks()
        {
            var cells = new HashSet<DataGridViewCell>(_moduleCells.Keys);
            var rows = new HashSet<TableEditorRow>(_moduleRows.Keys);
            _moduleCells.Clear();
            _moduleRows.Clear();
            _moduleColumns.Clear();

            Dictionary<string, List<TableEditorRow>> byKey = null;
            foreach (Finding finding in _shown)
            {
                if (finding.Severity == Severity.Info) continue;
                var mark = new Mark(finding.Severity, Prefixed(finding.Severity, finding.Title), finding.Title);
                // The rows whose wrong cell is seen: a finding that names its row too shows one sign, on that cell (#1887).
                var onACell = new HashSet<string>(TableReading.KeyComparer);
                foreach (EntityRef subject in finding.Subjects)
                {
                    if (TableEntities.TryRead(subject, out string tableId, out string key, out string header) && key != null
                        && string.Equals(tableId, _schema.TableId, StringComparison.Ordinal) && ColumnOf(header)?.Visible == true) onACell.Add(key);
                }
                foreach (EntityRef subject in finding.Subjects)
                {
                    if (!TableEntities.TryRead(subject, out string tableId, out string key, out string header)
                        || !string.Equals(tableId, _schema.TableId, StringComparison.Ordinal)) continue;
                    DataGridViewColumn column = ColumnOf(header);
                    if (header != null && column == null) continue;
                    if (key == null)
                    {
                        if (column != null) _moduleColumns[column.Name] = Joined(Get(_moduleColumns, column.Name), mark);
                        continue;
                    }
                    if (header == null && onACell.Contains(key)) continue;
                    if (byKey == null) byKey = ShownRowsByKey();
                    if (!byKey.TryGetValue(key, out List<TableEditorRow> keyed)) continue;
                    foreach (TableEditorRow row in keyed)
                    {
                        if (column == null) _moduleRows[row] = Joined(Get(_moduleRows, row), mark);
                        else
                        {
                            DataGridViewCell cell = _gridRowOf[row].Cells[column.Index];
                            _moduleCells[cell] = Joined(Get(_moduleCells, cell), mark);
                        }
                    }
                }
            }

            cells.UnionWith(_moduleCells.Keys);
            rows.UnionWith(_moduleRows.Keys);
            rows.UnionWith(cells.Select(c => c.OwningRow?.Tag as TableEditorRow).Where(r => r != null));
            RefreshCells(cells);
            foreach (TableEditorRow row in rows) RowChanged(GridRowOf(row));
            RefreshHeaders();
        }

        // The rows the grid shows, by key, in their order on the grid; the «*» row has none.
        private Dictionary<string, List<TableEditorRow>> ShownRowsByKey()
        {
            var byKey = new Dictionary<string, List<TableEditorRow>>(TableReading.KeyComparer);
            foreach (TableEditorRow row in _rows.Where(r => !r.IsNew && _gridRowOf.ContainsKey(r)))
            {
                if (!byKey.TryGetValue(row.Key ?? string.Empty, out List<TableEditorRow> keyed)) byKey.Add(row.Key ?? string.Empty, keyed = new List<TableEditorRow>());
                keyed.Add(row);
            }
            return byKey;
        }

        private static Mark Get<T>(Dictionary<T, Mark> marks, T at) => marks.TryGetValue(at, out Mark mark) ? mark : null;

        /// <summary>
        /// The module's mark on the value of <paramref name="header"/> in grid row <paramref name="row"/> (-1: no row), its
        /// cell's and its column's joined (ShowFindings): for a view that draws the value elsewhere, as the record does (#870
        /// part 4). False with no mark.
        /// </summary>
        internal bool TryModuleMark(int row, string header, out Severity severity, out string text)
        {
            DataGridViewColumn column = ColumnOf(header);
            Mark cell = row >= 0 && column != null && row < Rows.Count ? Get(_moduleCells, Rows[row].Cells[column.Index]) : null;
            Mark mark = Joined(cell, column == null ? null : Get(_moduleColumns, column.Name));
            severity = mark?.Severity ?? Severity.Info;
            text = mark?.Text;
            return mark != null;
        }

        /// <summary>
        /// Two marks on one place as one: the graver severity, and each message once, in the order given, a line each
        /// (#870 part 4). Either may be null.
        /// </summary>
        private Mark Joined(Mark first, Mark second)
        {
            if (first == null) return second;
            if (second == null) return first;
            List<string> lines = first.Message.Split('\n').ToList();
            foreach (string line in second.Message.Split('\n')) if (!lines.Contains(line, StringComparer.Ordinal)) lines.Add(line);
            Severity worst = first.Severity >= second.Severity ? first.Severity : second.Severity;
            string message = string.Join("\n", lines);
            return new Mark(worst, Prefixed(worst, message), message);
        }

        // Each column header's glyph: the read's problem there with the module's findings on the column (ShowFindings).
        private void RefreshHeaders()
        {
            foreach (DataGridViewColumn column in Columns)
                column.HeaderCell.ErrorText = Joined(Get(_columnFindings, column.Name), Get(_moduleColumns, column.Name))?.Text ?? string.Empty;
        }

        /// <summary>Works every list column's off-list warnings out again, on each row the grid shows (<see cref="SetList"/>).</summary>
        private void MarkOffList()
        {
            if (_lists.Count == 0) return;
            foreach (TableEditorRow row in _rows.ToList())
            {
                foreach (string header in _lists.Keys) MarkOffList(row, header);
            }
        }

        /// <summary>
        /// A list column's cell: a value that is not blank and that no item holds, matched by the text the cell shows (trimmed,
        /// case ignored, as RebarX's checks match a mark), carries a warning in the list's words; an empty list marks nothing. A finding already on the cell, as a
        /// read's problem, stands instead: it is an error, and the error wins. The mark stops no write and is no table problem.
        /// </summary>
        private void MarkOffList(TableEditorRow row, string header)
        {
            PickList list;
            if (header == null || !_lists.TryGetValue(header, out list)) return;
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return;
            DataGridViewCell cell = gridRow.Cells[Columns[header].Index];
            Mark before = _offList.Remove(cell) && _findings.TryGetValue(cell, out before) ? before : null;
            if (before != null) _findings.Remove(cell);

            CellValue value = row[header];
            string shown = value.IsBlank ? null : Shown(value, FormatOf(header));
            Mark mark = null;
            if (shown != null && list.Items.Count > 0 && !_findings.ContainsKey(cell)
                && !list.Items.Contains(shown.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                string words = list.OffList(shown);
                mark = new Mark(Severity.Warning, Prefixed(Severity.Warning, words), words);
                _findings.Add(cell, mark);
                _offList.Add(cell);
            }
            if (before == null && mark == null) return;
            if (before != null && mark != null && before.Message == mark.Message) return;
            RefreshCell(cell);
            RowChanged(gridRow);
        }

        /// <summary>
        /// A cell whose write Excel refused because it no longer held what the window saw (#555's Conflict): the cell shows
        /// Excel's value again, ends its wait, and carries the message as an error until the user next changes that cell
        /// or a read no longer finds its row (#147 S5). An edit open on that cell is closed without sending what it holds.
        /// On a row the window's filter keeps off the grid (<see cref="RowFilter"/>), the row takes Excel's value and the
        /// refusal, which is listed (<see cref="TableProblems"/>) until the filter shows the row, and is on its cell then.
        /// False when the editor no longer holds the row. The message is said once (#147 item 4).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        /// <exception cref="ArgumentException">The message is blank, or the editor has no such column.</exception>
        public bool ShowConflict(TableEditorRow row, string header, CellValue excelValue, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A conflict needs its message.", nameof(message));
            DataGridViewCell cell = ShownCell(row, header);
            if (cell == null)
            {
                if (!_hidden.Contains(row)) return false;
                string hidden = ColumnOf(header)?.Name ?? throw new ArgumentException("The editor has no column '" + header + "'.", nameof(header));
                row.Set(hidden, excelValue);
                SetHiddenPending(row, hidden, false);
                SetAnswer(row, hidden, new Mark(Severity.Error, Prefixed(Severity.Error, message), message));
                Announce(Prefixed(Severity.Error, message));
                return true;
            }
            string name = Columns[cell.ColumnIndex].Name;
            // An editor open on the cell measured its typing against the value it replaced: it is closed without sending
            // it, as SetRowPending does, so the cell, the row and the glyph all hold Excel's value (#984's gate).
            if (IsCurrentCellInEditMode && CurrentCell == cell) EndEditing();
            row.Set(name, excelValue);
            cell.Value = excelValue;
            _pending.Remove(cell);
            // The frame's room goes with the wait (#147 S4): RefreshCell below lays the column out and pads the cell again.
            SetAnswer(row, name, new Mark(Severity.Error, Prefixed(Severity.Error, message), message));
            RefreshCell(cell);
            Recompute();
            RowChanged(cell.OwningRow);
            Announce(Prefixed(Severity.Error, message));
            return true;
        }

        /// <summary>
        /// A delete Excel refused: the row no longer waits, and carries the message as an error until the user next changes
        /// the row or asks to delete it again (#147 S5). On a row the window's filter keeps off the grid
        /// (<see cref="RowFilter"/>), the refusal is listed (<see cref="TableProblems"/>) until the filter shows the row, and
        /// is on its first cell then. False when the editor no longer holds the row. The message is said once (#147 item 4).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        /// <exception cref="ArgumentException">The message is blank.</exception>
        public bool ShowRefusedDelete(TableEditorRow row, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A refusal needs its message.", nameof(message));
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null && !_hidden.Contains(row)) return false;
            row.Pending = RowPending.None;
            SetAnswer(row, RowAnswer, new Mark(Severity.Error, Prefixed(Severity.Error, message), message));
            if (gridRow != null) RowChanged(gridRow);
            Announce(_words.RowPrefixed(Severity.Error, message));
            return true;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // A read (Bind) keeps what waits

        /// <summary>A glyph's words and how grave it is.</summary>
        private sealed class Mark
        {
            public Mark(Severity severity, string text, string message)
            {
                Severity = severity;
                Text = text;
                Message = message;
            }

            public Severity Severity { get; }

            /// <summary>The words on the glyph, the role's prefix first.</summary>
            public string Text { get; }

            /// <summary>The message as it was given, without its prefix: what <see cref="TableEditor.TableProblems"/> lists for a row the filter hides.</summary>
            public string Message { get; }
        }

        /// <summary>What waits in the grid when a read comes, by row and header, to be shown again on the rows it finds (#147 N1, O5).</summary>
        private sealed class Waits
        {
            public readonly Dictionary<TableEditorRow, List<string>> Cells = new Dictionary<TableEditorRow, List<string>>();
            // A refused cell's header and words, by its row: the one the grid shows, and those on hidden rows.
            public readonly Dictionary<TableEditorRow, KeyValuePair<string, string>> Refusals = new Dictionary<TableEditorRow, KeyValuePair<string, string>>();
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
            // A row the filter hides keeps its waits by header, with no cell to stand on.
            foreach (KeyValuePair<TableEditorRow, HashSet<string>> hidden in _hiddenWaits) waits.Cells[hidden.Key] = new List<string>(hidden.Value);
            foreach (KeyValuePair<TableEditorRow, KeyValuePair<string, string>> hidden in _hiddenRefusals) waits.Refusals[hidden.Key] = hidden.Value;
            var refused = _refusal?.OwningRow?.Tag as TableEditorRow;
            if (refused != null) waits.Refusals[refused] = new KeyValuePair<string, string>(Columns[_refusal.ColumnIndex].Name, _refusalText);
            return waits;
        }

        /// <summary>
        /// The read's values on a row it found again, shown or hidden by the window's filter, but a cell still waiting for
        /// Excel keeps the value the window sent (#147 N1); a row the read now holds no longer waits to be added.
        /// </summary>
        private static void Refresh(TableEditorRow row, RowSnapshot read, Dictionary<string, CellValue> values, Waits waits)
        {
            List<string> waiting;
            waits.Cells.TryGetValue(row, out waiting);
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                if (waiting == null || !waiting.Contains(value.Key, TableHeaders.Comparer)) row.Set(value.Key, value.Value);
            }
            row.Key = read.Key ?? string.Empty;
            row.SheetRow = read.SheetRow;
            if (row.Pending == RowPending.Added) row.Pending = RowPending.None;
        }

        /// <summary>
        /// On the rows the read found again: the waiting cells, the stage-1 refusal with the text kept in its editor (#147
        /// item 13), and Excel's refusals (#147 S5). A row the read did not find loses them; one the window's filter hides
        /// keeps them as a shown one does, its waits and its stage-1 refusal by header and Excel's refusals on the row.
        /// </summary>
        private void RestoreWaits(Waits waits)
        {
            foreach (TableEditorRow gone in _answers.Keys.Where(r => !_gridRowOf.ContainsKey(r) && !_hidden.Contains(r)).ToList()) _answers.Remove(gone);
            // Every wait first, then each cell's own padding. The columns' room is not laid out here: Bind lays every column out
            // once after this (FitColumns), and that pads the waiting cells of a column that takes room (#1143's gate).
            List<DataGridViewCell> restored = waits.Cells.Where(row => _gridRowOf.ContainsKey(row.Key))
                                                .SelectMany(row => row.Value.Select(header => CellOf(row.Key, header))).ToList();
            foreach (DataGridViewCell cell in restored) _pending.Add(cell);
            foreach (DataGridViewCell cell in restored) PadCell(cell);
            // A row the filter hides has no cell to mark: its waits are kept by header until it is shown again.
            foreach (KeyValuePair<TableEditorRow, List<string>> hidden in waits.Cells.Where(row => !_gridRowOf.ContainsKey(row.Key) && _hidden.Contains(row.Key)))
                _hiddenWaits.Add(hidden.Key, new HashSet<string>(hidden.Value, TableHeaders.Comparer));
            foreach (KeyValuePair<TableEditorRow, Dictionary<string, Mark>> answers in _answers.Where(a => _gridRowOf.ContainsKey(a.Key)))
            {
                foreach (string header in answers.Value.Keys.Where(h => h != RowAnswer)) RefreshCell(CellOf(answers.Key, header));
            }
            _hiddenRefusals.Clear();
            foreach (KeyValuePair<TableEditorRow, KeyValuePair<string, string>> refused in waits.Refusals)
            {
                if (_hidden.Contains(refused.Key)) _hiddenRefusals.Add(refused.Key, refused.Value);
                else if (_refusal == null && _gridRowOf.ContainsKey(refused.Key))
                {
                    _refusal = CellOf(refused.Key, refused.Value.Key);
                    _refusalText = refused.Value.Value;
                    RefreshCell(_refusal);
                }
            }
        }

        /// <summary>
        /// Pairs each row of a read with the row the editor held it as, shown or kept off the grid by the window's filter
        /// (<see cref="RowFilter"/>), or with <c>null</c> for a row it did not hold (#147 N1): first by key; then a row added
        /// in the window that the read holds under the key its values make, so it is never shown twice; then a row
        /// whose key was blank, on the same sheet row, where the read's key is blank too or is the one its own values make, so
        /// a name typed after the row's other values leaves the user on their row (#1925). A read row under another key than the row
        /// the grid showed on its sheet row is another row, such as a pile deleted in Excel and another typed into its row
        /// (#147 S1): the old row's waits go with it.
        /// </summary>
        private List<KeyValuePair<RowSnapshot, TableEditorRow>> MatchRead(TableSnapshot snapshot, List<TableEditorRow> before)
        {
            var claimed = new HashSet<TableEditorRow>();
            var match = new TableEditorRow[snapshot.Rows.Count];
            Func<int, string> keyOf = i => snapshot.Rows[i].Key ?? string.Empty;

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
            var bySheetRow = new Dictionary<int, TableEditorRow>();
            foreach (TableEditorRow row in before.Where(r => !r.IsNew && r.Key.Length == 0))
            {
                if (!bySheetRow.ContainsKey(row.SheetRow)) bySheetRow.Add(row.SheetRow, row);
            }

            TableEditorRow found;
            for (int i = 0; i < match.Length; i++)
            {
                if (keyOf(i).Length > 0 && byKey.TryGetValue(keyOf(i), out found) && claimed.Add(found)) match[i] = found;
            }
            for (int i = 0; i < match.Length; i++)
            {
                if (match[i] == null && keyOf(i).Length > 0 && addedByKey.TryGetValue(keyOf(i), out found) && claimed.Add(found)) match[i] = found;
            }
            for (int i = 0; i < match.Length; i++)
            {
                if (match[i] != null || !bySheetRow.TryGetValue(snapshot.Rows[i].SheetRow, out found)) continue;
                if (keyOf(i).Length > 0 && !TableReading.KeyComparer.Equals(keyOf(i), TableReading.KeyOf(_schema, found.Values))) continue;
                if (claimed.Add(found)) match[i] = found;
            }
            return snapshot.Rows.Select((read, i) => new KeyValuePair<RowSnapshot, TableEditorRow>(read, match[i])).ToList();
        }

        /// <summary>
        /// The read's problems where they stand: on a row's cell, or on the row; on a column's header; else the table's own
        /// (<see cref="TableProblems"/>), as one on a row the window's filter hides is, on no cell. A missing optional column
        /// is a warning (#339); every other problem an error, as every view of the read says it
        /// (<see cref="TableFindings.SeverityOf"/>, #1074).
        /// </summary>
        private void ShowProblems(IEnumerable<TableProblem> problems)
        {
            foreach (TableProblem problem in problems)
            {
                Severity severity = TableFindings.SeverityOf(problem);
                DataGridViewColumn column = ColumnOf(problem.Header);
                // Only the rows the grid shows are looked through: a row the read holds but the filter hid (RowFilter) is in
                // none, so its problem goes to the table's, as one of a row the read no longer holds. The problem keeps its
                // own message and its key, which says which row it is on; it colours no cell until the filter shows the row.
                TableEditorRow row = problem.SheetRow > 0 ? _rows.FirstOrDefault(r => !r.IsNew && r.SheetRow == problem.SheetRow) : null;
                if (row != null) SetFinding(row, column == null ? null : column.Name, severity, problem.Message);
                else if (problem.SheetRow <= 0 && column != null)
                {
                    if (!_columnFindings.ContainsKey(column.Name)) _columnFindings.Add(column.Name, new Mark(severity, _words.Prefixed(problem), problem.Message));
                }
                else _tableProblems.Add(problem);
            }
            RefreshHeaders();
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The inside

        /// <summary>The message after its severity's prefix, as the grid and its record say every finding (#1074).</summary>
        private string Prefixed(Severity severity, string message) => _words.Prefixed(severity, message);

        private DataGridViewRow GridRowOf(TableEditorRow row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            DataGridViewRow gridRow;
            return _gridRowOf.TryGetValue(row, out gridRow) ? gridRow : null;
        }

        /// <summary>The cell of a row the grid shows, or <c>null</c> for a row it does not show, hidden by the window's filter or gone.</summary>
        private DataGridViewCell ShownCell(TableEditorRow row, string header)
        {
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return null;
            DataGridViewColumn column = ColumnOf(header) ?? throw new ArgumentException("The editor has no column '" + header + "'.", nameof(header));
            return gridRow.Cells[column.Index];
        }

        /// <summary>
        /// <see cref="SetPending"/> for a row the window's filter keeps off the grid (<see cref="RowFilter"/>), which has no
        /// cell to mark: the wait is kept on the row by header, or ends there, and the cell shows it once the row is shown
        /// again (<see cref="RestoreWaits"/>). False when the editor no longer holds the row at all.
        /// </summary>
        /// <exception cref="ArgumentException">The editor has no such column.</exception>
        private bool SetHiddenPending(TableEditorRow row, string header, bool pending)
        {
            if (!_hidden.Contains(row)) return false;
            string name = ColumnOf(header)?.Name ?? throw new ArgumentException("The editor has no column '" + header + "'.", nameof(header));
            HashSet<string> waiting;
            if (pending)
            {
                bool waitedBefore = AnyWaiting;
                if (!_hiddenWaits.TryGetValue(row, out waiting)) _hiddenWaits.Add(row, waiting = new HashSet<string>(TableHeaders.Comparer));
                waiting.Add(name);
                if (!waitedBefore) Announce(_words.Waiting);
            }
            else if (_hiddenWaits.TryGetValue(row, out waiting))
            {
                waiting.Remove(name);
                if (waiting.Count == 0) _hiddenWaits.Remove(row);
            }
            return true;
        }

        /// <summary>
        /// A row the window's filter hides leaves the editor, as <see cref="RemoveRow"/> takes a shown one out of the grid:
        /// with its wait and Excel's refusals.
        /// </summary>
        private void DropHidden(TableEditorRow row)
        {
            _hidden.Remove(row);
            _hiddenWaits.Remove(row);
            _hiddenRefusals.Remove(row);
            _answers.Remove(row);
        }

        private DataGridViewCell CellOf(TableEditorRow row, string header) => _gridRowOf[row].Cells[Columns[header].Index];

        private void SetAnswer(TableEditorRow row, string header, Mark answer)
        {
            Dictionary<string, Mark> answers;
            if (!_answers.TryGetValue(row, out answers)) _answers[row] = answers = new Dictionary<string, Mark>(TableHeaders.Comparer);
            answers[header] = answer;
        }

        private Mark AnswerOf(TableEditorRow row, string header)
        {
            Dictionary<string, Mark> answers;
            Mark answer;
            return row != null && _answers.TryGetValue(row, out answers) && answers.TryGetValue(header, out answer) ? answer : null;
        }

        /// <summary>A cell's glyph: Excel's refusal of it, else the read's finding.</summary>
        private Mark MarkOf(DataGridViewCell cell)
        {
            Mark answer = cell.ColumnIndex < 0 ? null : AnswerOf(cell.OwningRow?.Tag as TableEditorRow, Columns[cell.ColumnIndex].Name);
            if (answer != null) return answer;
            Mark module = Get(_moduleCells, cell);
            // A list column's off-list warning gives way to a module's finding on its cell, as to one set (SetFinding).
            Mark read = module != null && _offList.Contains(cell) ? null : Get(_findings, cell);
            return Joined(read, module);
        }

        /// <summary>
        /// The user changed a cell of the row, or asked to delete the row (<paramref name="header"/> <c>null</c>): Excel's
        /// refusal of that cell and the row's own have been acted on, so their glyphs go (#147 S5).
        /// </summary>
        private void EndAnswers(TableEditorRow row, string header)
        {
            // The cell's new value may be on its list, or off it (SetList).
            MarkOffList(row, header);
            Dictionary<string, Mark> answers;
            if (!_answers.TryGetValue(row, out answers)) return;
            bool cell = header != null && answers.Remove(header);
            bool own = answers.Remove(RowAnswer);
            if (answers.Count == 0) _answers.Remove(row);
            DataGridViewRow gridRow = GridRowOf(row);
            if ((!cell && !own) || gridRow == null) return;
            if (cell) RefreshCell(CellOf(row, header));
            RowChanged(gridRow);
        }

        /// <summary>
        /// A cell's glyph and words: the stage-1 refusal, else Excel's refusal, else the read's finding. Its column keeps the
        /// glyph's room (<see cref="PadCell"/>).
        /// </summary>
        private void RefreshCell(DataGridViewCell cell) => RefreshCells(new[] { cell });

        /// <summary>
        /// <see cref="RefreshCell"/> for many cells: every glyph first, then each column laid out once, as a column's room
        /// looks at all its rows (#984's gate: a column of 5,000 glyphs cleared one by one cost 12.5 M row visits).
        /// </summary>
        private void RefreshCells(IReadOnlyCollection<DataGridViewCell> cells)
        {
            List<DataGridViewCell> own = cells.Where(c => c.DataGridView == this).ToList();
            foreach (DataGridViewCell cell in own) cell.ErrorText = GlyphOf(cell);
            foreach (DataGridViewColumn column in own.Select(c => c.OwningColumn).Distinct()) RoomForColumn(column, takeBack: false);
            foreach (DataGridViewCell cell in own) PadCell(cell);
        }

        /// <summary>
        /// After a row's state changed: the row's own refusal or finding, on its first cell (<see cref="GlyphOf"/>); the row's
        /// gravest finding, for its colour; the lock of a row waiting to be deleted; its tooltips; and the row drawn again.
        /// </summary>
        private void RowChanged(DataGridViewRow gridRow)
        {
            var row = gridRow?.Tag as TableEditorRow;
            if (row == null || gridRow.DataGridView != this) return;
            Mark own = RowMarkOf(row);
            List<Mark> cells = gridRow.Cells.Cast<DataGridViewCell>().OrderBy(c => Columns[c.ColumnIndex].DisplayIndex)
                                      .Select(MarkOf).Where(m => m != null).ToList();
            ShowRowMark(gridRow);

            List<Mark> all = own == null ? cells : cells.Concat(new[] { own }).ToList();
            if (all.Count == 0) _rowKind.Remove(row);
            else _rowKind[row] = all.Max(m => m.Severity);
            LockIfDeleting(gridRow);
            foreach (DataGridViewCell cell in gridRow.Cells) cell.ToolTipText = ToolTipOf(cell.ColumnIndex, gridRow.Index) ?? string.Empty;
            InvalidateRow(gridRow.Index);
        }

        // What stands on the row as a whole: Excel's refusal of it, else the read's finding and the module's.
        private Mark RowMarkOf(TableEditorRow row) => AnswerOf(row, RowAnswer) ?? Joined(Get(_rowFindings, row), Get(_moduleRows, row));

        /// <summary>
        /// The words of a cell's glyph: the stage-1 refusal, else what stands on the row as a whole, on the row's first cell, as
        /// the row has no header to show it (#1698), and then the cell's own. "Row error:" tells the two apart.
        /// </summary>
        private string GlyphOf(DataGridViewCell cell)
        {
            if (cell == _refusal) return _refusalText;
            var row = cell.OwningRow?.Tag as TableEditorRow;
            bool first = Keyed && row != null && cell.OwningColumn == Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            string words = MarkOf(cell)?.Text ?? string.Empty;
            Mark whole = first ? RowMarkOf(row) : null;
            if (whole == null) return words;
            string rowWords = _words.RowPrefixed(whole.Severity, whole.Message);
            return words.Length == 0 ? rowWords : rowWords + "\n" + words;
        }

        // The gravest of what GlyphOf's words say.
        private Severity SeverityOf(DataGridViewCell cell)
        {
            if (cell == _refusal) return Severity.Error;
            Severity own = MarkOf(cell)?.Severity ?? Severity.Warning;
            var row = cell.OwningRow?.Tag as TableEditorRow;
            bool first = Keyed && row != null && cell.OwningColumn == Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            Mark whole = first ? RowMarkOf(row) : null;
            return whole != null && whole.Severity > own ? whole.Severity : own;
        }

        // Puts the row's own mark on its first cell. The column is laid out once, for the first glyph it gets: a read may mark
        // every row, and a column's room looks at all of them (#984's gate).
        private void ShowRowMark(DataGridViewRow gridRow)
        {
            DataGridViewColumn first = Keyed ? Columns.GetFirstColumn(DataGridViewElementStates.Visible) : null;
            if (first == null) return;
            DataGridViewCell cell = gridRow.Cells[first.Index];
            string words = GlyphOf(cell);
            if (cell.ErrorText == words) return;
            cell.ErrorText = words;
            if (words.Length > 0 && ColumnRoom(first) == 0) RoomForColumn(first, takeBack: false);
            PadCell(cell);
        }

        /// <summary>
        /// A row waiting to be deleted takes no edit (#147 N10); the grid's own read-only stays as <see cref="SetReadOnly"/>
        /// set it. The row's flag is set only when it changes: WinForms validates the cell being edited on every set, and a
        /// refusal there would set it again.
        /// </summary>
        private void LockIfDeleting(DataGridViewRow gridRow)
        {
            if (_readOnlyReason != null) return;
            var row = gridRow.Tag as TableEditorRow;
            bool locked = row != null && row.Pending == RowPending.Deleted;
            if (gridRow.ReadOnly != locked) gridRow.ReadOnly = locked;
        }

        /// <summary>Takes a row out of the grid with everything that stands on it.</summary>
        private void RemoveRow(TableEditorRow row)
        {
            DataGridViewRow gridRow = GridRowOf(row);
            if (gridRow == null) return;
            if (IsCurrentCellInEditMode && CurrentCell.RowIndex == gridRow.Index) EndEditing();
            foreach (DataGridViewCell cell in gridRow.Cells)
            {
                // While the cell is still the grid's (#147 S4): its own room goes, its column keeps its room, as it keeps a gone
                // glyph's (#147 round 7).
                if (_pending.Remove(cell))
                {
                    RoomForColumn(cell.OwningColumn, takeBack: false);
                    PadCell(cell);
                }
                _findings.Remove(cell);
                _offList.Remove(cell);
                _moduleCells.Remove(cell);
                if (_refusal == cell) ClearRefusal();
            }
            _rowFindings.Remove(row);
            _moduleRows.Remove(row);
            _answers.Remove(row);
            _rowKind.Remove(row);
            _gridRowOf.Remove(row);
            _rows.Remove(row);
            Rows.Remove(gridRow);
            Recompute();
            // No tooltip changes: a cell's tooltip leaves with its row, and nothing the rows that stay show depends on it.
        }

        /// <summary>The cells that show a glyph, or will once their state is drawn: each keeps its column's room (#147 S2).</summary>
        private IEnumerable<DataGridViewCell> GlyphCells()
        {
            IEnumerable<DataGridViewCell> answered = _answers.Where(a => _gridRowOf.ContainsKey(a.Key))
                                                             .SelectMany(a => a.Value.Keys.Where(h => h != RowAnswer).Select(h => CellOf(a.Key, h)));
            IEnumerable<DataGridViewCell> refused = _refusal != null && _refusal.DataGridView == this ? new[] { _refusal } : Enumerable.Empty<DataGridViewCell>();
            return _findings.Keys.Concat(_moduleCells.Keys).Concat(answered).Concat(refused).Where(c => c.DataGridView == this).Distinct();
        }

        /// <summary>
        /// A row's colour, the owner's «(B)» (#147 -7768873517): waiting to be added or deleted first, then its gravest
        /// finding; <c>null</c> for none, and under a contrast theme, which keeps Windows' colours (#147 N4).
        /// </summary>
        private Color? RoleOf(TableEditorRow row)
        {
            if (row.Pending == RowPending.Added) return _colours.Added;
            if (row.Pending == RowPending.Deleted) return _colours.Deleted;
            Severity severity;
            if (!_rowKind.TryGetValue(row, out severity)) return null;
            return severity == Severity.Error ? _colours.Error : _colours.Warning;
        }

        /// <summary>
        /// The answers' part of a cell's look: a row's text in its role's colour, struck through while it waits to be deleted,
        /// and a waiting cell in Supabase's waiting fill, kept when it is selected (#147 N3).
        /// </summary>
        private void FormatAnswers(DataGridViewCellFormattingEventArgs e, TableEditorRow row, bool italic)
        {
            Color? role = RoleOf(row);
            if (role.HasValue) e.CellStyle.ForeColor = role.Value;
            if (row.Pending == RowPending.Deleted) e.CellStyle.Font = italic ? ItalicStruck() : Struck();
            if (HighContrast || !_pending.Contains(Rows[e.RowIndex].Cells[e.ColumnIndex])) return;
            e.CellStyle.BackColor = e.CellStyle.SelectionBackColor = _colours.WaitingBack;
            e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = _colours.WaitingFore;
        }

        /// <summary>
        /// Draws a row's leading edge in its role's colour on its first cell on screen (grid.css@86c813ec:66-69, 87-90), with
        /// a gutter in the row's background beside it when selected, so the edge is seen on the colour it was measured on;
        /// and a selected waiting cell's frame (#147 N3). Under a contrast theme, which keeps Windows' colours (#147 N4), only
        /// an added row has an edge, in WindowText on a Window gutter, and a waiting cell is framed selected or not, in
        /// WindowText or HighlightText when it is selected, 2 px in from the grid lines (#147 S4). False when the cell has
        /// neither.
        /// </summary>
        private bool PaintAnswers(DataGridViewCellPaintingEventArgs e, bool paintCell)
        {
            var row = Rows[e.RowIndex].Tag as TableEditorRow;
            if (row == null) return false;
            // A selection the grid does not draw (record row 10) frames and edges the cell as an unselected one.
            bool selected = SelectionFillsAt(e.RowIndex, e.ColumnIndex);
            bool waiting = _pending.Contains(Rows[e.RowIndex].Cells[e.ColumnIndex]);
            bool leading = Columns[e.ColumnIndex] == Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            // A contrast theme has no role colour: only an added row's edge, in WindowText (#147 N4).
            Color? edge = HighContrast ? (row.Pending == RowPending.Added ? SystemColors.WindowText : (Color?)null) : RoleOf(row);
            bool framed = waiting && HighContrast;
            if (!(edge.HasValue && leading) && !framed) return false;

            if (paintCell) e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
            var cell = new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1);
            if (framed)
            {
                Rectangle at = Rectangle.Inflate(cell, -Scaled(ContrastFrameGap), -Scaled(ContrastFrameGap));
                using (var pen = new Pen(selected ? SystemColors.HighlightText : SystemColors.WindowText, Scaled(ContrastFrameWidth)) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
                    e.Graphics.DrawRectangle(pen, at.X, at.Y, at.Width - 1, at.Height - 1);
            }
            if (edge.HasValue && leading)
            {
                int w = Scaled(RowEdgeWidth);
                if (selected)
                {
                    Color background = HighContrast ? SystemColors.Window : _colours.Background;
                    using (var gutter = new SolidBrush(background)) e.Graphics.FillRectangle(gutter, cell.X, cell.Y, w * 2, cell.Height);
                }
                using (var brush = new SolidBrush(edge.Value)) e.Graphics.FillRectangle(brush, cell.X, cell.Y, w, cell.Height);
            }
            e.Handled = true;
            return true;
        }

        private Font Struck() => _struck ?? (_struck = new Font(Font, FontStyle.Strikeout));

        private Font ItalicStruck() => _italicStruck ?? (_italicStruck = new Font(Font, FontStyle.Italic | FontStyle.Strikeout));

        /// <summary>The fonts made from the grid's font, made again from the next one.</summary>
        private void DisposeAnswerFonts()
        {
            _struck?.Dispose();
            _italicStruck?.Dispose();
            _struck = _italicStruck = null;
        }
    }
}
