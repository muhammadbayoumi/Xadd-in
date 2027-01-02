using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.web;
using Microsoft.Win32;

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
        private readonly IModuleLog _log;

        /// <summary>Makes the window in its place, still hidden.</summary>
        /// <param name="api">The host's window calls.</param>
        /// <param name="dpiApi">The host's DPI calls.</param>
        /// <param name="frameApi">The host's calls for a title bar that the page draws.</param>
        /// <param name="engine">The browser. Ask <see cref="WebRuntime.Problem()"/> first.</param>
        /// <param name="store">Where the window's place and its parts are kept.</param>
        /// <param name="log">Takes what goes wrong.</param>
        /// <param name="title">The window's title.</param>
        /// <param name="near">The window the user came from; it may be zero.</param>
        /// <param name="oldModule">Whose own place counts until the window has one.</param>
        /// <param name="theme">Gives the look for the user's choices, by Office's and Windows' colours as they are now (<see cref="ThemeSignalSource.ThemeFor"/>).</param>
        /// <param name="product">The product's name, for Settings.</param>
        /// <param name="version">Its version, for Settings.</param>
        /// <param name="separators">The user's separators.</param>
        /// <param name="font">A TrueType font's file, which the drawings are measured in.</param>
        /// <param name="places">The window's own buttons; null for none.</param>
        public ProductWindow(IShellWindowApi api, IDpiApi dpiApi, IWindowFrameApi frameApi, WebEngine engine, IShellSettingsStore store, IModuleLog log, string title, IntPtr near,
                             string oldModule, Func<WindowSettings, WindowTheme> theme, string product, string version, NumberFormatInfo separators,
                             byte[] font, FramePlaces places = null)
            : this(api, dpiApi, frameApi, window => new WebPage(window, engine, log), store, log, title, near, oldModule, theme, product, version, separators, font, places,
                   new WindowClipboard())
        {
        }

        // One name for the main window and every detached tab, so that Windows keeps them on one taskbar button.
        private const string TaskbarIdentity = "mbi.window";

        // The windows of tabs, while they are open, and the mark that they share with this one.
        private readonly List<WebWindow> _tabs = new List<WebWindow>();
        private string _glyph;

        /// <summary>The same, with a page of the caller's.</summary>
        internal ProductWindow(IShellWindowApi api, IDpiApi dpiApi, IWindowFrameApi frameApi, Func<WebWindow, WebPage> page, IShellSettingsStore store, IModuleLog log, string title,
                               IntPtr near, string oldModule, Func<WindowSettings, WindowTheme> theme, string product, string version, NumberFormatInfo separators,
                               byte[] font, FramePlaces places = null, IWindowClipboard clipboard = null)
        {
            _log = log;
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (frameApi == null) throw new ArgumentNullException(nameof(frameApi));
            WindowPlacementRecord saved;
            // Out of the block the screens have other sizes, so another key, and the place would never be found.
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, dpiApi)) saved = store.ReadWindowPlacement(MonitorLayout.KeyOf(api.Monitors()), oldModule);
            Action<Action> later;
            Color edge;
            Window = WebWindow.Create(api, dpiApi, log, title, near, saved, true);
            try
            {
                Window.TakeTaskbarIdentity(frameApi, TaskbarIdentity);
                _page = page(Window);
                // Post catches nothing, and what a product throws in it would reach Excel.
                void Later(Action action) => Window.Post(() => ModuleGuard.Run(log, "Bringing the window up to date", action));
                Size inside = Inside(Window);
                // The line round the window goes with the look, where the page has the title bar.
                WindowTheme Look(WindowSettings now)
                {
                    WindowTheme look = theme(now);
                    edge = look.Edge;
                    if (Window.Caption != null) Window.DrawTitleBar(frameApi, edge);
                    return look;
                }
                WindowSettings settings = store.ReadWindowSettings() ?? WindowSettings.Install;
                // Windows' contrast flag is kept by .NET and read anew only after its own listener to the event below, which its first
                // read puts on. So the first read stands before the listener here.
                edge = theme(settings).Edge;
                // A choice is kept after the page has got its look: the file can keep its writer waiting.
                _talk = new WindowTalk(_page.Send, Later, log, inside.Width, inside.Height, settings, store.ReadParts() ?? KeptParts.Install, store.ChangeParts,
                                       now => Message(Look(now), now.Drawing), change => Later(() => store.ChangeWindowSettings(change)), product, version, separators, font, places,
                                       clipboard == null ? null : new QuietClipboard(clipboard, _page));
                later = Later;
            }
            catch
            {
                Window.Dispose();
                throw;
            }

            _talk.Detaching += tab => OpenTab(tab, api, dpiApi, frameApi, page);
            _page.Received += message =>
            {
                // Before the page is told its widths: its inside grows by Windows' title bar.
                bool ready = message.Name == WebMessages.Ready;
                if (ready) Window.DrawTitleBar(frameApi, edge);
                try
                {
                    _talk.Receive(message);
                }
                catch when (ready)
                {
                    // It may have been told nothing, and draws no title bar then.
                    Window.GiveTitleBarBack();
                    throw;
                }
            };
            Window.CaptionChanged += () => ModuleGuard.Run(log, "Telling the page the title bar", () =>
            {
                if (Window.Caption is ValueTuple<string, bool, bool, bool> now) _talk.Caption(now.Item1, now.Item2, now.Item3, now.Item4);
                else _talk.Gone();
            });
            bool moving = false;
            void Resize() => ModuleGuard.Run(log, "Telling the page the window's size", () =>
            {
                // A minimized window has no inside.
                if (Window.WindowState == FormWindowState.Minimized) return;
                Size now = Inside(Window);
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
            // Office tells nobody that its colours have changed; the user changes them in Office and comes back here (#717).
            Window.Activated += (s, e) =>
            {
                later(_talk.LookAgain);
                later(_talk.ComeBack);
            };
            Window.AsksBeforeClosing = AskBeforeClosing;
            // Cancelled, or a save failed: the window stays, also where the page hangs just after, and whichever closing had asked.
            _talk.ClosingEnded += _page.WaitNoMore;
            // Windows' contrast theme, and its light or dark. The event is the whole program's and can come on another thread.
            UserPreferenceChangedEventHandler changed = (s, e) => later(_talk.LookAgain);
            SystemEvents.UserPreferenceChanged += changed;
            // It would keep the closed window for as long as Excel runs.
            Window.Disposed += (s, e) => SystemEvents.UserPreferenceChanged -= changed;
            Window.Disposed += (s, e) => ModuleGuard.Run(log, "Closing the window", _talk.Dispose);
        }

        /// <summary>The window. A project's findings are told on its thread by a <see cref="WindowProject"/> made with it.</summary>
        public WebWindow Window { get; }

        /// <summary>Follows the host's projects, using this window's file dialogs unless the host supplies its own.</summary>
        public void Follow(WindowProjects projects, IWindowHost host = null) =>
            _talk.Follow(projects, host ?? new WindowFiles(Window, _log));

        /// <summary>
        /// Says that the product's button was pressed in the spreadsheet program: the project of the workbook in front there is shown, or why it cannot be, or what the
        /// window showed last. Nothing where the window follows no list. Who heard the press brings the window to the front.
        /// </summary>
        public void Pressed() => _talk.Pressed();

        /// <summary>Says that the host's answer about who is signed in may be another one (<see cref="FramePlaces"/>): the frame is drawn again where it is.</summary>
        public void AccountChanged() => _talk.AccountChanged();

        // Without a responsive, ready page, leave the projects open for recovery, as at the program's end.
        private bool AskBeforeClosing()
        {
            // Also where the question fails: the user could never close the window otherwise.
            bool asking = false;
            ModuleGuard.Run(_log, "Asking before closing the window", () =>
            {
                asking = Window.BrowserSilent?.Invoke() != true && _talk.CloseAll(close =>
                {
                    // Not closed: something in the window says why, or still asks.
                    Window.Post(() => ModuleGuard.Run(_log, "Closing the window", close ? (Action)Window.CloseAsked : Window.ComeInSight));
                });
                // The page has to draw the question, and to finish what is typed. One that hangs does neither, while its browser answers.
                if (asking) _page.WhenSilent(CloseUnasked);
            });
            return asking;
        }

        // As where there is no page: the projects stay in the list, and their work comes back.
        private void CloseUnasked()
        {
            Window.CloseAsked();
            // Last: a log that throws must not keep the window open.
            _log.Warning("The page does not answer. The window closes without its question.");
        }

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

        // An independent taskbar window, with Windows' own caption. Only the main window owns projects,
        // saves placement and asks about unsaved work. Both pages share the same browser environment.
        /// <summary>Shows the product's mark on this window and on every window of a tab.</summary>
        /// <param name="glyph">The mark's name among <see cref="LucideIcons"/>.</param>
        public void ShowMark(string glyph)
        {
            Window.ShowMark(glyph);
            _glyph = glyph;
        }

        /// <summary>Whether a window is this one or one of its tabs': the host gives the keyboard back from any of them.</summary>
        /// <param name="handle">The window's handle.</param>
        public bool Owns(IntPtr handle) => handle != IntPtr.Zero && (IsHandle(Window, handle) || _tabs.Any(tab => IsHandle(tab, handle)));

        private static bool IsHandle(WebWindow window, IntPtr handle) => window.IsHandleCreated && window.Handle == handle;

        private void OpenTab(DetachedTab tab, IShellWindowApi api, IDpiApi dpiApi, IWindowFrameApi frameApi, Func<WebWindow, WebPage> make)
        {
            WebWindow window = null;
            try
            {
                window = WebWindow.Create(api, dpiApi, _log, tab.Title, Window.Handle, null);
                window.TakeTaskbarIdentity(frameApi, TaskbarIdentity);
                void Close() => ModuleGuard.Run(_log, "Closing a detached tab", window.Dispose);
                void Activate() => ModuleGuard.Run(_log, "Bringing a detached tab into sight", window.ComeInSight);
                void Name() => window.Text = tab.Title;
                if (_glyph != null) window.ShowMark(_glyph);
                _tabs.Add(window);
                tab.TitleChanged += Name;
                tab.Closed += Close;
                tab.Activated += Activate;
                window.Disposed += (s, e) =>
                {
                    _tabs.Remove(window);
                    tab.TitleChanged -= Name;
                    tab.Closed -= Close;
                    tab.Activated -= Activate;
                    if (!tab.IsClosed) ModuleGuard.Run(_log, "Returning a tab to the pane", tab.Dispose);
                };

                WebPage page = make(window);
                page.GaveUp += () => window.Post(Close);
                page.Received += tab.Receive;
                Size inside = Inside(window);
                tab.Connect(page.Send, inside.Width, inside.Height);
                bool sizing = false;
                void Resize() => ModuleGuard.Run(_log, "Sizing a detached tab", () =>
                {
                    if (sizing || tab.IsClosed || window.WindowState == FormWindowState.Minimized) return;
                    Size now = Inside(window);
                    tab.Resize(now.Width, now.Height);
                });
                window.ClientSizeChanged += (s, e) => Resize();
                window.DpiTaken += Resize;
                window.ResizeBegin += (s, e) => sizing = true;
                window.ResizeEnd += (s, e) =>
                {
                    sizing = false;
                    Resize();
                };
                window.Activated += (s, e) => Window.Post(() => ModuleGuard.Run(_log, "Updating the window colours", _talk.LookAgain));
                window.Open();
                page.Open();
            }
            catch
            {
                window?.Dispose();
                if (!tab.IsClosed) tab.Dispose();
                throw;
            }
        }

        private static string Message(WindowTheme theme, DrawingColours drawing) => theme.IsContrast
            ? WebMessages.ThemeText("contrast", theme.IsDark, true, PackVariables.Contrast())
            : WebMessages.ThemeText(theme.Pack.Id, theme.IsDark, false, PackVariables.Of(theme.Pack, drawing));

        // In logical pixels, by the scale the page is drawn at: the window's DPI and Windows' text size (#2336). By the DPI
        // alone a bigger text gave the page half the room the window counted.
        private static Size Inside(WebWindow window) => new Size(DpiScale.ToLogical(window.ClientSize.Width, window.PageDpi),
                                                                 DpiScale.ToLogical(window.ClientSize.Height, window.PageDpi));
    }
}
