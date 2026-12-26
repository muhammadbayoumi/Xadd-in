using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Text;
using System.Windows.Forms;

namespace TwoScreens
{
    /// <summary>
    /// A quick look at one question: does a WebView2 window stay right when it moves between two screens of
    /// different scaling? A throwaway program; README.md says how it was run and what it showed. <c>--old</c> opens the same window without
    /// the Per Monitor v2 block.
    /// </summary>
    internal static class Program
    {
        internal static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;

        [STAThread]
        private static void Main(string[] args)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            bool old = Array.IndexOf(args, "--old") >= 0;
            Log.Open(old ? "old" : "new");
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("crashed", e.ExceptionObject.ToString());

            QuickWindow window;
            // Made, placed and shown inside the block, as the product's ShellHost does: a handle made outside it is System aware.
            using (old ? null : new DpiBlock(DpiBlock.PerMonitorV2))
            {
                window = new QuickWindow(old);
                window.Place();
                window.Show();
            }
            Application.Run(window);
        }
    }

    /// <summary>Sets the thread's DPI awareness until it is disposed: the product's DpiContext.</summary>
    internal sealed class DpiBlock : IDisposable
    {
        internal static readonly IntPtr PerMonitorV2 = new IntPtr(-4);
        private readonly IntPtr _before;

        internal DpiBlock(IntPtr context)
        {
            _before = Native.SetThreadDpiAwarenessContext(context);
        }

        public void Dispose()
        {
            if (_before != IntPtr.Zero) Native.SetThreadDpiAwarenessContext(_before);
        }
    }

    /// <summary>One line for each change, in two-screens.log beside the program. Both windows add to the same file.</summary>
    internal static class Log
    {
        private static StreamWriter _file;
        private static string _way;

        internal static void Open(string way)
        {
            _way = way;
            // AppendData makes each write an append of its own, so two programs' lines do not overwrite each other.
            var file = new FileStream(Path.Combine(Program.Folder, "two-screens.log"), FileMode.Append, FileSystemRights.AppendData,
                FileShare.ReadWrite, 4096, FileOptions.None);
            _file = new StreamWriter(file, new UTF8Encoding(false)) { AutoFlush = true };
        }

        internal static void Write(string what, string text) =>
            _file.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {_way} {what,-9} {text.Replace("\r", "").Replace("\n", " | ")}");
    }

    internal static class Native
    {
        internal const int SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002;
        internal const uint SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect
        {
            public int Left, Top, Right, Bottom;
            public override string ToString() => $"{Right - Left}x{Bottom - Top} at {Left},{Top}";
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Placement
        {
            public int Length, Flags, Show;
            public Point Minimized, Maximized;
            public Rect Normal;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Monitor
        {
            public int Length;
            public Rect Screen, Work;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        }

        /// <summary>The DPI of the screen a window is on, even when the window itself is not told: 96 is 100 %.</summary>
        internal static int ScreenDpi(IntPtr window)
        {
            using (new DpiBlock(DpiBlock.PerMonitorV2))
            {
                GetDpiForMonitor(MonitorFromWindow(window, 2), 0, out uint dpi, out _);
                return (int)dpi;
            }
        }

        internal static string Screens()
        {
            var screens = new List<string>();
            using (new DpiBlock(DpiBlock.PerMonitorV2))
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, dc, rect, data) =>
                {
                    var m = new Monitor { Length = Marshal.SizeOf(typeof(Monitor)) };
                    if (GetMonitorInfo(handle, ref m) && GetDpiForMonitor(handle, 0, out uint dpi, out _) == 0)
                        screens.Add($"{m.Name.TrimStart('\\', '.')} {m.Screen} scale {dpi * 100 / 96} %{((m.Flags & 1) != 0 ? " (main)" : "")}");
                    return true;
                }, IntPtr.Zero);
            return string.Join("; ", screens);
        }

        internal static string Awareness(IntPtr context)
        {
            string[] names = { "unaware", "System aware", "Per Monitor v1", "Per Monitor v2", "unaware, GDI scaled" };
            for (int i = 0; i < names.Length; i++)
                if (AreDpiAwarenessContextsEqual(context, new IntPtr(-1 - i))) return names[i];
            return "unknown";
        }

        private delegate bool MonitorProc(IntPtr handle, IntPtr dc, IntPtr rect, IntPtr data);

        [DllImport("user32.dll")] internal static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] internal static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
        [DllImport("user32.dll")] private static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
        [DllImport("user32.dll")] internal static extern int GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern int GetDpiForSystem();
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc each, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref Monitor info);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] internal static extern bool GetWindowPlacement(IntPtr window, ref Placement placement);
        [DllImport("user32.dll")] internal static extern bool SetWindowPlacement(IntPtr window, ref Placement placement);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] internal static extern bool ScreenToClient(IntPtr window, ref Point point);
    }
}
