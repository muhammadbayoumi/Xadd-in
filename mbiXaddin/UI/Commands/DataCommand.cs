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
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Core.Logging;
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

        /// <summary>
        /// The consecutive-click window, shared so the five buttons throttle alike. The phrase and the
        /// log label are bound here, beside the button, rather than written at the call site.
        /// </summary>
        private readonly ClickThrottle _throttle =
            new ClickThrottle("synced your data", "Sync");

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

        // Single COM adapter for this button (7-A/14-A).
        private readonly RibbonButtonApplier _applier;

        // Cached count of user data tables. Recomputed only when the data-sync slice changes (13-A):
        // every SetDataSync creates a NEW DataSyncState instance, so reference inequality is a cheap,
        // reliable "data changed" signal. Unrelated notifications (icons/license/update) reuse it, so
        // RefreshUi no longer hits SQLite on every state notification.
        private int _cachedTableCount = -1;
        private DataSyncState _lastDataSyncRef;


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

            // Build the COM applier before the first render so RefreshUi can push through it.
            _applier = new RibbonButtonApplier(_splitBtn, _splitBtn.Name, _iconService, _logger);

            // Wire events, then initial render.
            _state.Changed += OnStateChanged;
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
            // 1. Retain a snapshot of the current state
            var snap = _state.Snapshot;

            // 2. Guard check: lane-scoped, matching the ENABLE path.
            //    DataButtonView.From decides this button's Enabled from the DATA lane alone (decision
            //    7-A), so gating the CLICK on the global IsBusy applied 7-A to the button's appearance
            //    and not to its behaviour: the data lane latches ready while the icon and asset lanes are
            //    still downloading, the button reads "Up to Date" and is clickable, and every click is
            //    discarded with only a log line until the slowest unrelated lane finishes. The same
            //    happened for the whole reconnect window via IsRecoveringNetwork.
            //    DataSync.Status == Running is the condition that actually matters, it already covers the
            //    reconnect resync (SyncManager publishes Running), and SyncManager single-flights every
            //    entry point regardless — so this is a race backstop, not the lock.
            if (snap.DataSync.Status == DataSyncStatus.Running)
            {
                _logger.LogWarning("Sync execution blocked — a sync is already in progress.", SourceName);
                return;
            }

            // 3. Entry guard (Semaphore): prevent multiple concurrent clicks
            if (!await _gate.WaitAsync(0))
            {
                // Was a bare return. A swallowed click with no trace is what the whole surface audit was
                // about — and on the Assets button it is what let 13 passes run before anyone noticed.
                _logger.LogWarning("Sync click ignored — this button is already working.", SourceName);
                return;
            }

            // THE GATE IS HELD FROM HERE. The try opens immediately after it is taken, so the finally
            // at the bottom is the ONE place that releases it — on every path, including the throttle
            // return just below. Each early return used to carry its own _gate.Release() call, which was
            // correct but left the next early return anyone adds one line away from leaking the gate and
            // killing the button for the rest of the Excel session. AssetCommand already does it this
            // way, and says why at its finally.
            try
            {
                // The gate stops OVERLAPPING clicks; it does not stop CONSECUTIVE ones. A sync against an
                // unchanged server finishes in well under a second, so without a throttle a user can re-run
                // a full metadata round trip as fast as they can click — which is exactly what the log
                // caught on the Assets button.
                if (_throttle.ShouldRefuse(out ClickRefusal refusal))
                {
                    _logger.LogWarning(refusal.LogMessage, SourceName);
                    DialogHelper.Say(refusal.Copy);
                    return;
                }

                _cts = new CancellationTokenSource();

                // 4. Most important step: switch the state to UserAction to allow background messages to appear in the status bar
                using (_state.BeginUserAction(BootLane.Data))
                // 5. Open a unified scope (Sync) that wraps all operations to ensure an immediate visual response for the user
                using (var scope = _statusBar.BeginScope("Sync"))
                {
                    _logger.LogInfo(">>> Manual data synchronization sequence started by user.", SourceName);
                    _state.SetDataSync(DataSyncStatus.Running);

                    // ── Phase One: connectivity check (Network) ──
                    scope.Update("Network", "Validating server connectivity...");

                    // 18-A: ConfigureAwait(TRUE), like AssetCommand, IconCommand and UpdateCommand. This
                    // continuation shows modal dialogs and ends in RefreshUi, which writes RibbonButton
                    // properties — COM calls into Excel's STA. On ConfigureAwait(false) all of that ran
                    // on a thread-pool thread: the offline box could appear behind Excel or hang, and
                    // the ribbon writes were cross-thread. Everything after this await touches UI.
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(true);

                    if (!_state.Snapshot.IsOnline)
                    {
                        _logger.LogWarning("Manual sync aborted: Internet connection required.", SourceName);

                        // Shared copy — one title, one tone, one closing sentence across the five.
                        DialogHelper.Say(CommandDialogCopy.Offline(
                            "sync your data",
                            "Your saved data stays available and fully usable."));
                        // Reset the state to Failed to disable the loading indicator on the button
                        _state.SetDataSync(DataSyncStatus.Failed, "No network connection.");
                        return;
                    }

                    // STAMP HERE: the run has PROCEEDED past the connectivity abort. IconCommand has always stamped here —
                    // only once a sync attempt actually goes ahead — and the other four stamped on entry, so a
                    // click turned away offline still started the clock and refused the user's next, legitimate
                    // click for a run that never happened. Worse, the refusal then said the button HAD just done
                    // the work. All five now stamp where the work begins.
                    _throttle.Stamp();

                    // ── Phase Two: identity and license verification (License) ──
                    try
                    {
                        _logger.LogInfo("Re-verifying license credentials before data ingestion...", SourceName);
                        scope.Update("Security", "Verifying license credentials with secure server...");
                        _state.SetLicense(LicenseSyncStatus.Running);

                        // License refresh is forced because the user requested a manual sync
                        // 18-A: TRUE — the continuation below writes the status bar and can raise a
                        // licence dialog. See the note on the Phase One await.
                        await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(true);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Non-fatal: License pre-check encountered an issue: {ex.Message}. Proceeding with cached state.", SourceName);
                    }
                    finally
                    {
                        // In a FINALLY, not the catch. This command writes another lane's state (it sets
                        // Running above), and CheckLicenseAsync has a no-throw, no-publish early return
                        // when connectivity drops mid-call — the one path a catch can never cover. The
                        // lane then stayed Running with nobody to clear it: btnSubscription disabled and
                        // reading "Checking License..." for the rest of the session, on a button the
                        // user never touched. SubscriptionCommand, the lane's own owner, already uses a
                        // finally for exactly this; this copy did not.
                        if (_state.Snapshot.LicenseCheck.Status == LicenseSyncStatus.Running)
                            _state.SetLicense(LicenseSyncStatus.Idle);
                    }

                    // ── Phase Three: actual data synchronization (Data Sync) ──
                    scope.Update("Metadata", "Synchronizing table definitions and checking for updates...");

                    // ✅ Update the _lastReport field directly to ensure the data reaches the Tooltip method
                    var lastReport = await _syncManager
                        .RunAsync(forceMetaRefresh: true, isUserAction: true, ct: _cts.Token)
                        // 18-A: TRUE — everything after this await writes the bar, the button and
                        // the dialogs. See the note on the Phase One await.
                        .ConfigureAwait(true);


                    // The verb comes from the SAME ladder the button label uses, so the bar and the
                    // button can no longer tell the user two different stories about one run. Selecting
                    // on !IsAborted alone wrote "Success (2.3s) — ... 3 failed" while the button beside
                    // it switched to "Sync Failed", both reading the same report.
                    if (lastReport != null)
                    {
                        // ToSnapshot maps the Infrastructure report onto the Core DTO the pure view
                        // consumes — the same boundary crossing SyncManager itself uses.
                        var outcome = DataButtonView.ReportView(BuildReportSummary(lastReport.ToSnapshot()));

                        if (lastReport.IsAborted)
                            _logger.LogWarning($"Sync aborted. Reason: {lastReport.FailReason}", SourceName);
                        else
                            _logger.LogInfo($"Manual sync completed. Details: {lastReport}", SourceName);

                        scope.Complete(
                            $"{outcome.Label} ({lastReport.Duration.TotalSeconds:F1}s) — {lastReport.ToStatusBarString()}");

                        // ToSnapshot crosses the Infrastructure -> Core boundary, the same mapping
                        // SyncManager uses to publish the report the button reads.
                        AnnounceOutcome(lastReport.ToSnapshot());
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInfo("Sync operation was cancelled by the user.", SourceName);
                _state.SetDataSync(DataSyncStatus.Idle);

                // Re-declared, because this catch sits OUTSIDE the using above: by the time it runs the
                // origin is back to Background and the status bar discards everything written under it.
                // This line was on screen for nobody.
                using (_state.BeginUserAction(BootLane.Data))
                    _statusBar.SetMessage("Sync cancelled.");
            }
            catch (ThreadAbortException)
            {
                _logger.LogWarning("Execution thread was aborted.", SourceName);
                Thread.ResetAbort();
            }
            catch (Exception ex)
            {
                // 7. Preserve the full error details in the logs for technical analysis
                _logger.LogError("Critical failure encountered during manual sync pipeline.", ex, SourceName);
                _state.SetDataSync(DataSyncStatus.Failed, ex.Message);

                // Show the error reason to the user in the status bar before it disappears (for
                // transparency). Same reason as the cancel branch above — this catch is outside the
                // user-action scope, so without re-declaring it the bar simply blanked and a failed sync
                // looked exactly like one that had finished and auto-cleared.
                using (_state.BeginUserAction(BootLane.Data))
                    _statusBar.SetMessage("Sync Failed", ex.Message);

                DialogHelper.Say(CommandDialogCopy.Failed("sync your data", ex.Message));
            }
            finally
            {
                // Clean up resources and release the lock to allow future syncs
                _cts?.Dispose();
                _cts = null;

                _gate.Release();

                // Force the UI to refresh immediately to reflect the new reports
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
            // No need for Post — AddinState.Notify guarantees execution on the UI Thread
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
                // Recompute the (relatively expensive) SQLite table count ONLY when the data-sync slice
                // actually changed (13-A). Other notifications reuse the cached value — no disk I/O per
                // notification.
                if (_cachedTableCount < 0 || !ReferenceEquals(snap.DataSync, _lastDataSyncRef))
                {
                    _cachedTableCount = GetDataTableCount();
                    _lastDataSyncRef = snap.DataSync;
                }
                bool hasLocalData = _cachedTableCount > 0;

                // The data button already gates its label on the DATA lane (dataReady) — this just
                // centralizes and makes that decision testable (3-A). This command is the SOLE owner of
                // splitbtnData.Enabled, so the view honours `blocked` itself.
                var view = DataButtonView.From(
                    blocked: snap.IsBlockedByRequiredUpdate,
                    dataReady: snap.IsDataReady,
                    running: snap.DataSync.Status == DataSyncStatus.Running,
                    online: snap.IsOnline,
                    failed: snap.DataSync.Status == DataSyncStatus.Failed,
                    hasLocalData: hasLocalData,
                    report: BuildReportSummary(snap.DataSync.LastReport));

                // SuperTip is the verbose, formatted tooltip — kept command-side. The applier writes
                // COM properties only when the visible output changed (14-A).
                _applier.Apply(view, BuildDataSuperTip(snap, _cachedTableCount, hasLocalData));
            }
            catch (Exception ex)
            {
                // Decision 6-A: log instead of swallowing, and do NOT force-enable the button — an
                // exception here must never unlock it (e.g. during a required-update block). The button
                // simply keeps its last good state until the next notification renders successfully.
                _logger.LogError("DataCommand.RefreshUi failed to render button state.", ex, SourceName);
            }
        }

        // ============================================================
        // VIEW-MODEL ADAPTERS
        // ============================================================


        /// <summary>
        /// Answers the click. This button was the quietest of the five: a completed sync said NOTHING —
        /// the label changed and the status bar auto-cleared after three seconds, so a user who looked
        /// away had no way to tell a finished sync from a click that never registered.
        ///
        /// It reads the SAME ladder as the label (ReportView), so the dialog, the caption and the status
        /// bar cannot tell three different stories about one run.
        /// </summary>
        private void AnnounceOutcome(DataSyncReport report)
        {
            if (report == null) return;

            var summary = BuildReportSummary(report);
            var outcome = DataButtonView.ReportView(summary);

            // A withheld run has its own explanation and is not a sync outcome at all.
            if (report.SyncWithheld)
            {
                DialogHelper.Say(new DialogCopy(
                    "Data not updated",
                    $"{CommandDialogCopy.Product} did not download anything because your licence could " +
                    "not be confirmed.\n\nYour saved data is here and fully usable — nothing was hidden " +
                    "or removed.\n\nClick again once you are signed in to sync.",
                    DialogTone.Warning));
                return;
            }

            if (report.IsAborted || report.Failed > 0)
            {
                DialogHelper.Say(CommandDialogCopy.Failed("sync your data",
                    report.Failed > 0
                        ? CommandDialogCopy.Count(report.Failed, "table") + " could not be updated."
                        : null));
                return;
            }

            if (report.SourcesSynced > 0)
            {
                DialogHelper.Say(CommandDialogCopy.Updated(
                    "data",
                    new[]
                    {
                        CommandDialogCopy.Detail("Updated", report.SourcesSynced, "source"),
                        CommandDialogCopy.Detail("Unchanged", report.SourcesUnchanged, "source"),
                        CommandDialogCopy.Detail("Not due yet", report.SourcesNotDue, "source"),
                        CommandDialogCopy.Detail("Could not be reached", report.SourcesDeferred, "source"),
                        CommandDialogCopy.Detail("Needs a higher plan", report.SourcesBlocked, "source"),
                        CommandDialogCopy.Detail("Tables", report.TotalEntities, "table"),
                    },
                    footer: "The new data is in your sheets immediately."));
                return;
            }

            // Nothing came down. The label already distinguishes WHY (Limited Access, Deferred, Current
            // Data) — the dialog carries the same word so the two agree, and the counts prove the check
            // actually ran rather than merely returning.
            DialogHelper.Say(CommandDialogCopy.UpToDate(
                "data",
                null,
                CommandDialogCopy.Count(report.TotalEntities, "table") + ", " + outcome.ScreenTip.ToLowerInvariant()));
        }

        /// <summary>Projects a DataSyncReport into the dependency-free summary the pure view consumes.</summary>
        private static DataReportSummary BuildReportSummary(DataSyncReport report)
        {
            if (report == null) return DataReportSummary.None;
            return new DataReportSummary(
                hasReport: true,
                isAborted: report.IsAborted,
                passed: report.Passed,
                failed: report.Failed,
                teasers: report.Teasers,
                sourcesSynced: report.SourcesSynced,
                sourcesUnchanged: report.SourcesUnchanged,
                sourcesBlocked: report.SourcesBlocked,
                sourcesNotDue: report.SourcesNotDue,
                sourcesDeferred: report.SourcesDeferred,
                syncWithheld: report.SyncWithheld);
        }

        /// <summary>
        /// Builds the verbose SuperTip. It mirrors the SAME state order as DataButtonView.From so the
        /// tooltip always matches the rendered label/screen-tip.
        /// </summary>
        private string BuildDataSuperTip(AddinSnapshot snap, int tableCount, bool hasLocalData)
        {
            if (snap.IsBlockedByRequiredUpdate)
                return "A required add-in update must be installed before data actions are available.";

            if (!snap.IsDataReady)
                return "Loading core services — data will sync automatically after license verification.";

            if (snap.DataSync.Status == DataSyncStatus.Running)
                return "Downloading and processing data from the server.\nCheck the Excel status bar for progress.";

            // Mirrors DataButtonView.From's ordering — the withheld branch sits above connectivity there
            // too. The first sentence is load-bearing: it answers "did you delete my data?" before the
            // user has to ask it.
            if (snap.DataSync.LastReport != null && snap.DataSync.LastReport.SyncWithheld)
                return hasLocalData
                    ? $"Your data is here and fully usable ({tableCount} tables) — nothing was hidden or removed.\n\n" +
                      "No NEW data was downloaded: your licence tier could not be confirmed, and syncing at the " +
                      "wrong tier would load the wrong set of tables.\n\n" +
                      "Click to verify your licence and sync now."
                    : "No data has been downloaded yet: your licence tier could not be confirmed, and syncing at " +
                      "the wrong tier would load the wrong set of tables.\n\n" +
                      "Click to verify your licence and sync now.";

            if (!snap.IsOnline)
            {
                if (!hasLocalData)
                    return "No connection and no local data yet.\n\n" +
                           "The add-in will sync automatically when you're back online — or click to retry now.";

                if (snap.DataSync.LastReport != null)
                {
                    string lastSync = snap.DataSync.LastReport.FinishedAt?.ToLocalTime()
                                          .ToString("dd MMM, hh:mm tt") ?? "earlier this session";
                    return $"Offline — using data synced earlier this session ({tableCount} tables, {lastSync}).\n\n" +
                           "Click to retry the connection.";
                }

                return $"Offline — using cached data from a previous session ({tableCount} tables); it may be outdated.\n\n" +
                       "The add-in will sync automatically when you're back online.";
            }

            if (snap.DataSync.Status == DataSyncStatus.Failed)
                return $"Sync failed: {Truncate(snap.DataSync.Error, 200)}\n\nClick to retry.";

            if (snap.DataSync.LastReport != null)
                return BuildReportTooltip(snap.DataSync.LastReport);

            if (hasLocalData)
                return "Connected — local cache is available. Click to sync with the server.";

            return "Connected — the add-in will sync automatically shortly, or click to start now.";
        }

        // ============================================================
        // TOOLTIP BUILDER
        // ============================================================

        private string BuildReportTooltip(DataSyncReport report)
        {
            var sb = new StringBuilder();

            // ONE ladder, not two. This headline used to classify the run three ways (aborted / issues /
            // success) against DataButtonView.ReportView's seven, so on four outcomes the tooltip
            // contradicted the label it was attached to: a run where every source was blocked labelled
            // the button "Limited Access" and opened its tooltip with "SYNC COMPLETED SUCCESSFULLY".
            // Same for Deferred, Up to Date and a withheld run. Asking the view for the headline makes
            // that impossible by construction — and it is the tested ladder.
            var outcome = DataButtonView.ReportView(BuildReportSummary(report));
            sb.AppendLine(outcome.Label.ToUpperInvariant());
            sb.AppendLine(outcome.ScreenTip);

            sb.AppendLine(new string('-', 35));

            if (report.TotalSources > 0)
            {
                sb.AppendLine("SOURCE BREAKDOWN:");
                if (report.SourcesSynced > 0) sb.AppendLine($"   Synced:      {report.SourcesSynced}");
                if (report.SourcesUnchanged > 0) sb.AppendLine($"   Unchanged:   {report.SourcesUnchanged}");
                if (report.SourcesNotDue > 0) sb.AppendLine($"   Not due:     {report.SourcesNotDue}");
                if (report.SourcesDeferred > 0) sb.AppendLine($"   Deferred:    {report.SourcesDeferred}");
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

            if (report.Entries.Count > 0)
            {
                sb.AppendLine("DETAILS:");
                foreach (var r in report.Entries.Take(5))
                {
                    string rows = r.RowsIngested > 0 ? $" ({r.RowsIngested} rows)" : "";
                    sb.AppendLine($"   [{r.StatusTag}] {r.EntityKey}{rows}");
                }
                if (report.Entries.Count > 5)
                    sb.AppendLine($"   ... and {report.Entries.Count - 5} more");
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

        /// <summary>
        /// Local table count, or -1 when it could not be read.
        /// <para>
        /// The failure used to go to Debug.WriteLine, which carries [Conditional("DEBUG")] and is
        /// therefore COMPILED OUT of the shipped build: in release the exception was not logged
        /// anywhere at all.
        /// </para>
        /// <para>
        /// It also returned 0, and 0 is a VALID count — so RefreshUi cached it and stopped asking, and a
        /// database that was unreadable for one moment made the ribbon claim "no local data" for the rest
        /// of the session. -1 is this class's existing "not computed yet" sentinel (see the field
        /// initialiser), so RefreshUi's `_cachedTableCount &lt; 0` check retries on the next render
        /// instead. The tooltip is unaffected either way: every place it interpolates the count sits
        /// behind hasLocalData, which is false for both 0 and -1.
        /// </para>
        /// </summary>
        private int GetDataTableCount()
        {
            // MOCK (#225 MF1 a, 2026-12-09; never merges): "nodata=1" draws a first run whose data was withheld.
            if (mbiXaddin.Core.UI.StudyMockLive.NoData) return 0;
            try { return _db.GetTableNames().Count(t => !t.StartsWith("_SYS_") && !t.StartsWith("sqlite_")); }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Local table count unavailable: {ex.Message}", SourceName);
                return -1;
            }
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