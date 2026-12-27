using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;

namespace mbi.platform.hosting
{
    /// <summary>
    /// The host's <see cref="IShellHost"/> (design 3.5.1): one <see cref="ShellWindow"/> per module and workbook, created
    /// and shown inside a Per Monitor v2 block (design 3.2.2, 3.3), placed where it was last (3.10), and cleaned up once on
    /// every close path through <see cref="ShellWindow.Destroyed"/> (3.2.4; SP-S, #131 -7751768393). UI thread only, so
    /// it takes no lock.
    /// </summary>
    public sealed class ShellHost : IShellHost
    {
        /// <summary>The log source of the host's own lines.</summary>
        public const string LogSource = "Shell";

        private readonly IHostServices _services;
        private readonly IShellWindowApi _windows;
        private readonly IDpiApi _dpi;
        private readonly IUiDispatcher _ui;
        private readonly int _minLogicalWidth;
        private readonly int _minLogicalHeight;
        private readonly Func<IntPtr, ShellWindow> _createWindow;
        private readonly Func<ShellWindow, IShellView> _createView;
        private readonly IModuleLog _log;
        private readonly ShellSessionRegistry<ShellWindow> _registry = new ShellSessionRegistry<ShellWindow>();
        private readonly Dictionary<ShellWindow, Session> _sessions = new Dictionary<ShellWindow, Session>();
        private bool _shutDown;
        private bool _inDestroyed;

        /// <summary>
        /// A shell host over the host's services and Windows calls. <paramref name="ui"/> posts a destroyed window's
        /// <c>Dispose</c>, since its handle is gone; the minimum is the client area's, in logical pixels (the window's model gives
        /// 600 x 400). <paramref name="createWindow"/> replaces the window's constructor in tests. <paramref name="createView"/>
        /// makes the window's parts A to G over a module's content (W-S6, #306; H2, #589); without it the window opens empty.
        /// </summary>
        /// <exception cref="ArgumentNullException">A service is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A minimum is below 1.</exception>
        public ShellHost(
            IHostServices services, IShellWindowApi windows, IDpiApi dpi, IUiDispatcher ui,
            int minLogicalWidth, int minLogicalHeight, Func<IntPtr, ShellWindow> createWindow = null,
            Func<ShellWindow, IShellView> createView = null)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _windows = windows ?? throw new ArgumentNullException(nameof(windows));
            _dpi = dpi ?? throw new ArgumentNullException(nameof(dpi));
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            if (minLogicalWidth < 1) throw new ArgumentOutOfRangeException(nameof(minLogicalWidth), minLogicalWidth, "A minimum is positive.");
            if (minLogicalHeight < 1) throw new ArgumentOutOfRangeException(nameof(minLogicalHeight), minLogicalHeight, "A minimum is positive.");
            _minLogicalWidth = minLogicalWidth;
            _minLogicalHeight = minLogicalHeight;
            _createWindow = createWindow ?? (owner => new ShellWindow(_windows, owner, _minLogicalWidth, _minLogicalHeight));
            _createView = createView;
            _log = services.CreateLog(LogSource);
        }

        /// <summary>How many windows are open.</summary>
        public int Count => _registry.Count;

        /// <inheritdoc/>
        public IShell ForModule(string moduleId, string productName)
        {
            if (string.IsNullOrEmpty(moduleId)) throw new ArgumentException("A module id is required.", nameof(moduleId));
            if (string.IsNullOrWhiteSpace(productName)) throw new ArgumentException("A product name is required.", nameof(productName));
            return new ModuleShell(this, moduleId, productName);
        }

        /// <inheritdoc/>
        public void CloseAll(string moduleId, string reason)
        {
            var windows = _registry.ForModule(moduleId);
            if (windows.Count == 0) return;
            _log.Info($"Closing {windows.Count} window(s) of module '{moduleId}': {reason}.");
            foreach (var window in windows) window.Close();
        }

        /// <inheritdoc/>
        public void Shutdown()
        {
            if (_shutDown) return;
            _shutDown = true;
            try
            {
                var sessions = _sessions.Values.ToList();
                foreach (var session in sessions)
                {
                    Forget(session);
                    TryDispose(session.Window, "a window");
                }

                // Waiting edits join through SH-2's IShellContext.Edits; until then there are none, so the count is 0.
                const int discardedEdits = 0;
                _log.Info($"Excel's exit closed {sessions.Count} shell window(s), without prompts; {discardedEdits} waiting edit(s) discarded.");
            }
            catch (Exception ex)
            {
                TryLogError("The shell's shutdown failed part-way.", ex);
            }
            finally
            {
                // Last: the held workbooks (one table, H1's; #557).
                try
                {
                    _services.Anchors.ReleaseAll();
                }
                catch (Exception ex)
                {
                    TryLogError("Releasing the held workbooks failed.", ex);
                }
            }
        }

