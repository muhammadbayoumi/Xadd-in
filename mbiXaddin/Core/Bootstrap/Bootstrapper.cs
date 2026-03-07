using mbiXaddin.Core;
using mbiXaddin.Features.Icons;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using mbiXaddin.Infrastructure.Telemetry;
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
        private static int _isPipelineRunning = 0; // حارس Pipeline
        private static int _isReconnecting = 0;
        private static CancellationTokenSource _cts;

        private static INetworkMonitor _network;
        private static ILoggerService _logger;
        private static IAddinState _state;
        private static IStatusBarService _statusBar;
        private static ILicenseService _license;
        private static IUpdateService _updateService;
        private static IIconService _icons;

        /// <summary>
        /// نقطة الدخول الرئيسية عند تشغيل الإضافة.
        /// تم تصميمها لتكون خفيفة جداً لضمان سرعة إقلاع إكسيل.
        /// </summary>
        public static void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));

            // منع التشغيل المتكرر في نفس الجلسة
            if (Interlocked.Exchange(ref _isRunning, 1) == 1) return;

            try
            {
                _logger?.LogInfo("Starting Bootstrapper Initialization...", SourceName);

                // 1. إعداد سياق المزامنة للتعامل مع واجهة مستخدم ويندوز (WinForms)
                SetupContext();
                _cts = new CancellationTokenSource();

                // 2. بناء حاوية الخدمات (Dependency Injection Container)
                // ملحوظة: يجب أن تكون سريعة جداً ولا تحتوي على أي Task.Wait
                AddinServices.Initialize(excelApp);

                // 3. استخراج المراجع للخدمات الأساسية
                _state = Get<IAddinState>();
                _logger = Get<ILoggerService>();
                _statusBar = Get<IStatusBarService>();
                _network = Get<INetworkMonitor>();
                _license = Get<ILicenseService>();
                _updateService = Get<IUpdateService>();
                _icons = Get<IIconService>();

                // 4. ضبط الإعدادات الأولية للحالة وشريط الحالة
                if (_state != null) _state.SetOrigin(AddinOrigin.Background);
                if (_statusBar != null) _statusBar.IsSilent = true;

                // 5. ربط أحداث الشبكة العالمية
                WireEvents();

                // 6. تشغيل "خط أنابيب العمليات" في الخلفية تماماً
                // نستخدم Task.Run لضمان أن خيط إكسيل الرئيسي (UI Thread) حر تماماً
                var uiScheduler = TaskScheduler.FromCurrentSynchronizationContext();
                Task.Run(async () => await RunEnginePipelineAsync(_cts.Token), _cts.Token)
                    .ContinueWith(t => FinalizeStartup(), uiScheduler);

                _logger?.LogInfo("Bootstrapper sequence launched in background successfully.", SourceName);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("CRITICAL BOOT FAILURE: " + ex.Message);
                if (_logger != null) _logger.LogCritical("Critical boot failure during Initialize", ex, SourceName);
            }
        }

        /// <summary>
        /// المحرك الأساسي الذي يدير ترتيب تشغيل الخدمات بناءً على التبعيات.
        /// </summary>
        private static async Task RunEnginePipelineAsync(CancellationToken ct)
        {
            if (Interlocked.Exchange(ref _isPipelineRunning, 1) == 1) return;

            if (_state == null || ct.IsCancellationRequested)
            {
                _logger?.LogWarning("Pipeline initialization cancelled before starting.", SourceName);
                _isPipelineRunning = 0;
                return;
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            _logger?.LogDebug("Background Pipeline: Initiating Stage-Based sequence...", SourceName);

            try
            {
                // المرحلة 1: فحص الشبكة (Connectivity Probe)
                // هذه المرحلة هي بوابة العبور لبقية الخدمات
                if (_network != null)
                {
                    _logger?.LogDebug("Pipeline Stage 1: Probing Network...", SourceName);
                    await _network.RequestProbeAsync().ConfigureAwait(false);
                }

                // المرحلة 2: تحميل الـ manifest المحلي أولاً (دائماً)
                // يجب أن يكون جاهزاً قبل أي استدعاء للـ Ribbon

                if (_icons != null)
                {
                    _logger?.LogDebug("Pipeline Stage 2: Pre-loading local icon manifest...", SourceName);
                    await _icons.InitializeAsync().ConfigureAwait(false);
                }

                if (ct.IsCancellationRequested) return;

                // المرحلة 3: العمليات التي تعتمد على وجود إنترنت
                if (_state.Snapshot.IsOnline)
                {
                    _logger?.LogInfo("System is Online. Starting Cloud-dependent services...", SourceName);

                    // أ. فحص الرخصة (الأولوية القصوى)
                    if (_license != null)
                    {
                        _logger?.LogDebug("Pipeline Stage 3a: Validating License...", SourceName);
                        await _license.CheckLicenseAsync().ConfigureAwait(false);
                    }

                    // ب. فحص التحديثات ومزامنة الأيقونات (يعملان بالتوازي لتوفير الوقت)
                    // لا يتم البدء فيهما إلا لو كان المستخدم يملك رخصة أو انتهت مرحلة فحصها
                    _logger?.LogDebug("Pipeline Stage 3b: Starting Updates & Icons Sync...", SourceName);

                    var updateTask = _updateService != null
                        ? _updateService.CheckForUpdatesAsync()
                        : Task.CompletedTask;

                    var iconSyncTask = _icons != null
                        ? _icons.SyncIconsInBackgroundAsync()
                        : Task.CompletedTask;

                    await Task.WhenAll(updateTask, iconSyncTask).ConfigureAwait(false);
                }


                else
                {
                    _logger?.LogWarning("System is Offline. Skipping Cloud-dependent services. Using local cache.", SourceName);

                }

                watch.Stop();
                _logger?.LogInfo($"Background Pipeline: Fully executed in {watch.ElapsedMilliseconds}ms.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Background pipeline encountered a failure.", ex, SourceName);
            }

            finally
            {
                _isPipelineRunning = 0; // أضف هذا السطر
            }
        }

        /// <summary>
        /// إنهاء عملية الإقلاع وتنشيط واجهة المستخدم.
        /// </summary>
        private static void FinalizeStartup()
        {
            try
            {
                // 1. تفعيل شريط الحالة وإزالة رسائل التحميل
                if (_statusBar != null)
                {
                    _statusBar.IsSilent = false;
                    _statusBar.Clear();
                }

                // 2. إعلام النظام بأن الإضافة جاهزة تماماً للاستخدام
                if (_state != null)
                {
                    _state.SetBootStatus(BootStatus.Ready);
                    _state.SetExtra("Boot.Phase", "Ready");
                }

                // 3. حصاد الهوية لإرسال التليمتري (مرة واحدة عند الإقلاع)
                _logger?.LogDebug("Performing system identity harvest...", SourceName);
                var telemetry = Get<ITelemetryService>();
                if (telemetry != null)
                {
                    telemetry.TrackIdentity();
                    telemetry.TrackEvent("Addin_Startup_Complete", "System", "Success");
                }

                _logger?.LogInfo("Add-in system is now fully operational and idle.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Error during startup finalization", ex, SourceName);
            }
        }

        /// <summary>
        /// تنظيف الموارد عند إغلاق الإضافة أو إكسيل.
        /// </summary>
        public static void Shutdown()
        {
            try
            {
                _logger?.LogInfo("Initiating Bootstrapper shutdown sequence...", SourceName);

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
                _network = null;
                _logger = null;
                _statusBar = null;
                _license = null;
                _updateService = null;
                _state = null;
                _icons = null;
                _isRunning = 0;
            }
        }

        private static void WireEvents()
        {
            if (_network == null) return;
            _network.Changed += OnNetworkChanged;
            _network.Reconnected += OnNetworkReconnected;
        }

        private static void OnNetworkChanged(NetworkSnapshot snap)
        {
            _logger?.LogDebug($"Network event detected: {snap.Level}", SourceName);
        }

        private static void OnNetworkReconnected(NetworkSnapshot snap)
        {
            if (_state == null || _license == null) return;

            // منع تشغيل license sync أكثر من مرة عند Reconnect
            if (Interlocked.Exchange(ref _isReconnecting, 1) == 1) return;

            if (_state.Snapshot.Origin == AddinOrigin.Background && !_state.Snapshot.IsBusy)
            {
                _logger?.LogInfo("Network reconnected. Syncing license in background...", SourceName);
                Task.Run(async () => {
                    try
                    {
                        await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError("Background license sync failed after reconnect.", ex, SourceName);
                    }
                    {
                        // إعادة الـ flag بعد انتهاء العملية للسماح بـ reconnect مستقبلي
                        Interlocked.Exchange(ref _isReconnecting, 0);
                    }
                });
            }
            else
            {
                Interlocked.Exchange(ref _isReconnecting, 0);
            }
        }
        private static void SetupContext()
        {
            if (SynchronizationContext.Current == null)
            {
                SynchronizationContext.SetSynchronizationContext(new System.Windows.Forms.WindowsFormsSynchronizationContext());
            }
        }

        private static T Get<T>() where T : class
        {
            try
            {
                return AddinServices.Get<T>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Service Discovery Error [{typeof(T).Name}]: {ex.Message}");
                return null;
            }
        }
    }
}