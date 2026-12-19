using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>
    /// A text cell of the <see cref="TableEditor"/>: Windows' own, its error glyph laid out where the editor draws it, in
    /// the room its column keeps (#147 S2, S6, S8), so the glyph's tooltip shows over the glyph.
    /// </summary>
    internal sealed class TableTextCell : DataGridViewTextBoxCell
    {
        protected override Rectangle GetErrorIconBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex)
        {
            var editor = DataGridView as TableEditor;
            return base.GetErrorIconBounds(graphics, editor == null || rowIndex < 0 ? cellStyle : editor.GlyphStyle(cellStyle), rowIndex);
        }
    }

    /// <summary>
    /// A choice cell of the <see cref="TableEditor"/>: Windows' combo box cell, its list the column's choices (#147 item 10;
    /// map row 7). It shows its value as the editor formats it, so a value that is no choice, as a read may give one, shows
    /// as text, where Windows' own cell would raise a data error.
    /// </summary>
    internal sealed class TableChoiceCell : DataGridViewComboBoxCell
    {
        /// <summary>
        /// Where the editor draws the glyph, so its tooltip shows there (#147 S6): in the room the cell keeps (#147 round 8),
        /// or, on the current cell, left of Windows' drop-down arrow, where Windows lays it out (#147 S7).
        /// </summary>
        protected override Rectangle GetErrorIconBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex)
        {
            var editor = DataGridView as TableEditor;
            return base.GetErrorIconBounds(graphics, editor == null || rowIndex < 0 ? cellStyle : editor.GlyphStyle(cellStyle), rowIndex);
        }

        /// <summary>Whether the cell shows Windows' drop-down arrow on the given row: always, or on the current cell only.</summary>
        internal bool ShowsDropDown(int rowIndex)
        {
            if (DisplayStyle == DataGridViewComboBoxDisplayStyle.Nothing) return false;
            if (!DisplayStyleForCurrentCellOnly) return true;
            return DataGridView != null && DataGridView.CurrentCellAddress == new Point(ColumnIndex, rowIndex);
        }

        protected override object GetFormattedValue(object value, int rowIndex, ref DataGridViewCellStyle cellStyle,
                                                    TypeConverter valueTypeConverter, TypeConverter formattedValueTypeConverter,
                                                    DataGridViewDataErrorContexts context)
        {
            var editor = DataGridView as TableEditor;
            if (editor == null || rowIndex < 0) return base.GetFormattedValue(value, rowIndex, ref cellStyle, valueTypeConverter, formattedValueTypeConverter, context);
            DataGridViewCellFormattingEventArgs e = editor.FormatCell(ColumnIndex, rowIndex, value, cellStyle);
            cellStyle = e.CellStyle;
            return e.Value as string ?? string.Empty;
        }
    }

    /// <summary>
    /// The row menu drawn in the pack's popover colours (<see cref="TableEditorColours.MenuBack"/>); Windows' menu, its
    /// layout and keys unchanged (D16).
    /// </summary>
    internal sealed class TableMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly TableEditorColours _colours;

        public TableMenuRenderer(TableEditorColours colours) : base(new Table(colours))
        {
            _colours = colours;
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? _colours.MenuFore : _colours.MenuOff;
            base.OnRenderItemText(e);
        }

        private sealed class Table : ProfessionalColorTable
        {
            private readonly TableEditorColours _c;

            public Table(TableEditorColours colours)
            {
                _c = colours;
                UseSystemColors = false;
            }

            public override Color ToolStripDropDownBackground => _c.MenuBack;
            public override Color ImageMarginGradientBegin => _c.MenuBack;
            public override Color ImageMarginGradientMiddle => _c.MenuBack;
            public override Color ImageMarginGradientEnd => _c.MenuBack;
            public override Color MenuBorder => _c.MenuBorder;
            public override Color MenuItemBorder => _c.MenuHover;
            public override Color MenuItemSelected => _c.MenuHover;
            public override Color MenuItemSelectedGradientBegin => _c.MenuHover;
            public override Color MenuItemSelectedGradientEnd => _c.MenuHover;
            public override Color SeparatorDark => _c.MenuBorder;
            public override Color SeparatorLight => _c.MenuBack;
        }
    }
}
