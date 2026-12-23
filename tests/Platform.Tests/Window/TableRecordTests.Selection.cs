using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>The record's selected cell, ringed as the tables' is (#1887).</summary>
    public partial class TableRecordTests
    {
        [Theory]
        [MemberData(nameof(TableViewTests.AllPacks), MemberType = typeof(TableViewTests))]
        public void The_selected_value_is_ringed_as_high_as_its_row_with_none_of_Windows_highlight(string id)
        {
            WindowTheme theme = WindowTheme.From(PackRegistry.All.Single(p => p.Id == id));
            TableEditorColours colours = TableEditorColours.For(theme);
            With(theme, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(OneRow());
                Made(table);
                DataGridView grid = table.Record.Grids[0];
                grid.Rows[0].Height *= 3;
                grid.Height = grid.ColumnHeadersHeight + 2 * grid.Rows[0].Height;
                grid.CurrentCell = grid.Rows[0].Cells["Value"];
                grid.CurrentCell.Selected = true;
                using (var bitmap = new Bitmap(grid.Width, grid.Height))
                {
                    grid.DrawToBitmap(bitmap, new Rectangle(Point.Empty, grid.Size));
                    // Added up: Windows places no cell of a form that is not on screen.
                    DataGridViewColumn value = grid.CurrentCell.OwningColumn;
                    int left = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.DisplayIndex < value.DisplayIndex).Sum(c => c.Width);
                    var at = new Rectangle(left, grid.ColumnHeadersHeight, value.Width, grid.Rows[0].Height);
                    int ring = colours.SelectionRing.ToArgb(), middle = at.Top + at.Height / 2;
                    foreach (int y in new[] { at.Top, middle, at.Bottom - 2 })
                    {
                        Assert.Equal(ring, bitmap.GetPixel(at.Left, y).ToArgb());
                        Assert.Equal(ring, bitmap.GetPixel(at.Right - 1, y).ToArgb());
                    }
                    Assert.Equal(colours.Background.ToArgb(), bitmap.GetPixel(at.Left + 3, at.Top + 4).ToArgb());
                    for (int x = at.Left; x < at.Right; x++) Assert.NotEqual(SystemColors.Highlight.ToArgb(), bitmap.GetPixel(x, middle).ToArgb());
                }
            });
        }

        [Fact]
        public void In_a_contrast_theme_the_selected_value_keeps_Windows_highlight()
        {
            With(WindowTheme.Contrast(), (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(OneRow());
                Made(table);
                Assert.Equal(SystemColors.Highlight, table.Record.Grids[0].DefaultCellStyle.SelectionBackColor);
            });
        }
    }
}
