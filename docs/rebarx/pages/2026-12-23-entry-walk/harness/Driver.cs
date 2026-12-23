using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace mbi.entrywalk
{
    /// <summary>Real key and mouse messages through a model of Excel's loop, counted. Follows NativeKeyRouteTests.PumpLikeExcel.</summary>
    internal sealed class Driver
    {
        public int Chars, Tabs, Enters, Clicks, OtherKeys;
        public int Lost;
        public readonly StringBuilder Log = new StringBuilder();
        private readonly Form _window;
        private readonly IntPtr _layout;

        public Driver(Form window)
        {
            _window = window;
            SetKeyboardState(new byte[256]);
            _layout = GetKeyboardLayout(0);
            if (VkKeyScanEx('P', _layout) == -1 || ((long)_layout & 0xFF) != 9)
            {
                var all = new IntPtr[32];
                int n = GetKeyboardLayoutList(32, all);
                foreach (IntPtr l in all.Take(n)) if (((long)l & 0xFF) == 9) { ActivateKeyboardLayout(l, 0); _layout = l; break; }
            }
            Say("keyboard layout " + ((long)_layout).ToString("X"));
        }

        public void Say(string line) { Log.AppendLine(line); Console.WriteLine(line); }
        public string Counts() => "chars=" + Chars + " tab=" + Tabs + " enter=" + Enters + " click=" + Clicks + " other=" + OtherKeys + " | non-value=" + (Tabs + Enters + Clicks + OtherKeys);
        public void Zero() { Chars = Tabs = Enters = Clicks = OtherKeys = 0; }

        public void Type(string text) { foreach (char c in text) { Char(c); Chars++; } }

        private void Char(char c)
        {
            short scan = VkKeyScanEx(c, _layout);
            if (scan == -1) throw new InvalidOperationException("no key for " + c);
            Send((Keys)(scan & 0xFF), (scan & 0x100) != 0, false, false);
        }

        public void Press(Keys key, bool shift = false, bool ctrl = false, bool alt = false)
        {
            if (key == Keys.Tab) Tabs++; else if (key == Keys.Enter) Enters++; else OtherKeys++;
            Send(key, shift, ctrl, alt);
        }

        private void Send(Keys key, bool shift, bool ctrl, bool alt)
        {
            var state = new byte[256];
            if (shift) { state[0x10] = 0x80; state[0xA0] = 0x80; }
            if (ctrl) { state[0x11] = 0x80; state[0xA2] = 0x80; }
            if (alt) { state[0x12] = 0x80; state[0xA4] = 0x80; }
            state[(int)key] = 0x80;
            SetKeyboardState(state);
            int scan = MapVirtualKey((int)key, 0);
            IntPtr to = GetFocus();
            if (to == IntPtr.Zero) { Lost++; Say("  !! no focused window for " + key); to = _window.Handle; }
            int down = 1 | (scan << 16) | (alt ? 1 << 29 : 0);
            PostMessage(to, alt ? 0x0104 : 0x0100, (IntPtr)(int)key, (IntPtr)down);
            int taken = Pump();
            state[(int)key] = 0;
            SetKeyboardState(state);
            to = GetFocus();
            if (to != IntPtr.Zero) PostMessage(to, alt ? 0x0105 : 0x0101, (IntPtr)(int)key, new IntPtr(unchecked((int)(0xC0000001 | (uint)(scan << 16)))));
            taken += Pump();
            SetKeyboardState(new byte[256]);
            if (taken > 0) { Lost++; Say("  !! " + taken + " key message(s) went to Excel's loop for " + key); }
        }

        public void ClickAt(Control c, Point p)
        {
            Clicks++;
            IntPtr at = (IntPtr)((p.Y << 16) | (p.X & 0xFFFF));
            PostMessage(c.Handle, 0x0200, IntPtr.Zero, at);
            PostMessage(c.Handle, 0x0201, (IntPtr)1, at);
            PostMessage(c.Handle, 0x0202, IntPtr.Zero, at);
            Pump();
        }

        public void Click(Control c) => ClickAt(c, new Point(c.Width / 2, c.Height / 2));

        public void ClickCell(DataGridView g, int row, string column)
        {
            // What a user scrolls to first (wheel or scroll bar), written down, and not counted as a click.
            int c = g.Columns[column].Index;
            Rectangle r = g.GetCellDisplayRectangle(c, row, true);
            if (r.Width < 8 || r.Height < 8)
            {
                Say("  (cell " + (row + 1) + "/" + column + " off screen, visible part " + r + ", grid " + g.ClientSize + ", sideways " + g.HorizontalScrollingOffset + ": scrolled into view)");
                if (g.Columns[column].Frozen == false) g.FirstDisplayedScrollingColumnIndex = c;
                if (g.GetCellDisplayRectangle(c, row, true).Height < 8) g.FirstDisplayedScrollingRowIndex = row;
                Pump(); r = g.GetCellDisplayRectangle(c, row, true);
            }
            if (r.IsEmpty) throw new InvalidOperationException("cell not shown " + row + "/" + column);
            ClickAt(g, new Point(r.X + r.Width / 3, r.Y + r.Height / 2));
        }

        public void Settle(int ms = 700)
        {
            var w = Stopwatch.StartNew();
            while (w.ElapsedMilliseconds < ms) { Pump(); Thread.Sleep(5); }
        }

        /// <summary>Excel's loop: dispatches everything but the keys, which it keeps (NativeKeyRouteTests).</summary>
        public int Pump()
        {
            int taken = 0; Msg m;
            while (PeekMessage(out m, IntPtr.Zero, 0, 0, 0) && PeekMessage(out m, IntPtr.Zero, 0, 0, 1))
            {
                if (m.message >= 0x0100 && m.message <= 0x0109) { taken++; continue; }
                TranslateMessage(ref m);
                DispatchMessage(ref m);
            }
            return taken;
        }

        public Control Focus() { IntPtr h = GetFocus(); return h == IntPtr.Zero ? null : Control.FromChildHandle(h); }

        public string Where() => WhereIn() + (GetActiveWindow() == _window.Handle ? "" : "  [active window: " + ActiveName() + "]");
        private static string ActiveName() { IntPtr a = GetActiveWindow(); Control c = Control.FromHandle(a); return a == IntPtr.Zero ? "none" : c == null ? a.ToString() : c.GetType().Name + " '" + c.Text + "'"; }
        public void Activate() { SetActiveWindow(_window.Handle); Pump(); }
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr h);

        private string WhereIn()
        {
            Control c = Focus();
            if (c == null) return "focus: NONE";
            DataGridView g = null;
            for (Control p = c; p != null; p = p.Parent) if (p is DataGridView d) { g = d; break; }
            if (g == null) return "focus: " + c.GetType().Name + " '" + (string.IsNullOrEmpty(c.Text) ? c.Name : c.Text) + "'" + (c is TreeView t ? " node '" + t.SelectedNode?.Text + "'" : "");
            string at = g.CurrentCell == null ? "no current cell" : "row " + (g.CurrentCell.RowIndex + 1) + "/" + g.RowCount + " '" + Label(g) + "'";
            return "focus: grid " + (g.AccessibleName ?? g.Name) + " " + at + (g.IsCurrentCellInEditMode ? " EDITING «" + g.EditingControl?.Text + "»" + (g.EditingControl is ComboBox b ? (b.DroppedDown ? " list open" : " list closed") : "") : " value «" + g.CurrentCell?.FormattedValue + "»")
                   + (c is DataGridView || c == g.EditingControl ? "" : " [focus in " + c.GetType().Name + "]");
        }

        private static string Label(DataGridView g) =>
            g.Columns.Contains("Column") ? g.Rows[g.CurrentCell.RowIndex].Cells["Column"].Value + "/" + g.Columns[g.CurrentCell.ColumnIndex].Name : g.Columns[g.CurrentCell.ColumnIndex].Name;

        [StructLayout(LayoutKind.Sequential)] private struct Msg { public IntPtr hwnd; public int message; public IntPtr wParam, lParam; public int time, x, y; }
        [DllImport("user32.dll")] private static extern bool PeekMessage(out Msg m, IntPtr h, uint a, uint b, uint r);
        [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Msg m);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref Msg m);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern IntPtr GetFocus();
        [DllImport("user32.dll")] private static extern bool SetKeyboardState(byte[] s);
        [DllImport("user32.dll")] private static extern short VkKeyScanEx(char c, IntPtr l);
        [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint t);
        [DllImport("user32.dll")] private static extern int GetKeyboardLayoutList(int n, IntPtr[] l);
        [DllImport("user32.dll")] private static extern IntPtr ActivateKeyboardLayout(IntPtr l, uint f);
        [DllImport("user32.dll")] private static extern int MapVirtualKey(int c, int t);
    }
}
