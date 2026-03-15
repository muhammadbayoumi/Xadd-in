/* ========================================================================================================
 * FILE: DataCommand.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * State-driven SplitButton command for data synchronization.
 * Owns ALL sync lifecycle — boot auto-sync, reconnect auto-sync, and manual sync.
 *
 * AUTO-SYNC TRIGGERS (silent, no dialogs):
 *   1. Boot completes (BootStatus → Ready) AND online
 *   2. Network reconnects AND never synced this session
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
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Security;
using Microsoft.Office.Tools.Ribbon;
using System;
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
        private readonly RibbonButton _btnForceRefresh;
        private readonly RibbonButton _btnDbInfo;

        // ── Services ──
        private readonly SyncManager _syncManager;
        private readonly ILicenseService _license;
        private readonly LocalDbManager _db;
        private readonly MetadataRegistry _registry;
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;

        // ── Internal State ──
        private readonly SynchronizationContext _uiContext;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private SyncReport _lastReport;
        private CancellationTokenSource _cts;
        private bool _syncedThisSession;

        // ── Transition Detection ──
        private BootStatus _prevBootStatus = BootStatus.Initializing;
        private bool _prevIsOnline;

        // ============================================================
        // CONSTRUCTOR
        // ============================================================

        public DataCommand(
            RibbonSplitButton splitButton,
            RibbonButton btnForceRefresh,
            RibbonButton btnDbInfo,
            SyncManager syncManager,
            ILicenseService license,
            LocalDbManager db,
            MetadataRegistry registry,
            INetworkMonitor network,
            IAddinState state,
            IStatusBarService statusBar,
            ILoggerService logger)
        {
            _splitBtn = splitButton ?? throw new ArgumentNullException(nameof(splitButton));
            _btnForceRefresh = btnForceRefresh;
            _btnDbInfo = btnDbInfo;
            _syncManager = syncManager ?? throw new ArgumentNullException(nameof(syncManager));
            _license = license ?? throw new ArgumentNullException(nameof(license));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            // Capture initial state for transition detection
            var snap = _state.Snapshot;
            _prevBootStatus = snap.SystemBootState;
            _prevIsOnline = snap.IsOnline;

            // Wire events
            _state.Changed += OnStateChanged;

            if (_btnForceRefresh != null)
                _btnForceRefresh.Click += async (s, e) => await ExecuteAsync(forceRefresh: true);

            if (_btnDbInfo != null)
                _btnDbInfo.Click += (s, e) => ShowDatabaseInfo();

            // Initial render
            RefreshUi(snap);
        }

        // ============================================================
        // PUBLIC: MANUAL SYNC (user click)
        // ============================================================

        /// <summary>
        /// Manual sync — network check → license re-check → full sync.
        /// </summary>
        public async Task ExecuteAsync(bool forceRefresh = false)
        {
            var snap = _state.Snapshot;

            if (snap.IsBusy || snap.DataSync.Status == DataSyncStatus.Running)
            {
                _logger.LogWarning("Sync blocked — system is busy.", SourceName);
                return;
            }

            if (!await _gate.WaitAsync(0)) return;
            _cts = new CancellationTokenSource();

            try
            {
                _state.SetDataSync(DataSyncStatus.Running);

                // ── 1. Network ──
                using (var scope = _statusBar.BeginScope("Network"))
                {
                    scope.Update("Connectivity", "Validating server access...");
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(false);
                }

                if (!_state.Snapshot.IsOnline)
                {
                    DialogHelper.ShowWarning(
                        "Internet connection is required to sync data.\n\n" +
                        "The system will use locally cached data if available.",
                        "Connection Required");
                    _state.SetDataSync(DataSyncStatus.Failed, "No network connection.");
                    return;
                }

                // ── 2. License re-check ──
                try
                {
                    _logger.LogInfo("Re-checking license before manual sync...", SourceName);
                    await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"License pre-check failed: {ex.Message}. Continuing.", SourceName);
                }

                // ── 3. Full sync (force metadata on manual click) ──
                _lastReport = await _syncManager
                    .RunAsync(forceMetaRefresh: true, ct: _cts.Token)
                    .ConfigureAwait(false);

                if (_lastReport != null && !_lastReport.IsAborted)
                    _syncedThisSession = true;

                _state.SetDataSync(DataSyncStatus.Succeeded);
                _logger.LogInfo($"Manual sync complete: {_lastReport}", SourceName);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInfo("Sync cancelled.", SourceName);
                _state.SetDataSync(DataSyncStatus.Idle);
            }
            catch (ThreadAbortException) { Thread.ResetAbort(); }
            catch (Exception ex)
            {
                _logger.LogError("Sync execution failed.", ex, SourceName);
                _state.SetDataSync(DataSyncStatus.Failed, ex.Message);
            }
            finally
            {
                if (_state.Snapshot.DataSync.Status == DataSyncStatus.Running)
                    _state.SetDataSync(DataSyncStatus.Succeeded);

                _cts?.Dispose();
                _cts = null;
                _gate.Release();
            }
        }

        // ============================================================
        // PRIVATE: SILENT AUTO-SYNC (boot + reconnect)
        // ============================================================

        /// <summary>
        /// Silent sync — no dialogs, no license force-refresh, no force metadata.
        /// Uses cached license from Bootstrapper Stage 3a.
        /// </summary>
        private async Task RunSilentSyncAsync()
        {
            if (!await _gate.WaitAsync(0)) return; // another sync is running

            try
            {
                _logger.LogInfo("Silent auto-sync starting...", SourceName);
                _state.SetDataSync(DataSyncStatus.Running);

                _lastReport = await _syncManager
                    .RunAsync(forceMetaRefresh: false)
                    .ConfigureAwait(false);

                if (_lastReport != null && !_lastReport.IsAborted)
                    _syncedThisSession = true;

                _state.SetDataSync(DataSyncStatus.Succeeded);
                _logger.LogInfo($"Silent auto-sync complete: {_lastReport}", SourceName);
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"Silent auto-sync failed: {ex.Message}. Non-fatal.", SourceName);
                _state.SetDataSync(DataSyncStatus.Failed, ex.Message);
            }
            finally
            {
                if (_state.Snapshot.DataSync.Status == DataSyncStatus.Running)
                    _state.SetDataSync(DataSyncStatus.Idle);

                _gate.Release();
            }
        }

        // ============================================================
        // STATE CHANGE HANDLER (transition detection)
        // ============================================================

        private void OnStateChanged(AddinSnapshot snap)
        {
            // ── Detect transitions that trigger auto-sync ──
            DetectAutoSyncTriggers(snap);

            // ── Update UI ──
            if (_uiContext != null)
                _uiContext.Post(s => RefreshUi((AddinSnapshot)s), snap);
            else
                RefreshUi(snap);
        }

        private void DetectAutoSyncTriggers(AddinSnapshot snap)
        {
            // ── Trigger 1: Boot just completed + online → auto-sync ──
            bool bootJustCompleted = _prevBootStatus == BootStatus.Initializing
                                  && snap.SystemBootState == BootStatus.Ready;

            if (bootJustCompleted && snap.IsOnline && !_syncedThisSession)
            {
                _prevBootStatus = snap.SystemBootState;
                _prevIsOnline = snap.IsOnline;
                _logger.LogInfo("Boot completed + online → triggering auto-sync.", SourceName);
                Task.Run(() => RunSilentSyncAsync());
                return;
            }

            // ── Trigger 2: Network reconnected + never synced → auto-sync ──
            bool wasOffline = !_prevIsOnline;
            bool nowOnline = snap.IsOnline;
            bool justReconnected = wasOffline && nowOnline;

            if (justReconnected
                && !_syncedThisSession
                && snap.SystemBootState == BootStatus.Ready
                && snap.DataSync.Status != DataSyncStatus.Running)
            {
                _prevBootStatus = snap.SystemBootState;
                _prevIsOnline = snap.IsOnline;
                _logger.LogInfo("Network reconnected + never synced → triggering auto-sync.", SourceName);
                Task.Run(() => RunSilentSyncAsync());
                return;
            }

            // ── Update tracking state ──
            _prevBootStatus = snap.SystemBootState;
            _prevIsOnline = snap.IsOnline;
        }

        // ============================================================
        // UI RENDERING
        // ============================================================

        private void RefreshUi(AddinSnapshot snap)
        {
            if (_splitBtn == null) return;

            try
            {
                // ═══════════════════════════════════════
                // LABEL: "Data" (disabled)
                // ═══════════════════════════════════════
                if (snap.SystemBootState == BootStatus.Initializing)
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
                    else if (_syncedThisSession)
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

                if (_lastReport != null)
                {
                    RenderOnlineWithReport(_lastReport);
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
            _splitBtn.Label = label;
            _splitBtn.ScreenTip = screenTip;
            _splitBtn.SuperTip = superTip;
            _splitBtn.Enabled = enabled;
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
            string lastSync = _lastReport?.FinishedAt?.ToLocalTime().ToString("dd MMM, hh:mm tt")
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
        // DATABASE INFO (future menu item)
        // ============================================================

        private void ShowDatabaseInfo()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("DATABASE DIAGNOSTICS");
                sb.AppendLine(new string('=', 40));
                sb.AppendLine();
                sb.AppendLine($"Connected: {_db.IsConnected}");
                sb.AppendLine($"Diagnostics: {_db.GetDiagnostics()}");
                sb.AppendLine();

                var tables = _db.GetTableNames();
                var dataTables = tables.Where(t => !t.StartsWith("_SYS_") && !t.StartsWith("sqlite_")).ToList();

                sb.AppendLine($"System tables: {tables.Count(t => t.StartsWith("_SYS_"))}");
                sb.AppendLine($"Data tables:   {dataTables.Count}");
                sb.AppendLine();

                if (dataTables.Count > 0)
                {
                    sb.AppendLine("DATA TABLES:");
                    foreach (var table in dataTables)
                    {
                        try
                        {
                            var count = _db.ExecuteScalar($"SELECT COUNT(*) FROM [{table}];");
                            sb.AppendLine($"   {table}: {count} rows");
                        }
                        catch { sb.AppendLine($"   {table}: (error)"); }
                    }
                    sb.AppendLine();
                }

                sb.AppendLine($"Registry: {_registry.Count} context(s)");
                sb.AppendLine($"Session synced: {_syncedThisSession}");

                if (_lastReport != null)
                {
                    sb.AppendLine();
                    sb.AppendLine($"LAST SYNC: {_lastReport}");
                }

                DialogHelper.ShowInfo(sb.ToString(), "Database Information");
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError($"Failed to read database:\n{ex.Message}", "Error");
            }
        }

        // ============================================================
        // HELPERS
        // ============================================================

        private bool HasLocalData()
        {
            try { return GetDataTableCount() > 0; }
            catch { return false; }
        }

        private int GetDataTableCount()
        {
            try { return _db.GetTableNames().Count(t => !t.StartsWith("_SYS_") && !t.StartsWith("sqlite_")); }
            catch { return 0; }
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