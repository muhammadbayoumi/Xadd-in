using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.modules;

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
        private readonly IModuleLog _log;
        private readonly ShellSessionRegistry<ShellWindow> _registry = new ShellSessionRegistry<ShellWindow>();
        private readonly Dictionary<ShellWindow, Session> _sessions = new Dictionary<ShellWindow, Session>();
        private bool _shutDown;
        private bool _inDestroyed;

        /// <summary>
        /// A shell host over the host's services and Windows calls. <paramref name="ui"/> posts a destroyed window's
        /// <c>Dispose</c>, since its handle is gone; the minimum is the window's, in logical pixels (the window's model gives
        /// 600 x 400). <paramref name="createWindow"/> replaces the window's constructor in tests.
        /// </summary>
        /// <exception cref="ArgumentNullException">A service is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A minimum is below 1.</exception>
        public ShellHost(
            IHostServices services, IShellWindowApi windows, IDpiApi dpi, IUiDispatcher ui,
            int minLogicalWidth, int minLogicalHeight, Func<IntPtr, ShellWindow> createWindow = null)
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
            _log = services.CreateLog(LogSource);
        }

        /// <summary>How many windows are open.</summary>
        public int Count => _registry.Count;

        /// <inheritdoc/>
        /// <exception cref="ArgumentException"><paramref name="moduleId"/> is null or empty.</exception>
        public IShell ForModule(string moduleId)
        {
            if (string.IsNullOrEmpty(moduleId)) throw new ArgumentException("A module id is required.", nameof(moduleId));
            return new ModuleShell(this, moduleId);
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

        private void OpenOrActivate(string moduleId, IShellContentFactory factory, WorkbookRef workbook)
        {
            if (_shutDown) throw new InvalidOperationException("The shell host is shut down.");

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
            try
            {
                IModuleLog log = _services.CreateLog(moduleId);
                string layoutKey;
                using (DpiContext.Enter(DpiAwareness.PerMonitorV2, _dpi))
                {
                    // Everything below is created inside the block: a handle made after it would be System aware (#545).
                    window = _createWindow(anchor.Owner);
                    IntPtr handle = window.Handle;
                    var context = new ShellContext(workbook, window, _services.DialogsFor(handle), log);
                    content = factory.Create(context);
                    if (content == null) throw new InvalidOperationException($"Module '{moduleId}' created no window content.");

                    layoutKey = LayoutKey();
                    var placement = PlacementRules.ForOpen(
                        ReadPlacement(moduleId, layoutKey), layoutKey, _windows.MonitorOf(anchor.Owner),
                        _windows.PrimaryWorkAreaOrigin(), _minLogicalWidth, _minLogicalHeight);
                    window.ApplyPlacement(placement);
                    window.ShowOwned();
                }

                // Held only once shown (#551 item 6).
                _registry.Add(moduleId, workbook, window);
                _sessions.Add(window, new Session(moduleId, workbook, window, content));
                window.MoveSizeEnded += OnMoveSizeEnded;
                window.Destroyed += OnDestroyed;
            }
            catch
            {
                if (window != null) _sessions.Remove(window);
                if (window != null) _registry.Remove(moduleId, workbook, window);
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
            TryDispose(session.Content, "the content");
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
            public Session(string moduleId, WorkbookRef workbook, ShellWindow window, IShellContent content)
            {
                ModuleId = moduleId;
                Workbook = workbook;
                Window = window;
                Content = content;
            }

            public string ModuleId { get; }

            public WorkbookRef Workbook { get; }

            public ShellWindow Window { get; }

            public IShellContent Content { get; }
        }

        private sealed class ModuleShell : IShell
        {
            private readonly ShellHost _host;
            private readonly string _moduleId;

            public ModuleShell(ShellHost host, string moduleId)
            {
                _host = host;
                _moduleId = moduleId;
            }

            public void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook)
            {
                if (factory == null) throw new ArgumentNullException(nameof(factory));
                if (workbook == null) throw new ArgumentNullException(nameof(workbook));
                if (!string.Equals(factory.ContentId, _moduleId, StringComparison.Ordinal))
                    throw new ArgumentException($"The content '{factory.ContentId}' is not module '{_moduleId}''s.", nameof(factory));
                _host.OpenOrActivate(_moduleId, factory, workbook);
            }
        }

        private sealed class ShellContext : IShellContext
        {
            public ShellContext(IWorkbookInfo workbook, IShellDispatcher dispatcher, IDialogs dialogs, IModuleLog log)
            {
                Workbook = workbook;
                Dispatcher = dispatcher;
                Dialogs = dialogs;
                Log = log;
            }

            public IWorkbookInfo Workbook { get; }

            public IShellDispatcher Dispatcher { get; }

            public IDialogs Dialogs { get; }

            public IModuleLog Log { get; }
        }
    }
}
