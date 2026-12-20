using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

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

        /// <summary>
        /// Paints the cell. In a dark pack the closed box the current cell shows is the grid's own painting, which Windows'
        /// light combo theme would draw white (#974): the cell draws it in the face Windows gives its dark fields
        /// (<c>DarkMode_CFD::Combobox</c>, the class the editor's combo box takes through the host's seam), with the same
        /// layout: the arrow at the trailing end, the text and a glyph before it (#147 S7). Elsewhere Windows paints it.
        /// </summary>
        protected override void Paint(Graphics graphics, Rectangle clipBounds, Rectangle cellBounds, int rowIndex,
                                      DataGridViewElementStates cellState, object value, object formattedValue, string errorText,
                                      DataGridViewCellStyle cellStyle, DataGridViewAdvancedBorderStyle advancedBorderStyle,
                                      DataGridViewPaintParts paintParts)
        {
            var editor = DataGridView as TableEditor;
            VisualStyleRenderer face = editor != null && rowIndex >= 0 && editor.DarkNativeLook && !editor.IsCurrentCellInEditMode
                                       && ShowsDropDown(rowIndex) ? DarkField(ReadOnlyPart) : null;
            VisualStyleRenderer arrow = face == null ? null : DarkField(DropDownPart);
            if (arrow == null)
            {
                base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                           advancedBorderStyle, paintParts);
                return;
            }

            const DataGridViewPaintParts own = DataGridViewPaintParts.ContentBackground | DataGridViewPaintParts.ContentForeground
                                               | DataGridViewPaintParts.ErrorIcon | DataGridViewPaintParts.Focus;
            base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                       advancedBorderStyle, paintParts & ~own);

            Rectangle edges = BorderWidths(advancedBorderStyle);
            var box = new Rectangle(cellBounds.X + edges.X, cellBounds.Y + edges.Y,
                                    cellBounds.Width - edges.X - edges.Width, cellBounds.Height - edges.Y - edges.Height);
            if (box.Width <= 0 || box.Height <= 0) return;
            // Windows' own width for the cell's arrow (DataGridViewComboBoxCell), so the box keeps the light pack's layout.
            int arrowWidth = Math.Max(0, Math.Min(SystemInformation.HorizontalScrollBarThumbWidth, box.Width - 2 * ArrowMargin - 1));
            var arrowBox = new Rectangle(box.Right - arrowWidth - 1, box.Y + 1, arrowWidth, Math.Max(0, box.Height - 2));
            if ((paintParts & DataGridViewPaintParts.ContentBackground) != 0)
            {
                face.DrawBackground(graphics, box, clipBounds);
                if (arrowWidth > 0) arrow.DrawBackground(graphics, arrowBox, clipBounds);
            }

            Padding padding = cellStyle.Padding;
            var text = new Rectangle(box.X + ArrowMargin + padding.Left, box.Y + padding.Top,
                                     arrowBox.X - box.X - ArrowMargin - padding.Left, box.Height - padding.Top - padding.Bottom);
            if ((paintParts & DataGridViewPaintParts.ContentForeground) != 0 && text.Width > 0 && formattedValue is string shown)
            {
                // The cell style's alignment, as Windows' own cell follows it: a number to the right (TableEditor.AlignmentOf).
                TextRenderer.DrawText(graphics, shown, cellStyle.Font, text, face.GetColor(ColorProperty.TextColor),
                                      Across(cellStyle.Alignment) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                                      | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
            }
            if ((paintParts & DataGridViewPaintParts.ErrorIcon) != 0 && editor.ShowCellErrors && !string.IsNullOrEmpty(errorText))
                PaintErrorIcon(graphics, clipBounds, text, errorText);
            // Windows' focus cue last, over the face: painted before it, the face would cover it (#1014's pictures).
            if ((paintParts & DataGridViewPaintParts.Focus) != 0)
            {
                base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                           advancedBorderStyle, DataGridViewPaintParts.Focus);
            }
        }

        /// <summary>The text's horizontal flag for a cell style's alignment.</summary>
        private static TextFormatFlags Across(DataGridViewContentAlignment alignment)
        {
            switch (alignment)
            {
                case DataGridViewContentAlignment.TopRight:
                case DataGridViewContentAlignment.MiddleRight:
                case DataGridViewContentAlignment.BottomRight:
                    return TextFormatFlags.Right;
                case DataGridViewContentAlignment.TopCenter:
                case DataGridViewContentAlignment.MiddleCenter:
                case DataGridViewContentAlignment.BottomCenter:
                    return TextFormatFlags.HorizontalCenter;
                default:
                    return TextFormatFlags.Left;
            }
        }

        // The combo box theme's parts the closed box is drawn with (vsstyle.h: CP_READONLY, CP_DROPDOWNBUTTONRIGHT), in
        // their normal state, and Windows' margin around the cell's arrow (DataGridViewComboBoxCell's 3 px).
        private const int ReadOnlyPart = 5;
        private const int DropDownPart = 6;
        private const int ArrowMargin = 3;

        /// <summary>
        /// A part of Windows' dark field theme, or <c>null</c> where Windows draws no visual styles or has no such class (it
        /// ships it, undocumented, from Windows 10 1809; class N): the light face is then Windows' own, as before #974.
        /// </summary>
        private static VisualStyleRenderer DarkField(int part)
        {
            if (!VisualStyleRenderer.IsSupported) return null;
            VisualStyleElement element = VisualStyleElement.CreateElement("DarkMode_CFD::Combobox", part, 1);
            return VisualStyleRenderer.IsElementDefined(element) ? new VisualStyleRenderer(element) : null;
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