        private void OpenOrActivate(string moduleId, string productName, IShellContentFactory factory, WorkbookRef workbook)
        {
            if (_shutDown) throw new InvalidOperationException("The shell host is shut down.");

            // A null workbook (none open, or Protected View in front) holds no window, so the registry finds none and the
            // anchor source refuses it below with its reason (#643 gate).
            ShellWindow existing;
            if (_registry.TryGet(moduleId, workbook, out existing))
            {
                // SW_RESTORE brings a minimised window back as it was, maximised included; then it is brought forward.
                if (existing.WindowState == FormWindowState.Minimized) _windows.Restore(existing.Handle);
                _windows.Activate(existing.Handle);
                return;
            }

            var anchor = _services.Anchors.Resolve(workbook);
            if (!anchor.IsFound) throw new AnchorRefusedException(anchor.Refusal);

            ShellWindow window = null;
            IShellContent content = null;
            IShellView view = null;
            ShellAccount shownAccount = null;
            ShellContext context = null;
            try
            {
                IModuleLog log = _services.CreateLog(moduleId);
                string layoutKey;
                using (DpiContext.Enter(DpiAwareness.PerMonitorV2, _dpi))
                {
                    // Everything below is created inside the block: a handle made after it would be System aware (#545).
                    window = _createWindow(anchor.Owner);
                    IntPtr handle = window.Handle;
                    context = new ShellContext(this, workbook, window, _services.DialogsFor(handle), log);
                    content = factory.Create(context);
                    if (content == null) throw new InvalidOperationException($"Module '{moduleId}' created no window content.");
                    WindowContent drawn = content.Content;
                    if (drawn == null) throw new InvalidOperationException($"Module '{moduleId}''s content gave the window nothing to draw.");

                    // The window's parts over the content (H2, #589): made here, inside the block, like every control.
                    if (_createView != null)
                    {
                        view = _createView(window);
                        if (view == null) throw new InvalidOperationException("The view factory made no view.");
                        if (view is WindowView native && _services is IHostTableNumbers numbers)
                            native.TableNumbers = numbers.TableNumbers;
                        // Before Mount: Show makes the first page's body, which may ask for a table (R4, #310).
                        context.View = view;
                        shownAccount = ReadAccount();
                        ShellViews.Mount(window, view, drawn, content, InfoOf(productName, factory.Glyph, workbook, shownAccount));
                    }

                    layoutKey = LayoutKey();
                    var placement = PlacementRules.ForOpen(
                        ReadPlacement(moduleId, layoutKey), layoutKey, _windows.MonitorOf(anchor.Owner),
                        _windows.PrimaryWorkAreaOrigin(), _minLogicalWidth, _minLogicalHeight);
                    window.ApplyPlacement(placement);
                    window.ShowOwned();
                }

                // Held only once shown (#551 item 6).
                _registry.Add(moduleId, workbook, window);
                var session = new Session(moduleId, productName, factory.Glyph, workbook, window, content, view) { ShownAccount = shownAccount };
                _sessions.Add(window, session);
                context.Session = session;
                window.MoveSizeEnded += OnMoveSizeEnded;
                window.Destroyed += OnDestroyed;
            }
            catch
            {
                if (window != null) _sessions.Remove(window);
                if (window != null) _registry.Remove(moduleId, workbook, window);
                TryDispose(view, "the view");
                TryDispose(content, "the content");
                TryDispose(window, "a window");
                throw;
            }
        }

        private void OnMoveSizeEnded(object sender, EventArgs e)
        {
            Session session;
            if (!_sessions.TryGetValue((ShellWindow)sender, out session)) return;
            try
            {
                string layoutKey = LayoutKey();
                var record = layoutKey == null ? null : session.Window.CapturePlacement(layoutKey);
                if (record != null && record.IsUsable) _services.Settings.WritePlacement(session.ModuleId, record);
            }
            catch (Exception ex)
            {
                // Inside the window procedure: logged, never thrown.
                TryLogError($"Saving the place of module '{session.ModuleId}''s window failed.", ex);
            }
        }

        private void OnDestroyed(object sender, EventArgs e)
        {
            // Inside WM_DESTROY: nothing may escape into the window procedure (it would raise .NET's dialog over Excel).
            try
            {
                var window = (ShellWindow)sender;
                Session session;
                if (!_sessions.TryGetValue(window, out session)) return;
                Forget(session);
                // The handle is gone, so the dispose is posted, not invoked on the window (SP-S: the form is never
                // disposed). A dispatcher with no UI context runs the action at once, here: then it is skipped, since
                // disposing a form inside its own WM_DESTROY is what the post avoids.
                _inDestroyed = true;
                try
                {
                    _ui.Post(() =>
                    {
                        if (!_inDestroyed) TryDispose(window, "a window");
                    });
                }
                finally
                {
                    _inDestroyed = false;
                }
            }
            catch (Exception ex)
            {
                TryLogError("Cleaning up a destroyed shell window failed.", ex);
            }
        }

