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
    /// <item><description><c>WM_NCHITTEST</c>: a top resize band as tall as Windows' own frame, with corners as wide as
    /// <see cref="IWindowFrameApi.ResizeCornerWidth"/>, and none while Windows has the window maximised; <c>HTMAXBUTTON</c> over
    /// A3's maximise button, which gives Snap layouts (Microsoft, "Support snap layouts for desktop apps on Windows
    /// 11"); <c>HTCAPTION</c> over A's empty space, which gives dragging, double-click to maximise or restore, and the
    /// system menu on a right press and Alt+Space. Everything else is Windows' own answer.</description></item>
    /// <item><description>The non-client messages (#619): because the hit test answers <c>HTMAXBUTTON</c>, the pointer
    /// over maximise arrives as <c>WM_NCMOUSEMOVE</c> and its press as <c>WM_NCLBUTTONDOWN</c> and <c>WM_NCLBUTTONUP</c>.
    /// The frame draws their hover and press on A3 and presses maximise on the release, as Snap layouts' guide has it;
    /// left to Windows, a press would track Windows' own button over the drawn one. Every other non-client press is
    /// Windows' own. <c>WM_NCACTIVATE</c> draws A3 active or not and answers TRUE without Windows' handling, which
    /// would paint its own caption over the top row.</description></item>
    /// </list>
    /// The edge Windows 11 draws round the window takes the theme's <see cref="WindowTheme.Edge"/> through
    /// <c>DWMWA_BORDER_COLOR</c> (<see cref="WindowView"/>; owner, #306 -7769626550, Q3). Its Windows calls go through
    /// <see cref="IWindowFrameApi"/>.
    /// </summary>
    internal sealed class DrawnFrame : IWindowFrame
    {
        public const int HTCLIENT = 1;
        public const int HTCAPTION = 2;
        public const int HTMAXBUTTON = 9;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;

        private const int WM_NCACTIVATE = 0x0086;
        private const int WM_NCMOUSEMOVE = 0x00A0;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_NCLBUTTONUP = 0x00A2;
        private const int WM_NCLBUTTONDBLCLK = 0x00A3;
        private const int WM_NCMOUSELEAVE = 0x02A2;

        private readonly Form _window;
        private readonly IWindowFrameApi _api;
        private readonly ICaptionSurface _caption;
        private readonly Func<Point, int> _zoneAt;
        private bool _held;

        /// <param name="window">The window the frame is drawn for.</param>
        /// <param name="api">Windows' calls.</param>
        /// <param name="caption">A3, which draws maximise's hover and press and the window's active state.</param>
        /// <param name="zoneAt">
        /// What lies at a point on the screen inside the window's client area: <see cref="HTCAPTION"/>,
        /// <see cref="HTMAXBUTTON"/> or <see cref="HTCLIENT"/>, as the top row lays its parts out.
        /// </param>
        /// <exception cref="ArgumentNullException">Any argument is null.</exception>
        public DrawnFrame(Form window, IWindowFrameApi api, ICaptionSurface caption, Func<Point, int> zoneAt)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _caption = caption ?? throw new ArgumentNullException(nameof(caption));
            _zoneAt = zoneAt ?? throw new ArgumentNullException(nameof(zoneAt));
        }

        /// <inheritdoc/>
        public bool TryNcCalcSize(ref Message m)
        {
            if (m.WParam == IntPtr.Zero) return false;
            // NCCALCSIZE_PARAMS starts with the proposed window rectangle, which Windows turns into the client's: its
            // sides and bottom are kept, and its top goes back to the window's own top.
            var proposed = Marshal.PtrToStructure<Rect>(m.LParam);
            _api.DefWindowProc(m.HWnd, m.Msg, m.WParam, m.LParam);
            var client = Marshal.PtrToStructure<Rect>(m.LParam);
            // Windows' state, not WindowState: WinForms updates that after this message, so it is the state being left.
            client.Top = _api.IsMaximized(m.HWnd) ? proposed.Top + _api.ResizeFrameHeight(m.HWnd) : proposed.Top;
            Marshal.StructureToPtr(client, m.LParam, false);
            m.Result = IntPtr.Zero;
            return true;
        }

        /// <inheritdoc/>
        public bool TryNcHitTest(ref Message m)
        {
            IntPtr own = _api.DefWindowProc(m.HWnd, m.Msg, m.WParam, m.LParam);
            if ((int)own != HTCLIENT) return false;

            long l = (long)m.LParam;
            var screen = new Point(unchecked((short)l), unchecked((short)(l >> 16)));
            Rectangle window = _window.Bounds;
            if (!_api.IsMaximized(m.HWnd) && screen.Y < window.Top + _api.ResizeFrameHeight(m.HWnd))
            {
                int corner = _api.ResizeCornerWidth(m.HWnd);
                int code = screen.X < window.Left + corner ? HTTOPLEFT : screen.X >= window.Right - corner ? HTTOPRIGHT : HTTOP;
                m.Result = (IntPtr)code;
                return true;
            }

            int zone = _zoneAt(screen);
            if (zone == HTCLIENT) return false;
            m.Result = (IntPtr)zone;
            return true;
        }

        /// <inheritdoc/>
        public bool TryNonClientMessage(ref Message m)
        {
            bool onMaximize = (int)(long)m.WParam == HTMAXBUTTON;
            switch (m.Msg)
            {
                case WM_NCACTIVATE:
                    _caption.WindowActive = m.WParam != IntPtr.Zero;
                    // Losing activation mid-press (Alt+Tab, a dialog) cancels the press: its release may never come here.
                    if (!_caption.WindowActive) Clear();
                    m.Result = (IntPtr)1;
                    return true;
                case WM_NCMOUSEMOVE:
                    if (!onMaximize)
                    {
                        // Off maximise while held, the press is drawn up but stays held: back on it, it is drawn pressed
                        // again and the release presses it, as Windows' own caption buttons do.
                        LeaveMaximize();
                        return false;
                    }
                    if (_caption.Hover != CaptionPart.Maximize) _api.TrackNonClientLeave(m.HWnd);
                    _caption.Hover = CaptionPart.Maximize;
                    if (_held) _caption.Pressed = CaptionPart.Maximize;
                    m.Result = IntPtr.Zero;
                    return true;
                case WM_NCMOUSELEAVE:
                    // Out of the non-client area the release may never come here (no capture is taken), so leaving
                    // cancels the press.
                    Clear();
                    return false;
                case WM_NCLBUTTONDOWN:
                case WM_NCLBUTTONDBLCLK:
                    if (!onMaximize) return false;
                    _caption.Hover = CaptionPart.Maximize;
                    _caption.Pressed = CaptionPart.Maximize;
                    _held = true;
                    m.Result = IntPtr.Zero;
                    return true;
                case WM_NCLBUTTONUP:
                    if (!onMaximize)
                    {
                        Clear();
                        return false;
                    }
                    bool held = _held;
                    _held = false;
                    _caption.Pressed = CaptionPart.None;
                    m.Result = IntPtr.Zero;
                    if (held) _caption.Press(CaptionPart.Maximize);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Draws maximise neither hovered nor pressed; a press held on it stays held.</summary>
        private void LeaveMaximize()
        {
            if (_caption.Hover == CaptionPart.Maximize) _caption.Hover = CaptionPart.None;
            _caption.Pressed = CaptionPart.None;
        }

        /// <summary>Draws maximise neither hovered nor pressed, and ends a press held on it.</summary>
        private void Clear()
        {
            LeaveMaximize();
            _held = false;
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
