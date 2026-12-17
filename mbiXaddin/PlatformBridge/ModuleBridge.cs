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
using mbi.platform.window;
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
        // What TryGetService answers, by type: IResultSheets from #638 (#303; #354 issuecomment-7699413750).
        private static IReadOnlyDictionary<Type, Func<object>> _services;
        // The shell's services, made with the shell (Shell()).
        private static ShellHostServices _shellServices;
        // The one shell host (design 3.5.1), made on first use (rule L5); shut down first at Excel's exit (3.2.6).
        private static ShellHost _shell;
        // The shell's anchor source, made and forgotten with it: the press reads its workbook through it (H1 task 8), so
        // the press and the window share the one held-workbook table (#557).
        private static ExcelAnchorSource _anchors;

        // The window's minimum in logical pixels: mbi.window.core's WindowSizes.MinimumWidth and MinimumHeight, which
        // the add-in does not reference.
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
            var services = new ShellHostServices(logger, () => Globals.ThisAddIn.Application);
            _shellServices = services;
            _anchors = services.ExcelAnchors;
            SynchronizationContext uiContext = Bootstrapper.UiContext;
            var ui = new ModuleHostAdapter.UiDispatcherAdapter(
                uiContext, Thread.CurrentThread.ManagedThreadId, logger, ShellHost.LogSource);
            // W-S6 part 1's parts over the content: the drawn frame, A and E (#306).
            _shell = new ShellHost(
                services, NativeShellWindowApi.Instance, NativeDpiApi.Instance, ui, ShellMinimumWidth, ShellMinimumHeight,
                createView: window => new WindowView(window, WindowThemeFor(), NativeWindowFrameApi.Instance));
            return _shell;
        }

        /// <summary>
        /// The window's colours when it opens, in Excel's light or dark (Oxygen decision 0027; the owner's answer,
        /// #306 -7806971430): <see cref="WindowTheme.ForStart"/> holds the rule and its sources. A change of Office's
        /// theme while the window is open, and the user's own choice in Settings › Appearance, are #717.
        /// </summary>
        private static WindowTheme WindowThemeFor()
        {
            return WindowTheme.ForStart(System.Windows.Forms.SystemInformation.HighContrast, OfficeUiTheme(), AppsUseLightTheme());
        }

        // Office's UI Theme DWORD, read only: an administrator's policy key first, then the user's own key.
        // Null when neither holds one or the key cannot be read.
        private static int? OfficeUiTheme()
        {
            foreach (string path in new[]
            {
                @"Software\Policies\Microsoft\Office\16.0\Common",
                @"Software\Microsoft\Office\16.0\Common",
            })
            {
                try
                {
                    using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(path, false))
                    {
                        if (key?.GetValue("UI Theme") is int value) return value;
                    }
                }
                catch (System.Security.SecurityException)
                {
                }
            }

            return null;
        }

        // HKCU\...\Themes\Personalize AppsUseLightTheme, read only: 0 is dark; missing or unreadable is light, Windows' default.
        private static bool AppsUseLightTheme()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    return !(key?.GetValue("AppsUseLightTheme") is int value) || value != 0;
                }
            }
            catch (System.Security.SecurityException)
            {
                return true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ShutdownAll(string reasonCode)
        {
            ILoggerService logger = Resolve<ILoggerService>();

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
                _services = new ReadOnlyDictionary<Type, Func<object>>(new Dictionary<Type, Func<object>>
                {
                    { typeof(IResultSheets), () => resultSheets },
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
