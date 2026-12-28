using System;
using System.Drawing;
using System.Runtime.InteropServices;
using mbi.platform.hosting;
using mbi.platform.window;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// The user32, dwmapi and ntdll calls behind <see cref="IWindowFrameApi"/>, the drawn frame's seam (W-S6 part 1,
    /// #306). Here in the host, since platform code runs no native code (guard G13, design 2.9). The gallery links this
    /// file.
    /// </summary>
    public sealed class NativeWindowFrameApi : IWindowFrameApi
    {
        /// <summary>The one instance.</summary>
        public static readonly NativeWindowFrameApi Instance = new NativeWindowFrameApi();

        /// <inheritdoc/>
        public bool SetTaskbarIdentity(IntPtr hwnd, string id)
        {
            if (hwnd == IntPtr.Zero) return false;
            try
            {
                Guid iid = typeof(IPropertyStore).GUID;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out var store) < 0) return false;
                try
                {
                    var format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
                    var appId = new PropertyKey { Format = format, Number = 5 };
                    var preventPinning = new PropertyKey { Format = format, Number = 9 };
                    if (id == null)
                    {
                        var empty = new PropVariant();
                        bool cleared = store.SetValue(ref appId, ref empty) >= 0;
                        return store.SetValue(ref preventPinning, ref empty) >= 0 && cleared;
                    }

                    // Windows must know the button cannot be pinned before it sees the id.
                    var prevent = new PropVariant { Type = (ushort)VarEnum.VT_BOOL, Data = new IntPtr(-1) };
                    if (store.SetValue(ref preventPinning, ref prevent) < 0) return false;
                    var text = new PropVariant { Type = (ushort)VarEnum.VT_LPWSTR, Data = Marshal.StringToCoTaskMemUni(id) };
                    try { return store.SetValue(ref appId, ref text) >= 0; }
                    finally { Marshal.ThrowExceptionForHR(PropVariantClear(ref text)); }
                }
                finally { Marshal.ReleaseComObject(store); }
            }
            catch (Exception) { return false; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct PropertyKey { public Guid Format; public uint Number; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PropVariant
        {
            public ushort Type, Reserved1, Reserved2, Reserved3;
            public IntPtr Data, Extra;
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
            [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
            void Commit();
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, out IPropertyStore store);

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant value);

        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;
        private const int SM_CXSIZEFRAME = 32;
        private const int SM_CYSIZEFRAME = 33;
        private const int SM_CXPADDEDBORDER = 92;
        private const int SM_CXSIZE = 30;
        private const int WM_SYSCOMMAND = 0x0112;
        private const int TME_LEAVE = 0x0002;
        private const int SPI_GETCLIENTAREAANIMATION = 0x1042;
        private const int TME_NONCLIENT = 0x0010;
        private const uint SWP_FRAME = 0x0020 /* FRAMECHANGED */ | 0x0002 /* NOMOVE */ | 0x0001 /* NOSIZE */
            | 0x0004 /* NOZORDER */ | 0x0010 /* NOACTIVATE */;

        private readonly int _build;

        private NativeWindowFrameApi()
        {
            // Environment.OSVersion stops at the version the process's manifest declares; RtlGetVersion does not.
            var info = new OsVersionInfo { Size = Marshal.SizeOf(typeof(OsVersionInfo)) };
            _build = RtlGetVersion(ref info) == 0 ? info.Build : 0;
        }

        /// <inheritdoc/>
        public IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam) => DefWindowProcW(hwnd, msg, wParam, lParam);

        /// <inheritdoc/>
        public int ResizeFrameHeight(IntPtr hwnd) => Metric(SM_CYSIZEFRAME, hwnd) + Metric(SM_CXPADDEDBORDER, hwnd);

        /// <inheritdoc/>
        public int ResizeFrameWidth(IntPtr hwnd) => Metric(SM_CXSIZEFRAME, hwnd) + Metric(SM_CXPADDEDBORDER, hwnd);

        /// <inheritdoc/>
        public int ResizeCornerWidth(IntPtr hwnd) => ResizeFrameWidth(hwnd) + Metric(SM_CXSIZE, hwnd);

        /// <inheritdoc/>
        public bool IsMaximized(IntPtr hwnd) => IsZoomed(hwnd);

        /// <inheritdoc/>
        public void FrameChanged(IntPtr hwnd) => SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAME);

        /// <inheritdoc/>
        public bool SetEdgeColour(IntPtr hwnd, Color colour)
        {
            if (hwnd == IntPtr.Zero || _build < 22000) return false;
            int colorref = colour.R | (colour.G << 8) | (colour.B << 16);
            return DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref colorref, sizeof(int)) == 0;
        }

        /// <inheritdoc/>
        public bool SetCorner(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || _build < 22000) return false;
            int round = DWMWCP_ROUND;
            return DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int)) == 0;
        }

        /// <inheritdoc/>
        public void SystemCommand(IntPtr hwnd, int command) => PostMessage(hwnd, WM_SYSCOMMAND, (IntPtr)command, IntPtr.Zero);

        /// <inheritdoc/>
        public void TrackNonClientLeave(IntPtr hwnd)
        {
            var track = new TrackMouseEventInfo
            {
                Size = Marshal.SizeOf(typeof(TrackMouseEventInfo)),
                Flags = TME_LEAVE | TME_NONCLIENT,
                Hwnd = hwnd,
            };
            TrackMouseEvent(ref track);
        }

        /// <inheritdoc/>
        public void SetExplorerLook(IntPtr hwnd, bool on, bool dark)
        {
            if (hwnd == IntPtr.Zero) return;
            // No name gives the control its class's own look back.
            if (!on)
            {
                SetWindowTheme(hwnd, null, null);
                return;
            }
            // A theme class Windows lacks falls back to the control's plain look, not the one set before it (#872's gate,
            // quality OPTIONAL-1); every Windows 10 from 1809 ships DarkMode_Explorer.
            SetWindowTheme(hwnd, "Explorer", null);
            if (dark) SetWindowTheme(hwnd, "DarkMode_Explorer", null);
        }

        /// <inheritdoc/>
        public bool AnimatesClientArea()
        {
            bool on = true;
            return !SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref on, 0) || on;
        }

        private static int Metric(int index, IntPtr hwnd)
        {
            // Both calls came with Windows 10 1607; before it, the metric at the system DPI, as NativeShellWindowApi.DpiOf
            // falls back.
            try
            {
                uint dpi = GetDpiForWindow(hwnd);
                return GetSystemMetricsForDpi(index, dpi == 0 ? (uint)DpiScale.Default : dpi);
            }
            catch (EntryPointNotFoundException)
            {
                return GetSystemMetrics(index);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OsVersionInfo
        {
            public int Size;
            public int Major;
            public int Minor;
            public int Build;
            public int Platform;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string ServicePack;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TrackMouseEventInfo
        {
            public int Size;
            public int Flags;
            public IntPtr Hwnd;
            public int HoverTime;
        }

        [DllImport("user32.dll")]
        private static extern bool TrackMouseEvent(ref TrackMouseEventInfo track);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(int action, int param, ref bool value, int winIni);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")]
        private static extern IntPtr DefWindowProcW(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetricsForDpi(int index, uint dpi);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsZoomed(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("ntdll.dll")]
        private static extern int RtlGetVersion(ref OsVersionInfo info);
    }
}
