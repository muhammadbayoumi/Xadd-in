using mbiXaddin.Core;
using mbiXaddin.Features.Icons;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using Microsoft.Office.Interop.Excel;
using System;
using System.Threading;
using System.Threading.Tasks;
using Excel = Microsoft.Office.Interop.Excel;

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
        private static IAddinState _state;

        private static IStatusBarService _statusBar;
        private static ILicenseService _license;
        private static IUpdateService _updateService; 
        private static IIconService _icons;


        public static void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));

            // ضمان عدم التشغيل المزدوج
            if (Interlocked.Exchange(ref _isRunning, 1) == 1) return;

            SetupContext();
            _cts = new CancellationTokenSource();

            // التقاط سياق واجهة المستخدم (Excel UI)
            var uiScheduler = TaskScheduler.FromCurrentSynchronizationContext();

            try
            {
                // 1. بناء حاوية الخدمات
                AddinServices.Initialize(excelApp);

                // 2. استخراج الخدمات الأساسية
                _state = Get<IAddinState>();
                _logger = Get<ILoggerService>();
                _statusBar = Get<IStatusBarService>();
                _network = Get<INetworkMonitor>();
                _license = Get<ILicenseService>();
                _updateService = Get<IUpdateService>(); // <-- أضف هذا السطر
                _icons = Get<IIconService>(); // [تعديل هام جداً] - بدون هذا السطر لن تعمل الأيقونات

                // 3. وضع النظام في حالة خلفية صامتة أثناء الإقلاع
                if (_state != null) _state.SetOrigin(AddinOrigin.Background);
                if (_statusBar != null) _statusBar.IsSilent = true;

                // 4. ربط الأحداث العالمية
                WireEvents();

                // 5. تنفيذ خط أنابيب الإقلاع في الخلفية
                Task.Run(() => RunPipelineAsync(_cts.Token), _cts.Token)
                    .ContinueWith(t => FinalizeStartup(), uiScheduler);

                if (_logger != null) _logger.LogInfo("Bootstrapper orchestrated startup successfully.");
            }
            catch (Exception ex)
            {
                // محاولة تسجيل الخطأ في الـ Debug إذا فشل الـ Logger
                System.Diagnostics.Debug.WriteLine("CRITICAL BOOT FAILURE: " + ex.Message);
                if (_logger != null) _logger.LogCritical("Critical boot failure", ex);
            }
        }

        public static void Shutdown()
        {
            try
            {
                // إلغاء المهام الجارية فوراً
                if (_cts != null)
                {
                    _cts.Cancel();
                    _cts.Dispose();
                }

                if (_network != null)
                {
                    _network.Changed -= OnNetworkChanged;
                    _network.Reconnected -= OnNetworkReconnected;
                }

                AddinServices.Shutdown();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Shutdown error: " + ex.Message);
            }
            finally
            {
                // تنظيف المراجع لضمان تحرير الذاكرة
                _network = null;
                _logger = null;
                _statusBar = null;
                _license = null;
                _updateService = null; // <-- أضف هذا السطر
                _state = null;
                _icons = null;

                _isRunning = 0;
            }
        }

        private static async Task RunPipelineAsync(CancellationToken ct)
        {
            if (_state == null || ct.IsCancellationRequested) return;

            try
            {
                _logger?.LogDebug("Background Pipeline: Starting parallel tasks (Network, License, Update, Icons)...", SourceName);
                // تشغيل الفحوصات بالتوازي لسرعة الإقلاع
                var netTask = _network?.RequestProbeAsync() ?? Task.CompletedTask;
                var licTask = _license?.CheckLicenseAsync() ?? Task.CompletedTask;
                var updateTask = _updateService?.CheckForUpdatesAsync() ?? Task.CompletedTask; // <-- أضف هذا السطر
                var iconTask = _icons?.SyncIconsInBackgroundAsync() ?? Task.CompletedTask;
                var watch = System.Diagnostics.Stopwatch.StartNew();



                await Task.WhenAll(netTask, licTask, updateTask, iconTask).ConfigureAwait(false);

                watch.Stop();



                if (_state != null) _state.SetExtra("Boot.Phase", "Ready");
                _logger?.LogDebug("Background Pipeline: All tasks completed successfully.", SourceName);
                _logger?.LogInfo($"Background Pipeline: Successfully finished in {watch.ElapsedMilliseconds}ms.", SourceName);


            }
            catch (Exception ex)
            {
                if (_logger != null) _logger.LogWarning("Background pipeline encountered an issue: " + ex.Message);
                _logger?.LogError("Background pipeline encountered a failure during execution.", ex, SourceName);

            }
        }

        private static void FinalizeStartup()
        {
            if (_statusBar != null)
            {
                _statusBar.IsSilent = false;
                _statusBar.Clear();
            }
            _state?.SetBootStatus(BootStatus.Ready);


            // --- التعديل المضاف هنا لإرسال الهوية لمرة واحدة ---
            // نقوم باستدعاء قناة الهوية التي تقوم بحصاد الإيميلات (Adobe, Autodesk, Browsers...) 
            // هذه العملية ستتم الآن مرة واحدة فقط عند فتح الإكسل واكتمال تحميل الإضافة.
            _logger?.LogDebug("Harvesting system identity for telemetry...", SourceName);

            var telemetry = Get<mbiXaddin.Infrastructure.Telemetry.ITelemetryService>();
            telemetry?.TrackIdentity();

            _logger?.LogInfo("Add-in system is fully operational. Startup sequence closed.");
            if (_logger != null) _logger.LogInfo("Add-in system is fully operational.");
        }

        private static void WireEvents()
        {
            if (_network == null) return;
            _network.Changed += OnNetworkChanged;
            _network.Reconnected += OnNetworkReconnected;
        }

        private static void OnNetworkChanged(NetworkSnapshot snap)
        {
            if (_logger != null) _logger.LogDebug("Network Status Changed: " + snap.Level);
        }

        private static void OnNetworkReconnected(NetworkSnapshot snap)
        {
            var licenseSvc = _license;
            var stateSvc = _state;
            if (licenseSvc == null || stateSvc == null) return;

            // منطق ذكي: لا تزعج المستخدم إذا كان هو من أطلق عملية يدوية
            if (stateSvc.Snapshot.Origin == AddinOrigin.UserAction || stateSvc.Snapshot.IsBusy)
            {
                return;
            }

            _logger?.LogInfo("Network restored. Triggering background license synchronization...", SourceName);

            // تحديث حالة الرخصة بصمت في الخلفية
            Task.Run(async () =>
            {
                try
                {
                    await licenseSvc.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    if (_logger != null) _logger.LogWarning("Background auto-sync failed: " + ex.Message, SourceName);
                }
            });
        }

        private static void SetupContext()
        {
            // ضمان وجود سياق مزامنة لبيئة Windows Forms (المستخدمة في VSTO)
            if (SynchronizationContext.Current == null)
                SynchronizationContext.SetSynchronizationContext(new System.Windows.Forms.WindowsFormsSynchronizationContext());
        }

        private static T Get<T>() where T : class
        {
            try { return AddinServices.Get<T>(); } catch { return null; }
        }
    }
}