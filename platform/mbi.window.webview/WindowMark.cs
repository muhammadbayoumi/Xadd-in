using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.modules;
using mbi.platform.window;
using Microsoft.Win32;

namespace mbi.window.webview
{
    /// <summary>
    /// A product's mark as a window's two icons (#2473): the small one in the title bar and the big one on the taskbar. The mark is lines
    /// of one colour with nothing behind them, so each is drawn in a colour that is seen where it stands. It is used on the window's thread.
    /// </summary>
    internal sealed class WindowMark : IDisposable
    {
        private const int WM_SETICON = 0x0080;

        private readonly WebWindow _window;
        private readonly IModuleLog _log;
        private readonly string _glyph;
        private readonly Func<Color> _title;
        private readonly Func<Color> _taskbar;
        private readonly IntPtr[] _icons = new IntPtr[2];
        private bool _disposed;

        /// <summary>Makes the mark; <see cref="Draw"/> puts it on the window.</summary>
        /// <param name="window">The window.</param>
        /// <param name="log">Takes what goes wrong: the window keeps the icon it has then.</param>
        /// <param name="glyph">The mark's name among <see cref="LucideIcons"/>.</param>
        /// <param name="title">The colour in the title bar.</param>
        /// <param name="taskbar">The colour on the taskbar.</param>
        internal WindowMark(WebWindow window, IModuleLog log, string glyph, Func<Color> title, Func<Color> taskbar)
        {
            _window = window;
            _log = log;
            _glyph = glyph;
            _title = title;
            _taskbar = taskbar;
        }

        /// <summary>The colour of the title's own words.</summary>
        internal static Color OnTitle()
        {
            if (SystemInformation.HighContrast) return SystemColors.ActiveCaptionText;
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM", false))
                return OnTitle(key?.GetValue("ColorPrevalence"), key?.GetValue("AccentColor"));
        }

        /// <summary>
        /// The same by the user's accent colour, where title bars have it: <see cref="SystemColors"/> does not know of that. Windows writes
        /// white on a dark colour, by its own measure: (5 G + 2 R + B) / 8 up to 128.
        /// </summary>
        /// <param name="onTitles">1 where title bars have the accent colour.</param>
        /// <param name="accent">The colour, as 0xAABBGGRR.</param>
        internal static Color OnTitle(object onTitles, object accent) =>
            onTitles is int on && on == 1 && accent is int c && 5 * ((c >> 8) & 255) + 2 * (c & 255) + ((c >> 16) & 255) <= 8 * 128
                ? Color.White : SystemColors.ActiveCaptionText;

        /// <summary>White on a dark taskbar and black on a light one; in a contrast theme the colour of its words.</summary>
        internal static Color OnTaskbar()
        {
            if (SystemInformation.HighContrast) return SystemColors.WindowText;
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ThemeSignalSource.PersonalizeKey, false))
                return OnTaskbar(key?.GetValue("SystemUsesLightTheme"));
        }

        /// <summary>The same by Windows' own setting: 0 is dark. Where there is none Windows is light.</summary>
        internal static Color OnTaskbar(object usesLight) => usesLight is int light && light == 0 ? Color.White : Color.Black;

        /// <summary>Draws both again. Nothing once it is let go.</summary>
        internal void Draw()
        {
            // It is called from Windows' own messages, and what is thrown there would reach Excel.
            ModuleGuard.Run(_log, "Drawing the window's icons", () =>
            {
                if (_disposed || _window.IsDisposed) return;
                Set(0, _title(), _window.Dpi);
                // Twice as big: 32 where the small one is 16.
                Set(1, _taskbar(), 2 * _window.Dpi);
            });
        }

        private void Set(int which, Color colour, int dpi)
        {
            IntPtr window = _window.Handle, made;
            using (Bitmap drawn = LucideIcons.Draw(_glyph, colour, dpi)) made = drawn.GetHicon();
            SendMessage(window, WM_SETICON, new IntPtr(which), made);
            Drop(which);
            _icons[which] = made;
        }

        private void Drop(int which)
        {
            if (_icons[which] != IntPtr.Zero) DestroyIcon(_icons[which]);
            _icons[which] = IntPtr.Zero;
        }

        /// <summary>Lets go of the two icons. Called once the window has ended, which does not do it.</summary>
        public void Dispose()
        {
            _disposed = true;
            Drop(0);
            Drop(1);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr icon);
    }
}
