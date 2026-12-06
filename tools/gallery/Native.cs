using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace mbi.gallery
{
    /// <summary>The Windows calls the capture makes: the screen copy, and the DPI facts capture.json records.</summary>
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
                            throw new InvalidOperationException($"BitBlt from the screen failed (error {Marshal.GetLastWin32Error()}).");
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
}
