using System;
using System.Collections.Generic;
using System.Drawing;

namespace mbi.platform.hosting
{
    /// <summary>
    /// The Windows calls the shell window and its host make, behind a seam: platform code runs no native code (guard G13,
    /// design 2.9), so the host implements it (<c>mbiXaddin/PlatformBridge/NativeShellWindowApi.cs</c>) and tests fake it.
    /// </summary>
    public interface IShellWindowApi
    {
        /// <summary>
        /// The window's DPI, as <c>GetDpiForWindow</c> gives it; 96 where Windows has no such call. Never a control's
        /// <c>DeviceDpi</c>, which stays 96 for a Per Monitor v2 form in Excel (SP-S2, #131 -7751768393).
        /// </summary>
        int DpiOf(IntPtr hwnd);

        /// <summary>
        /// The window's restored bounds (<c>rcNormalPosition</c>, in workspace coordinates) and whether it is maximised,
        /// as <c>GetWindowPlacement</c> gives them; false when the call fails.
        /// </summary>
        bool TryGetPlacement(IntPtr hwnd, out Rectangle normal, out bool maximized);

        /// <summary>
        /// Sets the restored bounds, in workspace coordinates, with <c>SetWindowPlacement</c> and <c>SW_HIDE</c>, so a
        /// hidden window stays hidden; Windows moves bounds that would be off every screen back into view. Returns
        /// whether the call succeeded.
        /// </summary>
        bool SetPlacement(IntPtr hwnd, Rectangle normal);

        /// <summary>
        /// Moves and sizes the window to <paramref name="bounds"/> in screen coordinates, without changing its z-order or
        /// activating it (<c>SetWindowPos</c>). For <c>WM_DPICHANGED</c>'s suggested rectangle only: placement
        /// coordinates are never passed to it, or the window creeps (WINDOWPLACEMENT, Remarks).
        /// </summary>
        void SetBounds(IntPtr hwnd, Rectangle bounds);

        /// <summary>Every monitor, as <c>EnumDisplayMonitors</c> lists them.</summary>
        IReadOnlyList<MonitorInfo> Monitors();

        /// <summary>The monitor the window is on, or the nearest one.</summary>
        MonitorInfo MonitorOf(IntPtr hwnd);

        /// <summary>The top-left corner of the primary monitor's work area, the origin of workspace coordinates.</summary>
        Point PrimaryWorkAreaOrigin();

        /// <summary>Whether the handle still names a window.</summary>
        bool IsWindow(IntPtr hwnd);

        /// <summary>The foreground window (<c>GetForegroundWindow</c>), or zero.</summary>
        IntPtr Foreground();

        /// <summary>Restores a minimised window as it was before (<c>ShowWindow(SW_RESTORE)</c>), maximised included.</summary>
        void Restore(IntPtr hwnd);

        /// <summary>Brings the window to the foreground and activates it.</summary>
        void Activate(IntPtr hwnd);

        /// <summary>
        /// Takes the keys typed into <paramref name="window"/> past the message loop of the thread it lives on, until the
        /// returned handle is disposed (#1332). The window is modeless on Excel's thread, and Excel's own loop takes every
        /// keystroke it pumps for itself ("Message Hooks in Add-ins", Andrew Whitechapel, Microsoft): without this, a key
        /// typed into a focused cell goes to the active worksheet cell behind the window. Keys aimed at any other window,
        /// Excel's included, are left to the loop as they were. Called on the window's thread each time
        /// it is activated; the handle is disposed when it is deactivated or destroyed. Keys in a modeless window that this
        /// one owns (its own root) are not routed.
        /// </summary>
        IDisposable RouteKeys(System.Windows.Forms.Control window);
    }
}
