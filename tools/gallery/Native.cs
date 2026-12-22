using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace mbi.gallery
{
    /// <summary>
    /// The Windows calls the gallery makes: the screen copy, the DPI facts capture.json records, and the client Windows gives a
    /// scenario's window (#1526).
    /// </summary>
    internal static class Native
    {
        private const uint SrcCopy = 0x00CC0020;
        private const uint CaptureBlt = 0x40000000;
        private const int DwmwaExtendedFrameBounds = 9;
        private static readonly IntPtr PerMonitorAwareV2 = new IntPtr(-4);

        /// <summary>
        /// Copies a rectangle of the screen as it is composed: the window frame, its shadow and any popup on top
        /// (harness-study 3.2). BitBlt is called directly because Graphics.CopyFromScreen on .NET Framework 4.8
        /// refuses CaptureBlt.
        /// </summary>
        public static Bitmap CopyScreen(Rectangle area)
        {
            var bitmap = new Bitmap(area.Width, area.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    IntPtr target = g.GetHdc();
                    IntPtr screen = GetDC(IntPtr.Zero);
                    try
                    {
                        if (!BitBlt(target, 0, 0, area.Width, area.Height, screen, area.X, area.Y, SrcCopy | CaptureBlt))
                            throw new ScreenCopyException(Marshal.GetLastWin32Error());
                    }
                    finally
                    {
                        ReleaseDC(IntPtr.Zero, screen);
                        g.ReleaseHdc(target);
                    }
                }
                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Whether this thread's desktop is the one the user sees (Windows' input desktop), compared by name. A capture run on
        /// a desktop of its own (hidden-run.ps1, #648) is not; nor is a thread that may not open the input desktop.
        /// </summary>
        public static bool OnInputDesktop()
        {
            IntPtr input = OpenInputDesktop(0, false, DesktopReadObjects);
            if (input == IntPtr.Zero) return false;
            try
            {
                string own = DesktopName(GetThreadDesktop(GetCurrentThreadId()));
                return own != null && string.Equals(own, DesktopName(input), StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                CloseDesktop(input);
            }
        }

        private static string DesktopName(IntPtr desktop)
        {
            var name = new System.Text.StringBuilder(256);
            int needed;
            return desktop != IntPtr.Zero && GetUserObjectInformation(desktop, UoiName, name, name.Capacity * 2, out needed) ? name.ToString() : null;
        }

        /// <summary>
        /// On a desktop the screen cannot be read from (a capture run on its own desktop, so no window shows on the user's
        /// screen): composes this process's visible top-level windows that meet the area, bottom first, each as Windows
        /// renders it (PrintWindow, PW_RENDERFULLCONTENT), cut to the frame it draws. Shadows are not drawn.
        /// </summary>
        public static Bitmap ComposeWindows(Rectangle area, Color backdrop)
        {
            var windows = new List<IntPtr>();
            uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            EnumWindows((h, _) =>
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == self && IsWindowVisible(h) && IsOurs(h)) windows.Add(h);
                return true;
            }, IntPtr.Zero);
            windows.Reverse();
            var bitmap = new Bitmap(area.Width, area.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(backdrop);
                foreach (IntPtr h in windows)
                {
                    RECT r;
                    if (!GetWindowRect(h, out r)) continue;
                    var whole = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                    Rectangle source, target;
                    if (!TryPlace(whole, VisibleFrame(h, whole), area, out source, out target)) continue;
                    using (var one = new Bitmap(whole.Width, whole.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        bool printed;
                        using (Graphics wg = Graphics.FromImage(one))
                        {
                            IntPtr dc = wg.GetHdc();
                            try { printed = PrintWindow(h, dc, PwRenderFullContent); }
                            finally { wg.ReleaseHdc(dc); }
                        }
                        if (!printed) throw new InvalidOperationException($"PrintWindow drew nothing for a window of the gallery ({ClassOf(h)}).");
                        g.DrawImage(one, target, source, GraphicsUnit.Pixel);
                    }
                }
            }
            return bitmap;
        }

        /// <summary>
        /// Whether a window is one the gallery made: a WinForms window, the shadow Windows draws under its menus, or a
        /// native dialog (#32770), which only the confirmation's fallback scenarios open (ConfirmScenarios, SX-367), and the
        /// open list of a combo box (ComboLBox), which the TableEditor's "choice list open" opens (#932): left out, only
        /// its shadow was drawn, as a black box.
        /// The process also owns windows Windows makes for it, such as the input indicator's overlay
        /// (UAC_InputIndicatorOverlayWnd), which PrintWindow draws as a black square (round 2, should 9).
        /// </summary>
        private static bool IsOurs(IntPtr window) => IsGalleryClass(ClassOf(window));

        /// <summary>
        /// Whether a window class is the gallery's own: WinForms' windows, native dialogs and a combo box's open list. The
        /// shadow under a menu (<c>SysShadow</c>) is not: PrintWindow draws that layered window solid black, and the composed
        /// path draws no shadow (#648, #918).
        /// </summary>
        internal static bool IsGalleryClass(string className) =>
            className != null && (className.StartsWith("WindowsForms10.", StringComparison.Ordinal)
                                   || className == "#32770" || className == "ComboLBox");

        /// <summary>
        /// Where a window goes in the picture of <paramref name="area"/>: <paramref name="source"/> is its visible
        /// <paramref name="frame"/> within its window rectangle <paramref name="whole"/>, <paramref name="target"/> the same
        /// frame within the area. False when it is not drawn: off the area, of no size, or the backdrop (the area itself,
        /// whose fill is the cleared colour).
        /// </summary>
        internal static bool TryPlace(Rectangle whole, Rectangle frame, Rectangle area, out Rectangle source, out Rectangle target)
        {
            source = target = Rectangle.Empty;
            if (whole.Width <= 0 || whole.Height <= 0 || whole == area || !frame.IntersectsWith(area)) return false;
            source = new Rectangle(frame.X - whole.X, frame.Y - whole.Y, frame.Width, frame.Height);
            target = new Rectangle(frame.X - area.X, frame.Y - area.Y, frame.Width, frame.Height);
            return true;
        }

        private static string ClassOf(IntPtr window)
        {
            var name = new System.Text.StringBuilder(256);
            GetClassName(window, name, name.Capacity);
            return name.ToString();
        }

        private const uint PwRenderFullContent = 2;

        private delegate bool EnumWindowsProc(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr data);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT rect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int size);
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);

        /// <summary>The frame Windows draws, without the invisible resize borders; the window rectangle if unknown.</summary>
        public static Rectangle VisibleFrame(IntPtr window, Rectangle fallback)
        {
            RECT frame;
            if (DwmGetWindowAttribute(window, DwmwaExtendedFrameBounds, out frame, Marshal.SizeOf(typeof(RECT))) != 0)
                return fallback;
            return Rectangle.FromLTRB(frame.Left, frame.Top, frame.Right, frame.Bottom);
        }

        public static string WindowAwareness(IntPtr window) => Describe(GetWindowDpiAwarenessContext(window));

        public static string ThreadAwareness() => Describe(GetThreadDpiAwarenessContext());

        public static int WindowDpi(IntPtr window) => (int)GetDpiForWindow(window);

        public static int SystemDpi() => (int)GetDpiForSystem();

        /// <summary>
        /// The window's client size as Windows has it (GetClientRect), in the calling thread's DPI context. WinForms' own
        /// ClientSize is the size it last asked for until the window next moves (#1526).
        /// </summary>
        public static Size ClientSize(IntPtr window)
        {
            RECT client;
            if (!GetClientRect(window, out client)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            return new Size(client.Right - client.Left, client.Bottom - client.Top);
        }

        /// <summary>
        /// Asks the window for its frame again (SetWindowPos with SWP_FRAMECHANGED), without moving, sizing, reordering or
        /// activating it: Windows sends WM_NCCALCSIZE, and on the WM_WINDOWPOSCHANGED that follows WinForms reads the window's
        /// bounds and client from Windows (#1526).
        /// </summary>
        public static void ApplyFrame(IntPtr window)
        {
            if (!SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoZOrder | SwpNoActivate | SwpFrameChanged))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpFrameChanged = 0x0020;
        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetClientRect(IntPtr window, out RECT client);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        /// <summary>Each monitor's bounds in physical pixels and its effective DPI, read in a Per Monitor v2 block.</summary>
        public static IReadOnlyList<MonitorFacts> Monitors()
        {
            var monitors = new List<MonitorFacts>();
            IntPtr previous = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
            try
            {
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr dc, ref RECT clip, IntPtr data) =>
                {
                    var info = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
                    GetMonitorInfo(monitor, ref info);
                    uint dpiX, dpiY;
                    int dpi = GetDpiForMonitor(monitor, 0, out dpiX, out dpiY) == 0 ? (int)dpiX : 0;
                    monitors.Add(new MonitorFacts(info.szDevice,
                        Rectangle.FromLTRB(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right, info.rcMonitor.Bottom),
                        (info.dwFlags & 1) != 0, dpi));
                    return true;
                }, IntPtr.Zero);
            }
            finally
            {
                if (previous != IntPtr.Zero) SetThreadDpiAwarenessContext(previous);
            }
            return monitors;
        }

        private static string Describe(IntPtr context)
        {
            if (context == IntPtr.Zero) return "Unknown";
            if (AreDpiAwarenessContextsEqual(context, PerMonitorAwareV2)) return "PerMonitorV2";
            switch (GetAwarenessFromDpiAwarenessContext(context))
            {
                case 0: return "Unaware";
                case 1: return "System";
                case 2: return "PerMonitor";
                default: return "Unknown";
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr dc, ref RECT clip, IntPtr data);

        private const uint DesktopReadObjects = 0x0001;
        private const int UoiName = 2;
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("user32.dll")] private static extern IntPtr GetThreadDesktop(uint threadId);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool GetUserObjectInformation(IntPtr handle, int index, System.Text.StringBuilder info, int length, out int needed);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint operation);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out RECT value, int size);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetThreadDpiAwarenessContext();
        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] private static extern int GetAwarenessFromDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] private static extern bool AreDpiAwarenessContextsEqual(IntPtr first, IntPtr second);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc callback, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);
    }

    /// <summary>One display as capture.json records it.</summary>
    internal sealed class MonitorFacts
    {
        public MonitorFacts(string device, Rectangle bounds, bool primary, int dpi)
        {
            Device = device;
            Bounds = bounds;
            Primary = primary;
            Dpi = dpi;
        }

        public string Device { get; }

        public Rectangle Bounds { get; }

        public bool Primary { get; }

        public int Dpi { get; }

        /// <summary>The display scale in percent: 100, 150, 200.</summary>
        public int ScalePercent => Dpi == 0 ? 0 : (int)Math.Round(Dpi * 100.0 / 96.0);
    }

    /// <summary>The screen could not be copied (BitBlt failed); <see cref="Error"/> is Windows' error code.</summary>
    internal sealed class ScreenCopyException : InvalidOperationException
    {
        public ScreenCopyException(int error) : base($"BitBlt from the screen failed (error {error}).")
        {
            Error = error;
        }

        /// <summary>Windows' error code from BitBlt: 5 (access denied) on a desktop that is not the input desktop.</summary>
        public int Error { get; }
    }
}
