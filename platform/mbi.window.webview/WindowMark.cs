using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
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
        private readonly WebWindow _window;
        private readonly IModuleLog _log;
        private readonly string _glyph;
        private readonly Func<Color> _title;
        private readonly Func<Color> _taskbar;
        private readonly Icon[] _icons = new Icon[2];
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
            Icon made;
            using (Bitmap drawn = LucideIcons.Draw(_glyph, colour, dpi)) made = IconOf(drawn);
            try
            {
                _window.TakeIcon(which, made);
            }
            catch
            {
                made.Dispose();
                throw;
            }

            _icons[which]?.Dispose();
            _icons[which] = made;
        }

        // An icon's file with the one picture in it: read from a file, the icon is .NET's own to let go of.
        private static Icon IconOf(Bitmap picture)
        {
            using (var png = new MemoryStream())
            using (var file = new MemoryStream())
            using (var write = new BinaryWriter(file))
            {
                picture.Save(png, ImageFormat.Png);
                // The file's head: an icon, one picture.
                foreach (short value in new short[] { 0, 1, 1 }) write.Write(value);
                // The picture's: its size, no palette, one plane of 32 bits, how long it is and where it begins.
                write.Write((byte)picture.Width);
                write.Write((byte)picture.Height);
                write.Write((short)0);
                write.Write((short)1);
                write.Write((short)32);
                write.Write((int)png.Length);
                write.Write(22);
                write.Write(png.ToArray());
                file.Position = 0;
                return new Icon(file, picture.Size);
            }
        }

        /// <summary>Lets go of the two icons. Called once the window has ended, which does not do it.</summary>
        public void Dispose()
        {
            _disposed = true;
            foreach (Icon icon in _icons) icon?.Dispose();
        }
    }
}