        private void Forget(Session session)
        {
            // Once per window: a content's Dispose may close another window, whose Destroyed forgets it first.
            if (!_sessions.Remove(session.Window)) return;
            session.Window.MoveSizeEnded -= OnMoveSizeEnded;
            session.Window.Destroyed -= OnDestroyed;
            _registry.Remove(session.ModuleId, session.Workbook, session.Window);
            // The view owns the page and tab bodies the content made, so it goes first (H2, #589).
            TryDispose(session.View, "the view");
            TryDispose(session.Content, "the content");
        }

        /// <inheritdoc/>
        public void AccountChanged()
        {
            try
            {
                if (!_ui.IsUiThread)
                {
                    _ui.Post(AccountChanged);
                    return;
                }
                if (_shutDown || _sessions.Count == 0) return;
                ShellAccount now = ReadAccount();
                // Each window against the account it was last drawn with: one opened or redrawn since the change already shows it.
                // One window whose redraw fails keeps its old account, and the windows after it are still redrawn.
                foreach (var session in _sessions.Values.ToList())
                {
                    if (SameAccount(now, session.ShownAccount)) continue;
                    try
                    {
                        Redraw(session, now);
                    }
                    catch (Exception ex)
                    {
                        TryLogError($"Redrawing a window of '{session.ModuleId}' for a new account failed; it keeps the account it shows.", ex);
                    }
                }
            }
            catch (Exception ex)
            {
                TryLogError("Following a new account failed; the windows keep the account they show.", ex);
            }
        }

        private static bool SameAccount(ShellAccount a, ShellAccount b)
            => ReferenceEquals(a, b)
               || (a != null && b != null && string.Equals(a.Name, b.Name, StringComparison.Ordinal)
                   && string.Equals(a.Plan, b.Plan, StringComparison.Ordinal));

        private void Redraw(Session session) => Redraw(session, ReadAccount());

