using System;
using System.Drawing;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>
    /// The view's root, which holds A over the root that shares the width, and hears what the window as a whole answers:
    /// a press anywhere in it, by Windows' own <c>WM_PARENTNOTIFY</c>, which every ancestor of a pressed child is sent, so
    /// no hook and no message filter is needed (the sidebar over the page closes on a press outside it, NavigationView's
    /// light dismiss, #181 -7741202976); and the keys no child takes: F6 and Shift+F6 between the panes (Microsoft's
    /// keyboard accelerators, "Go to the next/previous UI pane"), and Esc, which closes the sidebar over the page
    /// (NavigationView's keyboard table). UI thread only.
    /// </summary>
    internal sealed class WindowRoot : Control
    {
        private const int WM_PARENTNOTIFY = 0x0210;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_XBUTTONDOWN = 0x020B;

        /// <summary>A press in the window, at a point on the screen.</summary>
        public Action<Point> Pressed { get; set; }

        /// <summary>Esc: whether the window took it (it closed something), so the page does not see it.</summary>
        public Func<bool> Escape { get; set; }

        /// <summary>F6 (true) or Shift+F6 (false): whether the focus moved to another pane.</summary>
        public Func<bool, bool> MovePane { get; set; }

        /// <summary>Ctrl+Shift+\: expands the open side pane, or restores the three parts (G6.2, #900).</summary>
        public Func<bool> Expand { get; set; }

        /// <summary>
        /// The pane F6 (<paramref name="forward"/>) or Shift+F6 moves to: the next of <paramref name="count"/> panes in
        /// reading order after <paramref name="current"/> that can take the focus, round from the last to the first; the
        /// current one again where no other can; or -1 where none can. A <paramref name="current"/> of -1 means the focus is
        /// in no pane, so F6 starts at the first and Shift+F6 at the last.
        /// </summary>
        public static int NextPane(int count, int current, bool forward, Func<int, bool> canTake)
        {
            if (canTake == null) throw new ArgumentNullException(nameof(canTake));
            if (count <= 0) return -1;
            int from = current >= 0 && current < count ? current : forward ? -1 : count;
            for (int step = 1; step <= count; step++)
            {
                int index = ((from + (forward ? step : -step)) % count + count) % count;
                if (canTake(index)) return index;
            }
            return -1;
        }

        /// <summary>Takes a key the window answers, as <see cref="ProcessCmdKey"/> does: whether it took it.</summary>
        internal bool Key(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.F6:
                    return MovePane?.Invoke(true) ?? false;
                case Keys.F6 | Keys.Shift:
                    return MovePane?.Invoke(false) ?? false;
                case Keys.Escape:
                    return Escape?.Invoke() ?? false;
                case Keys.Control | Keys.Shift | Keys.OemBackslash:
                case Keys.Control | Keys.Shift | Keys.OemPipe:
                    return Expand?.Invoke() ?? false;
                default:
                    return false;
            }
        }

        /// <summary>Hands a message to the root, as Windows does; for the tests, which show no window.</summary>
        internal void Send(ref Message m) => WndProc(ref m);

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            return Key(keyData) || base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_PARENTNOTIFY && IsPressNotice(m.WParam))
            {
                // A press's point comes in this window's client coordinates, in lParam's two words.
                long l = m.LParam.ToInt64();
                var point = new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF));
                Pressed?.Invoke(PointToScreen(point));
            }
            base.WndProc(ref m);
        }

        /// <summary>
        /// Whether a <c>WM_PARENTNOTIFY</c>'s wParam tells of a press: any mouse button down (left, right, middle, X), not
        /// a child created or destroyed. The low word is the event; an X button's high word names which one.
        /// </summary>
        internal static bool IsPressNotice(IntPtr wParam) => IsPress(LowWord(wParam));

        private static int LowWord(IntPtr value) => (int)(value.ToInt64() & 0xFFFF);

        private static bool IsPress(int message) =>
            message == WM_LBUTTONDOWN || message == WM_RBUTTONDOWN || message == WM_MBUTTONDOWN || message == WM_XBUTTONDOWN;
    }
}
