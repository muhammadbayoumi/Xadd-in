/* ========================================================================================================
 * FILE: Bootstrapper.cs (Core.Bootstrap)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY: 
 *   - Startup Orchestrator: العقل المسؤول عن ترتيب إقلاع كافة الخدمات.
 *   - Fixed NullReferenceException in async event handlers (Awaiting null bug).
 * ======================================================================================================== */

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

        private static int _isStarted = 0;
        private static CancellationTokenSource _startupCts;

        private static INetworkMonitor _network;
        private static ILoggerService _logger;
        private static IStatusBarService _statusBar;
        private static ILicenseService _license;
        private static IAddinState _state;

        public static void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));
            if (Interlocked.Exchange(ref _isStarted, 1) == 1) return;

            EnsureUiContext();
            _startupCts = new CancellationTokenSource();
            var uiScheduler = TaskScheduler.FromCurrentSynchronizationContext();

            try
            {
                // 1. بناء حاوية الخدمات
                AddinServices.Initialize(excelApp);

                // 2. استخراج الخدمات (Assignment)
                _state = SafeGet<IAddinState>();
                _logger = SafeGet<ILoggerService>();
                _statusBar = SafeGet<IStatusBarService>();
                _network = SafeGet<INetworkMonitor>();
                _license = SafeGet<ILicenseService>();

                // 3. ضبط الحالة الأولية
                _state?.SetOrigin(AddinOrigin.Background);
                if (_statusBar != null) _statusBar.IsSilent = true;

                // 4. ربط أحداث الشبكة (بعد التأكد من استخراج المراجع)
                WireNetworkEvents();

                // 5. إطلاق خطة الإقلاع
                Task.Run(() => RunStartupPipelineAsync(_startupCts.Token))
                    .ContinueWith(t => FinalizeStartup(t), uiScheduler);

                _logger?.LogInfo("Bootstrapper initialized successfully.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogCritical("Bootstrapper initialization failed!", ex, SourceName);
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

                if (_startupCts != null) { _startupCts.Cancel(); _startupCts.Dispose(); }
                AddinServices.Shutdown();
            }
            catch { }
            finally { _isStarted = 0; }
        }

        private static async Task RunStartupPipelineAsync(CancellationToken ct)
        {
            if (_state == null) return;

            _state.SetExtra("Boot.Phase", "Probing Network");
            _network?.RequestProbe(ConnectivityLevel.HttpOk);

            await Task.Delay(200, ct).ConfigureAwait(false);

            // استخدام Snapshot للتحقق الآمن
            var snap = _state.Snapshot;
            if (snap.Connectivity.Status == ConnectivityStatus.Online)
            {
                _state.SetExtra("Boot.Phase", "Verifying License");
                if (_license != null)
                {
                    await _license.CheckLicenseAsync(forceRefresh: false).ConfigureAwait(false);
                }
            }

            _state.SetExtra("Boot.Phase", "Ready");
        }

        private static void FinalizeStartup(Task backgroundTask)
        {
            if (_statusBar != null)
            {
                _statusBar.IsSilent = false;
                _statusBar.Clear();
            }
            _logger?.LogInfo("Add-in system is ready.", SourceName);
        }

        private static void WireNetworkEvents()
        {
            if (_network == null) return;
            _network.Changed += OnNetworkChanged;
            _network.Reconnected += OnNetworkReconnected;
        }

        private static void OnNetworkChanged(NetworkSnapshot snap)
        {
            _logger?.LogDebug($"Network Level: {snap.Level}", SourceName);
        }

        private static void OnNetworkReconnected(NetworkSnapshot snap)
        {
            _logger?.LogInfo("Network restored. Syncing license...", SourceName);

            // حل مشكلة الـ NullReferenceException نهائياً
            // نقوم بالتقاط المرجع محلياً قبل تشغيل الـ Task
            var licenseSvc = _license;
            if (licenseSvc == null) return;

            Task.Run(async () => {
                try
                {
                    // فحص صريح للمرجع داخل الـ Task لضمان عدم حدوث await null
                    if (licenseSvc != null)
                    {
                        await licenseSvc.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning("Background license refresh after reconnect failed: " + ex.Message, SourceName);
                }
            });
        }

        private static void EnsureUiContext()
        {
            if (SynchronizationContext.Current == null)
                SynchronizationContext.SetSynchronizationContext(new System.Windows.Forms.WindowsFormsSynchronizationContext());
        }

        private static T SafeGet<T>() where T : class
        {
            try { return AddinServices.Get<T>(); } catch { return null; }
        }
    }
}