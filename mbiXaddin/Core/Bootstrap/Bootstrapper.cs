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
            if (_state == null) return;

            // تشغيل الخدمات بالتوازي (Parallel Start)
            // الشبكة ستبدأ الفحص، والرخصة ستبدأ وتنتظر نتيجة الشبكة
            var netTask = _network.RequestProbeAsync();
            var licTask = _license.CheckLicenseAsync();

            await Task.WhenAll(netTask, licTask).ConfigureAwait(false);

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
            // 1. التحقق من وجود الخدمات الأساسية
            var licenseSvc = _license;
            var stateSvc = _state;
            if (licenseSvc == null || stateSvc == null) return;

            // 2. فحص "سياق الحالة" (State Awareness)
            // إذا كان المستخدم يقوم حالياً بعملية يدوية (ضغط على الزر)، ننسحب تماماً
            // لأن كود الـ ExecuteAsync في الكوماند سيتكفل بالمهمة ولن نحتاج لمزامنة مزدوجة.
            if (stateSvc.Snapshot.Origin == AddinOrigin.UserAction)
            {
                _logger?.LogDebug("Network restored but user action is in progress. Skipping auto-sync.", SourceName);
                return;
            }

            // 3. منع الازدواجية إذا كان النظام "مشغولاً" بالفعل بمزامنة أخرى
            if (stateSvc.Snapshot.IsBusy) return;

            _logger?.LogInfo("Network restored. Triggering background license synchronization...", SourceName);

            // 4. تشغيل المزامنة في الخلفية (Silent Background Task)
            Task.Run(async () =>
            {
                try
                {
                    // نستخدم forceRefresh: true لأن الشبكة كانت مقطوعة ونريد التأكد من حالة السيرفر الآن
                    // العملية هنا ستكون صامتة لأننا لم نغير الـ Origin إلى UserAction
                    await licenseSvc.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"Background auto-sync failed: {ex.Message}", SourceName);
                }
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