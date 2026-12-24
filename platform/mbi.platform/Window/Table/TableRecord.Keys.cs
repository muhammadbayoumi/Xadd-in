using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;

namespace mbi.platform.window
{
    // Tab from value to value, and a choice's list (#1721).
    internal sealed partial class TableRecord
    {
        // The room a choice keeps for its arrow at its trailing side, logical px: Windows' own arrow width at 96 dpi.
        private const int ArrowRoom = 17;

        // The list box Windows reuses for a section's choices, one a grid, whose handle asks for the pack's look again.
        private TableChoiceBox _choiceBox;

        // A press that began on the arrow of the choice already selected: the click opens its list.
        private DataGridViewCell _arrowPressed;

        /// <summary>
        /// Tab and Shift+Tab go to the next value that takes typing, as in the tables (TableEditor.TabToInputCell), through the
        /// section and on to the next one; past the page's last value, to the window's next control. A value the check refuses
        /// keeps its cell and says why. False, which leaves Windows' own Tab, where no value takes typing.
        /// </summary>
        private bool TabToValue(DataGridView grid, bool back)
        {
            DataGridViewCell from = grid.CurrentCell;
            if (_loading || from == null || !_parts.Any(p => p.Grid.Rows.Cast<DataGridViewRow>().Any(r => TakesTyping(p.Grid, r.Index)))) return false;
            if (grid.IsCurrentCellInEditMode)
            {
                // EndEdit closes the editor without the check a move runs, so the check runs first.
                if (!(from is RecordBoxCell) && !(from is UnitCell) && Refuses(grid, from.RowIndex, from.ColumnIndex, from.EditedFormattedValue as string)) return true;
                if (!grid.EndEdit()) return true;
            }

            int step = back ? -1 : 1;
            int part = _parts.FindIndex(p => p.Grid == grid);
            int row = from.RowIndex;
            while (part >= 0 && part < _parts.Count)
            {
                DataGridView at = _parts[part].Grid;
                for (; row >= 0 && row < at.RowCount; row += step)
                {
                    // A unit selector follows its number, except in earlier workbooks without the unit column.
                    var cells = at.Rows[row].Cells;
                    var unit = cells[UnitName] as UnitCell;
                    bool Ahead(DataGridViewCell cell) => at != grid || row != from.RowIndex || (cell.ColumnIndex - from.ColumnIndex) * step > 0;
                    bool takeUnit = unit != null && Ahead(unit) && CanChoose(unit);
                    bool takeValue = Ahead(cells[ValueName]) && TakesTyping(at, row);
                    if (!takeValue && !takeUnit) continue;
                    // The cell first: a section that takes the focus with none selected goes to its first.
                    at.CurrentCell = takeUnit && (back || !takeValue) ? unit : cells[ValueName];
                    if (at != grid)
                    {
                        at.Focus();
                        ShowCell(at);
                    }
                    return true;
                }
                part += step;
                if (part >= 0 && part < _parts.Count) row = back ? _parts[part].Grid.RowCount - 1 : 0;
            }
            // From the page's own edge, so no section after the last value takes the focus on the way out.
            Form form = FindForm();
            return form != null && form.SelectNextControl(back ? _parts[0].Grid : _parts[_parts.Count - 1].Grid, !back, true, true, true);
        }

        private bool TakesTyping(DataGridView grid, int rowIndex)
        {
            ColumnSpec spec = TypedSpec(grid, rowIndex, grid.Columns[ValueName].Index);
            int row = RowShown();
            return spec != null && row >= 0 && _editor.TakesTyping(row, spec.Header);
        }

        /// <summary>
        /// Lets the box take text and gives it the column's choices, as the tables do (TableEditor.TakeText): the text typed is
        /// the value, never completed to a choice, and the check answers one that is no choice.
        /// </summary>
        private void ShowChoices(TableChoiceBox box, ColumnSpec spec)
        {
            box.DropDownStyle = ComboBoxStyle.DropDown;
            box.AutoCompleteMode = AutoCompleteMode.None;
            string[] choices = spec.Choices.ToArray();
            if (!box.Items.Cast<object>().SequenceEqual(choices))
            {
                box.Items.Clear();
                box.Items.AddRange(choices);
            }
            box.Text = _editBlank ? string.Empty : _editShown;
            if (box != _choiceBox)
            {
                if (_choiceBox != null)
                {
                    _choiceBox.HandleCreated -= AskForNativeField;
                    _choiceBox.MouseWheel -= WheelOverChoice;
                }
                _choiceBox = box;
                box.HandleCreated += AskForNativeField;
                box.MouseWheel += WheelOverChoice;
            }
            ColourChoices();
        }

        // A change to the grid's font or bounds can close its list before we reach the editor.
        private void KeepOpenList(Action change)
        {
            if (_choiceBox == null || _choiceBox.IsDisposed) change();
            else _choiceBox.RestyleList(change);
        }

        // The open list has its own row height and width, independent of the newly scaled grid.
        private void ColourChoices()
        {
            var box = _choiceBox;
            if (box == null || box.IsDisposed) return;
            box.Font = _font;
            ChoiceBoxColours.Apply(box, _colours, _dpi);
            int widest = box.Items.Cast<string>().Select(c => TextRenderer.MeasureText(c, box.Font).Width).DefaultIfEmpty(0).Max();
            box.DropDownWidth = Math.Max(box.Width, widest + Scaled(ArrowRoom));
            AskForNativeField(box, EventArgs.Empty);
        }

