// Bootstrapper.cs — Core startup/shutdown orchestrator: resolves services from the DI container
// and runs the add-in boot sequence in order.

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Icon;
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

        // 4-A: background work tracked so Shutdown can JOIN it (bounded) after cancelling, instead
        // of letting AddinServices.Shutdown dispose IconService & friends underneath still-running
        // sync code (ObjectDisposedException / disposed-image races).
        private static Task _pipelineTask;
        private static Task _reconnectTask;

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
        private static UpdatePromptService _updatePrompt;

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

                _updatePrompt = new UpdatePromptService(_state, _logger);

                _logger?.LogInfo("Starting Bootstrapper Initialization...", SourceName);

                // 4. ضبط الإعدادات الأولية
                if (_state != null) _state.SetOrigin(AddinOrigin.Background);
                if (_statusBar != null) _statusBar.IsSilent = true;

                // 5. ربط أحداث الشبكة
                WireEvents();

                // 6. تشغيل Pipeline في الخلفية — UI Thread حر تماماً
                var token = _cts.Token;

                // 3-A: FinalizeStartup touches Excel COM (StatusBar) and the TaskPane, so it
                // MUST resume on the UI thread. CaptureContext() above forces the VSTO UI
                // SynchronizationContext to exist; if it is STILL missing we cannot marshal
                // safely. Instead of silently scheduling UI/COM work on a thread-pool thread
                // (a cross-thread call with no trace), log it loudly and fall back to Default
                // so startup at least completes in degraded mode.
                TaskScheduler uiScheduler;
                if (_capturedContext != null)
                {
                    uiScheduler = TaskScheduler.FromCurrentSynchronizationContext();
                }
                else
                {
                    uiScheduler = TaskScheduler.Default;
                    _logger?.LogCritical(
                        "UI SynchronizationContext unavailable after CaptureContext(). Startup " +
                        "finalization will run off the UI thread; Excel COM/UI updates may fail. " +
                        "This usually means the add-in loaded before Excel's UI thread was ready.",
                        null, SourceName);
                }

                // 4-A: keep a handle on the INNER pipeline task (not the UI continuation, which
                // needs the UI thread and must never be joined from it) for the bounded shutdown join.
                _pipelineTask = Task.Run(async () => await RunEnginePipelineAsync(token), token);
                _pipelineTask.ContinueWith(task =>
                    {
                        if (task.IsFaulted)
                        {
                            _logger?.LogError("Pipeline failed — starting in degraded mode.",
                                task.Exception?.InnerException, SourceName);
                        }
                        FinalizeStartup(pipelineOk: !task.IsFaulted && !task.IsCanceled);
                    }, uiScheduler);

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
                // ── Stage 0a: Seed entitlement from the signed offline proof ──
                // UNCONDITIONAL and FIRST — before the registry prime, the ribbon, the probe and the
                // lanes. The fully-offline boot never reaches CheckLicenseAsync (Stages 3-4 are gated
                // on IsOnline), so without this seed a paying user would silently run at the Free
                // safe-default. Idempotent: a later live verification simply upgrades the snapshot.
                if (_license != null)
                {
                    await _license.InitializeFromCacheAsync().ConfigureAwait(false);
                }

                // ── Stage 0: Prime metadata Registry from local cache (5-A) ──
                // FIRST — this is a fast LOCAL operation that needs NO network: it creates the
                // TIER-1 tables (via EnsureTier1Tables) and loads the registry from the SQLite
                // cache. Running it before the icon/probe stages guarantees the tables exist and
                // the dynamic ribbon works within the first second, even if the user interacts
                // (or closes Excel) before the slower network stages finish. When online, the
                // sync pipeline below refreshes the registry on top of this baseline.
                // LoadFromSqliteAsync also raises IMetadataRegistry.OnRegistryRebuilt, which the
                // Ribbon listens to in order to repopulate its dynamic content.
                var metaOrchPrime = Get<MetadataOrchestrator>();
                if (metaOrchPrime != null)
                {
                    bool primed = await metaOrchPrime.LoadFromSqliteAsync().ConfigureAwait(false);
                    _logger?.LogInfo(primed
                        ? "Registry primed from local cache — UI usable immediately."
                        : "No local cache to prime — registry will populate after first sync.",
                        SourceName);
                }

                if (ct.IsCancellationRequested) return;

                // ── Stage 1: Apply Local Icons IMMEDIATELY ──
                // Icons cached on disk from previous sessions are applied right away
                // so the Ribbon looks complete within <1 second — ZERO network dependency.
                // Network sync (checking for NEW icons) happens later in Stage 4.
                if (_icons != null)
                {
                    _logger?.LogDebug($"Stage 1: Applying cached local icons ({IconManifestTimeoutMs}ms timeout)...", SourceName);

                    // 4-A: the timeout now CANCELS the init instead of leaving it running detached.
                    // The stage CTS is disposed only once the task actually finishes (continuation),
                    // never while the cancelled work might still touch its token.
                    var stage1Cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var iconInitTask = _icons.InitializeAsync(stage1Cts.Token);
                    if (await Task.WhenAny(iconInitTask, Task.Delay(IconManifestTimeoutMs, ct)).ConfigureAwait(false) != iconInitTask)
                    {
                        stage1Cts.Cancel();
                        _logger?.LogWarning("Local icon load timed out — cancelled. Ribbon will use fallback icons.", SourceName);
                    }
                    var _ = iconInitTask.ContinueWith(
                        t => { var observed = t.Exception; stage1Cts.Dispose(); },
                        TaskScheduler.Default);
                }

                if (ct.IsCancellationRequested) return;

                // ── Stage 2: Network Probe ──
                if (_network != null)
                {
                    _logger?.LogDebug($"Stage 2: Probing Network ({NetworkProbeTimeoutMs}ms timeout)...", SourceName);
                    var probeTask = _network.RequestProbeAsync();
                    if (await Task.WhenAny(probeTask, Task.Delay(NetworkProbeTimeoutMs, ct)).ConfigureAwait(false) != probeTask)
                    {
                        _logger?.LogWarning("Network probe timed out. Proceeding with current connectivity state.", SourceName);
                    }
                }

                if (ct.IsCancellationRequested) return;

                // ── Stages 3–4: Cloud Services (require network) ──
                if (_state.Snapshot.IsOnline)
                {
                    _logger?.LogInfo("System is Online. Starting cloud services in parallel...", SourceName);

                    // ──────────────────────────────────────────────────────────────────
                    // PARALLEL EXECUTION — fault-tolerant
                    // ──────────────────────────────────────────────────────────────────
                    // Lane A (sequential):  License → Data Sync (Sync needs License tier)
                    // Lane B (independent): Update Check
                    // Lane C (independent): Icon Sync
                    //
                    // كل lane يلتقط أخطاءه بنفسه — فشل واحد لا يوقف الباقي.
                    // النتيجة: وقت إقلاع أقصر + degraded mode حقيقي.
                    // ──────────────────────────────────────────────────────────────────

                    UpdateCheckResult updateCheckResult = null;

                    // 4-A: all three lanes run on a token LINKED to the boot token, so the global
                    // timeout below can actually CANCEL the stragglers (previously they kept running
                    // detached after "Cloud pipeline timed out"). Disposed only when every lane has
                    // truly finished (continuation on allLanes).
                    var lanesCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var laneCt = lanesCts.Token;

                    // ── Lane A: License → Data Sync (sequential, internally) ──
                    var licenseAndSyncTask = Task.Run(async () =>
                    {
                        try
                        {
                            // 3a: License Check (must complete before data sync)
                            if (_license != null)
                            {
                                _logger?.LogDebug($"[Lane A] License check ({LicenseCheckTimeoutMs}ms timeout)...", SourceName);
                                var licenseTask = _license.CheckLicenseAsync();
                                if (await Task.WhenAny(licenseTask, Task.Delay(LicenseCheckTimeoutMs, laneCt)).ConfigureAwait(false) != licenseTask)
                                {
                                    _logger?.LogWarning("[Lane A] License check timed out. Continuing with cached state.", SourceName);
                                }
                            }

                            // License lane's first pass is done (verified / failed / offline-skip / timeout)
                            // — enable the Subscription button now, before the (slower) data sync runs.
                            _state?.SetLaneReady(BootLane.License);

                            if (laneCt.IsCancellationRequested) return;

                            // 3b: Local metadata was already primed in Stage 0. We deliberately
                            //     do NOT reload from SQLite here — that would clear and rebuild the
                            //     registry a second time. The network sync below refreshes it.

                            // 3c: Network sync (updates metadata + ingests data)
                            if (!laneCt.IsCancellationRequested)
                            {
                                _logger?.LogInfo("[Lane A] Starting data sync...", SourceName);
                                var syncManager = Get<SyncManager>();
                                if (syncManager != null)
                                {
                                    // Defect #5: always fetch metadata LIVE at startup so any change to
                                    // the system sheets (columns/order/format/mappings/transforms) is
                                    // seen immediately and the v2 fingerprint can act on it. The 24h TTL
                                    // cache stays as the offline fallback (SyncMetadataAsync catches a
                                    // failed live fetch and loads it).
                                    await syncManager.RunAsync(forceMetaRefresh: true, isUserAction: false, ct: laneCt).ConfigureAwait(false);
                                }
                            }
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            // Lane A فشل — لا يجب أن يوقف Lane B أو C
                            _logger?.LogError("[Lane A] License/Sync failed.", ex, SourceName);
                        }
                        finally
                        {
                            // Unstick both Lane-A buttons even on early return / exception / cancel.
                            _state?.SetLaneReady(BootLane.License);
                            _state?.SetLaneReady(BootLane.Data);
                        }
                    }, laneCt);

                    // ── Lane B: Update Check (independent) ──
                    var updateTask = Task.Run(async () =>
                    {
                        try
                        {
                            if (_updateService != null)
                            {
                                _logger?.LogDebug("[Lane B] Checking for updates...", SourceName);
                                var result = await _updateService.CheckForUpdatesAsync().ConfigureAwait(false);
                                if (result != null) updateCheckResult = result;
                            }
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            _logger?.LogError("[Lane B] Update check failed.", ex, SourceName);
                        }
                        finally
                        {
                            _state?.SetLaneReady(BootLane.Update);
                        }
                    }, laneCt);

                    // ── Lane C: Icon Sync (independent) ──
                    var iconSyncTask = Task.Run(async () =>
                    {
                        try
                        {
                            if (_icons != null)
                            {
                                _logger?.LogDebug("[Lane C] Syncing icons...", SourceName);
                                await _icons.SyncIconsInBackgroundAsync(laneCt).ConfigureAwait(false);
                            }
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            _logger?.LogError("[Lane C] Icon sync failed.", ex, SourceName);
                        }
                        finally
                        {
                            _state?.SetLaneReady(BootLane.Icon);
                        }
                    }, laneCt);

                    // ── Wait for all 3 lanes (with global timeout) — shared policy (2-B) ──
                    var allLanes = Task.WhenAll(licenseAndSyncTask, updateTask, iconSyncTask);
                    if (!await AwaitAllOrTimeoutAsync(allLanes, CloudSyncTimeoutMs, ct).ConfigureAwait(false))
                    {
                        // 4-A: actually stop the stragglers instead of leaving them running detached.
                        lanesCts.Cancel();
                        _logger?.LogWarning("Cloud pipeline timed out — remaining lanes cancelled.", SourceName);
                    }

                    // Observe any post-timeout cancellation faults and dispose the linked CTS only
                    // once every lane has genuinely finished.
                    var __ = allLanes.ContinueWith(
                        t => { var observed = t.Exception; lanesCts.Dispose(); },
                        TaskScheduler.Default);

                    // ── Route update result (classify only — no UI here) ──
                    if (!ct.IsCancellationRequested)
                        _updatePrompt?.RouteUpdateResult(updateCheckResult);
                }
                else
                {
                    // The registry was already primed from the local cache in Stage 0,
                    // so the add-in is fully functional on cached data until the network returns.
                    _logger?.LogWarning(
                        "System is Offline. Running on locally cached data until the network returns.",
                        SourceName);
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

            // Syncing هي المرحلة الأطول (تحميل ملفات) — الأكثر عرضة للإلغاء
            var iconState = _state?.Snapshot.IconState;
            if (iconState == IconSyncStatus.Checking || iconState == IconSyncStatus.Syncing)
                _state.SetIconSyncStatus(IconSyncStatus.Idle);
        }

        /// <summary>
        /// إنهاء عملية الإقلاع وتنشيط واجهة المستخدم.
        /// يُنفَّذ دائماً — حتى لو Pipeline فشل — لأن المستخدم لازم يقدر يستخدم الـ Add-in.
        /// الفرق: Telemetry و Update Prompt لا يُنفّذان في degraded mode.
        /// </summary>
        private static void FinalizeStartup(bool pipelineOk = true)
        {
            // 3-B: when CaptureContext() failed, this method runs on a thread-pool thread
            // (uiScheduler fell back to TaskScheduler.Default). StatusBar and the TaskPane are
            // Excel COM / WinForms objects with UI-thread affinity, so touching them here would
            // be an unsafe cross-thread call. State updates are safe — AddinStateService marshals
            // its own notifications — so we ALWAYS announce readiness, but gate the UI/COM work on
            // having a real UI context and log loudly when we must skip it.
            bool onUiThread = _capturedContext != null;

            try
            {
                // 1. Activate the status bar — UI/COM, only when we are on the UI thread.
                if (onUiThread && _statusBar != null)
                {
                    _statusBar.IsSilent = false;
                    _statusBar.Clear();
                }

                // 2. Announce readiness — ALWAYS (state marshals to the UI thread internally,
                //    so the user is never blocked, even in a degraded startup).
                if (_state != null)
                {
                    _state.SetBootStatus(BootStatus.Ready);
                    // Backstop: guarantee every lane's button is enabled by boot end — covers the OFFLINE
                    // path (cloud lanes are skipped entirely) and any lane that never reported ready.
                    _state.SetLaneReady(BootLane.License);
                    _state.SetLaneReady(BootLane.Data);
                    _state.SetLaneReady(BootLane.Update);
                    _state.SetLaneReady(BootLane.Icon);
                    _state.SetExtra("Boot.Phase", pipelineOk ? "Ready" : "Degraded");
                }

                // 3. Telemetry + Update Prompt — only if the pipeline succeeded.
                if (pipelineOk)
                {
                    // Telemetry is background/network work — safe off the UI thread.
                    var telemetry = Get<ITelemetryService>();
                    if (telemetry != null)
                    {
                        telemetry.TrackIdentity();
                        telemetry.TrackEvent("Addin_Startup_Complete", "System", "Success");
                    }

                    // The update prompt builds a TaskPane (UI/COM) — only safe on the UI thread.
                    if (onUiThread)
                    {
                        var taskPaneManager = Get<ITaskPaneManager>();
                        _updatePrompt?.ShowUpdatePromptIfNeeded(taskPaneManager);
                    }
                    else
                    {
                        _logger?.LogWarning(
                            "Update prompt skipped — no UI context (degraded startup). " +
                            "It will surface on the next network reconnect or manual check.",
                            SourceName);
                    }
                }

                _logger?.LogInfo(pipelineOk
                    ? (onUiThread
                        ? "Add-in is now fully operational."
                        : "Add-in is operational, but UI finalization was skipped (no UI context).")
                    : "Add-in started in degraded mode (pipeline failed). Local data may be available.",
                    SourceName);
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

                // 4-A ordering: unwire network events FIRST so no NEW reconnect work can start
                // mid-shutdown, then cancel, then JOIN (bounded) before disposing anything.
                if (_network != null)
                {
                    _network.Changed -= OnNetworkChanged;
                    _network.Reconnected -= OnNetworkReconnected;
                }

                // إلغاء كل المهام الخلفية
                _cts?.Cancel();

                // 4-A: bounded join — give the cancelled background work a moment to actually exit
                // BEFORE AddinServices.Shutdown disposes IconService & friends underneath it. The
                // pipeline/reconnect bodies use ConfigureAwait(false) (no UI-thread dependency), so
                // a short wait here cannot deadlock; anything slower is abandoned as before.
                WaitBounded(_pipelineTask, 3000, "pipeline");
                WaitBounded(_reconnectTask, 2000, "reconnect");
                _pipelineTask = null;
                _reconnectTask = null;

                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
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
                _updatePrompt = null;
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
            // 4-A: the null-check → .Token pair used to race Shutdown's _cts.Dispose() and throw an
            // unhandled ObjectDisposedException inside the event handler. A disposed CTS here simply
            // means we are shutting down — skip the reconnect sync.
            CancellationToken token;
            try
            {
                token = _cts?.Token ?? CancellationToken.None;
            }
            catch (ObjectDisposedException)
            {
                _state.SetNetworkRecovery(false);
                Interlocked.Exchange(ref _isReconnecting, 0);
                return;
            }

            // 4-A: tracked for the bounded shutdown join.
            _reconnectTask = Task.Run(async () =>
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
                        _icons.SyncIconsInBackgroundAsync(token),   // ← pass the reconnect token
                        // Defect #5: network just returned — fetch metadata LIVE (never the stale TTL
                        // cache) so freshly-published sheet changes are detected on reconnect.
                        syncManager != null ? syncManager.RunAsync(forceMetaRefresh: true, isUserAction: false, token) : Task.CompletedTask
                    );
                    // Shared wait-all-or-timeout policy (2-B).
                    if (await AwaitAllOrTimeoutAsync(syncTasks, ReconnectSyncTimeoutMs, token).ConfigureAwait(false))
                    {
                        _logger?.LogInfo("Background sync after reconnect completed.", SourceName);
                    }
                    else
                    {
                        _logger?.LogWarning("Reconnect sync timed out. Some tasks may still be running.", SourceName);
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


        /// <summary>
        /// 2-B: Awaits a group of fault-tolerant background tasks with a single global
        /// timeout. Shared by the startup pipeline and the network-reconnect handler so the
        /// "wait-all-or-timeout" policy lives in exactly one place. Returns true if the work
        /// completed before the timeout elapsed, false otherwise.
        /// </summary>
        private static async Task<bool> AwaitAllOrTimeoutAsync(Task work, int timeoutMs, CancellationToken ct)
        {
            return await Task.WhenAny(work, Task.Delay(timeoutMs, ct)).ConfigureAwait(false) == work;
        }

        /// <summary>
        /// 4-A: bounded, exception-tolerant join of a background task during shutdown. Cancellation
        /// faults from the just-cancelled work are expected and observed here; a task slower than
        /// the cap is abandoned (same behavior as before, but only after a real chance to exit).
        /// </summary>
        private static void WaitBounded(Task task, int timeoutMs, string name)
        {
            if (task == null || task.IsCompleted) return;
            try
            {
                if (!task.Wait(timeoutMs))
                    _logger?.LogWarning($"Shutdown: {name} task did not finish within {timeoutMs}ms — abandoning.", SourceName);
            }
            catch (AggregateException)
            {
                // Expected: OperationCanceledException surfacing from the cancelled work.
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
                Debug.WriteLine($"Service Discovery Error [{typeof(T).Name}]: {ex.Message}");
                return null;
            }
        }
    }
}