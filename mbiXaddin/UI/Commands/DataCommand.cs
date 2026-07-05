/* ========================================================================================================
 * FILE: DataCommand.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * State-driven SplitButton command for data synchronization.
 * Owns ALL sync lifecycle — boot auto-sync, reconnect auto-sync, and manual sync.
 *
 *
 * MANUAL SYNC (user click):
 *   1. Network check → 2. License re-check → 3. Full sync (forceMetaRefresh: true)
 *
 * LABEL STATES:
 *   Data       → disabled  (Boot / Syncing)
 *   Online     → connected (sub: Up to Date, No Changes, Partial, Sync Failed, Limited Access)
 *   Offline    → no internet, but synced this session
 *   Idle       → no internet AND no data ever
 *   Frozen     → no internet, has cached data from previous sessions
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.Commands
{
    public interface IDataCommand : IDisposable
    {
        Task ExecuteAsync(bool forceRefresh = false);
    }

    public sealed class DataCommand : IDataCommand
    {
        private const string SourceName = "DataCommand";

        // ── Controls ──
        private readonly RibbonSplitButton _splitBtn;

        // ── Services ──
        private readonly SyncManager _syncManager;
        private readonly ILicenseService _license;
        private readonly LocalDbManager _db;
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;
        private readonly IIconService _iconService;

        // ── Internal State ──
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private CancellationTokenSource _cts;


        // ============================================================
        // CONSTRUCTOR
        // ============================================================

        public DataCommand(
            RibbonSplitButton splitButton,
            SyncManager syncManager,
            ILicenseService license,
            LocalDbManager db,
            INetworkMonitor network,
            IAddinState state,
            IStatusBarService statusBar,
            ILoggerService logger,
            IIconService iconService)
        {
            _splitBtn = splitButton ?? throw new ArgumentNullException(nameof(splitButton));
            _syncManager = syncManager ?? throw new ArgumentNullException(nameof(syncManager));
            _license = license ?? throw new ArgumentNullException(nameof(license));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _iconService = iconService ?? throw new ArgumentNullException(nameof(iconService));

            // Wire events
            _state.Changed += OnStateChanged;
            // Initial render
            RefreshUi(_state.Snapshot);
        }

        // ============================================================
        // PUBLIC: MANUAL SYNC (user click)
        // ============================================================

        /// <summary>
        /// Manual sync — network check → license re-check → full sync.
        /// </summary>
        public async Task ExecuteAsync(bool forceRefresh = false)
        {
            // 1. استبقاء لقطة من الحالة الحالية
            var snap = _state.Snapshot;

            // 2. فحص الحماية: منع التشغيل إذا كان النظام مشغولاً أو المزامنة تعمل بالفعل
            if (snap.IsBusy || snap.DataSync.Status == DataSyncStatus.Running)
            {
                _logger.LogWarning("Sync execution blocked — system is busy or sync is already in progress.", SourceName);
                return;
            }

            // 3. حارس المدخل (Semaphore): منع النقرات المتعددة المتزامنة
            if (!await _gate.WaitAsync(0)) return;

            _cts = new CancellationTokenSource();

            try
            {
                // 4. أهم خطوة: تحويل الحالة لـ UserAction للسماح لرسائل الخلفية بالظهور في شريط الحالة
                using (_state.BeginUserAction())
                // 5. فتح نطاق موحد (Sync) يغلف كل العمليات لضمان استجابة بصرية فورية للمستخدم
                using (var scope = _statusBar.BeginScope("Sync"))
                {
                    _logger.LogInfo(">>> Manual data synchronization sequence started by user.", SourceName);
                    _state.SetDataSync(DataSyncStatus.Running);

                    // ── المرحلة الأولى: فحص الاتصال (Network) ──
                    scope.Update("Network", "Validating server connectivity...");
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(false);

                    if (!_state.Snapshot.IsOnline)
                    {
                        _logger.LogWarning("Manual sync aborted: Internet connection required.", SourceName);
                        DialogHelper.ShowWarning(
                            "Internet connection is required to sync data.\n\n" +
                            "Locally cached data will be used if available.\n" +
                            "The system will sync automatically when connection is restored.",
                            "Connection Offline");
                        // إعادة الحالة للفشل لتعطيل علامة التحميل على الزر
                        _state.SetDataSync(DataSyncStatus.Failed, "No network connection.");
                        return;
                    }

                    // ── المرحلة الثانية: التحقق من الهوية والترخيص (License) ──
                    try
                    {
                        _logger.LogInfo("Re-verifying license credentials before data ingestion...", SourceName);
                        scope.Update("Security", "Verifying license credentials with secure server...");
                        _state.SetLicense(LicenseSyncStatus.Running);

                        // تحديث الرخصة إجباري لأن المستخدم طلب مزامنة يدوية
                        await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        if (_state.Snapshot.LicenseCheck.Status == LicenseSyncStatus.Running)
                            _state.SetLicense(LicenseSyncStatus.Idle);
                        _logger.LogWarning($"Non-fatal: License pre-check encountered an issue: {ex.Message}. Proceeding with cached state.", SourceName);
                    }

                    // ── المرحلة الثالثة: مزامنة البيانات الفعلية (Data Sync) ──
                    scope.Update("Metadata", "Synchronizing table definitions and checking for updates...");

                    // ✅ تحديث الحقل _lastReport مباشرة لضمان وصول البيانات لدالة الـ Tooltip
                    var lastReport = await _syncManager
                        .RunAsync(forceMetaRefresh: true, isUserAction: true, ct: _cts.Token)
                        .ConfigureAwait(false);


                    // التحقق من نتيجة العملية
                    if (lastReport != null && !lastReport.IsAborted)
                    {
                        _logger.LogInfo($"Manual sync successfully completed. Details: {lastReport}", SourceName);
                        scope.Complete($"Success ({lastReport.Duration.TotalSeconds:F1}s) — {lastReport.ToStatusBarString()}");
                    }
                    else if (lastReport != null && lastReport.IsAborted)
                    {
                        _logger.LogWarning($"Sync operation was aborted. Reason: {lastReport.FailReason}", SourceName);
                        scope.Complete("Sync aborted.");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInfo("Sync operation was cancelled by the user.", SourceName);
                _state.SetDataSync(DataSyncStatus.Idle);
                _statusBar.SetMessage("Sync cancelled.");
            }
            catch (ThreadAbortException)
            {
                _logger.LogWarning("Execution thread was aborted.", SourceName);
                Thread.ResetAbort();
            }
            catch (Exception ex)
            {
                // 7. الحفاظ على كامل تفاصيل الخطأ في السجلات للتحليل التقني
                _logger.LogError("Critical failure encountered during manual sync pipeline.", ex, SourceName);
                _state.SetDataSync(DataSyncStatus.Failed, ex.Message);

                // إظهار سبب الخطأ للمستخدم في شريط الحالة قبل الاختفاء (لضمان الشفافية)
                _statusBar.SetMessage("Sync Failed", ex.Message);

                DialogHelper.ShowError(
                    "Data synchronization could not be completed.\n\n" +
                    $"Details: {ex.Message}\n\n" +
                    "Click the sync button to try again.",
                    "Sync Failed");
            }
            finally
            {
                // تنظيف الموارد وفك القفل للسماح بمزامنات مستقبلية
                _cts?.Dispose();
                _cts = null;

                _gate.Release();

                // إجبار واجهة المستخدم على التحديث فوراً لتعكس التقارير الجديدة
                RefreshUi(_state.Snapshot);
            }
        }

        // ============================================================
        // STATE CHANGE HANDLER (transition detection)
        // ============================================================

        private void OnStateChanged(AddinSnapshot snap)
        {
            // ── Detect transitions that trigger auto-sync ──

            // ── Update UI ──
            // لا حاجة لـ Post — AddinState.Notify يضمن التنفيذ على UI Thread
            RefreshUi(snap);
        }


        // ============================================================
        // UI RENDERING
        // ============================================================

        private void RefreshUi(AddinSnapshot snap)
        {
            if (_splitBtn == null) return;

            try
            {
                // A required add-in update hard-locks the data button. This command is now the SOLE owner
                // of splitbtnData.Enabled (mbiXRibbon no longer writes it), so it must honour `blocked`
                // itself — otherwise a late RefreshUi would re-enable the button after the ribbon's
                // blocked-loop disabled it.
                if (snap.IsBlockedByRequiredUpdate)
                {
                    Render("Data", "Update Required",
                        "A required add-in update must be installed before data actions are available.",
                        enabled: false);
                    return;
                }

                // ═══════════════════════════════════════
                // LABEL: "Data" (disabled)
                // ═══════════════════════════════════════
                // Gate on the DATA lane only (2-A): show "initializing" until the sync lane finishes its
                // first pass, instead of until the whole boot pipeline completes.
                if (!snap.IsDataReady)
                {
                    Render("Data", "System Initializing",
                        "The system is loading core services.\n\n" +
                        "Data synchronization will begin automatically\n" +
                        "after license verification completes.",
                        enabled: false);
                    return;
                }

                if (snap.DataSync.Status == DataSyncStatus.Running)
                {
                    Render("Data", "Synchronization in Progress",
                        "Downloading and processing data from the server.\n\n" +
                        "Check the Excel status bar for progress details.",
                        enabled: false);
                    return;
                }

                // ═══════════════════════════════════════
                // No network → Idle / Frozen / Offline
                // ═══════════════════════════════════════
                if (!snap.IsOnline)
                {
                    bool hasData = HasLocalData();

                    if (!hasData)
                    {
                        Render("Idle", "No Connection & No Data",
                            "FIRST-TIME SETUP REQUIRED\n" +
                            new string('-', 35) + "\n" +
                            "Cannot reach the server and no local data\n" +
                            "exists from a previous session.\n\n" +
                            "The system will sync automatically when\n" +
                            "an internet connection is detected.\n\n" +
                            "Or click to retry now.",
                            enabled: true);
                    }
                    else if (snap.DataSync.LastReport != null)
                    {
                        RenderOffline();
                    }
                    else
                    {
                        RenderFrozen();
                    }
                    return;
                }

                // ═══════════════════════════════════════
                // LABEL: "Online" (with sub-states)
                // ═══════════════════════════════════════

                if (snap.DataSync.Status == DataSyncStatus.Failed)
                {
                    RenderOnline("Sync Failed",
                        "SYNC FAILED\n" +
                        new string('-', 35) + "\n" +
                        $"Error: {Truncate(snap.DataSync.Error, 200)}\n\n" +
                        "Click to retry.");
                    return;
                }

                // التعديل هنا: نقرأ التقرير من لقطة الحالة (snap) لكي نرى ما فعله الـ Bootstrapper
                if (snap.DataSync.LastReport != null)
                {
                    RenderOnlineWithReport(snap.DataSync.LastReport);
                    return;
                }

                // Connected, no sync yet (waiting for auto-sync to kick in)
                if (HasLocalData())
                {
                    RenderOnline("Ready",
                        "CONNECTED\n" +
                        new string('-', 35) + "\n" +
                        "Local database has cached data.\n\n" +
                        "Click to sync with the server.");
                }
                else
                {
                    RenderOnline("Awaiting Sync",
                        "CONNECTED — PREPARING\n" +
                        new string('-', 35) + "\n" +
                        "The system is connected and will sync\n" +
                        "automatically shortly.\n\n" +
                        "Or click to start immediately.");
                }
            }
            catch
            {
                _splitBtn.Label = "Data";
                _splitBtn.Enabled = true;
            }
        }

        // ============================================================
        // RENDER HELPERS
        // ============================================================

        private void Render(string label, string screenTip, string superTip, bool enabled)
        {
            // 1. مراقبة: هل النص سيتغير فعلاً؟ أم أنه نفس النص القديم؟
            bool isLabelChanged = _splitBtn.Label != label;

            // 2. تطبيق التغييرات
            _splitBtn.Label = label;
            _splitBtn.ScreenTip = screenTip;
            _splitBtn.SuperTip = superTip;
            _splitBtn.Enabled = enabled;

            // 3. التنفيذ الموجه: إذا تغير النص، حدث أيقونة هذا الزر فقط!
            if (isLabelChanged && _iconService.IsManifestLoaded)
            {
                _iconService.RefreshIconForControl(_splitBtn, _splitBtn.Name);
            }
        }
        private void RenderOnline(string screenTip, string superTip)
        {
            Render("Online", screenTip, superTip, enabled: true);
        }

        private void RenderOnlineWithReport(SyncReport report)
        {
            string screenTip;

            if (report.IsAborted)
                screenTip = "Sync Aborted";
            else if (report.Failed > 0 && report.Passed > 0)
                screenTip = $"Partial ({report.Failed} failed)";
            else if (report.Failed > 0 && report.Passed == 0)
                screenTip = "Sync Failed";
            else if (report.Teasers > 0 && report.SourcesSynced == 0)
                screenTip = "Limited Access";
            else if (report.SourcesSynced > 0)
                screenTip = "Up to Date";
            else if (report.SourcesUnchanged > 0 && report.SourcesSynced == 0)
                screenTip = "No Changes";
            else
                screenTip = "Synchronized";

            RenderOnline(screenTip, BuildReportTooltip(report));
        }

        private void RenderOffline()
        {
            int tables = GetDataTableCount();
            string lastSync = _state.Snapshot.DataSync.LastReport?.FinishedAt?.ToLocalTime().ToString("dd MMM, hh:mm tt")
                               ?? "Earlier this session";

            Render("Offline", "Connection Lost",
                "OFFLINE — USING SESSION DATA\n" +
                new string('-', 35) + "\n" +
                $"Tables available:  {tables}\n" +
                $"Last synced:       {lastSync}\n\n" +
                "Data was synchronized earlier this session\n" +
                "and is still available locally.\n\n" +
                "Click to retry connection.",
                enabled: true);
        }

        private void RenderFrozen()
        {
            int tables = GetDataTableCount();

            Render("Frozen", "Using Cached Data",
                "FROZEN — USING PREVIOUS SESSION DATA\n" +
                new string('-', 35) + "\n" +
                $"Tables available:  {tables}\n\n" +
                "The system could not reach the server.\n" +
                "Data from a previous session is loaded.\n\n" +
                "This data may be outdated. Prices, rates,\n" +
                "and availability might have changed.\n\n" +
                "The system will sync automatically when\n" +
                "an internet connection is detected.",
                enabled: true);
        }

        // ============================================================
        // TOOLTIP BUILDER
        // ============================================================

        private string BuildReportTooltip(SyncReport report)
        {
            var sb = new StringBuilder();

            if (report.IsAborted)
                sb.AppendLine("SYNC ABORTED");
            else if (report.Failed > 0)
                sb.AppendLine("SYNC COMPLETED WITH ISSUES");
            else
                sb.AppendLine("SYNC COMPLETED SUCCESSFULLY");

            sb.AppendLine(new string('-', 35));

            if (report.TotalSources > 0)
            {
                sb.AppendLine("SOURCE BREAKDOWN:");
                if (report.SourcesSynced > 0) sb.AppendLine($"   Synced:      {report.SourcesSynced}");
                if (report.SourcesUnchanged > 0) sb.AppendLine($"   Unchanged:   {report.SourcesUnchanged}");
                if (report.SourcesBlocked > 0) sb.AppendLine($"   Blocked:     {report.SourcesBlocked}");
                if (report.SourcesFailed > 0) sb.AppendLine($"   Failed:      {report.SourcesFailed}");
                sb.AppendLine();
            }

            sb.AppendLine("TABLE SUMMARY:");
            sb.AppendLine($"   Total:     {report.TotalEntities}");
            if (report.Passed > 0) sb.AppendLine($"   OK:        {report.Passed}");
            if (report.Teasers > 0) sb.AppendLine($"   Teaser:    {report.Teasers} (upgrade needed)");
            if (report.Skipped > 0) sb.AppendLine($"   Skipped:   {report.Skipped}");
            if (report.Failed > 0) sb.AppendLine($"   Failed:    {report.Failed}");
            sb.AppendLine();

            if (report.OrphansRemoved > 0 || report.LicensePurged > 0 || report.RegionPurged > 0)
            {
                sb.AppendLine("CLEANUP:");
                if (report.OrphansRemoved > 0) sb.AppendLine($"   Orphans removed:  {report.OrphansRemoved}");
                if (report.LicensePurged > 0) sb.AppendLine($"   License purged:   {report.LicensePurged}");
                if (report.RegionPurged > 0) sb.AppendLine($"   Region purged:    {report.RegionPurged}");
                sb.AppendLine();
            }

            if (report.Results.Count > 0)
            {
                sb.AppendLine("DETAILS:");
                foreach (var r in report.Results.Take(5))
                {
                    string tag = r.Success && !r.Skipped && !r.IsTeaser ? "OK" :
                                 r.IsTeaser ? "TEASER" :
                                 r.Skipped ? "SKIP" : "FAIL";
                    string rows = r.RowsIngested > 0 ? $" ({r.RowsIngested} rows)" : "";
                    sb.AppendLine($"   [{tag}] {r.EntityKey}{rows}");
                }
                if (report.Results.Count > 5)
                    sb.AppendLine($"   ... and {report.Results.Count - 5} more");
                sb.AppendLine();
            }

            sb.AppendLine(new string('-', 35));
            sb.AppendLine($"Duration: {report.Duration.TotalSeconds:F1}s");
            if (report.FinishedAt.HasValue)
                sb.AppendLine($"Completed: {report.FinishedAt.Value.ToLocalTime():dd MMM, hh:mm tt}");
            sb.AppendLine();
            sb.AppendLine("Click to sync again.");

            return sb.ToString();
        }

        // ============================================================
        // HELPERS
        // ============================================================

        private bool HasLocalData()
        {
            try { return GetDataTableCount() > 0; }
            catch (Exception ex) { Debug.WriteLine($"[WARN] DataCommand check failed: {ex.Message}"); return false; }
        }

        private int GetDataTableCount()
        {
            try { return _db.GetTableNames().Count(t => !t.StartsWith("_SYS_") && !t.StartsWith("sqlite_")); }
            catch (Exception ex) { Debug.WriteLine($"[WARN] DataCommand count failed: {ex.Message}"); return 0; }
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Unknown error";
            return s.Length <= max ? s : s.Substring(0, max) + "...";
        }

        // ============================================================
        // DISPOSE
        // ============================================================

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _cts?.Cancel();
            _cts?.Dispose();
            _gate.Dispose();
        }
    }
}