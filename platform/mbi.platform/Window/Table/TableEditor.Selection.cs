using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.validation;
using mbi.window.core;

namespace mbi.platform.window
{
    // The selection and the findings' signs, in the pack's colours (#1887, the owner's words of 2026-12-23). A contrast theme
    // keeps Windows' highlight and its error icon.
    public partial class TableEditor
    {
        private readonly Dictionary<string, Bitmap> _signs = new Dictionary<string, Bitmap>(StringComparer.Ordinal);
        private bool _manySelected;

        /// <summary>Whether the grid draws the cell as selected: selected, and not the current cell of a grid without the keys.</summary>
        private bool SelectionDrawnAt(int rowIndex, int columnIndex) =>
            rowIndex >= 0 && columnIndex >= 0 && Rows[rowIndex].Cells[columnIndex].Selected && !SelectionHiddenAt(rowIndex, columnIndex);

        /// <summary>
        /// Whether a selected cell takes the selection's fill. In a pack the current cell keeps its row's ground, as Excel's
        /// active cell does, and the ring shows it; a row selected whole is filled whole.
        /// </summary>
        private bool SelectionFillsAt(int rowIndex, int columnIndex) =>
            SelectionDrawnAt(rowIndex, columnIndex) && !SelectionUnfilledAt(rowIndex, columnIndex);

        // Whether the cell shows its own ground, not the fill, though it may be selected.
        private bool SelectionUnfilledAt(int rowIndex, int columnIndex) =>
            SelectionHiddenAt(rowIndex, columnIndex)
            || (!HighContrast && rowIndex == CurrentCellAddress.Y && columnIndex == CurrentCellAddress.X
                && (Rows.GetRowState(rowIndex) & DataGridViewElementStates.Selected) == 0);

        /// <summary>
        /// The selection's ring in the pack's <c>ring</c>, the window's focus colour: Supabase rings its grid's selected cell
        /// and fills nothing (grid.css@86c813ec:42-45). Cells selected side by side take one ring round them all, as Excel
        /// draws a range: a cell draws the sides past which nothing is selected. It starts after the row's bar or edge.
        /// </summary>
        private void PaintSelectionRing(DataGridViewCellPaintingEventArgs e)
        {
            if (HighContrast || !SelectionDrawnAt(e.RowIndex, e.ColumnIndex)) return;
            if (!e.Handled) e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
            e.Handled = true;
            DataGridViewColumn column = Columns[e.ColumnIndex];
            DataGridViewColumn before = Columns.GetPreviousColumn(column, DataGridViewElementStates.Visible, DataGridViewElementStates.None);
            DataGridViewColumn after = Columns.GetNextColumn(column, DataGridViewElementStates.Visible, DataGridViewElementStates.None);
            int mark = before == null ? RowMarkWidth(e.RowIndex) : 0;
            bool below = SelectionDrawnAt(Rows.GetNextRow(e.RowIndex, DataGridViewElementStates.Visible), e.ColumnIndex);
            // Over the rows' line too where the range goes on, so that its sides have no gap.
            var at = new Rectangle(e.CellBounds.X + mark, e.CellBounds.Y, e.CellBounds.Width - mark, e.CellBounds.Height - (below ? 0 : 1));
            AnchorStyles sides = AnchorStyles.None;
            if (before == null || !SelectionDrawnAt(e.RowIndex, before.Index)) sides |= AnchorStyles.Left;
            if (after == null || !SelectionDrawnAt(e.RowIndex, after.Index)) sides |= AnchorStyles.Right;
            if (!SelectionDrawnAt(Rows.GetPreviousRow(e.RowIndex, DataGridViewElementStates.Visible), e.ColumnIndex)) sides |= AnchorStyles.Top;
            if (!below) sides |= AnchorStyles.Bottom;
            _colours.DrawRing(e.Graphics, at, _dpi, sides);
        }

