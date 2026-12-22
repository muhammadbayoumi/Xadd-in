using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// #1574 (#1357 fault d): a value typed into a RebarX table and not confirmed, then one press on the Drawing pane's
    /// other view. The press confirms the value, and the same press switches the view, as it does with no value open or
    /// with the cell's own value typed again. The window is the gallery's "data" one, RebarX as Excel's user has it
    /// (RebarXScenarios); the press is Windows' own: the button goes down on the radio, and comes up on the window that
    /// holds the capture then, or else on the one under the pointer.
    /// </summary>
    public class RebarXFirstPressTests
    {
        private static readonly Point OffScreen = new Point(-20000, -20000);

        private const string DrawingsView = "Elevation and sections";
        private const string SheetView = "Sheet 2";

        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int MK_LBUTTON = 0x0001;

        // The longitudinal zone typed in (the owner's steps, #1357 -7963443128: Cage › Longitudinal › Count): the samples'
        // P1 zone 1, whose Count is 20 (TableEditorSamples.LongitudinalRows).
        private const int ZoneRow = 0;
        private const string SampleCount = "20";
        // No bar is an Error (V-01) that leaves P1 out: confirmed inside the press, it puts "Not drawn: P1 (Error)" above the
        // views, which would move the view pressed from under the pointer before the button comes up.
        private const string LeavesP1Out = "0";

        [Theory]
        [InlineData("clay-light-data-drawing", SheetView, null)]
        [InlineData("clay-light-data-drawing", SheetView, SampleCount)]
        [InlineData("clay-light-data-drawing", SheetView, "19")]
        [InlineData("clay-light-data-drawing", SheetView, LeavesP1Out)]
        [InlineData("clay-light-data-sheet-2", DrawingsView, null)]
        [InlineData("clay-light-data-sheet-2", DrawingsView, SampleCount)]
        [InlineData("clay-light-data-sheet-2", DrawingsView, "19")]
        [InlineData("clay-light-data-sheet-2", DrawingsView, LeavesP1Out)]
        public void One_press_on_the_other_view_switches_it_and_confirms_a_value_left_open(string state, string other, string typed)
        {
            With(state, form =>
            {
                Open(form, "cage");
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                string count = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count);
                if (typed != null) TypeWithoutConfirming(zones, ZoneRow, count, typed);
                Assert.False(View(form, other).Checked, state);

                List<Exception> thrown = Press(View(form, other));

                // The value is confirmed: the editor is closed and the cell holds what was typed.
                Assert.False(zones.IsCurrentCellInEditMode, state);
                if (typed != null) Assert.Equal(CellValue.FromNumber(double.Parse(typed)), zones.Rows[ZoneRow].Cells[count].Value);
                // The same press switched the view.
                Assert.True(View(form, other).Checked, other + " after one press, with " + (typed ?? "no value") + " open");
                Assert.False(View(form, other == SheetView ? DrawingsView : SheetView).Checked, state);
                Assert.Equal(other == SheetView, Descendants(form).OfType<DrawingCanvas>().Any(c => c.Visible && c.AccessibleName.StartsWith(SheetView + ", ", StringComparison.Ordinal)));
                // The drawings follow the value confirmed: with no bar, P1 is listed as not drawn and P2 is shown.
                if (typed == LeavesP1Out)
                {
                    Assert.Contains(Descendants(form).OfType<System.Windows.Forms.Label>(), l => !l.IsDisposed && l.Text == "Not drawn: P1 (Error)");
                    Assert.Equal(new object[] { "P2", "P3" }, TypeList(form).Items.Cast<object>());
                    Assert.Equal("P2", TypeList(form).SelectedItem);
                }
                Assert.Empty(thrown);
            });
        }

        // The pane's list of types is pressed the same way: one press opens it, a value left open or not.
        [Theory]
        [InlineData(null)]
        [InlineData(SampleCount)]
        [InlineData("19")]
        [InlineData(LeavesP1Out)]
        public void One_press_on_the_type_list_opens_it_and_confirms_a_value_left_open(string typed)
        {
            With("clay-light-data-drawing", form =>
            {
                Open(form, "cage");
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                string count = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count);
                if (typed != null) TypeWithoutConfirming(zones, ZoneRow, count, typed);

                List<Exception> thrown = Press(TypeList(form));

                Assert.False(zones.IsCurrentCellInEditMode);
                if (typed != null) Assert.Equal(CellValue.FromNumber(double.Parse(typed)), zones.Rows[ZoneRow].Cells[count].Value);
                ComboBox list = TypeList(form);
                Assert.True(list.DroppedDown, "The type list after one press, with " + (typed ?? "no value") + " open");
                list.DroppedDown = false;
                Pump();
                Assert.Empty(thrown);
            });
        }

        // A press the view never captures: the button came up while the focus moved, as when a message loop inside the
        // confirm reads the release, and WinForms' WmMouseDown returns before it captures. No capture change comes, so the
        // check the hold posted ends the press and draws the reads it held (#1605's gate). The view itself is not chosen: no
        // press reached it.
        [Theory]
        [InlineData("clay-light-data-drawing", SheetView)]
        [InlineData("clay-light-data-sheet-2", DrawingsView)]
        public void A_press_the_view_never_captures_still_draws_the_value_it_confirmed(string state, string other)
        {
            With(state, form =>
            {
                Open(form, "cage");
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                string count = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count);
                TypeWithoutConfirming(zones, ZoneRow, count, LeavesP1Out);
                RadioButton view = View(form, other);
                int entered = 0;
                EventHandler release = (sender, e) =>
                {
                    entered++;
                    LeftButton(down: false);
                };
                view.Enter += release;
                List<Exception> thrown;
                try
                {
                    thrown = Press(view);
                }
                finally
                {
                    view.Enter -= release;
                }

                Assert.Equal(1, entered);
                Assert.False(zones.IsCurrentCellInEditMode);
                Assert.Contains(Descendants(form).OfType<System.Windows.Forms.Label>(), l => !l.IsDisposed && l.Text == "Not drawn: P1 (Error)");
                Assert.Equal(new object[] { "P2", "P3" }, TypeList(form).Items.Cast<object>());
                Assert.Empty(thrown);
            });
        }

        private static ComboBox TypeList(Form form) =>
            Descendants(form).OfType<ComboBox>().Single(c => !c.IsDisposed && c.AccessibleName == "Pile type");

        // The page opened from the tree, as a pick there opens it (RebarXScenarios.Pick).
        private static void Open(Form form, string pageId)
        {
            TreeView tree = Descendants(form).OfType<TreeView>().First();
            IntPtr made = tree.Handle;
            tree.SelectedNode = tree.Nodes.Find(pageId, true).Single();
            Pump();
        }

        private static TableEditor Grid(Form form, string tableId) =>
            Descendants(form).OfType<TableEditor>().Single(grid => grid.Visible && grid.Schema.TableId == tableId);

        private static RadioButton View(Form form, string text) =>
            Descendants(form).OfType<RadioButton>().Single(r => !r.IsDisposed && r.Text == text);

        // Windows' editor opened on the cell with the text typed into it, and left open: no Enter, no Tab.
        private static void TypeWithoutConfirming(TableEditor grid, int row, string column, string text)
        {
            grid.Focus();
            grid.CurrentCell = grid.Rows[row].Cells[column];
            Assert.True(grid.BeginEdit(true));
            grid.EditingControl.Text = text;
            grid.NotifyCurrentCellDirty(true);
            Pump();
            Assert.True(grid.IsCurrentCellInEditMode);
            Assert.True(grid.EditingControl.Focused, "The editor has the focus, as it does when the user types.");
        }

        // One press of the left button at the control's middle, as Windows delivers it: down on the control, then up on the
        // window that holds the capture after the down was handled, or else on the window under the pointer, each in that
        // window's own coordinates, each from the message loop. What a window message threw, in order.
        // The button reads as down from the down to the up, as it does in a real press: WinForms reads it from the thread's
        // key state (Control.MouseButtons), which a posted message leaves up. Read up, a radio taking the focus checks itself
        // (RadioButton.OnEnter, as an arrow key moving onto it does), so the press would pass without its release.
        private static List<Exception> Press(Control control)
        {
            var thrown = new List<Exception>();
            Point screen = control.PointToScreen(new Point(control.Width / 2, control.Height / 2));
            try
            {
                LeftButton(down: true);
                Post(control.Handle, WM_LBUTTONDOWN, MK_LBUTTON, screen);
                Pump(thrown);
                IntPtr up = GetCapture();
                if (up == IntPtr.Zero) up = WindowFromPoint(screen);
                Assert.NotEqual(IntPtr.Zero, up);
                LeftButton(down: false);
                Post(up, WM_LBUTTONUP, 0, screen);
                Pump(thrown);
            }
            finally
            {
                LeftButton(down: false);
            }
            return thrown;
        }

        // The left button's state in this thread's key state, which Control.MouseButtons reads.
        private static void LeftButton(bool down)
        {
            var keys = new byte[256];
            Assert.True(GetKeyboardState(keys));
            keys[(int)Keys.LButton] = down ? (byte)0x80 : (byte)0;
            Assert.True(SetKeyboardState(keys));
            Assert.Equal(down ? MouseButtons.Left : MouseButtons.None, Control.MouseButtons & MouseButtons.Left);
        }

        private static void Post(IntPtr window, int message, int keys, Point screen)
        {
            Point client = screen;
            Assert.True(ScreenToClient(window, ref client));
            Assert.True(PostMessage(window, message, (IntPtr)keys, (IntPtr)((client.Y << 16) | (client.X & 0xFFFF))));
        }

        // Runs what is queued, as the window's message loop does. An exception a window message throws is thrown from here:
        // WinForms would otherwise show its own dialog, and hold the test (ScenarioHost.RunMessages).
        private static void Pump()
        {
            var thrown = new List<Exception>();
            Pump(thrown);
            if (thrown.Count > 0) throw new InvalidOperationException("A window message threw.", thrown[0]);
        }

        // As Pump, keeping what a window message threw in thrown, and going on as WinForms' dialog's Continue does.
        private static void Pump(List<Exception> thrown)
        {
            ThreadExceptionEventHandler keep = (sender, e) => thrown.Add(e.Exception);
            Application.ThreadException += keep;
            try
            {
                for (int i = 0; i < 5; i++) Application.DoEvents();
            }
            finally
            {
                Application.ThreadException -= keep;
            }
        }

        // The state built, shown off the screen and settled, as the catalogue's own tests do (RebarXScenarioTests).
        private static void With(string state, Action<Form> check)
        {
            Scenario scenario = ScenarioCatalog.All.Single(s => s.Id == RebarXScenarios.Surface + " / " + state);
            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]);
                try
                {
                    ScenarioHost.ShowAt(form, OffScreen, null);
                    Assert.True(ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound), state);
                    check(form);
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
            });
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr GetCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        private static extern bool ScreenToClient(IntPtr window, ref Point point);

        [DllImport("user32.dll")]
        private static extern bool GetKeyboardState(byte[] keys);

        [DllImport("user32.dll")]
        private static extern bool SetKeyboardState(byte[] keys);
    }
}
