using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform;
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
    /// holds the capture then, or else on the one under the pointer. #1603: the same for one press on a drawing.
    /// </summary>
    public class RebarXFirstPressTests
    {
        private static readonly Point OffScreen = new Point(-20000, -20000);

        private const string DrawingsView = "Elevation and sections";
        private const string SheetView = "Sheet 2";

        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_MOUSELEAVE = 0x02A3;
        private const int MK_LBUTTON = 0x0001;
        private const int MK_CONTROL = 0x0008;

        // The longitudinal zone typed in (the owner's steps, #1357 -7963443128: Cage › Longitudinal › Count): the samples'
        // P1 zone 1, whose Count is 20 (TableEditorSamples.LongitudinalRows).
        private const int ZoneRow = 0;
        private const string SampleCount = "20";
        // 400 main bars run into each other (S-01), which leaves P1 out: confirmed inside the press, it puts its "Not drawn"
        // line above the views, which would move the view pressed from under the pointer before the button comes up.
        private const string LeavesP1Out = "400";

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
                // The drawings follow the value confirmed: with bars that run into each other, P1 is listed as not drawn and P2 is shown.
                if (typed == LeavesP1Out)
                {
                    Assert.Contains(Descendants(form).OfType<System.Windows.Forms.Label>(), l => !l.IsDisposed && l.Text == "Not drawn: P1 (bars run into each other)");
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
                Assert.Contains(Descendants(form).OfType<System.Windows.Forms.Label>(), l => !l.IsDisposed && l.Text == "Not drawn: P1 (bars run into each other)");
                Assert.Equal(new object[] { "P2", "P3" }, TypeList(form).Items.Cast<object>());
                Assert.Empty(thrown);
            });
        }

        // A press on a drawing, with a value left open in a table (#1603): it selects the bar it would select with nothing
        // open. The drawing is zoomed in first, so a drawing fitted again before the press acts would give another bar, or none.
        [Theory]
        [InlineData(null)]
        [InlineData(SampleCount)]
        [InlineData("19")]
        public void One_press_on_a_drawing_selects_the_bar_under_it_and_confirms_a_value_left_open(string typed)
        {
            With("clay-light-data-drawing", form =>
            {
                Open(form, "cage");
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                string count = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count);
                DrawingCanvas drawing = Drawing(form, "Elevation, P1");
                ZoomIn(drawing);
                double scale = drawing.View.Scale;
                Point on = OnABar(drawing);
                Assert.Empty(Press(drawing, on));
                EntityRef bar = drawing.Selected;
                Assert.False(bar.IsEmpty, "The press with nothing open selects a bar.");
                drawing.Select(default(EntityRef));
                if (typed != null) TypeWithoutConfirming(zones, ZoneRow, count, typed);

                List<Exception> thrown = Press(drawing, on);

                Assert.False(zones.IsCurrentCellInEditMode);
                if (typed != null) Assert.Equal(CellValue.FromNumber(double.Parse(typed)), zones.Rows[ZoneRow].Cells[count].Value);
                Assert.Same(drawing, Drawing(form, "Elevation, P1"));
                Assert.Equal(bar, drawing.Selected);
                Assert.Equal(scale, ViewOf(drawing).Scale, 9);
                Assert.True(drawing.Focused);
                Assert.Empty(thrown);
            });
        }

        // The same press drags the drawing, on the elevation and on the sheet.
        [Theory]
        [InlineData("clay-light-data-drawing", "Elevation, P1")]
        [InlineData("clay-light-data-sheet-2", "Sheet 2, P1")]
        public void One_drag_on_a_drawing_moves_it_and_confirms_a_value_left_open(string state, string caption)
        {
            With(state, form =>
            {
                Open(form, "cage");
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                DrawingCanvas drawing = Drawing(form, caption);
                ZoomIn(drawing);
                Point2 centre = drawing.View.WorldCentre;
                double scale = drawing.View.Scale;
                TypeWithoutConfirming(zones, ZoneRow, RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count), "19");

                // Windows gives the canvas the pointer's places at its own scale, so the drag is the one the canvas saw.
                int from = 0, to = 0;
                drawing.MouseDown += (sender, e) => from = e.X;
                drawing.MouseUp += (sender, e) => to = e.X;

                List<Exception> thrown = Press(drawing, dragX: 40);

                Assert.False(zones.IsCurrentCellInEditMode);
                Assert.Same(drawing, Drawing(form, caption));
                Assert.Equal(scale, ViewOf(drawing).Scale, 9);
                Assert.True(to - from >= 30, "The canvas had the whole press: " + from + " to " + to);
                Assert.Equal(centre.X - (to - from) / scale, ViewOf(drawing).WorldCentre.X, 6);
                Assert.Empty(thrown);
            });
        }

        // The value confirmed by the press leaves the pressed type out: the pane shows the next type, fitted, with nothing
        // selected, as it does after any edit.
        [Fact]
        public void A_press_on_a_drawing_whose_type_the_value_leaves_out_shows_the_next_type_fitted()
        {
            With("clay-light-data-drawing", form =>
            {
                Open(form, "cage");
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                DrawingCanvas drawing = Drawing(form, "Elevation, P1");
                ZoomIn(drawing);
                Point on = OnABar(drawing);
                TypeWithoutConfirming(zones, ZoneRow, RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count), LeavesP1Out);

                List<Exception> thrown = Press(drawing, on);

                Assert.Contains(Descendants(form).OfType<System.Windows.Forms.Label>(), l => !l.IsDisposed && l.Text == "Not drawn: P1 (bars run into each other)");
                DrawingCanvas next = Drawing(form, "Elevation, P2");
                Assert.True(next.Selected.IsEmpty);
                AssertFitted(next);
                Assert.Empty(thrown);
            });
        }

        // #1439: one press on a type's "Not drawn" line opens the Issues tab on its Error, with a value left open or none, even
        // where that value moves the line: "400" leaves P1 out too, whose line comes above P4's.
        [Theory]
        [InlineData(null)]
        [InlineData("19")]
        [InlineData(LeavesP1Out)]
        public void One_press_on_a_not_drawn_line_opens_its_issue_and_confirms_a_value_left_open(string typed)
        {
            With("clay-light-not-drawn", form =>
            {
                Open(form, "cage");
                ((WindowView)form.Tag).OpenTab("rebarx.drawing");
                Pump();
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                string count = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count);
                if (typed != null) TypeWithoutConfirming(zones, ZoneRow, count, typed);

                List<Exception> thrown = Press(NotDrawn(form, "P4"), OnItsWords, hover: true);

                Assert.Empty(thrown);
                if (typed != null) Assert.Equal(CellValue.FromNumber(double.Parse(typed)), zones.Rows[ZoneRow].Cells[count].Value);
                FindingsList list = Descendants(form).OfType<FindingsList>().Single(l => l.Visible);
                DataGridView rows = Descendants(list).OfType<DataGridView>().Single();
                Assert.True(rows.Focused, "the row has the focus");
                Assert.Contains("Drawing/P4", list.Shown.ElementAt(rows.CurrentCellAddress.Y).Blocks);
            });
        }

        // The value left open mends the type the line is about: the press still opens the tab, and the line goes after it.
        [Fact]
        public void A_press_on_a_not_drawn_line_that_the_value_takes_away_opens_the_tab_and_throws_nothing()
        {
            With("clay-light-not-drawn", form =>
            {
                Open(form, "cage");
                ((WindowView)form.Tag).OpenTab("rebarx.drawing");
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                string count = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count);
                TypeWithoutConfirming(zones, ZoneRow, count, LeavesP1Out);
                Assert.True(zones.EndEdit());
                Pump();
                LinkLine line = NotDrawn(form, "P1");
                TypeWithoutConfirming(zones, ZoneRow, count, SampleCount);

                List<Exception> thrown = Press(line, OnItsWords, hover: true);

                Assert.Empty(thrown);
                Assert.Contains(Descendants(form).OfType<FindingsList>(), l => l.Visible);
                Assert.True(line.IsDisposed, "P1 is drawn again, so its line went");
            });
        }

        // An edit elsewhere leaves the line the control it was, so the keyboard's focus stays on it.
        [Fact]
        public void A_not_drawn_line_stays_the_same_control_and_keeps_the_focus_across_a_refill()
        {
            With("clay-light-not-drawn", form =>
            {
                Open(form, "cage");
                ((WindowView)form.Tag).OpenTab("rebarx.drawing");
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                LinkLine line = NotDrawn(form, "P4");
                string version = Drawing(form, "Elevation, P1").Scene.Version;
                TypeWithoutConfirming(zones, ZoneRow, RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count), "19");

                // The focus moved by the keyboard confirms the value, which refills the tab at once.
                line.Focus();
                Pump();

                Assert.NotEqual(version, Drawing(form, "Elevation, P1").Scene.Version);
                Assert.Same(line, NotDrawn(form, "P4"));
                Assert.True(line.Focused);
            });
        }

        // The line spans the pane, and only its words are the link.
        private static readonly Point OnItsWords = new Point(30, 8);

        private static LinkLine NotDrawn(Form form, string mark) =>
            Descendants(form).OfType<LinkLine>().Single(l => !l.IsDisposed && l.Text == "Not drawn: " + mark + " (bars run into each other)");

        // An edit with no press on a drawing leaves the pane as before #1603: the drawings fitted, nothing selected.
        [Fact]
        public void A_value_confirmed_in_its_table_fits_the_drawings_and_selects_nothing()
        {
            With("clay-light-data-drawing", form =>
            {
                Open(form, "cage");
                TableEditor zones = Grid(form, PileTables.Longitudinal);
                DrawingCanvas drawing = Drawing(form, "Elevation, P1");
                ZoomIn(drawing);
                Point on = OnABar(drawing);
                Assert.Empty(Press(drawing, on));
                Assert.False(drawing.Selected.IsEmpty);
                string version = drawing.Scene.Version;
                TypeWithoutConfirming(zones, ZoneRow, RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count), "19");

                Assert.True(zones.EndEdit());
                Pump();

                DrawingCanvas after = Drawing(form, "Elevation, P1");
                Assert.NotEqual(version, after.Scene.Version);
                Assert.True(after.Selected.IsEmpty);
                AssertFitted(after);
            });
        }

        private static DrawingCanvas Drawing(Form form, string caption) =>
            Descendants(form).OfType<DrawingCanvas>().Single(c => !c.IsDisposed && c.Visible && c.AccessibleName == caption);

        // Ctrl and the wheel over the drawing's middle, a few notches in.
        private static void ZoomIn(DrawingCanvas drawing)
        {
            double fitted = ViewOf(drawing).Scale;
            Point screen = drawing.PointToScreen(new Point(drawing.Width / 2, drawing.Height / 2));
            for (int i = 0; i < 3; i++)
                Assert.True(PostMessage(drawing.Handle, WM_MOUSEWHEEL, (IntPtr)((120 << 16) | MK_CONTROL), (IntPtr)((screen.Y << 16) | (screen.X & 0xFFFF))));
            Pump();
            Assert.True(ViewOf(drawing).Scale > fitted * 1.2, "The wheel zoomed the drawing in.");
        }

        // A point on an upright bar line the zoomed drawing shows, the furthest from its middle.
        private static Point OnABar(DrawingCanvas drawing)
        {
            ViewTransform view = ViewOf(drawing);
            int middle = drawing.Height / 2;
            Point[] on = drawing.Scene.Layers.SelectMany(l => l.Primitives).OfType<Polyline>()
                .Where(line => !line.Entity.IsEmpty && line.Points.Count == 2 && line.Points[0].X == line.Points[1].X)
                .Select(line => new { From = view.ToDevice(line.Points[0]), To = view.ToDevice(line.Points[1]) })
                .Where(l => Math.Min(l.From.Y, l.To.Y) < middle && Math.Max(l.From.Y, l.To.Y) > middle && l.From.X > 0 && l.From.X < drawing.Width)
                .Select(l => new Point((int)Math.Round(l.From.X), middle)).ToArray();
            Assert.NotEmpty(on);
            return on.OrderByDescending(p => Math.Abs(p.X - drawing.Width / 2)).First();
        }

        // The view is the one a fit gives.
        private static void AssertFitted(DrawingCanvas drawing)
        {
            ViewTransform shown = ViewOf(drawing);
            drawing.FitToExtents();
            ViewTransform fitted = ViewOf(drawing);
            Assert.Equal(fitted.Scale, shown.Scale, 9);
            Assert.Equal(fitted.WorldCentre, shown.WorldCentre);
        }

        // The view the drawing shows. A window kept off the screen is never painted, which is when a fit is worked out: asking
        // for bounds works it out too.
        private static ViewTransform ViewOf(DrawingCanvas drawing)
        {
            drawing.DeviceBoundsOf(default(EntityRef));
            return drawing.View;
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

        // One press of the left button at the control's middle, or at the point given, as Windows delivers it: down on the control, then up on the
        // window that holds the capture after the down was handled, or else on the window under the pointer, each in that
        // window's own coordinates, each from the message loop. What a window message threw, in order.
        // The button reads as down from the down to the up, as it does in a real press: WinForms reads it from the thread's
        // key state (Control.MouseButtons), which a posted message leaves up. Read up, a radio taking the focus checks itself
        // (RadioButton.OnEnter, as an arrow key moving onto it does), so the press would pass without its release.
        private static List<Exception> Press(Control control, Point? at = null, int dragX = 0, bool hover = false)
        {
            var thrown = new List<Exception>();
            Point screen = control.PointToScreen(at ?? new Point(control.Width / 2, control.Height / 2));
            var stays = new PointerStays();
            if (hover) Application.AddMessageFilter(stays);
            try
            {
                // Windows' link takes a press only where the pointer moved onto it first, as a real one always has.
                if (hover) Post(control.Handle, WM_MOUSEMOVE, 0, screen);
                LeftButton(down: true);
                Post(control.Handle, WM_LBUTTONDOWN, MK_LBUTTON, screen);
                Pump(thrown);
                IntPtr up = GetCapture();
                if (up == IntPtr.Zero) up = WindowFromPoint(screen);
                Assert.NotEqual(IntPtr.Zero, up);
                if (dragX != 0)
                {
                    screen.Offset(dragX, 0);
                    Post(up, WM_MOUSEMOVE, MK_LBUTTON, screen);
                    Pump(thrown);
                }
                LeftButton(down: false);
                Post(up, WM_LBUTTONUP, 0, screen);
                Pump(thrown);
            }
            finally
            {
                LeftButton(down: false);
                Application.RemoveMessageFilter(stays);
            }
            return thrown;
        }

        // The machine's own pointer is elsewhere, so Windows says it left the control as soon as the posted move is handled, and
        // a link lets its press go. A real press has the pointer on the link.
        private sealed class PointerStays : IMessageFilter
        {
            public bool PreFilterMessage(ref Message m) => m.Msg == WM_MOUSELEAVE;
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