        /// <summary>The room the ring, and the row's bar or edge before it, take from a cell's typing box; none in a contrast theme.</summary>
        internal Padding RingRoomOf(DataGridViewCell cell)
        {
            if (HighContrast) return Padding.Empty;
            bool leading = cell.OwningColumn == Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            int w = TableEditorColours.RingWidth(_dpi);
            return new Padding(w + (leading ? RowMarkWidth(cell.RowIndex) : 0), w, w, w);
        }

        /// <summary>In a pack the ring shows the current cell, and Windows' dotted box inside it would be a second frame (#1887).</summary>
        protected override bool ShowFocusCues => HighContrast && base.ShowFocusCues;

        // The width the bar or the role's edge takes at the start of the row's first cell.
        private int RowMarkWidth(int rowIndex)
        {
            TableEditorRow row = TableRowAt(rowIndex);
            if (row != null && RoleOf(row).HasValue) return Scaled(RowEdgeWidth);
            return CurrentRowShownAt(rowIndex) ? Scaled(CurrentBarWidth) : 0;
        }

        /// <inheritdoc />
        protected override void OnSelectionChanged(EventArgs e)
        {
            base.OnSelectionChanged(e);
            // Windows draws again the cells whose state changed; the sides of the cells beside them change too.
            bool many = GetCellCount(DataGridViewElementStates.Selected) > 1;
            if (many || _manySelected) Invalidate();
            _manySelected = many;
        }

        /// <summary>
        /// The sign of a cell's finding: its kind's own, as the banners and the Issues list draw it (#1540), in the room Windows
        /// lays its error icon in, whose tooltip and place stay.
        /// </summary>
        private void PaintSign(DataGridViewCellPaintingEventArgs e, DataGridViewCell cell)
        {
            Rectangle room = cell.ErrorIconBounds;
            if (room.IsEmpty) return;
            Severity severity = SeverityOf(cell);
            Color ground = SelectionFillsAt(e.RowIndex, e.ColumnIndex) ? e.CellStyle.SelectionBackColor : e.CellStyle.BackColor;
            Bitmap sign = Sign(severity, SignColour(severity, ground));
            e.Graphics.DrawImage(sign, e.CellBounds.X + room.X + (room.Width - sign.Width) / 2,
                                 e.CellBounds.Y + room.Y + (room.Height - sign.Height) / 2, sign.Width, sign.Height);
        }

        /// <summary>The kind's colour, or the text's where it is under 3:1 on the cell's ground (WCAG 2.2, 1.4.11), as the Issues list does.</summary>
        internal Color SignColour(Severity severity, Color ground)
        {
            Color colour = severity == Severity.Error ? _colours.Error.Value : _colours.Warning.Value;
            return PackColours.ContrastRatio(colour, ground) >= 3.0 ? colour : _colours.Foreground;
        }

        /// <summary>
        /// The whole of the pack's sign in place of Windows' smaller error icon, so that a finding's tooltip opens over all of
        /// it. It ends where the icon does, in line with the values. A contrast theme keeps Windows' own bounds and icon.
        /// </summary>
        internal Rectangle SignBounds(Rectangle icon)
        {
            if (HighContrast || icon.IsEmpty) return icon;
            int size = Scaled(LucideIcons.Size);
            return new Rectangle(icon.Right - size, icon.Y + (icon.Height - size) / 2, size, size);
        }

        private Bitmap Sign(Severity severity, Color colour)
        {
            string name = BannerBar.IconOf(severity == Severity.Error ? BannerKind.StopsWork : BannerKind.Warning);
            string key = name + "|" + _dpi.ToString(CultureInfo.InvariantCulture) + "|" + colour.ToArgb().ToString(CultureInfo.InvariantCulture);
            Bitmap sign;
            if (!_signs.TryGetValue(key, out sign)) _signs[key] = sign = LucideIcons.Draw(name, colour, _dpi);
            return sign;
        }

        private void DisposeSigns()
        {
            foreach (Bitmap sign in _signs.Values) sign.Dispose();
            _signs.Clear();
        }
    }
}
