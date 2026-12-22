using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.Automation;
using mbi.platform.editing;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>
    /// The access part of the editor, W-S7's fourth (#147 item 4, «findings, refusals and waiting reach only the mouse»):
    /// what the grid says to a screen reader without moving focus. A refusal, a refused paste, clear or delete, the
    /// read-only reason, Excel's answers and the first wait are each said once, as UI Automation notifications that
    /// Narrator reads (SHEET.md, "UI Automation read": kind Other, ImportantMostRecent). And what each cell, row and header
    /// is called, and says besides its value (#147 items 3 and 24, N11 and N13).
    /// </summary>
    public partial class TableEditor
    {
        /// <summary>The last words the editor said to UI Automation, or <c>null</c>: what a test reads back.</summary>
        internal string LastAnnouncement { get; private set; }

        /// <summary>How many announcements the editor made: what a test counts to see a word said once.</summary>
        internal int Announcements { get; private set; }

        /// <summary>Whether Windows took the last announcement: false while the grid has no handle.</summary>
        internal bool LastAnnouncementRaised { get; private set; }

        /// <summary>
        /// A batch Excel took only in part (#555's PartlyWritten): the parts it wrote are already ended with
        /// <see cref="EndPending"/> and <see cref="EndRowPending"/>, and the part it refused is shown with
        /// <see cref="ShowConflict"/> or <see cref="ShowRefusedDelete"/>. This says so once, in words, "Error:" first.
        /// </summary>
        public void ShowPartlyWritten() => Announce(Prefixed(Severity.Error, _words.PartlyWritten));

        /// <summary>Whether a cell or a row waits for Excel now: a wait is said only when the grid goes from none to one.</summary>
        private bool AnyWaiting => _pending.Count > 0 || _rows.Any(r => r.Pending != RowPending.None);

        /// <summary>
        /// A row's name to a screen reader: its key as Excel shows it, for the row and its header (#147 N11), where Windows
        /// says "Row" and a zero-based index; <c>null</c>, Windows' own, for a table without keys, whose one row needs none.
        /// </summary>
        internal string RowName(int rowIndex)
        {
            string key = ShownKey(rowIndex);
            // #1377's mock, round 3: the «*» row is named by its words, «New zone», as it shows them. Main names it as a row
            // without a key, "[words pending #296]".
            if (GridLookMock.On && key != null && !string.IsNullOrEmpty(NewRowWords) && NewRowLine != null && ReferenceEquals(TableRowAt(rowIndex), NewRowLine))
                return NewRowWords;
            return key == null ? null : key.Length == 0 ? _words.UnnamedRow : key;
        }

        /// <summary>A row's key as Excel shows it, "" while it is blank; <c>null</c> for a table without keys or no such row.</summary>
        private string ShownKey(int rowIndex)
        {
            TableEditorRow row = Keyed ? TableRowAt(rowIndex) : null;
            return row == null ? null : TableReading.DisplayKey(TableReading.KeyOf(_schema, row.Values));
        }

        /// <summary>A cell's name to a screen reader: its column's header and its row's key, "Easting, A-02" (#147 N11).</summary>
        internal string CellName(int columnIndex, int rowIndex)
        {
            if (columnIndex < 0 || columnIndex >= Columns.Count || rowIndex < 0) return null;
            string row = RowName(rowIndex);
            string header = Columns[columnIndex].HeaderText;
            return row == null ? header : header + ", " + row;
        }

        /// <summary>A column header's name where its words do not say it: the × column's, "Delete" (#147 N13); else <c>null</c>.</summary>
        internal string ColumnHeaderName(int columnIndex) =>
            columnIndex >= 0 && columnIndex < Columns.Count && Columns[columnIndex].Name == DeleteColumnName ? _words.DeleteColumn : null;

        /// <summary>
        /// What a cell says to a screen reader besides its value: everything the grid shows of it only by a glyph, a colour
        /// or italics. Its finding or refusal, that it waits for Excel, that its row was added, or deleted and so takes no
        /// change (#147 N10), and where an italic value comes from (#147 items 4 and 24). <c>null</c> when it says nothing.
        /// </summary>
        internal string DescribeCell(int columnIndex, int rowIndex)
        {
            if (columnIndex < 0 || columnIndex >= Columns.Count || rowIndex < 0 || rowIndex >= Rows.Count) return null;
            DataGridViewCell cell = Rows[rowIndex].Cells[columnIndex];
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(cell.ErrorText)) parts.Add(cell.ErrorText);
            if (_pending.Contains(cell)) parts.Add(_words.Waiting);
            TableEditorRow row = TableRowAt(rowIndex);
            if (row != null && row.Pending == RowPending.Added) parts.Add(_words.AddedRow);
            if (row != null && row.Pending == RowPending.Deleted)
            {
                parts.Add(_words.DeletedRow);
                parts.Add(_words.DeletingRowLocked);
            }
            string italic = ItalicDescription(columnIndex, rowIndex);
            if (italic != null) parts.Add(italic);
            return parts.Count == 0 ? null : string.Join(" ", parts);
        }

        /// <summary>
        /// Says <paramref name="text"/> to UI Automation as a notification, which Narrator reads without moving focus
        /// (<see cref="AccessibleObject.RaiseAutomationNotification"/>, .NET Framework 4.8 on Windows 10 1709 and later).
        /// Before the grid has a handle nothing is raised; the words are still kept as the last announcement.
        /// </summary>
        private void Announce(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            LastAnnouncement = text;
            Announcements++;
            LastAnnouncementRaised = IsHandleCreated && AccessibilityObject.RaiseAutomationNotification(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text);
        }
    }
}
