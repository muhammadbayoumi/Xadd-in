using System;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>
    /// A value typed into the table's record (<see cref="TableRecord"/>, #1319): the record's value cell is the window's
    /// place to type, and the value goes through the grid's own commit, so it leaves as a typed cell does
    /// (<see cref="CellEdited"/>, which <see cref="TableEdits"/> sends as one Set). The grid's rules hold: the platform's
    /// check refuses what a cell would refuse, a derived column, one the page fills (<see cref="SetFilled"/>) and a read-only
    /// table take nothing.
    /// </summary>
    public partial class TableEditor
    {
        /// <summary>
        /// Whether a record may type into <paramref name="header"/> of row <paramref name="rowIndex"/>: the table is read,
        /// can be changed now (<see cref="SetReadOnly"/>), something sends what is typed (<see cref="Sends"/>), the row is
        /// there and not waiting to be deleted, and the column is typed: neither derived nor one the page fills
        /// (<see cref="SetFilled"/>), which take nothing in the grid either.
        /// </summary>
        internal bool TakesTyping(int rowIndex, string header)
        {
            if (_loading || _readOnlyReason != null || ReadOnly || !Sends) return false;
            TableEditorRow row = TableRowAt(rowIndex);
            ColumnSpec spec = _schema.FindColumn(header);
            if (row == null || spec == null || row.Pending == RowPending.Deleted) return false;
            return !_derived.ContainsKey(spec.Header) && !_filled.Contains(spec.Header);
        }

        /// <summary>
        /// Whether a value committed here leaves for the workbook: a <see cref="TableEdits"/> listens to
        /// <see cref="CellEdited"/>. A table with no store stays read-only (#1319). The view's own listener
        /// (<see cref="TableView"/>, which keeps the «*» row) sends nothing, so a bare <c>CellEdited != null</c> would not tell.
        /// </summary>
        private bool Sends => CellEdited != null && CellEdited.GetInvocationList().Any(d => d.Target is TableEdits);

        /// <summary>
        /// What the platform's check says of <paramref name="text"/> typed into <paramref name="header"/> of row
        /// <paramref name="rowIndex"/>: the refusal, or null when the cell would take it.
        /// </summary>
        internal TableProblem CheckTyped(int rowIndex, string header, string text)
        {
            TableEditorRow row = TableRowAt(rowIndex) ?? throw new ArgumentOutOfRangeException(nameof(rowIndex));
            ColumnSpec spec = _schema.FindColumn(header) ?? throw new ArgumentException("The table has no column '" + header + "'.", nameof(header));
            return TableReading.CheckCell(_schema, spec.Header, Typed(text, spec), row.Key, row.SheetRow);
        }

        /// <summary>
        /// Commits <paramref name="text"/> typed into <paramref name="header"/> of row <paramref name="rowIndex"/>, as Enter
        /// commits a typed cell: the grid's value changes and <see cref="CellEdited"/> is raised. A value the row holds
        /// already is no edit (#979) and raises nothing. Returns the check's refusal, with nothing changed, or null.
        /// </summary>
        /// <exception cref="InvalidOperationException">The cell takes no typing now (<see cref="TakesTyping"/>).</exception>
        internal TableProblem CommitTyped(int rowIndex, string header, string text)
        {
            if (!TakesTyping(rowIndex, header)) throw new InvalidOperationException("'" + header + "' takes no typing now.");
            TableEditorRow row = TableRowAt(rowIndex);
            ColumnSpec spec = _schema.FindColumn(header);
            CellValue after = Typed(text, spec);
            // OnCellEndEdit's order: a value the row holds already is no edit, before the check.
            CellValue before = row[spec.Header];
            if (after == before) return null;
            TableProblem refused = TableReading.CheckCell(_schema, spec.Header, after, row.Key, row.SheetRow);
            if (refused != null) return refused;
            // The grid's editor on the same cell would send it again as it closes: closed first, without sending.
            if (IsCurrentCellInEditMode && CurrentCell.RowIndex == rowIndex && Columns[CurrentCell.ColumnIndex].Name == spec.Header) EndEditing();
            SetValue(row, spec.Header, after);
            Recompute();
            ApplyTips();
            CellEdited?.Invoke(this, new CellEditedEventArgs(row, spec.Header, before, after));
            return null;
        }
    }
}