        private void Redraw(Session session, ShellAccount account)
        {
            // Only a window still held: before it is shown its session is not set, and once forgotten it is not held.
            Session held;
            if (session == null || session.View == null) return;
            if (!_sessions.TryGetValue(session.Window, out held) || !ReferenceEquals(held, session)) return;
            // Inside the window's DPI context, like the open: a handle the view makes here would otherwise take Excel's (#545).
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, _dpi))
            {
                session.View.Redraw(InfoOf(session.ProductName, session.Glyph, session.Workbook, account));
                session.ShownAccount = account;
            }
        }

        // A content asks for one of its tabs (#1287): only a window still held, as Redraw, inside the window's DPI context.
        private void ShowTab(Session session, string tabId)
        {
            Session held;
            if (tabId == null || session == null || session.View == null) return;
            if (!_sessions.TryGetValue(session.Window, out held) || !ReferenceEquals(held, session)) return;
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, _dpi))
                session.View.OpenTab(tabId);
        }

        private void ShowPage(Session session, string pageId)
        {
            Session held;
            if (pageId == null || session == null || session.View == null) return;
            if (!_sessions.TryGetValue(session.Window, out held) || !ReferenceEquals(held, session)) return;
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, _dpi))
                session.View.ShowPage(pageId);
        }

        private static ShellViewInfo InfoOf(string productName, string glyph, IWorkbookInfo workbook, ShellAccount account)
            => new ShellViewInfo(productName, glyph, workbook.DisplayName, account);

        // Who is signed in, read at each open, redraw and AccountChanged (B2, #807). A failed read shows nobody, which the
        // account button draws as the product's mark and name, and is logged rather than lost.
        private ShellAccount ReadAccount()
        {
            try
            {
                return _services.Account;
            }
            catch (Exception ex)
            {
                TryLogError("Reading who is signed in failed; the window's account button shows the product instead.", ex);
                return null;
            }
        }

        private string LayoutKey()
        {
            var monitors = _windows.Monitors();
            return monitors == null || monitors.Count == 0 ? null : MonitorLayout.KeyOf(monitors);
        }

        private WindowPlacementRecord ReadPlacement(string moduleId, string layoutKey)
        {
            if (layoutKey == null) return null;
            try
            {
                return _services.Settings.ReadPlacement(moduleId, layoutKey);
            }
            catch (Exception ex)
            {
                TryLogError($"Reading the place of module '{moduleId}''s window failed; it opens at the first-open place.", ex);
                return null;
            }
        }

        private void TryDispose(IDisposable disposable, string what)
        {
            if (disposable == null) return;
            try
            {
                disposable.Dispose();
            }
            catch (Exception ex)
            {
                TryLogError($"Disposing {what} failed.", ex);
            }
        }

        private void TryLogError(string message, Exception ex)
        {
            try
            {
                _log.Error(message, ex);
            }
            catch (Exception)
            {
                // A failing log must not break cleanup or shutdown.
            }
        }

        private sealed class Session
        {
            public Session(string moduleId, string productName, string glyph, WorkbookRef workbook, ShellWindow window,
                           IShellContent content, IShellView view)
            {
                ModuleId = moduleId;
                ProductName = productName;
                Glyph = glyph;
                Workbook = workbook;
                Window = window;
                Content = content;
                View = view;
            }

            public string ModuleId { get; }

            public string ProductName { get; }

            public string Glyph { get; }

            public WorkbookRef Workbook { get; }

            public ShellWindow Window { get; }

            public IShellContent Content { get; }

            /// <summary>The account the window was last drawn with, so <see cref="AccountChanged"/> redraws only what differs. UI thread only.</summary>
            public ShellAccount ShownAccount { get; set; }

            public IShellView View { get; }
        }

        private sealed class ModuleShell : IShell
        {
            private readonly ShellHost _host;
            private readonly string _moduleId;
            private readonly string _productName;

            public ModuleShell(ShellHost host, string moduleId, string productName)
            {
                _host = host;
                _moduleId = moduleId;
                _productName = productName;
            }

            public void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook)
            {
                if (factory == null) throw new ArgumentNullException(nameof(factory));
                if (!string.Equals(factory.ContentId, _moduleId, StringComparison.Ordinal))
                    throw new ArgumentException($"The content '{factory.ContentId}' is not module '{_moduleId}''s.", nameof(factory));
                _host.OpenOrActivate(_moduleId, _productName, factory, workbook);
            }
        }

        private sealed class ShellContext : IShellContext, IShellTabs, IShellPages, IShellFindings, IShellLinks, IShellValidation
        {
            private readonly ShellHost _host;

            public ShellContext(ShellHost host, IWorkbookInfo workbook, IShellDispatcher dispatcher, IDialogs dialogs, IModuleLog log)
            {
                _host = host;
                Workbook = workbook;
                Dispatcher = dispatcher;
                Dialogs = dialogs;
                Log = log;
            }

            public IWorkbookInfo Workbook { get; }

            public IShellDispatcher Dispatcher { get; }

            public IDialogs Dialogs { get; }

            public IModuleLog Log { get; }

            /// <summary>The window's session, set once the window is shown and held.</summary>
            public Session Session { get; set; }

            /// <summary>The window's view, set as soon as it is made, before it shows the content; null where the host makes none.</summary>
            public IShellView View { get; set; }

            public void Redraw() => _host.Redraw(Session);

            public void ShowTab(string tabId) => _host.ShowTab(Session, tabId);

            public void ShowPage(string pageId) => _host.ShowPage(Session, pageId);

            /// <summary>The host's validation scheduler (#870), or null where its services give none.</summary>
            public IValidationScheduler Scheduler => (_host._services as IHostValidation)?.Scheduler;

            public TableView CreateTable(TableSchema schema)
            {
                if (schema == null) throw new ArgumentNullException(nameof(schema));
                if (View == null) throw new InvalidOperationException("The window has no view to draw a table in: ask from a page's or a tab's body.");
                return View.CreateTable(schema);
            }

            public DrawingCanvas CreateCanvas(string caption)
            {
                if (caption == null) throw new ArgumentNullException(nameof(caption));
                if (View == null) throw new InvalidOperationException("The window has no view to draw a canvas in: ask from a page's or a tab's body.");
                return View.CreateCanvas(caption);
            }

            public FindingsList CreateFindingsList(IFindingsView findings, Func<Finding, string> place, FindingsListOptions options)
            {
                if (findings == null) throw new ArgumentNullException(nameof(findings));
                if (View == null) throw new InvalidOperationException("The window has no view to draw a list in: ask from a page's or a tab's body.");
                return View.CreateFindingsList(findings, place, options);
            }

            public LinkLine CreateLink(string text)
            {
                if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("A link has words.", nameof(text));
                if (View == null) throw new InvalidOperationException("The window has no view to draw a link in: ask from a page's or a tab's body.");
                return View.CreateLink(text);
            }

            public ChoiceRow CreateChoiceRow(string label)
            {
                if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A choice row has a label.", nameof(label));
                if (View == null) throw new InvalidOperationException("The window has no view to draw a choice row in: ask from a page's or a tab's body.");
                return View.CreateChoiceRow(label);
            }
        }
    }
}
