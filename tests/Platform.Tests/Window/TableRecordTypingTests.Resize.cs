using System.Drawing;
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

        private static void CheckResizeEditor(DataGridView grid, bool editing)
        {
            if (!editing) return;
            Assert.True(grid.IsCurrentCellInEditMode);
            Assert.Equal("12345", grid.EditingControl.Text);
        }
    }
}
