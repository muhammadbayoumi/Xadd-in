// ModuleBridge.cs: lazy host-to-platform bridge (design 2.4.2 rules L5/L6, 2.4.3, 2.6.2).
// No static field initializers: state is created on the first press so start-up never touches mbi.platform.
// Public signatures name host and BCL types only; only ModuleSession.cs calls them (guard G1c).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.modules;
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
        private const string SourceName = "ModuleBridge";
        private const long ShutdownWarningMs = 1000;

        // No field initializers (rule L5): created lazily on first activation.
        private static Dictionary<string, ModuleEntry> _entries;
        private static IModuleLoader _loader;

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

            // Piece M1 carries no workbook (EntryContext.Workbook stays null; the shell comes in SH-1).
            var context = new EntryContext(commandId, null, ownerWindow);
            return await entry.Runtime.RunEntryAsync(context).ConfigureAwait(true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ShutdownAll(string reasonCode)
        {
            if (_entries == null || _entries.Count == 0) return;

            ILoggerService logger = Resolve<ILoggerService>();
            string reason = string.IsNullOrEmpty(reasonCode) ? "excel-shutdown" : reasonCode;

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
                entry.Runtime.Stop(reason);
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

            var cts = new CancellationTokenSource();
            Version hostVersion = typeof(ModuleBridge).Assembly.GetName().Version;
            var adapter = new ModuleHostAdapter(
                descriptor.Id,
                descriptor.DisplayName,
                logger,
                SynchronizationContext.Current,
                Thread.CurrentThread.ManagedThreadId,
                cts.Token,
                hostVersion);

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
            var updated = new ModuleStatus(
                ModuleRuntimeMap.ToHostStatus(runtime.State),
                ModuleRuntimeMap.StatusFailureCode(runtime.Failure),
                runtime.RetryPending,
                current.Switch,
                current.SwitchReason);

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
