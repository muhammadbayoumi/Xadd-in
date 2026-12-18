using System.ComponentModel;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>
    /// A choice cell of the <see cref="TableEditor"/>: Windows' combo box cell, its list the column's choices (#147 item 10;
    /// map row 7). It shows its value as the editor formats it, so a value that is no choice, as a read may give one, shows
    /// as text, where Windows' own cell would raise a data error.
    /// </summary>
    internal sealed class TableChoiceCell : DataGridViewComboBoxCell
    {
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
}
