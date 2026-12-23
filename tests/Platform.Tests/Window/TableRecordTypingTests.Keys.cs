using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    public partial class TableRecordTypingTests
    {
        /// <summary>
        /// Tab from value to value, and a choice's list (#1721), in a shown form that holds the focus. They run alone
        /// (<see cref="ActiveWindowTests"/>): another test's window would take the activation, and the typing would end.
        /// </summary>
        [Collection(ActiveWindowTests.Name)]
        public class TabAndList
        {
            private const int Code = 0;
            private const int Ring = 1;

            [Fact]
            public void Tab_goes_to_the_next_value_and_leaves_the_section_only_after_its_last()
            {
                With((store, edits, view) =>
                {
                    DataGridView code = view.Record.Grids[Code], bars = view.Record.Grids[Bars];
                    code.Focus();
                    code.CurrentCell = code.Rows[Ring].Cells[TableRecord.ValueName];
                    Press(Keys.Tab);
                    Assert.Equal(new Point(1, Stock), bars.CurrentCellAddress);
                    Press(Keys.Tab);
                    Assert.Equal(new Point(1, Cover), bars.CurrentCellAddress);

                    // Back, past the fixed row, which takes no typing.
                    Assert.True(Dialog(bars, Keys.Shift | Keys.Tab));
                    Assert.Equal(new Point(1, Stock), bars.CurrentCellAddress);
                    Assert.True(Dialog(bars, Keys.Shift | Keys.Tab));
                    Assert.Equal(new Point(1, Ring), code.CurrentCellAddress);
                    Dialog(code, Keys.Shift | Keys.Tab);
                    Assert.NotEqual(new Point(1, 0), code.CurrentCellAddress);
                    Assert.Equal(0, store.Calls);
                }, show: true);
            }

            [Fact]
            public void Tab_after_a_typed_value_stores_it_and_goes_on_and_a_refused_one_keeps_its_cell()
            {
                With((store, edits, view) =>
                {
                    DataGridView bars = view.Record.Grids[Bars];
                    Open(bars, Stock, "");
                    Press(Keys.Tab);
                    Assert.Equal(new Point(1, Stock), bars.CurrentCellAddress);
                    Assert.True(bars.IsCurrentCellInEditMode);
                    Assert.NotNull(bars.Rows[Stock].Tag);
                    Assert.Equal(0, store.Calls);

                    bars.EditingControl.Text = "11000";
                    bars.NotifyCurrentCellDirty(true);
                    Press(Keys.Tab);
                    Application.DoEvents();
                    Assert.Equal(new Point(1, Cover), bars.CurrentCellAddress);
                    Assert.Null(bars.Rows[Stock].Tag);
                    Assert.Equal(CellValue.FromNumber(11000), store.Read(Settings).Snapshot.Rows[0]["Stock length"]);
                }, show: true);
            }

            [Fact]
            public void Where_no_value_takes_typing_Tab_is_Windows_own()
            {
                With((store, edits, view) =>
                {
                    DataGridView bars = view.Record.Grids[Bars];
                    bars.Focus();
                    bars.CurrentCell = bars.Rows[Stock].Cells[TableRecord.ValueName];
                    Press(Keys.Tab);
                    Assert.NotEqual(Cover, bars.CurrentCellAddress.Y);
                }, attach: false, show: true);
            }

            [Theory]
            [InlineData(Keys.F4, false)]
            [InlineData(Keys.Down, true)]
            public void A_choice_opens_its_list_and_the_one_picked_is_stored(Keys key, bool alt)
            {
                With((store, edits, view) =>
                {
                    DataGridView code = view.Record.Grids[Code];
                    code.Focus();
                    code.CurrentCell = code.Rows[Ring].Cells[TableRecord.ValueName];
                    Assert.True(code.CurrentCell.KeyEntersEditMode(new KeyEventArgs(alt ? key | Keys.Alt : key)));
                    Assert.False(code.CurrentCell.KeyEntersEditMode(new KeyEventArgs(alt ? key : key | Keys.Alt)));
                    if (alt) Assert.True(code.BeginEdit(true));
                    else Press(key);

                    var box = Assert.IsType<TableChoiceBox>(code.EditingControl);
                    Assert.Equal(new[] { "Even", "Ends first", "Middle first" }, box.Items.Cast<string>());
                    Assert.Equal("Even", box.Text);
                    Assert.Equal(!alt, box.DroppedDown);
                    box.SelectedIndex = 2;
                    Press(Keys.Tab);
                    Application.DoEvents();
                    Assert.Equal(1, store.Calls);
                    Assert.Equal(CellValue.FromText("Middle first"), store.Read(Settings).Snapshot.Rows[0]["Ring distribution"]);
                }, show: true);
            }

            // "E" starts "Even" and "Ends first": it is neither, and is refused in words, never turned into one of them.
            [Fact]
            public void The_start_of_a_choice_typed_is_refused_not_completed()
            {
                With((store, edits, view) =>
                {
                    DataGridView code = view.Record.Grids[Code];
                    Open(code, Ring, "E");
                    Press(Keys.Tab);
                    Assert.Equal(new Point(1, Ring), code.CurrentCellAddress);
                    Assert.True(code.IsCurrentCellInEditMode);
                    Assert.Equal("E", code.EditingControl.Text);
                    Assert.NotEqual(string.Empty, code.Rows[Ring].Cells[TableRecord.ValueName].ToolTipText);
                    Assert.Equal(0, store.Calls);
                }, show: true);
            }

            [Fact]
            public void A_blank_choice_with_a_fallback_opens_empty_and_stays_blank_unless_one_is_picked()
            {
                With((store, edits, view) =>
                {
                    DataGridView code = view.Record.Grids[Code];
                    code.Focus();
                    code.CurrentCell = code.Rows[Ring].Cells[TableRecord.ValueName];
                    Assert.True(code.BeginEdit(true));
                    Assert.Equal(string.Empty, code.EditingControl.Text);
                    Press(Keys.Tab);
                    Assert.Equal(0, store.Calls);
                    Assert.Equal("Even", Value(view, Code, Ring));
                }, blankRing: true, show: true);
            }

            [Fact]
            public void Only_a_press_on_the_arrow_of_the_selected_choice_opens_its_list()
            {
                With((store, edits, view) =>
                {
                    DataGridView code = view.Record.Grids[Code];
                    code.Focus();
                    DataGridViewCell ring = code.Rows[Ring].Cells[TableRecord.ValueName];
                    Rectangle at = code.GetCellDisplayRectangle(ring.ColumnIndex, Ring, false);
                    var arrow = new Point(at.Right - 8, at.Top + at.Height / 2);

                    // The first press selects it; no arrow was there to press.
                    code.CurrentCell = null;
                    Click(code, arrow);
                    Assert.Same(ring, code.CurrentCell);
                    Assert.False(code.EditingControl is TableChoiceBox first && first.DroppedDown);
                    Click(code, arrow);
                    var box = Assert.IsType<TableChoiceBox>(code.EditingControl);
                    Assert.True(box.DroppedDown);

                    // Its list stands right under it, or over it where the screen ends, and holds the widest choice.
                    var info = new ListInfo { Size = Marshal.SizeOf(typeof(ListInfo)) };
                    Assert.True(GetComboBoxInfo(box.Handle, ref info));
                    Assert.True(GetWindowRect(info.List, out Edges list));
                    Rectangle own = box.RectangleToScreen(box.ClientRectangle);
                    Assert.InRange(list.Left, own.Left - 2, own.Left + 2);
                    Assert.True(Math.Abs(list.Top - own.Bottom) <= 2 || Math.Abs(list.Bottom - own.Top) <= 2, "list " + list.Top + "-" + list.Bottom + ", box " + own);
                    Assert.True(list.Right - list.Left >= TextRenderer.MeasureText("Middle first", box.Font).Width);
                }, show: true);
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct Edges
            {
                public int Left, Top, Right, Bottom;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct ListInfo
            {
                public int Size;
                public Edges Item, Button;
                public int State;
                public IntPtr Combo, Edit, List;
            }

            [DllImport("user32.dll")]
            private static extern bool GetComboBoxInfo(IntPtr combo, ref ListInfo info);

            [DllImport("user32.dll")]
            private static extern bool GetWindowRect(IntPtr hwnd, out Edges edges);

            [DllImport("user32.dll", EntryPoint = "SendMessageW")]
            private static extern IntPtr SendMouse(IntPtr hwnd, int message, IntPtr w, IntPtr l);

            private static void Click(Control at, Point where)
            {
                var l = (IntPtr)((where.Y << 16) | (where.X & 0xFFFF));
                SendMouse(at.Handle, 0x0201, (IntPtr)1, l);
                SendMouse(at.Handle, 0x0202, IntPtr.Zero, l);
                Application.DoEvents();
            }

            // A key through the message loop to whatever holds the focus, as the keyboard sends it.
            private static void Press(Keys key)
            {
                IntPtr focused = GetFocus();
                Assert.NotEqual(IntPtr.Zero, focused);
                Assert.True(PostMessage(focused, 0x0100, (IntPtr)(int)key, (IntPtr)1));
                Application.DoEvents();
                PostMessage(GetFocus(), 0x0101, (IntPtr)(int)key, new IntPtr(unchecked((int)0xC0000001)));
                Application.DoEvents();
            }

            [DllImport("user32.dll")]
            private static extern IntPtr GetFocus();

            [DllImport("user32.dll", EntryPoint = "PostMessageW")]
            private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr w, IntPtr l);

            private static bool Dialog(DataGridView grid, Keys key) =>
                (bool)grid.GetType().GetMethod("ProcessDialogKey", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(grid, new object[] { key });
        }
    }
}
