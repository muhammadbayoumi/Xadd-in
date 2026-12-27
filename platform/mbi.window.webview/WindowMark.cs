using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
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
        private readonly string _glyph;
        private readonly Func<Color> _title;
        private readonly Func<Color> _taskbar;
        private readonly IntPtr[] _icons = new IntPtr[2];
        private bool _disposed;

        /// <summary>Puts the mark on the window, and draws it again as the window's DPI or Windows' colours change.</summary>
        /// <param name="window">The window.</param>
        /// <param name="glyph">The mark's name among <see cref="LucideIcons"/>.</param>
        /// <param name="title">The colour in the title bar.</param>
        /// <param name="taskbar">The colour on the taskbar.</param>
        internal WindowMark(WebWindow window, string glyph, Func<Color> title, Func<Color> taskbar)
        {
            _window = window;
            _glyph = glyph;
            _title = title;
            _taskbar = taskbar;
            Draw();
        }

        /// <summary>The colour of the title's own words.</summary>
        internal static Color OnTitle() => SystemColors.ActiveCaptionText;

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
            if (_disposed) return;
            Set(0, _title(), _window.Dpi);
            // Twice as big: 32 where the small one is 16.
            Set(1, _taskbar(), 2 * _window.Dpi);
        }

        private void Set(int which, Color colour, int dpi)
        {
            IntPtr made;
            using (Bitmap drawn = LucideIcons.Draw(_glyph, colour, dpi)) made = drawn.GetHicon();
            SendMessage(_window.Handle, WM_SETICON, new IntPtr(which), made);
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
