using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>
    /// The «*» new-row line (#1277 part 3, #1285 rule 6): one blank row the window keeps at the end of the table, never
    /// Windows' own new-row line (<see cref="DataGridView.AllowUserToAddRows"/> stays false). It is a row the window added
    /// (<see cref="TableEditorRow.IsNew"/>) like any other, so it sends nothing until it has a value (<see cref="TableEdits"/>);
    /// once it has one it is an ordinary added row, and a fresh blank «*» row follows it. A read keeps it at the end, as it
    /// keeps every added row Excel does not hold yet.
    /// </summary>
    public partial class TableEditor
    {
        /// <summary>The star the new-row line begins with: in the left column where there is one (<see cref="ShowsRowMarks"/>), else in its first cell.</summary>
        internal const string NewRowMark = "*";

        private bool _newRowLineOn;
        private TableEditorRow _newRowLine;
        private string _newRowText;

        /// <summary>
        /// The new-row line's grey words, such as "New pile", which run on over its blank cells as concept v26's do (the owner's
        /// answer 2 on #1698, -7980693728). Null for the star alone.
        /// </summary>
        internal string NewRowText
        {
            get => _newRowText;
            set
            {
                if (_newRowText == value) return;
                _newRowText = value;
                Invalidate();
            }
        }

        /// <summary>Whether the table ends in the «*» new-row line (<see cref="KeepNewRowLine"/>).</summary>
        internal bool NewRowLineOn
        {
            get => _newRowLineOn;
            set
            {
                if (_newRowLineOn == value) return;
                _newRowLineOn = value;
                KeepNewRowLine();
            }
        }

        /// <summary>The «*» row the table ends in now, or null where it has none.</summary>
        internal TableEditorRow NewRowLine => IsNewRowLine(_newRowLine) ? _newRowLine : null;

        /// <summary>The rows other than the «*» row.</summary>
        internal int RowsOtherThanNewRowLine => RowCount - (NewRowLine != null ? 1 : 0);

        /// <summary>
        /// Keeps exactly one «*» row at the end while the line is on, and none while it is off, while the table is read or
        /// while it cannot be changed. A «*» row that took a value stays as the added row it now is, and a blank one follows.
        /// The current cell stays where it is.
        /// </summary>
        internal void KeepNewRowLine()
        {
            bool wanted = _newRowLineOn && !_loading && _readOnlyReason == null;
            TableEditorRow star = _newRowLine;
            if (star != null && GridRowOf(star) != null && !IsNewRowLine(star))
            {
                // It took a value (or Excel holds it now): an ordinary row from here on.
                GridRowOf(star).HeaderCell.Value = null;
                star = null;
            }
            else if (star != null && GridRowOf(star) == null)
            {
                star = null;
            }
            if (!wanted)
            {
                if (star != null) RemoveRow(star);
                _newRowLine = null;
                return;
            }
            if (star != null && _rows.Count > 0 && ReferenceEquals(_rows[_rows.Count - 1], star))
            {
                _newRowLine = star;
                GridRowOf(star).HeaderCell.Value = NewRowMark;
                return;
            }
            // None, or not the last: a blank one at the end.
            if (star != null) RemoveRow(star);
            star = NewRow(new Dictionary<string, CellValue>(TableHeaders.Comparer));
            AddRow(star, -1);
            _newRowLine = star;
            GridRowOf(star).HeaderCell.Value = NewRowMark;
            Recompute();
            ApplyTips();
        }

        /// <summary>Where a row the page's button adds goes: before the «*» row, or after the last row where there is none.</summary>
        internal int AddedRowPosition()
        {
            TableEditorRow star = NewRowLine;
            return star == null ? -1 : _rows.IndexOf(star);
        }

        private bool IsNewRowLineAt(int rowIndex)
        {
            TableEditorRow row = TableRowAt(rowIndex);
            return row != null && row == NewRowLine;
        }

        // The new row's star and words: grey as an inherited value is, and as readable on the current row (#1698 -7980782972).
        private Color NewRowColour(int rowIndex) =>
            CurrentRowShownAt(rowIndex) ? _colours.CurrentRowInherited : _colours.LookOf(ValueKind.Inherited).Text;

        /// <summary>
        /// A cell of the new-row line: its ground, and its part of the line's words, which start in the row's first cell and run
        /// on over the blank cells after it. The line has no ×: there is no row yet to delete. The words go, and the star stays,
        /// while they would be cut (<see cref="NewRowWordsCut"/>); no star is drawn under the box a cell is typed in.
        /// </summary>
        private void PaintNewRow(DataGridViewCellPaintingEventArgs e)
        {
            bool delete = Columns[e.ColumnIndex].Name == DeleteColumnName;
            e.Paint(e.ClipBounds, delete ? DataGridViewPaintParts.Background | DataGridViewPaintParts.Border : DataGridViewPaintParts.All);
            e.Handled = true;
            string words = RowHeadersVisible ? _newRowText : (NewRowMark + " " + _newRowText).TrimEnd();
            DataGridViewColumn first = Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            if (delete || string.IsNullOrEmpty(words) || first == null) return;
            if (NewRowWordsCut(e.RowIndex, first, words)) words = RowHeadersVisible ? string.Empty : NewRowMark;
            if (words.Length == 0 || (IsCurrentCellInEditMode && CurrentCellAddress == new Point(e.ColumnIndex, e.RowIndex))) return;
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0 && !SelectionHiddenAt(e.RowIndex, e.ColumnIndex);
            int left = GetColumnDisplayRectangle(first.Index, false).Left + Side;
            var all = new Rectangle(left, e.CellBounds.Y, System.Math.Max(0, ClientSize.Width - left), e.CellBounds.Height - 1);
            GraphicsState before = e.Graphics.Save();
            e.Graphics.SetClip(new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width, e.CellBounds.Height - 1), CombineMode.Intersect);
            TextRenderer.DrawText(e.Graphics, words, Font, all, selected ? e.CellStyle.SelectionForeColor : NewRowColour(e.RowIndex),
                                  TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix
                                  | TextFormatFlags.PreserveGraphicsClipping);
            e.Graphics.Restore(before);
        }

        // Whether something in the line would cut its words, so that a part of them reads as a value beside it: a cell of it is
        // typed in, or the cursor shows on a cell they run over.
        private bool NewRowWordsCut(int rowIndex, DataGridViewColumn first, string words)
        {
            if (CurrentCellAddress.Y != rowIndex) return false;
            if (IsCurrentCellInEditMode) return true;
            if (!SelectionShown) return false;
            int right = GetColumnDisplayRectangle(first.Index, false).Left + Side + TextRenderer.MeasureText(words, Font).Width;
            return GetColumnDisplayRectangle(CurrentCellAddress.X, false).Left < right;
        }

        // A «*» row: one the window added that holds no value and was never sent.
        private bool IsNewRowLine(TableEditorRow row) =>
            row != null && row.IsNew && row.Pending == RowPending.None && row.Values.All(v => v.Value.IsBlank) && GridRowOf(row) != null;
    }
}
