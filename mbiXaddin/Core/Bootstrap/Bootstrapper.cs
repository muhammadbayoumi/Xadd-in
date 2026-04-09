using mbiXaddin.Core;
using mbiXaddin.Features.Icons;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using mbiXaddin.UI.Commands;
using mbiXaddin.UI.TaskPane;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Core.Bootstrap
{

    public static class Bootstrapper
    {
        private const string SourceName = "Bootstrapper";

        // ─── حدود زمنية صارمة لكل مرحلة (بالمللي ثانية) ───
        private const int NetworkProbeTimeoutMs = 10_000;
        private const int IconManifestTimeoutMs = 10_000;
        private const int LicenseCheckTimeoutMs = 30_000;
        private const int CloudSyncTimeoutMs = 50_000;
        private const int ReconnectDebounceMs = 3_000;
        private const int ReconnectSyncTimeoutMs = 15_000;


        // ─── حراس التشغيل (Atomic Guards) ───
        private static int _isRunning = 0;
        private static int _isPipelineRunning = 0;
        private static int _isReconnecting = 0;
        private static CancellationTokenSource _cts;

        // ─── سياق واجهة المستخدم ───
        private static SynchronizationContext _capturedContext;

        // ─── مراجع الخدمات ───
        private static INetworkMonitor _network;
        private static ILoggerService _logger;
        private static IAddinState _state;
        private static IStatusBarService _statusBar;
        private static ILicenseService _license;
        private static IUpdateService _updateService;
        private static IIconService _icons;

        /// <summary>
        /// نقطة الدخول الرئيسية عند تشغيل الإضافة.
        /// مصممة لتكون خفيفة جداً لضمان سرعة إقلاع إكسل.
        /// </summary>
        public static void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));

            // منع التشغيل المتكرر في نفس الجلسة
            if (Interlocked.Exchange(ref _isRunning, 1) == 1) return;

            try
            {
                // 1. حفظ سياق إكسل الأصلي (بدون إنشاء واحد جديد قد يتعارض معه)
                CaptureContext();
                _cts = new CancellationTokenSource();

                // 2. بناء حاوية الخدمات (سريعة — لا I/O ولا Task.Wait)
                AddinServices.Initialize(excelApp);

                // 3. استخراج المراجع للخدمات الأساسية
                _state = Get<IAddinState>();
                _logger = Get<ILoggerService>();
                _statusBar = Get<IStatusBarService>();
                _network = Get<INetworkMonitor>();
                _license = Get<ILicenseService>();
                _updateService = Get<IUpdateService>();
                _icons = Get<IIconService>();

                _logger?.LogInfo("Starting Bootstrapper Initialization...", SourceName);

                // 4. ضبط الإعدادات الأولية
                if (_state != null) _state.SetOrigin(AddinOrigin.Background);
                if (_statusBar != null) _statusBar.IsSilent = true;

                // 5. ربط أحداث الشبكة
                WireEvents();

                // 6. تشغيل Pipeline في الخلفية — UI Thread حر تماماً
                var token = _cts.Token;
                var uiScheduler = _capturedContext != null
                    ? TaskScheduler.FromCurrentSynchronizationContext()
                    : TaskScheduler.Default;

                Task.Run(async () => await RunEnginePipelineAsync(token), token)
                    .ContinueWith(_ => FinalizeStartup(), uiScheduler);

                _logger?.LogInfo("Bootstrapper sequence launched in background successfully.", SourceName);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("CRITICAL BOOT FAILURE: " + ex.Message);
                _logger?.LogCritical("Critical boot failure during Initialize", ex, SourceName);
            }
        }

        /// <summary>
        /// المحرك الأساسي — يدير ترتيب تشغيل الخدمات بناءً على التبعيات.
        /// كل مرحلة لها حد زمني صارم لضمان عدم تجمد الإقلاع.
        /// </summary>
        private static async Task RunEnginePipelineAsync(CancellationToken ct)
        {
            if (Interlocked.Exchange(ref _isPipelineRunning, 1) == 1) return;

            if (_state == null || ct.IsCancellationRequested)
            {
                _logger?.LogWarning("Pipeline cancelled before starting.", SourceName);
                _isPipelineRunning = 0;
                return;
            }

            var watch = Stopwatch.StartNew();
            _logger?.LogDebug("Background Pipeline: Initiating...", SourceName);

            try
            {

                // ── Stage 1: Network Probe ──
                if (_network != null)
                {
                    _logger?.LogDebug($"Stage 1: Probing Network ({NetworkProbeTimeoutMs}ms timeout)...", SourceName);
                    var probeTask = _network.RequestProbeAsync();
                    if (await Task.WhenAny(probeTask, Task.Delay(NetworkProbeTimeoutMs, ct)).ConfigureAwait(false) != probeTask)
                    {
                        _logger?.LogWarning("Network probe timed out. Proceeding with current connectivity state.", SourceName);
                    }
                }

                if (ct.IsCancellationRequested) return;

                // ── Stage 2: Local Icon Manifest ──
                if (_icons != null)
                {
                    _logger?.LogDebug($"Stage 2: Loading local icon manifest ({IconManifestTimeoutMs}ms timeout)...", SourceName);
                    var iconInitTask = _icons.InitializeAsync();
                    if (await Task.WhenAny(iconInitTask, Task.Delay(IconManifestTimeoutMs, ct)).ConfigureAwait(false) != iconInitTask)
                    {
                        _logger?.LogWarning("Icon manifest load timed out. Ribbon will use fallback icons.", SourceName);
                    }
                }

                if (ct.IsCancellationRequested) return;

                // ── Stage 3+4: Cloud Services (require network) ──
                if (_state.Snapshot.IsOnline)
                {
                    _logger?.LogInfo("System is Online. Starting cloud services...", SourceName);

                    // ── 3a: License Check (highest priority) ──
                    if (_license != null)
                    {
                        _logger?.LogDebug($"Stage 3a: Validating License ({LicenseCheckTimeoutMs}ms timeout)...", SourceName);
                        var licenseTask = _license.CheckLicenseAsync();
                        if (await Task.WhenAny(licenseTask, Task.Delay(LicenseCheckTimeoutMs, ct)).ConfigureAwait(false) != licenseTask)
                        {
                            _logger?.LogWarning("License check timed out. Continuing with cached state.", SourceName);
                        }
                    }

                    if (ct.IsCancellationRequested) return;

                    // ══════════════════════════════════════════════════════
                    // ── 3b: Updates + Icons (parallel) ── [معدّل]
                    // ══════════════════════════════════════════════════════
                    _logger?.LogDebug($"Stage 3b: Updates & Icons sync ({CloudSyncTimeoutMs}ms timeout)...", SourceName);

                    UpdateCheckResult updateCheckResult = null;     // ─── تخزين النتيجة ───

                    var updateTask = _updateService != null
                        ? _updateService.CheckForUpdatesAsync().ContinueWith(t =>
                        {
                            if (!t.IsFaulted && t.Result != null)
                                updateCheckResult = t.Result;
                        })
                        : Task.CompletedTask;

                    var iconSyncTask = _icons != null
                        ? _icons.SyncIconsInBackgroundAsync()
                        : Task.CompletedTask;

                    var allCloudTasks = Task.WhenAll(updateTask, iconSyncTask);
                    if (await Task.WhenAny(allCloudTasks, Task.Delay(CloudSyncTimeoutMs, ct)).ConfigureAwait(false) != allCloudTasks)
                    {
                        _logger?.LogWarning("Cloud sync timed out. Background tasks may still be running.", SourceName);
                    }


                    /*
                     * ==============================================================================================
                     * ARCHITECTURAL & ETHICAL NOTE: ZERO-INTERRUPTION UPDATES (SILENT PATCHING)
                     * ==============================================================================================
                     * This block implements a "Zero-Interruption" background update routing mechanism, adopting 
                     * modern UX standards seen in industry leaders like Google Chrome and VS Code. 
                     * * Ethically and architecturally, interrupting a user's workflow with modal dialogs for 
                     * minor bug fixes or non-critical patches causes "UI fatigue" and reduces productivity. 
                     * Since the user has already granted trust by manually installing the add-in initially, 
                     * we seamlessly deploy stability improvements in the background. Critical or breaking 
                     * updates (IsRequired = true) will bypass this and still demand explicit user interaction.
                     * ==============================================================================================
                     */

                    // ══════════════════════════════════════════════════════
                    // ─── توجيه التحديث حسب النوع ───
                    // ══════════════════════════════════════════════════════
                    if (updateCheckResult != null && updateCheckResult.IsUpdateAvailable && !ct.IsCancellationRequested)
                    {
                        if (updateCheckResult.IsRequired)
                        {
                            // ── حالة إجبارية: التنبيه يظهر في FinalizeStartup ──
                            _logger?.LogInfo("Required update detected. Ribbon will be locked.", SourceName);
                        }
                        else if (updateCheckResult.IsSilentPatch)
                        {
                            // ── حالة ذكية: تنبيه لطيف مع عدّاد Later ──
                            _logger?.LogInfo("Silent Patch detected. Will prompt user gently.", SourceName);
                            _state?.SetSilentPatchReady(true);
                        }
                        else
                        {
                            // ── حالة عادية: الزر يتغير فقط ──
                            _logger?.LogInfo("Normal update available. Ribbon button updated.", SourceName);
                        }
                    }

                    // ─── Stage 4: Data synchronization ───
                    // STRATEGY: Load local data FIRST (instant) so UI is usable immediately,
                    // then sync from network in the same pipeline to get updates.
                    if (!ct.IsCancellationRequested)
                    {
                        var metaOrch = Get<MetadataOrchestrator>();

                        // 4a: Instant local load — Registry becomes usable in <1 second
                        if (metaOrch != null)
                        {
                            _logger?.LogInfo("Stage 4a: Loading local metadata (instant)...", SourceName);
                            bool hasLocal = await metaOrch.LoadFromSqliteAsync().ConfigureAwait(false);

                            if (hasLocal)
                                _logger?.LogInfo("Stage 4a: Registry ready from local cache.", SourceName);
                            else
                                _logger?.LogInfo("Stage 4a: No local data. First run — will fetch from network.", SourceName);
                        }

                        // 4b: Network sync — updates metadata + ingests new data
                        if (!ct.IsCancellationRequested)
                        {
                            _logger?.LogInfo("Stage 4b: Starting network sync...", SourceName);
                            var syncManager = Get<SyncManager>();
                            if (syncManager != null)
                            {
                                await syncManager.RunAsync(forceMetaRefresh: false, isUserAction: false, ct: ct).ConfigureAwait(false);
                            }
                        }
                    }
                }
                else
                {
                    _logger?.LogWarning("System is Offline. Using local cache only.", SourceName);
                }

                watch.Stop();
                _logger?.LogInfo($"Background Pipeline: Completed in {watch.ElapsedMilliseconds}ms.", SourceName);
            }
            catch (OperationCanceledException)
            {
                _logger?.LogInfo("Pipeline cancelled by shutdown request.", SourceName);
                ResetStuckStates();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Background pipeline encountered a failure.", ex, SourceName);
                ResetStuckStates();
            }
            finally
            {
                _isPipelineRunning = 0;
            }
        }

        /// <summary>
        /// إعادة الحالات العالقة إلى Idle (مستخرجة لتجنب التكرار)
        /// </summary>
        private static void ResetStuckStates()
        {
            if (_state?.Snapshot.LicenseCheck.Status == LicenseSyncStatus.Running)
                _state.SetLicense(LicenseSyncStatus.Idle);
            if (_state?.Snapshot.DataSync.Status == DataSyncStatus.Running)
                _state.SetDataSync(DataSyncStatus.Idle);
            if (_state?.Snapshot.UpdateState == UpdateStatus.Checking)
                _state.SetUpdateStatus(UpdateStatus.Idle);
            if (_state?.Snapshot.IconState == IconSyncStatus.Checking)
                _state.SetIconSyncStatus(IconSyncStatus.Idle);
        }

        /// <summary>
        /// إنهاء عملية الإقلاع وتنشيط واجهة المستخدم.
        /// </summary>
        private static void FinalizeStartup()
        {
            try
            {
                // 1. تفعيل شريط الحالة
                if (_statusBar != null)
                {
                    _statusBar.IsSilent = false;
                    _statusBar.Clear();
                }

                // 2. إعلام النظام بالجاهزية
                if (_state != null)
                {
                    _state.SetBootStatus(BootStatus.Ready);
                    _state.SetExtra("Boot.Phase", "Ready");
                }

                // 3. إرسال التليمتري
                var telemetry = Get<ITelemetryService>();
                if (telemetry != null)
                {
                    telemetry.TrackIdentity();
                    telemetry.TrackEvent("Addin_Startup_Complete", "System", "Success");
                }

                // 4. تنبيهات التحديث
                var snap = _state?.Snapshot;
                if (snap != null && snap.UpdateState == UpdateStatus.UpdateAvailable)
                {
                    //if (snap.IsUpdateRequired)
                    //{
                    //    // ── إجباري: رسالة فورية ──
                    //    DialogHelper.ShowMessage(
                    //        $"A critical update (v{snap.NewVersion}) is required.\n\n" +
                    //        $"{snap.UpdateNotes ?? "Security and stability improvements."}\n\n" +
                    //        "All features are disabled until you install the update.\n" +
                    //        "Click the 'Install Update' button in the ribbon.",
                    //        "⚠ Update Required",
                    //        System.Windows.Forms.MessageBoxIcon.Warning,
                    //        System.Windows.Forms.MessageBoxButtons.OK);
                    //}
                    if (snap.IsUpdateRequired)
                    {
                        _logger?.LogInfo("Required update detected. Opening informational View in TaskPane.", SourceName);

                        var taskPaneManager = Get<ITaskPaneManager>();

                        if (taskPaneManager != null)
                        {
                            var updateInfo = new UpdateCheckResult
                            {
                                NewVersion = snap.NewVersion,
                                DownloadUrl = snap.DownloadUrl,
                                Sha256 = snap.UpdateSha256,
                                ReleaseNotes = snap.UpdateNotes
                            };

                            // عرض الواجهة البسيطة العصرية
                            taskPaneManager.Show("update_required_view", () => new mbiXaddin.UI.TaskPane.Views.SimpleUpdateView(
                                updateInfo,
                                _logger
                            ), width: 350);
                        }
                    }
                    else if (snap.IsSilentPatchReady)
                    {
                        // ── ذكي: تنبيه لطيف مرة في اليوم ──
                        string ver = snap.NewVersion;

                        if (!SilentUpdateTracker.WasPromptedToday(ver))
                        {
                            bool exhausted = SilentUpdateTracker.IsLaterExhausted(ver);
                            int laterCount = SilentUpdateTracker.GetLaterCount(ver);

                            if (exhausted)
                            {
                                // بعد 3 مرات Later — يصبح إجباري
                                _state.SetUpdateResult(
                                    snap.NewVersion, snap.DownloadUrl, snap.UpdateNotes,
                                    isRequired: true, snap.UpdateSha256);

                                DialogHelper.ShowMessage(
                                    $"Update v{ver} has been postponed {laterCount} times.\n\n" +
                                    "This update is now required to continue using the add-in.\n" +
                                    "Click 'Install Update' in the ribbon.",
                                    "⚠ Update Required",
                                    System.Windows.Forms.MessageBoxIcon.Warning,
                                    System.Windows.Forms.MessageBoxButtons.OK);
                            }
                            else
                            {
                                // تنبيه لطيف مع Later
                                var result = DialogHelper.ShowMessage(
                                    $"A new version (v{ver}) is ready to install.\n\n" +
                                    $"{snap.UpdateNotes ?? "Improvements and bug fixes."}\n\n" +
                                    $"You have used {laterCount} of 3 postponements.",
                                    "Update Available",
                                    System.Windows.Forms.MessageBoxIcon.Information,
                                    System.Windows.Forms.MessageBoxButtons.YesNo);

                                if (result == System.Windows.Forms.DialogResult.Yes)
                                {
                                    // المستخدم وافق — نشغّل التثبيت عبر الزر
                                    // الـ UpdateCommand سيتكفل بالباقي عند الضغط
                                    SilentUpdateTracker.RecordPromptShown(ver);
                                }
                                else
                                {
                                    SilentUpdateTracker.RecordLater(ver);
                                    _logger?.LogInfo($"User postponed update. Later count: {laterCount + 1}/3", SourceName);
                                }
                            }
                        }
                    }
                }

                _logger?.LogInfo("Add-in is now fully operational.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Error during startup finalization.", ex, SourceName);
            }
        }

        /// <summary>
        /// تنظيف الموارد عند إغلاق الإضافة أو إكسل.
        /// </summary>
        public static void Shutdown()
        {
            try
            {
                _logger?.LogInfo("Initiating Bootstrapper shutdown...", SourceName);



                // إلغاء كل المهام الخلفية
                if (_cts != null)
                {
                    _cts.Cancel();
                    _cts.Dispose();
                    _cts = null;
                }

                // فك ربط أحداث الشبكة
                if (_network != null)
                {
                    _network.Changed -= OnNetworkChanged;
                    _network.Reconnected -= OnNetworkReconnected;
                }

                // إغلاق حاوية الخدمات
                AddinServices.Shutdown();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Shutdown error: " + ex.Message);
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
                _capturedContext = null;
                _isRunning = 0;

            }
        }

        // ═══════════════════════════════════════════════════════════
        // أحداث الشبكة
        // ═══════════════════════════════════════════════════════════

        private static void WireEvents()
        {
            if (_network == null) return;
            _network.Changed += OnNetworkChanged;
            _network.Reconnected += OnNetworkReconnected;
        }

        private static void OnNetworkChanged(NetworkSnapshot snap)
        {
            _logger?.LogDebug($"Network event: {snap.Level}", SourceName);
        }

        private static void OnNetworkReconnected(NetworkSnapshot snap)
        {
            // 1. التحقق من الخدمات
            if (_state == null || _license == null || _updateService == null || _icons == null) return;

            // 2. لا تتدخل إذا Pipeline الأساسي يعمل
            if (_isPipelineRunning == 1) return;

            // 3. فقط إذا النظام جاهز تماماً
            if (_state.Snapshot.SystemBootState != BootStatus.Ready) return;

            // 4. حارس منع التكرار
            if (Interlocked.Exchange(ref _isReconnecting, 1) == 1) return;

            _logger?.LogInfo("Network recovered. Starting background sync...", SourceName);

            _state.SetNetworkRecovery(true);
            // التقاط الـ token قبل الدخول في Task.Run
            var token = _cts?.Token ?? CancellationToken.None;

            Task.Run(async () =>
            {
                try
                {
                    // Debounce: انتظار استقرار الشبكة
                    await Task.Delay(ReconnectDebounceMs, token).ConfigureAwait(false);

                    // 1. فحص الرخصة أولاً (خطوة حرجة قبل مزامنة البيانات)
                    _logger?.LogDebug("Reconnect: Validating license tier...", SourceName);
                    await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);

                    // 2. تشغيل المزامنة والتحديثات والأيقونات بالتوازي
                    _logger?.LogDebug("Reconnect: Triggering background updates and data sync...", SourceName);

                    var syncManager = Get<SyncManager>();
                    var syncTasks = Task.WhenAll(
                        _updateService.CheckForUpdatesAsync(),
                        _icons.SyncIconsInBackgroundAsync(),
                        syncManager != null ? syncManager.RunAsync(forceMetaRefresh: false, isUserAction: false, token) : Task.CompletedTask
                    );

                    if (await Task.WhenAny(syncTasks, Task.Delay(ReconnectSyncTimeoutMs, token)).ConfigureAwait(false) != syncTasks)
                    {
                        _logger?.LogWarning("Reconnect sync timed out. Some tasks may still be running.", SourceName);
                    }
                    else
                    {
                        _logger?.LogInfo("Background sync after reconnect completed.", SourceName);
                    }
                }
                catch (OperationCanceledException)
                {
                    ResetStuckStates();
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Background sync after reconnect failed.", ex, SourceName);
                    ResetStuckStates();
                }
                finally
                {
                    _state.SetNetworkRecovery(false);
                    Interlocked.Exchange(ref _isReconnecting, 0);
                }
            }, token);
        }

        // ═══════════════════════════════════════════════════════════
        // أدوات مساعدة
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// حفظ سياق UI الأصلي لإكسل.
        /// يتضمن حيلة VSTO لإجبار إنشاء الـ Context إذا كان إكسيل ما زال في طور الإقلاع.
        /// </summary>
        private static void CaptureContext()
        {
            // خدعة VSTO: إذا كان السياق مفقوداً (يحدث غالباً أثناء إقلاع Add-in)، نجبر النظام على إنشائه
            if (SynchronizationContext.Current == null)
            {
                using (var dummyControl = new System.Windows.Forms.Control())
                {
                    // استدعاء Handle يجبر الويندوز على تهيئة مسار الواجهة (UI Thread)
                    var forceHandleCreation = dummyControl.Handle;
                }
            }

            _capturedContext = SynchronizationContext.Current;
        }


        private static T Get<T>() where T : class
        {
            try
            {
                return AddinServices.Get<T>();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Service Discovery Error [{typeof(T).Name}]: {ex.Message}");
                return null;
            }
        }
    }
}