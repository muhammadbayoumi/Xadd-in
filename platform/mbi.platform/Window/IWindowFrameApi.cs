using System;
using System.Drawing;

namespace mbi.platform.window
{
    /// <summary>
    /// The Windows calls the drawn frame makes, behind a seam: platform code runs no native code (guard G13, design 2.9),
    /// so the host implements it (<c>mbiXaddin/PlatformBridge/NativeWindowFrameApi.cs</c>), as it does
    /// <see cref="hosting.IShellWindowApi"/>.
    /// </summary>
    public interface IWindowFrameApi
    {
        /// <summary>Windows' own handling of a message (<c>DefWindowProc</c>).</summary>
        IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        /// <summary>
        /// The height of the resize frame Windows gives a sizable window at its DPI (<c>SM_CYSIZEFRAME</c> and
        /// <c>SM_CXPADDEDBORDER</c>): the top resize band, and what a maximised window has off the monitor.
        /// </summary>
        int ResizeFrameHeight(IntPtr hwnd);

        /// <summary>The width of the same frame at the window's sides (<c>SM_CXSIZEFRAME</c> and <c>SM_CXPADDEDBORDER</c>).</summary>
        int ResizeFrameWidth(IntPtr hwnd);

        /// <summary>
        /// How far along the top resize band each top corner reaches from the window's edge: the side frame
        /// (<see cref="ResizeFrameWidth"/>) and a caption button's width (<c>SM_CXSIZE</c>). Microsoft documents no corner
        /// size; this is how Wine's <c>DefWindowProc</c> answers <c>WM_NCHITTEST</c> on a top border
        /// (<c>dlls/win32u/defwnd.c</c>, the "top sizing border" check, at e93c13b), with the rectangle already inset by
        /// the frame.
        /// </summary>
        int ResizeCornerWidth(IntPtr hwnd);

        /// <summary>
        /// Whether Windows has the window maximised now (<c>IsZoomed</c>). Not <see cref="System.Windows.Forms.Form.WindowState"/>:
        /// WinForms updates that only at <c>WM_WINDOWPOSCHANGED</c>, after <c>WM_NCCALCSIZE</c> has been answered.
        /// </summary>
        bool IsMaximized(IntPtr hwnd);

        /// <summary>Makes Windows ask <c>WM_NCCALCSIZE</c> again (<c>SetWindowPos</c> with <c>SWP_FRAMECHANGED</c>).</summary>
        void FrameChanged(IntPtr hwnd);

        /// <summary>
        /// Sets the edge Windows 11 draws round the window (<c>DWMWA_BORDER_COLOR</c>); false, and nothing set, before
        /// Windows 11 (build 22000).
        /// </summary>
        bool SetEdgeColour(IntPtr hwnd, Color colour);

        /// <summary>
        /// Asks Windows 11 to round the window's corners (<c>DWMWA_WINDOW_CORNER_PREFERENCE</c> = <c>DWMWCP_ROUND</c>, 8 px),
        /// as the confirm card's and the toast's are (#887, #994); false, and nothing set, before Windows 11 (build 22000),
        /// where the window draws its own 1-px edge instead.
        /// </summary>
        bool SetCorner(IntPtr hwnd);

        /// <summary>Sends the window one of Windows' own commands (<c>WM_SYSCOMMAND</c>), as its caption buttons do.</summary>
        void SystemCommand(IntPtr hwnd, int command);

        /// <summary>
        /// Asks Windows for <c>WM_NCMOUSELEAVE</c> when the pointer leaves the window's non-client area
        /// (<c>TrackMouseEvent</c> with <c>TME_LEAVE | TME_NONCLIENT</c>), so the drawn maximise button loses its hover.
        /// </summary>
        void TrackNonClientLeave(IntPtr hwnd);

        /// <summary>
        /// Gives a common control Windows' Explorer look (<c>SetWindowTheme</c>): a tree's chevrons in place of the classic
        /// boxed plus and minus, as File Explorer's navigation pane draws them. In a dark pack it takes the dark variant File
        /// Explorer uses, <c>DarkMode_Explorer</c>, which Windows ships without documenting, from Windows 10 1809; where
        /// Windows lacks it, the control falls back to its plain look. Off, the control takes Windows' own look again, as a contrast theme needs.
        /// </summary>
        void SetExplorerLook(IntPtr hwnd, bool on, bool dark);

        /// <summary>
        /// Whether Windows animates inside windows: Settings' «Animation effects» (<c>SPI_GETCLIENTAREAANIMATION</c>). Off, C's
        /// skeleton stays still (W-S6 part 3, #903 -7863016354, point 6). True where Windows cannot say, as Windows' default.
        /// </summary>
        bool AnimatesClientArea();

        /// <summary>Sets the window's application id and prevents pinning, or clears both for null. Returns whether Windows accepted both.</summary>
        bool SetTaskbarIdentity(IntPtr hwnd, string id);
    }
}
