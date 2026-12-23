using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>The ring round a value of the record while it is typed in (#1887).</summary>
    public partial class TableRecordTypingTests
    {
        [Fact]
        public void The_ring_stays_whole_round_the_box_a_value_is_typed_in()
        {
            With((store, edits, view) =>
            {
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Cover, "115");
                int ring = view.Editor.Colours.SelectionRing.ToArgb();
                // Added up: Windows places no cell of a form that is not on screen.
                DataGridViewColumn value = grid.Columns[TableRecord.ValueName];
                int left = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.DisplayIndex < value.DisplayIndex).Sum(c => c.Width);
                int top = grid.ColumnHeadersHeight + Enumerable.Range(0, Cover).Sum(r => grid.Rows[r].Height);
                var at = new Rectangle(left, top, value.Width, grid.Rows[Cover].Height);
                using (var picture = new Bitmap(grid.Width, grid.Height))
                {
                    grid.DrawToBitmap(picture, new Rectangle(Point.Empty, grid.Size));
                    for (int x = at.Left; x < at.Right; x++)
                    {
                        Assert.Equal(ring, picture.GetPixel(x, at.Top + 1).ToArgb());
                        Assert.Equal(ring, picture.GetPixel(x, at.Bottom - 3).ToArgb());
                    }
                }
            });
        }
    }
}
