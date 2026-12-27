using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.window.core;
using mbi.window.web;

namespace mbi.window.webview
{
    /// <summary>
    /// A window that shows a product's projects (#2217): the <see cref="WebWindow"/>, its <see cref="WebPage"/> and what the two say to
    /// each other (<see cref="WindowTalk"/>). It opens where it was closed and keeps its place and its parts. It is used on the thread that made it.
    /// </summary>
    public sealed class ProductWindow
    {
        private readonly WebPage _page;
        private readonly WindowTalk _talk;

        /// <summary>Makes the window in its place, still hidden.</summary>
        /// <param name="api">The host's window calls.</param>
        /// <param name="dpiApi">The host's DPI calls.</param>
        /// <param name="engine">The browser. Ask <see cref="WebRuntime.Problem()"/> first.</param>
        /// <param name="store">Where the window's place and its parts are kept.</param>
        /// <param name="log">Takes what goes wrong.</param>
        /// <param name="title">The window's title.</param>
        /// <param name="near">The window the user came from; it may be zero.</param>
        /// <param name="oldModule">Whose own place counts until the window has one.</param>
        /// <param name="look">Gives the message of the look, <see cref="WebMessages.Theme"/>.</param>
        /// <param name="separators">The user's separators.</param>
        /// <param name="font">A TrueType font's file, which the drawings are measured in.</param>
        /// <param name="places">The window's own buttons; null for none.</param>
        public ProductWindow(IShellWindowApi api, IDpiApi dpiApi, WebEngine engine, IShellSettingsStore store, IModuleLog log, string title, IntPtr near,
                             string oldModule, Func<string> look, NumberFormatInfo separators, byte[] font, FramePlaces places = null)
            : this(api, dpiApi, window => new WebPage(window, engine, log), store, log, title, near, oldModule, look, separators, font, places, new WindowClipboard())
        {
        }

        /// <summary>The same, with a page of the caller's.</summary>
        internal ProductWindow(IShellWindowApi api, IDpiApi dpiApi, Func<WebWindow, WebPage> page, IShellSettingsStore store, IModuleLog log, string title,
                               IntPtr near, string oldModule, Func<string> look, NumberFormatInfo separators, byte[] font, FramePlaces places = null,
                               IWindowClipboard clipboard = null)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            WindowPlacementRecord saved;
            // Out of the block the screens have other sizes, so another key, and the place would never be found.
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, dpiApi)) saved = store.ReadWindowPlacement(MonitorLayout.KeyOf(api.Monitors()), oldModule);
            Window = WebWindow.Create(api, dpiApi, log, title, near, saved);
            try
            {
                _page = page(Window);
                // Post catches nothing, and what a product throws in it would reach Excel.
                void Later(Action action) => Window.Post(() => ModuleGuard.Run(log, "Bringing the window up to date", action));
                Size inside = Inside();
                _talk = new WindowTalk(_page.Send, Later, log, inside.Width, inside.Height, store.ReadWindowSettings() ?? WindowSettings.Install,
                                       store.ReadParts() ?? KeptParts.Install, store.ChangeParts, look, separators, font, places,
                                       clipboard == null ? null : new QuietClipboard(clipboard, _page));
            }
            catch
            {
                Window.Dispose();
                throw;
            }

            _page.Received += _talk.Receive;
            bool moving = false;
            void Resize() => ModuleGuard.Run(log, "Telling the page the window's size", () =>
            {
                // A minimized window has no inside.
                if (Window.WindowState == FormWindowState.Minimized) return;
                Size now = Inside();
                _talk.Resize(now.Width, now.Height, moving);
            });
            Window.ClientSizeChanged += (s, e) => Resize();
            Window.DpiTaken += Resize;
            // The user has hold of the window's edge, or of its title.
            Window.ResizeBegin += (s, e) => moving = true;
            Window.ResizeEnd += (s, e) =>
            {
                moving = false;
                Resize();
            };
            Window.FormClosing += (s, e) => ModuleGuard.Run(log, "Keeping the window's place", () =>
            {
                WindowPlacementRecord place = Window.CapturePlacement();
                if (place != null) store.WriteWindowPlacement(place);
            });
            Window.Disposed += (s, e) => ModuleGuard.Run(log, "Closing the window", _talk.Dispose);
        }

        /// <summary>The window. A project's findings are told on its thread by a <see cref="WindowProject"/> made with it.</summary>
        public WebWindow Window { get; }

        /// <summary>Shows the window and opens its page, once.</summary>
        /// <exception cref="InvalidOperationException">It was opened before.</exception>
        public void Open()
        {
            Window.Open();
            _page.Open();
        }

        /// <summary>Adds an open project. The first one is shown. The window closes no project: who opened it does, after the window's end.</summary>
        public void Add(FrameProject project) => _talk.Add(project);

        /// <summary>Shows an open project at its first page; one that is shown stays as it is. False where it is not open.</summary>
        public bool Show(string key) => _talk.Show(key);

        /// <summary>Takes a project out. Whoever opened it closes it after this. False where it is not open.</summary>
        public bool Remove(string key) => _talk.Remove(key);

        /// <summary>Sends the look alone, when it is another one.</summary>
        public void SendLook() => _talk.SendLook();

        // In logical pixels, by the window's own DPI.
        private Size Inside() => new Size(DpiScale.ToLogical(Window.ClientSize.Width, Window.Dpi), DpiScale.ToLogical(Window.ClientSize.Height, Window.Dpi));
    }
}
