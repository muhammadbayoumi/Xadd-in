using System.Collections.Generic;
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
        /// <summary>The «*» in the row header of the new-row line.</summary>
        internal const string NewRowMark = "*";

        private bool _newRowLineOn;
        private TableEditorRow _newRowLine;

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
                GridRowOf(star).HeaderCell.Value = HeaderMark;
                return;
            }
            // None, or not the last: a blank one at the end.
            if (star != null) RemoveRow(star);
            star = NewRow(new Dictionary<string, CellValue>(TableHeaders.Comparer));
            AddRow(star, -1);
            _newRowLine = star;
            GridRowOf(star).HeaderCell.Value = HeaderMark;
            Recompute();
            ApplyTips();
        }

        /// <summary>#1377's mock: the «*» in the row header only where today's row header and today's «*» row are drawn.</summary>
        private static string HeaderMark => !GridLookMock.On || (GridLookMock.RowHeader && GridLookMock.Star == 'B') ? NewRowMark : null;

        /// <summary>Where a row the page's button adds goes: before the «*» row, or after the last row where there is none.</summary>
        internal int AddedRowPosition()
        {
            TableEditorRow star = NewRowLine;
            return star == null ? -1 : _rows.IndexOf(star);
        }

        // A «*» row: one the window added that holds no value and was never sent.
        private bool IsNewRowLine(TableEditorRow row) =>
            row != null && row.IsNew && row.Pending == RowPending.None && row.Values.All(v => v.Value.IsBlank) && GridRowOf(row) != null;
    }
}
