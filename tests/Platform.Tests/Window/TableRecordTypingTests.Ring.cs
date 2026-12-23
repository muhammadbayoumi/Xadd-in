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
                // On screen, so that the picture holds the typing box.
                view.FindForm().Show();
                Application.DoEvents();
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
                    for (int y = at.Top; y < at.Bottom - 1; y++)
                    {
                        Assert.Equal(ring, picture.GetPixel(at.Left + 1, y).ToArgb());
                        Assert.Equal(ring, picture.GetPixel(at.Right - 2, y).ToArgb());
                    }
                }
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Windows_dotted_box_is_drawn_in_a_contrast_theme_alone(bool contrast)
        {
            With((store, edits, view) =>
            {
                Form form = view.FindForm();
                form.Show();
                if (contrast) view.ApplyTheme(WindowTheme.Contrast());
                const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                // WM_UPDATEUISTATE, UIS_CLEAR with UISF_HIDEFOCUS: the keyboard is in use, so Windows shows its cues.
                Message keys = Message.Create(form.Handle, 0x0128, (System.IntPtr)((1 << 16) | 2), System.IntPtr.Zero);
                form.GetType().GetMethod("WndProc", own).Invoke(form, new object[] { keys });
                DataGridView grid = view.Record.Grids[Bars];
                Assert.Equal(contrast, (bool)grid.GetType().GetProperty("ShowFocusCues", own).GetValue(grid));
            });
        }
    }
}
