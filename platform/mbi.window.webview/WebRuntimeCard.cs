using System;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.window.core;

namespace mbi.window.webview
{
    /// <summary>
    /// The card a user sees where WebView2 is missing or too old (#2672): one button to Microsoft's page, one that tries again, and Cancel. Windows Forms draws it, so
    /// it needs no WebView2. Nothing is downloaded or run here.
    /// </summary>
    public static class WebRuntimeCard
    {
        internal const string Title = "Microsoft Edge WebView2 is required";
        internal const string Download = "Download from Microsoft";
        internal const string Retry = "Retry";

        /// <summary>Whether the window can open. Where it cannot yet, the card stands until it can or the user cancels.</summary>
        /// <param name="owner">The window the card stands over, or zero for none.</param>
        /// <param name="stands">Whether the press still counts, asked before each card and after each answer: that window can go, and Excel can close, meanwhile.</param>
        /// <param name="dpi">That window's DPI from Windows, asked for each card.</param>
        /// <param name="theme">The theme of now, asked for each card.</param>
        /// <param name="frame">Windows' frame calls.</param>
        /// <param name="dpiApi">Windows' thread DPI calls.</param>
        /// <param name="log">Told where Microsoft's page does not open.</param>
        /// <param name="open">Opens an address in the user's browser.</param>
        /// <exception cref="ArgumentNullException"><paramref name="stands"/>, <paramref name="dpi"/>, <paramref name="theme"/>, <paramref name="log"/> or <paramref name="open"/> is null.</exception>
        public static bool Ask(IntPtr owner, Func<bool> stands, Func<int> dpi, Func<WindowTheme> theme, IWindowFrameApi frame, IDpiApi dpiApi, IModuleLog log, Action<string> open)
        {
            if (dpi == null) throw new ArgumentNullException(nameof(dpi));
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            IWin32Window over = owner == IntPtr.Zero ? null : new Owner(owner);
            return Ask(WebRuntime.Problem, stands, problem => AlertCard.ShowAlone(over, dpi(), theme(), frame, dpiApi, Title, problem, Download, ButtonEmphasis.Primary, Retry), log, open);
        }

        internal static bool Ask(Func<string> problem, Func<bool> stands, Func<string, DialogResult> show, IModuleLog log, Action<string> open)
        {
            if (stands == null) throw new ArgumentNullException(nameof(stands));
            if (log == null) throw new ArgumentNullException(nameof(log));
            if (open == null) throw new ArgumentNullException(nameof(open));
            string words = problem();
            while (words != null)
            {
                if (!stands()) return false;
                DialogResult answer = show(words);
                if (!stands()) return false;
                switch (answer)
                {
                    case DialogResult.OK:
                        try
                        {
                            open(WebRuntime.Address);
                        }
                        catch (Exception exception)
                        {
                            // The card stands again, and holds the address.
                            log.Warning("Microsoft's page did not open: " + exception.Message);
                        }

                        break;
                    case DialogResult.No:
                        words = problem();
                        break;
                    default:
                        return false;
                }
            }

            return true;
        }

        private sealed class Owner : IWin32Window
        {
            internal Owner(IntPtr handle) => Handle = handle;

            public IntPtr Handle { get; }
        }
    }
}
