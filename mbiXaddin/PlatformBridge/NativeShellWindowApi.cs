using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using mbi.platform.hosting;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// The user32 and shcore calls behind <see cref="IShellWindowApi"/>. Here in the host, since platform code runs no
    /// native code (guard G13, design 2.9). Where Windows lacks a DPI call (before Windows 10 1607, or 8.1 for
    /// <c>GetDpiForMonitor</c>) the DPI is 96. Platform.Tests links this file.
    /// </summary>
    public sealed class NativeShellWindowApi : IShellWindowApi
    {
        /// <summary>The one instance.</summary>
        public static readonly NativeShellWindowApi Instance = new NativeShellWindowApi();

        private const int SW_HIDE = 0;
        private const int SW_SHOWMINIMIZED = 2;
        private const int SW_SHOWMAXIMIZED = 3;
        private const int SW_RESTORE = 9;
        private const int WPF_RESTORETOMAXIMIZED = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint MONITORINFOF_PRIMARY = 1;
        private const int MDT_EFFECTIVE_DPI = 0;

        private NativeShellWindowApi()
        {
        }

        /// <inheritdoc/>
        public int DpiOf(IntPtr hwnd)
        {
            try
            {
                uint dpi = GetDpiForWindow(hwnd);
                return dpi == 0 ? DpiScale.Default : (int)dpi;
            }
            catch (EntryPointNotFoundException)
            {
                return DpiScale.Default;
            }
        }

        /// <inheritdoc/>
        public bool TryGetPlacement(IntPtr hwnd, out Rectangle normal, out bool maximized)
        {
            var wp = NewPlacement();
            if (!GetWindowPlacement(hwnd, ref wp))
            {
                normal = Rectangle.Empty;
                maximized = false;
                return false;
            }

            normal = wp.rcNormalPosition.ToRectangle();
            // A maximised window that is minimised keeps WPF_RESTORETOMAXIMIZED: it is remembered as maximised. Windows
            // leaves the flag set once the window is back, so it counts only while the window is minimised.
            maximized = wp.showCmd == SW_SHOWMAXIMIZED ||
                        (wp.showCmd == SW_SHOWMINIMIZED && (wp.flags & WPF_RESTORETOMAXIMIZED) != 0);
            return true;
        }

        /// <inheritdoc/>
        public bool SetPlacement(IntPtr hwnd, Rectangle normal)
        {
            var wp = NewPlacement();
            wp.showCmd = SW_HIDE;
            wp.rcNormalPosition = Rect.From(normal);
            return SetWindowPlacement(hwnd, ref wp);
        }

        /// <inheritdoc/>
        public void SetBounds(IntPtr hwnd, Rectangle bounds) =>
            SetWindowPos(hwnd, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, SWP_NOZORDER | SWP_NOACTIVATE);

        /// <inheritdoc/>
        public IReadOnlyList<MonitorInfo> Monitors()
        {
            var monitors = new List<MonitorInfo>();
            MonitorEnumProc callback = (IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data) =>
            {
                MonitorInfo info;
                if (TryRead(monitor, out info)) monitors.Add(info);
                return true;
            };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            GC.KeepAlive(callback);
            return monitors;
        }

        /// <inheritdoc/>
        public MonitorInfo MonitorOf(IntPtr hwnd)
        {
            MonitorInfo info;
            if (TryRead(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), out info)) return info;
            var screen = System.Windows.Forms.Screen.PrimaryScreen;
            return new MonitorInfo(screen.Bounds, screen.WorkingArea, DpiScale.Default, true);
        }

        /// <inheritdoc/>
        public Point PrimaryWorkAreaOrigin()
        {
            foreach (var monitor in Monitors())
                if (monitor.IsPrimary) return monitor.WorkArea.Location;
            return System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Location;
        }

        /// <inheritdoc/>
        public bool IsWindow(IntPtr hwnd) => hwnd != IntPtr.Zero && IsWindowNative(hwnd);

        /// <inheritdoc/>
        public IntPtr Foreground() => GetForegroundWindow();

        /// <inheritdoc/>
        public void Restore(IntPtr hwnd) => ShowWindow(hwnd, SW_RESTORE);

        /// <inheritdoc/>
        public void Activate(IntPtr hwnd) => SetForegroundWindow(hwnd);

        /// <inheritdoc/>
        public IDisposable RouteKeys(System.Windows.Forms.Control window) => new NativeKeyRoute(window);

        private static bool TryRead(IntPtr monitor, out MonitorInfo info)
        {
            var mi = new MonitorInfoNative { cbSize = Marshal.SizeOf(typeof(MonitorInfoNative)) };
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref mi))
            {
                info = default(MonitorInfo);
                return false;
            }

            info = new MonitorInfo(mi.rcMonitor.ToRectangle(), mi.rcWork.ToRectangle(), MonitorDpi(monitor), (mi.dwFlags & MONITORINFOF_PRIMARY) != 0);
            return true;
        }

        private static int MonitorDpi(IntPtr monitor)
        {
            try
            {
                uint x, y;
                return GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out x, out y) == 0 && x > 0 ? (int)x : DpiScale.Default;
            }
            catch (DllNotFoundException)
            {
                return DpiScale.Default;
            }
            catch (EntryPointNotFoundException)
            {
                return DpiScale.Default;
            }
        }

        private static WindowPlacement NewPlacement() =>
            new WindowPlacement { length = Marshal.SizeOf(typeof(WindowPlacement)) };

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public static Rect From(Rectangle r) => new Rect { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };

            public Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowPlacement
        {
            public int length;
            public int flags;
            public int showCmd;
            public NativePoint ptMinPosition;
            public NativePoint ptMaxPosition;
            public Rect rcNormalPosition;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfoNative
        {
            public int cbSize;
            public Rect rcMonitor;
            public Rect rcWork;
            public uint dwFlags;
        }

        private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowPlacement(IntPtr hwnd, ref WindowPlacement placement);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPlacement(IntPtr hwnd, ref WindowPlacement placement);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoNative info);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll", EntryPoint = "IsWindow")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowNative(IntPtr hwnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr hwnd, int command);
    }
}
