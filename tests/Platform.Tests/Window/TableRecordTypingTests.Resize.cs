using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    public partial class TableRecordTypingTests
    {
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void SettingsResizeDropsTheBarWhenColumnsFit(bool restore, bool editing)
        {
            With((store, edits, table) =>
            {
                Form form = table.FindForm();
                TableRecord record = table.Record;
                DataGridView grid = record.Grids[Bars];
                if (editing) Open(grid, Stock, "12345");
                if (restore)
                {
                    form.WindowState = FormWindowState.Maximized;
                    Application.DoEvents();
                    Assert.Equal(FormWindowState.Maximized, form.WindowState);
                }
                int wide = record.ClientSize.Width;
                Assert.False(record.HorizontalScroll.Visible);
                int layouts = 0, paints = 0;
                record.Layout += (s, e) => layouts++;
                record.Paint += (s, e) => paints++;
                if (restore) form.WindowState = FormWindowState.Normal;
                else form.Width -= 150;
                Application.DoEvents();

                Assert.True(record.ClientSize.Width < wide);
                foreach (DataGridView section in record.Grids)
                {
                    Assert.Equal(record.ClientSize.Width, section.Width);
                    Assert.True(section.Columns.GetColumnsWidth(DataGridViewElementStates.Visible) <= section.ClientSize.Width);
                }
                CheckResizeEditor(grid, editing);
                Assert.False(record.HorizontalScroll.Visible,
                    $"Client {record.ClientSize}, display {record.DisplayRectangle.Width}, grid {grid.Width}");
                Assert.Equal(record.ClientSize.Width, record.DisplayRectangle.Width);
                Assert.InRange(layouts, 1, 2);
                Assert.InRange(paints, 0, 1);
                int settled = layouts;
                Application.DoEvents();
                Assert.Equal(settled, layouts);
            }, show: true);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SettingsResizeKeepsVerticalPosition(bool editing)
        {
            With((store, edits, table) =>
            {
                Form form = table.FindForm();
                TableRecord record = table.Record;
                DataGridView grid = record.Grids[Bars];
                form.ClientSize = new Size(900, record.ContentHeight / 2);
                Application.DoEvents();
                Assert.False(record.HorizontalScroll.Visible);
                if (editing) Open(grid, Stock, "12345");
                record.AutoScrollPosition = new Point(0, record.ContentHeight / 3);
                int top = record.AutoScrollPosition.Y;
                Assert.True(top < 0);
                form.Width -= 150;
                Application.DoEvents();
                Assert.Equal(top, record.AutoScrollPosition.Y);
                CheckResizeEditor(grid, editing);
                Assert.False(record.HorizontalScroll.Visible);
            }, show: true);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SettingsResizeKeepsTheBarWhenColumnsOverflow(bool editing)
        {
            With((store, edits, table) =>
            {
                Form form = table.FindForm();
                TableRecord record = table.Record;
                DataGridView grid = record.Grids[Bars];
                if (editing) Open(grid, Stock, "12345");
                form.Width = 200;
                Application.DoEvents();
                Assert.True(record.HorizontalScroll.Visible);
                // A bar left over from the wide window would disappear on the next layout.
                form.Height += 20;
                Application.DoEvents();
                Assert.True(grid.Columns.GetColumnsWidth(DataGridViewElementStates.Visible) > record.ClientSize.Width);
                CheckResizeEditor(grid, editing);
                Assert.True(record.HorizontalScroll.Visible);
                Assert.True(record.DisplayRectangle.Width >= grid.Columns.GetColumnsWidth(DataGridViewElementStates.Visible));
                form.Width = 900;
                Application.DoEvents();
                Assert.False(record.HorizontalScroll.Visible);
                CheckResizeEditor(grid, editing);
            }, show: true);
        }

        [Theory]
        [InlineData(96)]
        [InlineData(120)]
        [InlineData(144)]
        public void SettingsShowsTheBarOnlyWhereColumnsOverflowAtEverySizeAndScale(int dpi)
        {
            With((store, edits, table) =>
            {
                Form form = table.FindForm();
                TableRecord record = table.Record;
                table.ApplyDpi(dpi);
                Application.DoEvents();
                int Least() => record.Grids.Max(g => g.Columns[TableRecord.ColumnName].Width + g.Columns[TableRecord.ValueName].Width
                    + g.Columns[TableRecord.UnitName].Width + g.Columns[TableRecord.SourceName].MinimumWidth);
                int full = record.ContentHeight, least = Least(), layouts = 0;
                record.Layout += (s, e) => layouts++;
                // Wide, about as wide as the columns need, and narrower; as high as the page needs, and lower, with a bar down the side.
                foreach (Size size in new[]
                {
                    new Size(1100, full), new Size(least + 8, full + 30), new Size(least - 6, full + 30), new Size(least + 35, full - 20),
                    new Size(least + 12, full + 4), new Size(1000, full / 2), new Size(least - 40, full / 2), new Size(800, full / 2),
                    new Size(least - 40, full + 60), new Size(1200, full + 60), new Size(least + 2, full / 2), new Size(900, full - 5),
                })
                {
                    layouts = 0;
                    form.ClientSize = size;
                    Application.DoEvents();
                    string at = $"{dpi}: {size}, client {record.ClientSize}, columns {Least()}, scrolled {record.AutoScrollPosition}";
                    int client = record.ClientSize.Width;
                    Assert.True(record.HorizontalScroll.Visible == Least() > client, at);
                    Assert.All(record.Grids, grid => Assert.True(grid.Width == Math.Max(client, Least()), at + $", grid {grid.Width}"));
                    Assert.True(layouts <= 6, at + $", {layouts} layouts");
                    // It is settled: another layout changes nothing.
                    record.PerformLayout();
                    Assert.Equal(client, record.ClientSize.Width);
                    // The next size begins with the page scrolled to its right end.
                    if (record.HorizontalScroll.Visible) record.AutoScrollPosition = new Point(5000, 0);
                    Application.DoEvents();
                }
            }, show: true);
        }

        private static void CheckResizeEditor(DataGridView grid, bool editing)
        {
            if (!editing) return;
            Assert.True(grid.IsCurrentCellInEditMode);
            Assert.Equal("12345", grid.EditingControl.Text);
        }
    }
}
