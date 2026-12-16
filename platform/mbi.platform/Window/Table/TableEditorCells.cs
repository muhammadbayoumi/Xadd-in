using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>
    /// A value cell of the <see cref="TableEditor"/>: Windows' text cell, whose accessible description also says what the
    /// grid shows only in colour, italics or a glyph (#147 items 4 and 24): its finding, that it waits for Excel, or that
    /// its value is derived or inherited.
    /// </summary>
    internal sealed class TableTextCell : DataGridViewTextBoxCell
    {
        /// <summary>Where the editor draws the glyph, in the room its column keeps, so its tooltip shows there (#147 S6).</summary>
        protected override Rectangle GetErrorIconBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex)
        {
            var editor = DataGridView as TableEditor;
            return base.GetErrorIconBounds(graphics, editor == null || rowIndex < 0 ? cellStyle : editor.GlyphStyle(this, cellStyle), rowIndex);
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewTextBoxCellAccessibleObject
        {
            public Accessible(DataGridViewCell owner) : base(owner)
            {
            }

            /// <summary>The column's header and the row's key, "Easting, A-02" (#147 N11).</summary>
            public override string Name => (Owner?.DataGridView as TableEditor)?.CellName(Owner.ColumnIndex, Owner.RowIndex) ?? base.Name;

            public override string Description => (Owner?.DataGridView as TableEditor)?.DescribeCell(Owner) ?? base.Description;

            public override string Help => (Owner?.DataGridView as TableEditor)?.DescribeCell(Owner) ?? base.Help;

            /// <summary>What the cell shows; a blank cell is "", where Windows' own reads "(null)".</summary>
            public override string Value
            {
                get => Owner?.RowIndex >= 0 ? Owner.FormattedValue as string ?? string.Empty : base.Value;
                set => base.Value = value;
            }
        }
    }

    /// <summary>
    /// A row of the <see cref="TableEditor"/>: Windows' row, named to a screen reader by its key, where Windows' says "Row"
    /// and a zero-based index (#147 N11).
    /// </summary>
    internal sealed class TableGridRow : DataGridViewRow
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewRowAccessibleObject
        {
            public Accessible(DataGridViewRow owner) : base(owner)
            {
            }

            public override string Name => (Owner?.DataGridView as TableEditor)?.RowName(Owner.Index) ?? base.Name;
        }
    }

    /// <summary>A row's header, named by the row's key (#147 N11); its accessible description is its glyph's words (#147 items 4 and 11).</summary>
    internal sealed class TableRowHeaderCell : DataGridViewRowHeaderCell
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewRowHeaderCellAccessibleObject
        {
            public Accessible(DataGridViewRowHeaderCell owner) : base(owner)
            {
            }

            public override string Name => (Owner?.DataGridView as TableEditor)?.RowName(Owner.RowIndex) ?? base.Name;

            public override string Description => string.IsNullOrEmpty(Owner?.OwningRow?.ErrorText) ? base.Description : Owner.OwningRow.ErrorText;

            public override string Help => string.IsNullOrEmpty(Owner?.OwningRow?.ErrorText) ? base.Help : Owner.OwningRow.ErrorText;
        }
    }

    /// <summary>
    /// A column's header, whose accessible description is its glyph's words, such as a column the sheet lacks; the delete
    /// column's, which shows no words, is named "Delete" (#147 N13).
    /// </summary>
    internal sealed class TableColumnHeaderCell : DataGridViewColumnHeaderCell
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewColumnHeaderCellAccessibleObject
        {
            public Accessible(DataGridViewColumnHeaderCell owner) : base(owner)
            {
            }

            public override string Name => (Owner?.DataGridView as TableEditor)?.ColumnHeaderName(Owner.ColumnIndex) ?? base.Name;

            public override string Description => string.IsNullOrEmpty(Owner?.ErrorText) ? base.Description : Owner.ErrorText;

            public override string Help => string.IsNullOrEmpty(Owner?.ErrorText) ? base.Help : Owner.ErrorText;
        }
    }

    /// <summary>
    /// A choice cell of the <see cref="TableEditor"/>: Windows' combo box cell, its list the column's choices (#147 item 10;
    /// map row 7). It shows a value that is no choice, as a read may give one, as text, where Windows' own cell would
    /// raise a data error.
    /// </summary>
    internal sealed class TableChoiceCell : DataGridViewComboBoxCell
    {
        /// <summary>
        /// Where the editor draws the glyph, so its tooltip shows there (#147 S6): in the room the cell keeps (#147 round 8), or, on the
        /// current cell, left of Windows' drop-down arrow, where Windows lays it out (#147 S7).
        /// </summary>
        protected override Rectangle GetErrorIconBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex)
        {
            var editor = DataGridView as TableEditor;
            return base.GetErrorIconBounds(graphics, editor == null || rowIndex < 0 ? cellStyle : editor.GlyphStyle(this, cellStyle), rowIndex);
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

        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewComboBoxCellAccessibleObject
        {
            public Accessible(DataGridViewCell owner) : base(owner)
            {
            }

            public override string Name => (Owner?.DataGridView as TableEditor)?.CellName(Owner.ColumnIndex, Owner.RowIndex) ?? base.Name;

            public override string Description => (Owner?.DataGridView as TableEditor)?.DescribeCell(Owner) ?? base.Description;

            public override string Help => (Owner?.DataGridView as TableEditor)?.DescribeCell(Owner) ?? base.Help;
        }
    }

    /// <summary>
    /// A row's delete button (#147: «one × per row»). Its accessible name is "Delete row" and the row's key (#147 item 3);
    /// turned off by a rule, it is unavailable to UI Automation, does nothing when invoked, and says why.
    /// </summary>
    internal sealed class TableDeleteCell : DataGridViewButtonCell
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewButtonCellAccessibleObject
        {
            public Accessible(DataGridViewCell owner) : base(owner)
            {
            }

            private TableEditor Editor => Owner?.DataGridView as TableEditor;

            private bool Off => Editor != null && Owner.RowIndex >= 0 && Editor.DeleteOffReason(Owner.RowIndex) != null;

            public override string Name => Editor != null && Owner.RowIndex >= 0 ? Editor.DeleteName(Owner.RowIndex) : base.Name;

            public override string Description => Editor != null && Owner.RowIndex >= 0 ? Editor.DeleteOffReason(Owner.RowIndex) : base.Description;

            public override string Help => Description;

            public override AccessibleStates State => Off ? base.State | AccessibleStates.Unavailable : base.State;

            public override string DefaultAction => Off ? string.Empty : base.DefaultAction;

            public override void DoDefaultAction()
            {
                if (!Off) base.DoDefaultAction();
            }
        }
    }

    /// <summary>The row menu drawn in the theme's colours; Windows' menu, its layout and keys unchanged.</summary>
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
