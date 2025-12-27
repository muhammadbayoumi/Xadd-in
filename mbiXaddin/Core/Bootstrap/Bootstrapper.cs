using System;
using System.Threading;
using System.Threading.Tasks;
using Excel = Microsoft.Office.Interop.Excel;

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Core.Bootstrap
{
    public interface IBootstrapper
    {
        void Initialize(Excel.Application excelApp);
        void Shutdown();
    }

    public static class Bootstrapper
    {
        private const string SourceName = "Bootstrapper";

        private static int _isRunning = 0;
        private static CancellationTokenSource _cts;

        private static INetworkMonitor _network;
        private static ILoggerService _logger;
        private static IStatusBarService _statusBar;
        private static ILicenseService _license;
        private static IAddinState _state;

        public static void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));
            if (Interlocked.Exchange(ref _isRunning, 1) == 1) return;

            SetupContext();
            _cts = new CancellationTokenSource();
            var uiScheduler = TaskScheduler.FromCurrentSynchronizationContext();

            try
            {
                // 1. Build DI Container
                AddinServices.Initialize(excelApp);

                // 2. Extract Core Services
                _state = Get<IAddinState>();
                _logger = Get<ILoggerService>();
                _statusBar = Get<IStatusBarService>();
                _network = Get<INetworkMonitor>();
                _license = Get<ILicenseService>();

                // 3. Initial Silent State
                _state?.SetOrigin(AddinOrigin.Background);
                if (_statusBar != null) _statusBar.IsSilent = true;

                // 4. Wire Global Events
                WireEvents();

                // 5. Execute Background Pipeline
                Task.Run(() => RunPipelineAsync(_cts.Token))
                    .ContinueWith(t => FinalizeStartup(), uiScheduler);

                _logger?.LogInfo("Bootstrapper orchestrated startup successfully.");
            }
            catch (Exception ex)
            {
                _logger?.LogCritical("Critical boot failure", ex);
            }
        }

        public static void Shutdown()
        {
            try
            {
                if (_network != null)
                {
                    _network.Changed -= OnNetworkChanged;
                    _network.Reconnected -= OnNetworkReconnected;
                }

                _cts?.Cancel();
                _cts?.Dispose();
                AddinServices.Shutdown();
            }
            catch { }
            finally { _isRunning = 0; }
        }

        private static async Task RunPipelineAsync(CancellationToken ct)
        {
            if (_state == null || ct.IsCancellationRequested) return;

            // Phase 1: Network Discovery
            _state.SetExtra("Boot.Phase", "Networking");
            if (_network != null) await _network.RequestProbeAsync().ConfigureAwait(false);

            // Phase 2: License Verification (Only if online)
            if (_state.Snapshot.IsOnline)
            {
                _state.SetExtra("Boot.Phase", "Licensing");
                if (_license != null) await _license.CheckLicenseAsync().ConfigureAwait(false);
            }

            _state.SetExtra("Boot.Phase", "Ready");
        }

        private static void FinalizeStartup()
        {
            if (_statusBar != null)
            {
                _statusBar.IsSilent = false;
                _statusBar.Clear();
            }
            _logger?.LogInfo("Add-in system is fully operational.");
        }

        private static void WireEvents()
        {
            if (_network == null) return;
            _network.Changed += OnNetworkChanged;
            _network.Reconnected += OnNetworkReconnected;
        }

        private static void OnNetworkChanged(NetworkSnapshot snap) =>
            _logger?.LogDebug($"Network Status: {snap.Level}");

        private static void OnNetworkReconnected(NetworkSnapshot snap)
        {
            _logger?.LogInfo("Network restored, re-syncing license...");

            var licenseSvc = _license;
            if (licenseSvc == null) return;

            // Trigger silent background refresh on reconnection
            Task.Run(async () => {
                try { await licenseSvc.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false); }
                catch { }
            });
        }

        private static void SetupContext()
        {
            if (SynchronizationContext.Current == null)
                SynchronizationContext.SetSynchronizationContext(new System.Windows.Forms.WindowsFormsSynchronizationContext());
        }

        private static T Get<T>() where T : class
        {
            try { return AddinServices.Get<T>(); } catch { return null; }
        }
    }
}