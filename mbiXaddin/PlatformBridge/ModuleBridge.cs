// ModuleBridge.cs: lazy host-to-platform bridge (design 2.4.2 rules L5/L6, 2.4.3, 2.6.2).
// No static field initializers: state is created on the first press so start-up never touches mbi.platform.
// Public signatures name host and BCL types only; only ModuleSession.cs calls them (guard G1c).

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.pages;
using mbiXaddin.Bootstrap;
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Modules;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Bridges host commands and shutdown into <see cref="ModuleRuntime"/> instances.
    /// </summary>
    internal static class ModuleBridge
    {
        // The host's log source, decided once in ModuleRuntimeMap (design 2.6.7).
        private const string SourceName = ModuleRuntimeMap.HostLogSource;
        private const long ShutdownWarningMs = 1000;

        // No field initializers (rule L5): created lazily on first activation.
        private static Dictionary<string, ModuleEntry> _entries;
        private static IModuleLoader _loader;
        // What TryGetService answers, by type: IResultSheets from #638 (#303; #354 issuecomment-7699413750), and IContentHasher,
        // the host's SHA-256 for a module's snapshot fingerprints (RebarX's Calculate, #1095).
        private static IReadOnlyDictionary<Type, Func<object>> _services;
        // The shell's services, made with the shell (Shell()).
        private static ShellHostServices _shellServices;
        // The one shell host (design 3.5.1), made on first use (rule L5); shut down first at Excel's exit (3.2.6).
        private static ShellHost _shell;
        // The shell's anchor source, made and forgotten with it: the press reads its workbook through it (H1 task 8), so
        // the press and the window share the one held-workbook table (#557).
        private static ExcelAnchorSource _anchors;
        // Whether the web window already hears who signs in and out.
        private static bool _accountFollowed;

        // The window's minimum client size in logical pixels (#782): mbi.window.core's WindowSizes.MinimumWidth and
        // MinimumHeight, which the add-in does not reference.
        private const int ShellMinimumWidth = 600;
        private const int ShellMinimumHeight = 400;

        private static T Resolve<T>() where T : class
            => AddinServices.IsInitialized ? AddinServices.Get<T>() : null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static async Task<bool> OpenAsync(string moduleId, string commandId, IntPtr ownerWindow)
        {
            if (string.IsNullOrEmpty(moduleId)) throw new ArgumentException("A module id is required.", nameof(moduleId));
            if (string.IsNullOrEmpty(commandId)) throw new ArgumentException("A command id is required.", nameof(commandId));

            ILoggerService logger = Resolve<ILoggerService>();
            ModuleDescriptor descriptor = ModuleCatalog.Find(moduleId);
            if (descriptor == null)
            {
                logger?.LogError($"Module '{moduleId}' is not in ModuleCatalog.", null, SourceName);
                return false;
            }

            // Read at the press, before the module loads, as the owner window's handle is (design 3.2.1; SP-S, #131).
            WorkbookRef workbook = ActiveWorkbook(logger);
            ModuleEntry entry = GetOrCreateEntry(descriptor, logger);
            bool wasReady = entry.Runtime.State == ModuleRuntimeState.Ready;

            if (!entry.Runtime.EnsureReady(() => entry.Adapter))
            {
                return false;
            }

            if (!wasReady)
            {
                logger?.LogInfo(
                    $"Module '{moduleId}' ready (version={entry.Runtime.ModuleVersion}, " +
                    $"loadMs={entry.Runtime.LoadTime.TotalMilliseconds:F0}, " +
                    $"initMs={entry.Runtime.InitializeTime.TotalMilliseconds:F0}).",
                    SourceName);
            }

            var context = new EntryContext(commandId, workbook, ownerWindow);
            return await entry.Runtime.RunEntryAsync(context).ConfigureAwait(true);
        }

        /// <summary>
        /// The workbook behind the press: Excel's active workbook, under the key the shell's anchor source minted for it.
        /// Null when none is active (none open, or a Protected View window in front; the shell refuses either when the
        /// module asks for its window), or when Excel will not answer, which is logged and the module opens without one.
        /// </summary>
        private static WorkbookRef ActiveWorkbook(ILoggerService logger)
        {
            Shell();
            try
            {
                return _anchors.ForActiveWorkbook();
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidComObjectException)
            {
                logger?.LogWarning(
                    $"The press's workbook could not be read ({ex.GetType().Name}); the module opens without one.", SourceName);
                return null;
            }
        }

        /// <summary>
        /// The shell host, made on the first call on the UI thread: the first press, after ModuleSession has recorded it,
        /// so the shell's shutdown runs at Excel's exit (rule L7).
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ShellHost Shell()
        {
            if (_shell != null) return _shell;
            ILoggerService logger = Resolve<ILoggerService>();
            var services = new ShellHostServices(logger, () => Globals.ThisAddIn.Application, () => Resolve<IAddinState>()?.Snapshot);
            _shellServices = services;
            _anchors = services.ExcelAnchors;
            // A key the window's route could not deliver is logged, not lost in silence (#1332, X6).
            NativeKeyRoute.Failed = (message, ex) =>
            {
                if (logger != null) logger.LogError(message, ex, SourceName);
                else System.Diagnostics.Trace.TraceError(SourceName + ": " + message + " " + ex);
            };
            SynchronizationContext uiContext = Bootstrapper.UiContext;
            var ui = new ModuleHostAdapter.UiDispatcherAdapter(
                uiContext, Thread.CurrentThread.ManagedThreadId, logger, ShellHost.LogSource);
            // W-S6 part 1's parts over the content: the drawn frame, A, and the root that shares the width with E under the page (#306, #754).
            _shell = new ShellHost(
                services, NativeShellWindowApi.Instance, NativeDpiApi.Instance, ui, ShellMinimumWidth, ShellMinimumHeight,
                createView: window => new WindowView(window, WindowThemeFor(logger), NativeWindowFrameApi.Instance, NativeControlThemeApi.Instance, NativeDpiApi.Instance));
            // B2's account follows the licence as the ribbon's button does (#922 gate): Changed already arrives on the UI
            // thread (AddinState.Notify), and the shell redraws only when the account it shows has changed.
            IAddinState state = Resolve<IAddinState>();
            if (state != null) state.Changed += _ => _shell?.AccountChanged();
            return _shell;
        }

        /// <summary>
        /// A ribbon message on the mbi window's card, alone and owned by <paramref name="owner"/> (#995 part 2a; #887 Q1
        /// 1A and 1C). Dispatch only: <see cref="CardAnswers.Ask"/> decides which buttons take the card and the answer the
        /// caller gets; buttons it leaves on Windows' box answer <see cref="System.Windows.Forms.DialogResult.None"/>.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static System.Windows.Forms.DialogResult ShowCard(
            System.Windows.Forms.IWin32Window owner, string title, string message, System.Windows.Forms.MessageBoxButtons buttons)
            => CardAnswers.Ask(buttons, action => Card(owner, title, message, action, ButtonEmphasis.Primary));

        /// <summary>A confirm on the card, alone and owned by <paramref name="owner"/>: true when the action was chosen.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool ConfirmOnCard(
            System.Windows.Forms.IWin32Window owner, string title, string message, string confirmLabel, bool destructive)
            => CardAnswers.Confirm(destructive, emphasis => Card(owner, title, message, confirmLabel, emphasis));

        /// <summary>
        /// The part of the card's label check that does not depend on the DPI (<see cref="AlertCard.CheckLabelWords"/>);
        /// throws <see cref="ArgumentException"/> before any dialog, on any thread.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void CheckCardLabelWords(string confirmLabel) => AlertCard.CheckLabelWords(confirmLabel);

        /// <summary>
        /// The card's whole label check (<see cref="AlertCard.CheckConfirmLabel"/>, the one decider) at the real DPI of
        /// <paramref name="owner"/>, on the UI thread: GDI's widths do not scale linearly, so 96 cannot stand in for it.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void CheckCardLabelAt(string confirmLabel, System.Windows.Forms.IWin32Window owner)
            => AlertCard.CheckConfirmLabel(confirmLabel, DpiOf(owner));

        private static int DpiOf(System.Windows.Forms.IWin32Window owner)
            => owner == null ? DpiScale.Default : NativeShellWindowApi.Instance.DpiOf(owner.Handle);

        // The card at the owner's DPI (#813), in the mbi window's theme (one decision: WindowThemeFor), with Windows' frame.
        private static System.Windows.Forms.DialogResult Card(System.Windows.Forms.IWin32Window owner, string title, string message,
            string actionLabel, ButtonEmphasis emphasis)
            => AlertCard.ShowAlone(owner, DpiOf(owner), WindowThemeFor(Resolve<ILoggerService>()), NativeWindowFrameApi.Instance,
                NativeDpiApi.Instance, title, message, actionLabel, emphasis, null);

        /// <summary>
        /// The window's colours when it opens, in Excel's light or dark (Oxygen decision 0027; the owner's answer,
        /// #306 -7806971430), or as the user chose in the web window's Settings, which keeps its choice in the same file (#2333):
        /// <see cref="ThemeSignalSource"/> and <see cref="WindowTheme.ForSettings"/> hold the rules and
        /// their sources; this gives them the read of the user's hive, read only, and the log. This window follows no
        /// change while it is open: the web window does (#717).
        /// </summary>
        private static WindowTheme WindowThemeFor(ILoggerService logger) =>
            // A card can come before the first window, and there is no store then.
            ThemeSignals(logger).ThemeFor(_shellServices?.Settings.ReadWindowSettings() ?? WindowSettings.Install);

        private static ThemeSignalSource ThemeSignals(ILoggerService logger) => new ThemeSignalSource(
            ReadUserValue,
            () => System.Windows.Forms.SystemInformation.HighContrast,
            (message, ex) => logger?.LogWarning(message, SourceName));

        private static object ReadUserValue(string keyPath, string valueName)
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(keyPath, false))
            {
                return key?.GetValue(valueName);
            }
        }

        /// <summary>
        /// Opens the web window on a product's projects, or brings the open one to the front (#3210). What goes wrong is thrown: the module's press ends with it, and the
        /// runtime reports it in the words of every module's button.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OpenWebWindow(IPagedProduct product, IntPtr excelWindow, IWorkbookTableStore store, IResultSheets results, ILoggerService logger)
        {
            // Excel did not answer the press, which logged it.
            if (excelWindow == IntPtr.Zero) throw new InvalidOperationException("Excel did not say which of its windows the press came from.");
            // The window asks by itself which workbook is in front (#2681). One that Excel does not tell is no missing workbook, so the press ends here. It also lets go of
            // the workbooks that closed while no window was open.
            _anchors.ForActiveWorkbook();
            if (!_accountFollowed)
            {
                // Who signs in or out shows at once. Heard from the first press on: before it, nothing of the web window is loaded.
                _accountFollowed = true;
                IAddinState state = Resolve<IAddinState>();
                if (state != null) state.Changed += _ => WebWindowRun.AccountChanged();
            }

            WebWindowRun.Open(_shellServices, excelWindow, product, store, results, () => ThemeSignals(logger));
        }

        /// <summary>The web window, as a module's host gives it. Nothing of the window is loaded before <see cref="Open"/>.</summary>
        private sealed class WebProductWindow : IProductWindow
        {
            private readonly IWorkbookTableStore _store;
            private readonly IResultSheets _results;
            private readonly ILoggerService _logger;

            public WebProductWindow(IWorkbookTableStore store, IResultSheets results, ILoggerService logger)
            {
                _store = store;
                _results = results;
                _logger = logger;
            }

            public void Open(IPagedProduct product, IntPtr from) => OpenWebWindow(product, from, _store, _results, _logger);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ShutdownAll(string reasonCode)
        {
            ILoggerService logger = Resolve<ILoggerService>();
            // Before the shell, whose services the window's end uses.
            try
            {
                WebWindowRun.Close();
            }
            catch (Exception ex)
            {
                logger?.LogError("The web window did not close.", ex, SourceName);
            }

            // After the windows that hear Excel through them, and before the shell lets go of the workbooks. Nothing here throws.
            _shellServices?.EndSignals();

            // First: the shell closes its windows itself, since the add-in shuts down before Excel destroys them (SP-S).
            if (_shell != null)
            {
                try
                {
                    _shell.Shutdown();
                }
                catch (Exception ex)
                {
                    logger?.LogError("The shell's shutdown failed.", ex, SourceName);
                }

                _shell = null;
                _anchors = null;
                _shellServices = null;
            }

            if (_entries == null || _entries.Count == 0) return;

            foreach (KeyValuePair<string, ModuleEntry> pair in _entries)
            {
                ModuleEntry entry = pair.Value;
                try
                {
                    entry.ShutdownCts.Cancel();
                }
                catch (Exception ex)
                {
                    logger?.LogError($"Error cancelling shutdown token for module '{pair.Key}'.", ex, SourceName);
                }

                var sw = Stopwatch.StartNew();
                try
                {
                    // At Excel's exit (#584) one module's failing stop must not skip the others'.
                    entry.Runtime.Stop(reasonCode);
                }
                catch (Exception ex)
                {
                    logger?.LogError($"Module '{pair.Key}' failed to stop.", ex, SourceName);
                }

                sw.Stop();

                if (sw.ElapsedMilliseconds > ShutdownWarningMs)
                {
                    logger?.LogWarning(
                        $"Module '{pair.Key}' shutdown took {sw.ElapsedMilliseconds} ms (budget {ShutdownWarningMs} ms).",
                        SourceName);
                }

                try
                {
                    entry.ShutdownCts.Dispose();
                }
                catch (Exception ex)
                {
                    logger?.LogError($"Error disposing shutdown token source for module '{pair.Key}'.", ex, SourceName);
                }
            }

            _entries.Clear();
        }

        // Keep the file assembly out of service registration. Only a request for the writer runs this code.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IResultWorkbook CreateResultWorkbook() => new mbi.project.file.ResultWorkbook();

        private static ModuleEntry GetOrCreateEntry(ModuleDescriptor descriptor, ILoggerService logger)
        {
            if (_entries == null)
            {
                _entries = new Dictionary<string, ModuleEntry>(StringComparer.OrdinalIgnoreCase);
            }

            ModuleEntry existing;
            if (_entries.TryGetValue(descriptor.Id, out existing))
            {
                return existing;
            }

            if (_loader == null)
            {
                _loader = new ProbingPathLoader();
            }

            if (_services == null)
            {
                // One IResultSheets for every module. The factory may run off Excel's thread: the instance reaches the shell
                // (made on Excel's thread) only inside Write, after its thread check (#638).
                var resultSheets = new ExcelResultSheets(
                    () => { Shell(); return _shellServices; }, logger, Thread.CurrentThread.ManagedThreadId);
                // One IWorkbookTables for every module, made and checked the same way: SH-4's read slice (#139), which a
                // module's window shows its tables through (RebarX R4, #310).
                var workbookTables = new ExcelWorkbookTables(
                    () => { Shell(); return _shellServices; }, Thread.CurrentThread.ManagedThreadId);
                // One IWorkbookTableCreation for every module, made and checked the same way: the creation half of SH-4, which
                // a module's first open calls to create its tables with their starting rows (RebarX R4 step 2e, #310; #1220).
                var tableCreation = new ExcelWorkbookTableCreation(
                    () => { Shell(); return _shellServices; }, logger, Thread.CurrentThread.ManagedThreadId);
                // One IWorkbookTableStore for every module, made and checked the same way: SH-4's write half and its change
                // signal, which a module's EditService writes the window's edits through (#1277 part 1, #1278).
                var tableStore = new ExcelTableStore(
                    () => { Shell(); return _shellServices; }, logger, Thread.CurrentThread.ManagedThreadId);
                // One IContentHasher for every module, the host's HashUtility behind the platform's interface: the fingerprint of
                // a module's input snapshot goes through it before a result sheet is stamped with it (RebarX's Calculate, #1095).
                // It holds no state and touches no Excel object, so any thread may use it.
                var hasher = new ShellHostServices.HashUtilityHasher();
                var productWindow = new WebProductWindow(tableStore, resultSheets, logger);
                _services = new ReadOnlyDictionary<Type, Func<object>>(new Dictionary<Type, Func<object>>
                {
                    { typeof(IResultSheets), () => resultSheets },
                    { typeof(IWorkbookTables), () => workbookTables },
                    { typeof(IWorkbookTableCreation), () => tableCreation },
                    { typeof(IWorkbookTableStore), () => tableStore },
                    // The one web window, which a product's button opens (#3210).
                    { typeof(IProductWindow), () => productWindow },
                    { typeof(IContentHasher), () => hasher },
                    { typeof(IResultWorkbook), CreateResultWorkbook },
                    // The windows' own, once there are windows: a module's work off Excel's thread goes through it (guard G13, #2583).
                    { typeof(IValidationScheduler), () => _shellServices?.Scheduler },
                });
            }

            var cts = new CancellationTokenSource();
            Version hostVersion = typeof(ModuleBridge).Assembly.GetName().Version;
            var adapter = new ModuleHostAdapter(
                descriptor.Id,
                descriptor.DisplayName,
                logger,
                Bootstrapper.UiContext,
                Thread.CurrentThread.ManagedThreadId,
                cts.Token,
                hostVersion,
                _services,
                Shell().ForModule(descriptor.Id, descriptor.DisplayName));

            var runtime = new ModuleRuntime(
                descriptor.Id,
                descriptor.AssemblyName,
                descriptor.EntryTypeName,
                _loader,
                adapter);

            adapter.AttachRuntime(runtime);
            runtime.StateChanged += (s, e) => PublishStatus(descriptor.Id, runtime);

            var created = new ModuleEntry(runtime, adapter, cts);
            _entries[descriptor.Id] = created;
            return created;
        }

        private static void PublishStatus(string moduleId, ModuleRuntime runtime)
        {
            IAddinState state = Resolve<IAddinState>();
            if (state == null) return;

            ModuleStatus current = ModuleStatuses.Of(state.Snapshot.Modules, moduleId);
            ModuleStatus updated =
                ModuleRuntimeMap.Status(runtime.State, runtime.Failure, runtime.RetryPending, current);

            state.SetModuleStatus(moduleId, updated);
        }

        private sealed class ModuleEntry
        {
            public ModuleEntry(ModuleRuntime runtime, ModuleHostAdapter adapter, CancellationTokenSource shutdownCts)
            {
                Runtime = runtime;
                Adapter = adapter;
                ShutdownCts = shutdownCts;
            }

            public ModuleRuntime Runtime { get; }
            public ModuleHostAdapter Adapter { get; }
            public CancellationTokenSource ShutdownCts { get; }
        }
    }
}
