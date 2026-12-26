using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace mbi.gallery
{
    /// <summary>
    /// The web window with RebarX's sheets in it, for a person who tries it on two monitors. F8 shows the next pile type and
    /// F9 the next look. The title says whether the page fits its window, read again twice a second.
    /// </summary>
    internal static class WebRun
    {
        // Under this name window.json keeps the window's place.
        internal const string PlaceId = "web";

        /// <summary>Opens the window where it was closed last, or else on the screen of the window in front.</summary>
        internal static WebWindow Open(WebSheets sheets, WebEngine engine, IShellSettingsStore places, IModuleLog log)
        {
            IShellWindowApi api = NativeShellWindowApi.Instance;
            WindowPlacementRecord saved;
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
                saved = places.ReadPlacement(PlaceId, MonitorLayout.KeyOf(api.Monitors()));
            WebWindow window = WebWindow.Create(api, NativeDpiApi.Instance, log, sheets.Name, api.Foreground(), saved);
            var page = new WebPage(window, engine, log);
            WebView2 View() => window.Controls.OfType<WebView2>().FirstOrDefault();

            // Guarded: writing a sheet throws on a text that holds half of an emoji, which Excel's LEFT leaves, and in Excel the
            // exception would reach WinForms.
            void OnKey(object sender, KeyEventArgs e) => ModuleGuard.Run(log, "Showing the next type or look", () =>
            {
                if (e.KeyCode == Keys.F8)
                {
                    sheets.NextType();
                    SendSheet(sheets, page.Send);
                }
                else if (e.KeyCode == Keys.F9)
                {
                    sheets.NextLook();
                    page.Send(sheets.Look());
                }
            });

            page.Received += message =>
            {
                if (message.Name != WebMessages.Ready) return;
                // The page can be ready again in the same control or in a new one. The keys first: a sheet that cannot be written
                // throws, and F8 has to lead on from it.
                View().KeyDown -= OnKey;
                View().KeyDown += OnKey;
                page.Send(sheets.Look());
                SendSheet(sheets, page.Send);
            };

            var timer = new Timer { Interval = 500 };
            timer.Tick += (s, e) => ModuleGuard.Fire(log, "Reading the page's size", async () =>
            {
                if (window.WindowState == FormWindowState.Minimized) return;
                CoreWebView2 core = View()?.CoreWebView2;
                string size = core == null ? null : await core.ExecuteScriptAsync(PageSize);
                // Minimized or closed while the page answered.
                if (window.IsDisposed || window.WindowState == FormWindowState.Minimized) return;
                window.Text = sheets.Name + ". " + Numbers(window.Dpi, window.ClientSize, size) + ". F8 type, F9 look";
            });
            timer.Start();

            window.FormClosing += (s, e) =>
            {
                WindowPlacementRecord place = window.CapturePlacement();
                if (place != null) places.WritePlacement(PlaceId, place);
            };
            window.Disposed += (s, e) => timer.Dispose();
            window.Open();
            page.Open();
            return window;
        }

        /// <summary>
        /// Sends the type's sheet. Where it cannot be written, words take its place, so that the drawing before it does not stay
        /// under the new type's title; the exception goes on to the guard, which logs it.
        /// </summary>
        internal static void SendSheet(WebSheets sheets, Action<string> send)
        {
            string sheet;
            try
            {
                sheet = sheets.Sheet();
            }
            catch
            {
                send(WebMessages.WordsText("This sheet cannot be drawn. The log says why."));
                throw;
            }

            send(sheet);
        }

        /// <summary>The script that gives <see cref="Numbers"/> the page's size: its ratio, its width and its height.</summary>
        internal const string PageSize = "[devicePixelRatio, innerWidth, innerHeight].join(' ')";

        /// <summary>
        /// One line on whether the page fits its window: the window's DPI and inside in device pixels, then the page's ratio
        /// and size.
        /// </summary>
        /// <param name="dpi">The window's DPI.</param>
        /// <param name="inside">The window's inside, in device pixels.</param>
        /// <param name="page">The answer to <see cref="PageSize"/>, a JSON text; null where there is no page.</param>
        internal static string Numbers(int dpi, Size inside, string page)
        {
            string[] parts = (page ?? "").Trim('"').Split(' ');
            if (parts.Length != 3) return "NO PAGE";
            double[] n = parts.Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
            // The page gives whole CSS pixels, so its size can be a little off the window's.
            bool fits = Math.Abs(n[0] - dpi / 96.0) < 0.01 && Math.Abs(n[1] * n[0] - inside.Width) <= 2 && Math.Abs(n[2] * n[0] - inside.Height) <= 2;
            return string.Format(CultureInfo.InvariantCulture, "{0}: window {1} DPI, {2} x {3}; page {4:0.###}, {5} x {6}",
                                 fits ? "FITS" : "DOES NOT FIT", dpi, inside.Width, inside.Height, n[0], n[1], n[2]);
        }
    }
}
