using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace mbi.platform.window
{
    public partial class TableEditor
    {
        // Keep the measured widths separately. A narrow window must not lose the wider measurement
        // or have to measure every row again during a resize. SetList may replace a column by name.
        private readonly Dictionary<string, int> _keyWidths = new Dictionary<string, int>();
        private DataGridViewColumn _lastKey;
        private bool _keysPinned = true;
        private bool _sizingKeys;

        private bool InKeyBand(DataGridViewColumn column) =>
            _lastKey != null && column.DisplayIndex >= 0 && column.DisplayIndex <= _lastKey.DisplayIndex;

        private int KeyWidth(DataGridViewColumn column) =>
            _keyWidths.TryGetValue(column.Name, out int width) ? width : column.Width;

        private int DataWidth => Math.Max(0, ClientSize.Width - (RowHeadersVisible ? RowHeadersWidth : 0));

        internal string KeyTitle => string.Join(", ", _schema.KeyHeaders.Select(h => Columns[_schema.FindColumn(h).Header].HeaderText));

        // Let Windows decide whether the original fits, using exactly the same measurement as
        // FitColumn. Reserve a small inset inside the padding when trying shorter alternatives.
        private static bool Fits(string text, Font font, int width) =>
            TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width <= width;

        internal string SelectedKeyOverflow()
        {
            if (_lastKey == null || _rebinding || IsLoading || CurrentRow == null || IsNewRowLineAt(CurrentRow.Index)) return null;
            foreach (string header in _schema.KeyHeaders)
            {
                DataGridViewCell cell = CurrentRow.Cells[_schema.FindColumn(header).Header];
                if (cell.OwningColumn.Visible && cell.PreferredSize.Width > cell.OwningColumn.Width)
                    return _schema.KeyHeaders.Count == 1 ? cell.FormattedValue as string : ShownKey(CurrentRow.Index);
            }
            return null;
        }

        // Shorten only the painted string. Editing, copying, measuring and accessibility all need
        // the original value. Keep the identifying number at the end, even for similar prefixes.
        internal string KeyForPaint(DataGridViewCell cell, string text, DataGridViewCellStyle style)
        {
            DataGridViewColumn column = cell.OwningColumn;
            if (!InKeyBand(column) || string.IsNullOrEmpty(text)) return text;
            int room = column.Width - style.Padding.Horizontal - 4;
            if (Fits(text, style.Font, room) || cell.PreferredSize.Width <= column.Width) return text;

            int[] starts = StringInfo.ParseCombiningCharacters(text);
            int low = 1, high = starts.Length - 1;
            string best = "…";
            while (low <= high)
            {
                int keep = low + (high - low) / 2;
                int tail = Math.Min(6, (keep + 1) / 2);
                string candidate = text.Substring(0, starts[keep - tail]) + "…" + text.Substring(starts[starts.Length - tail]);
                if (Fits(candidate, style.Font, room))
                {
                    best = candidate;
                    low = keep + 1;
                }
                else high = keep - 1;
            }
            return best;
        }

        // A grid can briefly be narrower than even its row header during layout. WinForms throws
        // if asked to restore a scrolling column when the fixed columns leave no room (#1859).
        private bool HasScrollingRoom() =>
            DataWidth > Columns.GetColumnsWidth(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen)
                        + (VerticalScrollBar.Visible ? VerticalScrollBar.Width : 0);

        private void SizeKeyColumns()
        {
            if (_sizingKeys || _lastKey == null || _lastKey.DataGridView != this || DataWidth == 0) return;
            _sizingKeys = true;
            try
            {
                // Share a single budget across composite keys. Short columns keep their natural width.
                var keys = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && InKeyBand(c)).OrderBy(KeyWidth).ToList();
                int left = DataWidth * 3 / 10;
                for (int i = 0; i < keys.Count; i++)
                {
                    DataGridViewColumn column = keys[i];
                    int width = Math.Max(2, Math.Min(KeyWidth(column), left / (keys.Count - i)));
                    column.MinimumWidth = Math.Min(LeastWidth, width);
                    if (column.Width != width) column.Width = width;
                    left -= width;
                }
            }
            finally { _sizingKeys = false; }
        }

        /// <inheritdoc />
        protected override void OnColumnWidthChanged(DataGridViewColumnEventArgs e)
        {
            // A drag can also widen a pinned column beyond the viewport.
            if (!_sizingKeys && InKeyBand(e.Column) && _keyWidths.ContainsKey(e.Column.Name))
            {
                _keyWidths[e.Column.Name] = e.Column.Width;
                SizeKeyColumns();
            }
            base.OnColumnWidthChanged(e);
        }
    }
}