        // The wheel over a closed box scrolls the page, as over any other value: Windows would turn it to the next choice.
        private void WheelOverChoice(object sender, MouseEventArgs e)
        {
            if (((ComboBox)sender).DroppedDown) return;
            Wheel(e.Delta);
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
        }

        private void AskForNativeField(object sender, EventArgs e)
        {
            var box = (Control)sender;
            if (_themeApi != null && box.IsHandleCreated) _themeApi.SetDarkField(box.Handle, _editor.DarkNativeLook);
        }

        // A choice keeps its arrow's room selected or not, so selecting it moves no word.
        private void KeepArrowRoom(DataGridViewCell value)
        {
            if (!(value is RecordChoiceCell)) return;
            value.Style.Padding = Padding.Empty;
            Padding padding = value.InheritedStyle.Padding;
            value.Style.Padding = new Padding(padding.Left, padding.Top, Math.Max(padding.Right, Scaled(ArrowRoom)), padding.Bottom);
        }

        // Where the selected choice draws its arrow, in the cell's own coordinates.
        private Rectangle ArrowOf(Size cell)
        {
            int edge = TableEditorColours.RingWidth(_dpi);
            int width = Math.Min(Scaled(ArrowRoom), Math.Max(0, cell.Width - 2 * edge));
            return new Rectangle(cell.Width - edge - width, edge, width, Math.Max(0, cell.Height - 1 - 2 * edge));
        }

        private bool ShowsArrow(DataGridView grid, int rowIndex, int columnIndex) =>
            rowIndex >= 0 && columnIndex >= 0 && grid.CurrentCellAddress == new Point(columnIndex, rowIndex)
            && grid.Rows[rowIndex].Cells[columnIndex] is RecordChoiceCell && TakesTyping(grid, rowIndex);

        private DataGridViewCell ArrowAt(DataGridView grid, DataGridViewCellMouseEventArgs e) =>
            e.Button == MouseButtons.Left && ShowsArrow(grid, e.RowIndex, e.ColumnIndex)
            && ArrowOf(grid.CurrentCell.Size).Contains(e.Location) ? grid.CurrentCell : null;

        private void OpenList(DataGridView grid, DataGridViewCellMouseEventArgs e)
        {
            var pressed = _arrowPressed;
            _arrowPressed = null;
            if (pressed == null || pressed != ArrowAt(grid, e)) return;
            if ((grid.IsCurrentCellInEditMode || grid.BeginEdit(true)) && grid.EditingControl is TableChoiceBox box) box.DroppedDown = true;
        }

        // The arrow on the selected choice alone, as the tables show it, so the others read as text.
        private void PaintArrow(DataGridView grid, DataGridViewCellPaintingEventArgs e)
        {
            if (_loading || !ShowsArrow(grid, e.RowIndex, e.ColumnIndex)) return;
            if (!e.Handled) e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
            e.Handled = true;
            Rectangle arrow = ArrowOf(e.CellBounds.Size);
            arrow.Offset(e.CellBounds.Location);
            if (arrow.Width == 0 || arrow.Height == 0) return;
            if (_colours.IsContrast) ControlPaint.DrawComboButton(e.Graphics, arrow, ButtonState.Flat);
            else ChoiceBoxColours.DrawArrow(e.Graphics, arrow, _colours.Foreground, _dpi);
        }

        /// <summary>
        /// A choice (#1721): drawn as the record's other values, wrapped where it is long, and typed in the tables' own list box
        /// (<see cref="TableChoiceBox"/>), which F4, Alt+Down and its arrow open.
        /// </summary>
        internal sealed class RecordChoiceCell : RecordValueCell
        {
            /// <inheritdoc />
            public override Type EditType => typeof(TableChoiceBox);

            /// <inheritdoc />
            public override bool KeyEntersEditMode(KeyEventArgs e) =>
                (e.KeyCode == Keys.F4 && !e.Control && !e.Alt && !e.Shift) || (e.KeyCode == Keys.Down && e.Alt && !e.Control && !e.Shift)
                || base.KeyEntersEditMode(e);

            /// <summary>The box has a height of its own, so it stands in the middle of a taller row.</summary>
            public override void PositionEditingControl(bool setLocation, bool setSize, Rectangle cellBounds, Rectangle cellClip,
                                                        DataGridViewCellStyle cellStyle, bool singleVerticalBorderAdded,
                                                        bool singleHorizontalBorderAdded, bool isFirstDisplayedColumn, bool isFirstDisplayedRow)
            {
                // The box draws its own arrow, so the room the cell keeps for one is the box's.
                cellStyle = new DataGridViewCellStyle(cellStyle) { Padding = Padding.Empty };
                base.PositionEditingControl(setLocation, setSize, cellBounds, cellClip, cellStyle, singleVerticalBorderAdded,
                                            singleHorizontalBorderAdded, isFirstDisplayedColumn, isFirstDisplayedRow);
                Control box = DataGridView.EditingControl, panel = DataGridView.EditingPanel;
                if (setLocation && box != null && panel != null) box.Top = Math.Max(0, (panel.Height - box.Height) / 2);
            }
        }
    }
}
