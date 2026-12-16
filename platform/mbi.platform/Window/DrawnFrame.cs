using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's drawn frame (Oxygen rule <c>app-window-draws-its-title-bar</c>, decision 0028; W-S6 part 1, #306),
    /// plugged into <see cref="ShellWindow.Frame"/>. It keeps everything Windows' title bar gives (titlebar-design;
    /// rule 0028), with Windows' own frame and styles left as they are:
    /// <list type="bullet">
    /// <item><description><c>WM_NCCALCSIZE</c>: the client area is the window less its side and bottom resize borders,
    /// which Windows keeps; the caption is gone and the top row (A) takes its place. Maximised, the client starts below
    /// the frame Windows pushes off the monitor, so nothing is cut.</description></item>
    /// <item><description><c>WM_NCHITTEST</c>: a top resize band as tall as Windows' own frame; <c>HTMAXBUTTON</c> over
    /// A3's maximise button, which gives Snap layouts (Microsoft, "Support snap layouts for desktop apps on Windows
    /// 11"); <c>HTCAPTION</c> over A's empty space, which gives dragging, double-click to maximise or restore, and the
    /// system menu on a right press and Alt+Space. Everything else is Windows' own answer.</description></item>
    /// </list>
    /// The edge Windows 11 draws round the window takes the theme's <see cref="WindowTheme.Edge"/> through
    /// <c>DWMWA_BORDER_COLOR</c>, on Windows 11 (build 22000) and later only, and no other DWM attribute (owner,
    /// #306 -7769626550, Q3). Hover and press on the drawn maximise button wait on #619, which gives the frame the
    /// non-client mouse messages and <c>WM_NCACTIVATE</c>. Its Windows calls go through <see cref="IWindowFrameApi"/>.
    /// </summary>
    internal sealed class DrawnFrame : IWindowFrame
    {
        public const int HTCLIENT = 1;
        public const int HTCAPTION = 2;
        public const int HTMAXBUTTON = 9;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;

        private readonly Form _window;
        private readonly IWindowFrameApi _api;
        private readonly Func<Point, int> _zoneAt;

        /// <param name="window">The window the frame is drawn for.</param>
        /// <param name="api">Windows' calls.</param>
        /// <param name="zoneAt">
        /// What lies at a point on the screen inside the window's client area: <see cref="HTCAPTION"/>,
        /// <see cref="HTMAXBUTTON"/> or <see cref="HTCLIENT"/>, as the top row lays its parts out.
        /// </param>
        public DrawnFrame(Form window, IWindowFrameApi api, Func<Point, int> zoneAt)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _zoneAt = zoneAt ?? throw new ArgumentNullException(nameof(zoneAt));
        }

        public bool TryNcCalcSize(ref Message m)
        {
            if (m.WParam == IntPtr.Zero) return false;
            // NCCALCSIZE_PARAMS starts with the proposed window rectangle, which Windows turns into the client's: its
            // sides and bottom are kept, and its top goes back to the window's own top.
            var proposed = Marshal.PtrToStructure<Rect>(m.LParam);
            _api.DefWindowProc(m.HWnd, m.Msg, m.WParam, m.LParam);
            var client = Marshal.PtrToStructure<Rect>(m.LParam);
            client.Top = _window.WindowState == FormWindowState.Maximized ? proposed.Top + _api.ResizeFrameHeight(m.HWnd) : proposed.Top;
            Marshal.StructureToPtr(client, m.LParam, false);
            m.Result = IntPtr.Zero;
            return true;
        }

        public bool TryNcHitTest(ref Message m)
        {
            IntPtr own = _api.DefWindowProc(m.HWnd, m.Msg, m.WParam, m.LParam);
            if ((int)own != HTCLIENT) return false;

            long l = (long)m.LParam;
            var screen = new Point(unchecked((short)l), unchecked((short)(l >> 16)));
            Rectangle window = _window.Bounds;
            if (_window.WindowState != FormWindowState.Maximized && screen.Y < window.Top + _api.ResizeFrameHeight(m.HWnd))
            {
                int corner = _api.ResizeFrameWidth(m.HWnd) * 2;
                int code = screen.X < window.Left + corner ? HTTOPLEFT : screen.X >= window.Right - corner ? HTTOPRIGHT : HTTOP;
                m.Result = (IntPtr)code;
                return true;
            }

            int zone = _zoneAt(screen);
            if (zone == HTCLIENT) return false;
            m.Result = (IntPtr)zone;
            return true;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
    }
}
