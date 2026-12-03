/* ========================================================================================================
 * FILE: SyncManager.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * PIPELINE:
 *   RunAsync()
 *     ├─ STEP 1: Network check
 *     ├─ STEP 2: SyncMetadata (fetches from Google Sheets → SQLite TIER-1 → Registry)
 *     ├─ STEP 3: Reconcile (the brain — compares Registry vs SQLite vs User context)
 *     │    ├─ 3a: Orphan cleanup       (tables/sources deleted from server)
 *     │    ├─ 3b: Orphan source states  (deleted/renamed sources)
 *     │    ├─ 3c: License enforcement   (tier change or expiry)
 *     │    ├─ 3d: Region enforcement    (user or source region change)
 *     │    └─ 3e: Schema drift          (handled per-entity in DataIngestionService)
 *     └─ STEP 4: Ingest (only entities that passed reconciliation)
 *
 * PRINCIPLE:
 *   After metadata sync, Registry = single source of truth.
 *   SQLite must be a perfect mirror — no orphans, no stale data, no unauthorized data.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Core.Security;

namespace mbiXaddin.Infrastructure.Services
{

    // ============================================================
    // SYNC MANAGER
    // ============================================================

    // Split across files (god-class decomposition #10): STEP 3 (the reconciliation engine —
    // Reconcile/CleanOrphan*/Enforce*) lives in SyncManager.Reconcile.cs. Same class.
    public partial class SyncManager
    {
        private const string SourceName = "SyncManager";

        private readonly ILoggerService _log;
        private readonly IStatusBarService _statusBar;
        private readonly IAddinState _addinState;
        private readonly INetworkMonitor _network;
        private readonly MetadataOrchestrator _metaOrchestrator;
        private readonly IMetadataRegistry _registry;
        private readonly DataIngestionService _ingestion;
        private readonly ValidationOrchestrator _validator;
        private readonly LocalDbManager _db;
        private readonly ISecurityContext _security;
        private readonly DownloadEngine _download;
        private readonly ILicenseService _license;

        // STEP 3 of the pipeline, extracted into a focused, testable collaborator (arch review T3).
        private readonly ReconciliationExecutor _reconciler;

        private int _isRunning = 0;

        public SyncManager(
            ILoggerService log,
            IStatusBarService statusBar,
            IAddinState addinState,
            INetworkMonitor network,
            MetadataOrchestrator metaOrchestrator,
            IMetadataRegistry registry,
            DataIngestionService ingestion,
            ValidationOrchestrator validator,
            LocalDbManager db,
            ISecurityContext security,
            DownloadEngine download,
            ILicenseService license)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _addinState = addinState ?? throw new ArgumentNullException(nameof(addinState));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _metaOrchestrator = metaOrchestrator ?? throw new ArgumentNullException(nameof(metaOrchestrator));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _ingestion = ingestion ?? throw new ArgumentNullException(nameof(ingestion));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _security = security ?? throw new ArgumentNullException(nameof(security));
            _download = download ?? throw new ArgumentNullException(nameof(download));
            _license = license ?? throw new ArgumentNullException(nameof(license));

            // _db is the LocalDbManager (IReconcileStore) and _download is the DownloadEngine
            // (ILibraryFileCleaner) — the reconciliation engine sees only the narrow slices it needs.
            _reconciler = new ReconciliationExecutor(_log, _db, _registry, _security, _download);
        }

        // ============================================================
        // PUBLIC API — thin shims over the single coordinator (defect #10)
        // ============================================================

        /// <summary>
        /// Full sync. Used by the boot/reconnect callers and DataCommand. DataCommand runs its own
        /// UI-rich pre-flight (offline dialog, license status), so the coordinator's pre-flight is
        /// suppressed here (includePreflight: false) to avoid probing/re-checking twice.
        /// </summary>
        public async Task<SyncReport> RunAsync(
            bool forceMetaRefresh = false,
            bool isUserAction = false,
            CancellationToken ct = default)
            => (await ExecuteAsync(
                    SyncRequest.FullSync(isUserAction, forceMetaRefresh, includePreflight: false), ct)
                .ConfigureAwait(false)).Report;

        /// <summary>
        /// Per-entity "Update Table" sync. Routes through the coordinator with the SAME pre-flight as a
        /// full user sync (defect #10), so it picks up a tier change instead of ingesting at a stale tier.
        /// </summary>
        public async Task<EntitySyncResult> SyncEntityAsync(string entityKey, CancellationToken ct = default)
            => (await ExecuteAsync(SyncRequest.Entity(entityKey), ct).ConfigureAwait(false)).Entity;

        // ============================================================
        // COORDINATOR (defect #10) — sole owner of single-flight + pre-flight + dispatch
        // ============================================================

        public async Task<SyncOutcome> ExecuteAsync(SyncRequest request, CancellationToken ct = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.Kind == SyncKind.Entity && string.IsNullOrWhiteSpace(request.EntityKey))
                throw new ArgumentNullException(nameof(request), "Entity sync requires an EntityKey.");

            // Single-flight guard shared by EVERY entry point: a manual per-entity sync must never run
            // concurrently with a full sync (or another entity sync) — both write the same SQLite tables
            // and _SYS_SYNC_STATE, so overlapping runs risk interleaved writes and stale state snapshots.
            if (Interlocked.CompareExchange(ref _isRunning, 1, 0) != 0)
            {
                _log.LogWarning($"Sync already running. Ignored ({request.Kind}).", SourceName);
                return SyncOutcome.Busy(request);
            }

            try
            {
                // ── Shared pre-flight (defect #10): probe + license re-check, driven by the request so the
                //    full-sync and Update-Table paths can no longer diverge. Callers react to WasOffline.
                bool online = _network.Current.IsOnline;
                if (request.ProbeNetwork)
                {
                    await _network.RequestProbeAsync(userInvoked: request.IsUserAction).ConfigureAwait(false);
                    online = _network.Current.IsOnline;
                }

                if (request.RecheckLicense && online)
                {
                    try
                    {
                        await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        // Non-fatal: proceed on the cached license state (mirrors DataCommand's policy).
                        _log.LogWarning($"License re-check before sync was non-fatal: {ex.Message}", SourceName);
                    }
                }

                if (request.Kind == SyncKind.Entity)
                {
                    var entityResult = await RunEntitySyncCoreAsync(
                        request.EntityKey, request.IsUserAction, ct).ConfigureAwait(false);
                    return SyncOutcome.ForEntity(entityResult, !online);
                }

                var full = await RunFullSyncCoreAsync(
                    request.ForceMetaRefresh, request.IsUserAction, ct).ConfigureAwait(false);
                return SyncOutcome.ForFull(full, !online);
            }
            finally
            {
                Interlocked.Exchange(ref _isRunning, 0);
            }
        }

        // ============================================================
        // FULL SYNC CORE
        // ============================================================

        private async Task<SyncReport> RunFullSyncCoreAsync(
            bool forceMetaRefresh,
            bool isUserAction,
            CancellationToken ct)
        {
            var report = new SyncReport { IsUserAction = isUserAction };

            using (var scope = _statusBar.BeginScope("Sync"))
            {
                _addinState.SetDataSync(DataSyncStatus.Running);

                try
                {
                    // ── STEP 1: Network ──
                    scope.Update(SourceName, "Checking network...");
                    report.WasOnline = _network.Current.IsOnline;

                    if (!report.WasOnline)
                    {
                        _log.LogWarning("No network. Attempting offline load.", SourceName);
                        bool offline = await TryOfflineLoadAsync().ConfigureAwait(false);
                        report.MetadataSynced = false;

                        // Every exit from here MUST publish a terminal status. SetDataSync(Running) was
                        // published above, and this return used to skip it — leaving the Data button
                        // frozen on "Syncing Data..." and DISABLED until a boot-timeout cleanup happened
                        // to rescue it, or for the whole session if none did.
                        report.Complete();

                        if (!offline)
                        {
                            report.FailReason = "No network and no local data.";
                            _addinState.SetDataSync(DataSyncStatus.Failed, report.FailReason, report.ToSnapshot());
                            scope.Complete("Offline — no data");
                        }
                        else
                        {
                            // Idle, not Succeeded: the cache was loaded, but nothing was synced, and
                            // Succeeded would tell the stale-entity notifier a real run had happened.
                            _addinState.SetDataSync(DataSyncStatus.Idle, null, report.ToSnapshot());
                            scope.Complete("Loaded from local storage");
                        }
                        return report;
                    }

                    ct.ThrowIfCancellationRequested();

                    // ── STEP 2: Metadata ──
                    // Heal-pending pre-check: a registry loaded from the SQLite TTL-cache has NO
                    // SOURCE_URIs (they are deliberately excluded from persistence), so it can serve
                    // reads but can never DOWNLOAD. If any source needs a (re)download this run — a
                    // tier-stale stamp awaiting the defect-② heal, or a registered source with no
                    // sync state — the metadata MUST come from a live fetch, or the download would
                    // fail with an empty URL until the TTL expires. Within the TTL window these are
                    // the only download triggers (VERSION_TAG/schema can't change without a metadata
                    // change), so the check is complete.
                    if (!forceMetaRefresh)
                    {
                        string pendingDownload = FindPendingDownloadReason();
                        if (pendingDownload != null)
                        {
                            forceMetaRefresh = true;
                            _log.LogInfo(
                                $"Forcing live metadata fetch: {pendingDownload} — the cached registry holds no download URLs.",
                                SourceName);
                        }
                    }

                    scope.Update(SourceName, "Syncing metadata...");
                    MetadataOutcome metaOutcome = await SyncMetadataAsync(forceMetaRefresh, scope).ConfigureAwait(false);
                    report.MetadataSynced = metaOutcome != MetadataOutcome.Failed;

                    // Whether a source with no link is a publishing defect (live sheet, empty cell) or a
                    // cache artefact that the next live fetch heals (SourceRetryPolicy).
                    bool metadataLive = metaOutcome == MetadataOutcome.Fresh;

                    if (metaOutcome == MetadataOutcome.Failed || _registry.Count == 0)
                    {
                        // Terminal status required here too — same frozen-button trap as the offline
                        // return above.
                        report.FailReason = "Metadata sync failed or empty.";
                        report.Complete();
                        _addinState.SetDataSync(DataSyncStatus.Failed, report.FailReason, report.ToSnapshot());
                        scope.Complete("Metadata unavailable");
                        return report;
                    }

                    ct.ThrowIfCancellationRequested();

                    // ── STEP 3: RECONCILE ──
                    // Build the safety gate BEFORE any destructive step. Destructive reconciliation only
                    // runs on a positively-verified source of truth:
                    //   • licenseVerified — SecurityContext.IsTierVerified: true ONLY when a signed live
                    //     server response was applied THIS session. It has exactly one writer
                    //     (LicenseService.ApplyNewProfile), so — unlike AddinState.LicenseCheck.Status,
                    //     which several UI commands also write — no status-setter can spoof the gate.
                    //     CachedGrace (signed offline proof) grants READ access but never enforcement.
                    //   • metadataFresh — the Registry was rebuilt from a live fetch, not a stale SQLite
                    //     fallback, so it is authoritative enough to drive orphan deletion.
                    // The tier is captured ONCE here and reused for reconcile + ingest selection, so a
                    // license verdict landing mid-run cannot split the run across two different tiers.
                    bool licenseVerified = _security.IsTierVerified;
                    var tierNow = _security.GetCurrentTier();
                    var gate = new ReconciliationGate(licenseVerified, metaOutcome == MetadataOutcome.Fresh);
                    report.LicenseUnverified = !gate.LicenseVerified;
                    report.LicenseCachedGrace = _security.Verification == TierVerification.CachedGrace;
                    report.MetadataStale = !gate.MetadataFresh;

                    // Captured HERE, with the tier and for the same reason: one run, one trust decision.
                    // Sampling it at the point of use would let a verdict landing mid-run ingest under a
                    // trust level the reconcile above never saw.
                    bool withholdIngestion =
                        IngestionTrustPolicy.ShouldWithholdIngestion((int)_security.Verification);

                    scope.Update(SourceName, "Reconciling...");
                    _reconciler.Reconcile(report, gate, tierNow, metaOutcome);

                    ct.ThrowIfCancellationRequested();

                    // ── STEP 3b: INGESTION TRUST ──
                    // Nobody has answered for this device — no signed verdict this session and no valid
                    // signed offline proof — so the kernel is sitting on the Free safe default. That
                    // default is right for READS and wrong for a WRITE: GetVisible(Free) below would
                    // select the wrong table subset and stamp every row with a tier nobody confirmed.
                    //
                    // Placed AFTER metadata and reconcile on purpose. Both are tier-independent (the
                    // registry stores every entity with its own REQUIRED_TIER and filters at read time;
                    // orphan cleanup walks GetAll()), they are what keeps the ribbon populated, and the
                    // destructive steps are already closed because ReconciliationGate fails closed
                    // without a verified licence. Only the tier-dependent write stops here.
                    //
                    // Idle, NOT Succeeded: nothing failed, but nothing was ingested either, and
                    // Succeeded drives the stale-entity notifier (NotificationUi.OnStateChanged), which
                    // would drain the record of what the user has touched on behalf of a run that
                    // touched nothing. Idle also clears Running, so the button does not freeze — the
                    // defect the offline return above still has.
                    if (withholdIngestion)
                    {
                        report.SyncWithheld = true;
                        report.Complete();

                        _log.LogWarning(
                            "Ingestion WITHHELD: the licence tier is unknown (no verified verdict this " +
                            "session and no valid signed offline proof). Cached data stays fully readable; " +
                            "nothing new was ingested and nothing was removed.", SourceName);

                        _addinState.SetDataSync(DataSyncStatus.Idle, null, report.ToSnapshot());
                        scope.Complete($"Held — {report.ToStatusBarString()}");
                        return report;
                    }

                    // ── STEP 4: Ingest ──
                    var contexts = _registry.GetVisible(tierNow);
                    int total = contexts.Count;
                    int done = 0;

                    _log.LogInfo($"Starting ingestion: {total} entities.", SourceName);

                    // Progress to the shared state, once per finished entity. The status-bar scope above is
                    // silent during boot, so this is the only way the first-run setup bar learns how far the
                    // data lane has got (issue #30). Low frequency by nature: one publish per table.
                    _addinState.SetDataSyncProgress(total, 0);

                    foreach (var context in contexts)
                    {
                        ct.ThrowIfCancellationRequested();
                        done++;
                        scope.Update(SourceName,
                            $"[{done}/{total}] {context.DisplayName ?? context.EntityKey}");

                        report.Add(await IngestEntitySafeAsync(context, scope, isUserAction, metadataLive, ct).ConfigureAwait(false));
                        _addinState.SetDataSyncProgress(total, done);
                    }

                    // ── STEP 5: Complete ──
                    // Stamp the finish time BEFORE snapshotting. ToSnapshot copies FinishedAt and
                    // Duration, and the finally block below used to be the first thing to set them —
                    // so every snapshot the UI ever received carried FinishedAt = null and
                    // Duration = 0, which is also why the status bar always read "Done (0.0s)".
                    // Complete() is set-once, so the finally call still covers the paths that never
                    // get here and cannot overwrite this stamp.
                    report.Complete();

                    _addinState.SetDataSync(
                        report.Failed == 0 ? DataSyncStatus.Succeeded : DataSyncStatus.Failed,
                        report.Failed > 0 ? $"{report.Failed} failed." : null,
                        report.ToSnapshot());   // map Infrastructure SyncReport -> Core DataSyncReport at the boundary

                    scope.Complete($"Done ({report.Duration.TotalSeconds:F1}s) — {report.ToStatusBarString()}");
                    _log.LogInfo(report.ToString(), SourceName);
                }
                catch (OperationCanceledException)
                {
                    report.FailReason = "Cancelled.";
                    _addinState.SetDataSync(DataSyncStatus.Failed, "Cancelled");
                    scope.Complete("Cancelled");
                }
                catch (Exception ex)
                {
                    report.FailReason = ex.Message;
                    _addinState.SetDataSync(DataSyncStatus.Failed, ex.Message);
                    _log.LogError("Unhandled exception.", ex, SourceName);
                    scope.Complete("Sync failed");
                }
                finally
                {
                    report.Complete();
                }
            }

            return report;
        }

        // ============================================================
        // ENTITY SYNC CORE ("Update Table")
        // ============================================================

        private async Task<EntitySyncResult> RunEntitySyncCoreAsync(
            string entityKey, bool isUserAction, CancellationToken ct)
        {
            // Built BEFORE the work, not after. SyncReport stamps StartedAt in its field initializer and
            // Duration is FinishedAt - StartedAt, so constructing it once everything was already done
            // made every "Update Table" tooltip read "0.0s" regardless of how long the ingest took.
            //
            // MetadataSynced now records the decision made on the next line rather than re-reading
            // connectivity afterwards — it means "a metadata refresh was attempted", which is what the
            // tooltip claims, and a connection dropping mid-run no longer rewrites history.
            bool online = _network.Current.IsOnline;
            var report = new SyncReport { IsUserAction = isUserAction, MetadataSynced = online };

            // Defect #2: "Update Table" must see the latest PUBLISHED version, not a possibly-stale
            // cached registry. Refresh metadata LIVE first (the SYS_* sheets are interlinked, so the
            // whole registry is rebuilt), THEN look up the entity. Offline/failed refresh falls back
            // to the cached registry inside SyncMetadataAsync, so the button still ingests what it has.
            if (online)
            {
                using (var metaScope = _statusBar.BeginScope("Refreshing metadata..."))
                    await SyncMetadataAsync(force: true, metaScope).ConfigureAwait(false);
            }

            var context = _registry.Get(entityKey);
            if (context == null)
                return new EntitySyncResult
                { EntityKey = entityKey, Skipped = true, FailReason = "Not in registry." };

            // Same trust rule as the full sync. This path never consulted the security kernel at all, so
            // guarding only the full sync would leave one "Update Table" click able to write the very
            // subset the rule exists to prevent. The metadata refresh above is tier-independent and has
            // already run, so the table's definition is still current — only the row write stops.
            // This text reaches the user verbatim in a dialog (ActionRouter), so it reads as English.
            if (IngestionTrustPolicy.ShouldWithholdIngestion((int)_security.Verification))
            {
                _log.LogWarning(
                    $"Update Table WITHHELD for '{entityKey}': the licence tier is unknown. " +
                    "The table keeps its cached data.", SourceName);

                return new EntitySyncResult
                {
                    EntityKey = entityKey,
                    Skipped = true,
                    FailReason = "Your licence could not be confirmed, so this table was not updated. " +
                                 "It still shows its cached data and will update once the licence verifies."
                };
            }

            EntitySyncResult result;
            using (var scope = _statusBar.BeginScope(context.DisplayName ?? entityKey))
                result = await IngestEntitySafeAsync(context, scope, ct: ct).ConfigureAwait(false);

            // "Update Table" used to finish without telling the state anything — SetDataSync is only
            // called by the full-sync path — so the ribbon never learned a sync had happened and the
            // data button kept whatever it last showed. Reported here as a one-entity run; the caller's
            // IsUserAction is what keeps the staleness notice quiet for a click (they asked for this
            // update) while a future background caller would still be reported honestly.
            report.Add(result);
            report.Complete();

            _addinState.SetDataSync(
                result.Success ? DataSyncStatus.Succeeded : DataSyncStatus.Failed,
                result.Success ? null : result.FailReason,
                report.ToSnapshot());

            return result;
        }

        // ============================================================
        // STEP 2: METADATA
        // ============================================================

        private async Task<MetadataOutcome> SyncMetadataAsync(bool force, IStatusScope scope)
        {
            try
            {
                // A live server fetch is authoritative (Fresh); a 24h-TTL cache hit is NOT (Cached).
                // Only Fresh opens the destructive orphan-cleanup gate downstream (defect #1).
                var origin = await _metaOrchestrator.SyncMetadataAsync(force, scope).ConfigureAwait(false);
                return origin == MetadataOrigin.Live ? MetadataOutcome.Fresh : MetadataOutcome.Cached;
            }
            catch (MetadataFetchException fetchEx)
            {
                // Expected degraded mode (network/degenerate fetch, real cause in the message) —
                // a warning, not an error: the cache fallback below is the designed behaviour.
                _log.LogWarning($"Metadata not refreshed: {fetchEx.Message}", SourceName);
                return await LoadMetadataFallbackAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogError("MetadataOrchestrator failed.", ex, SourceName);
                return await LoadMetadataFallbackAsync().ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Returns a human-readable reason when some source will need a DOWNLOAD this run (so the
        /// registry must be live-fetched, never the URL-less SQLite cache), or null when every
        /// source can be served by skip decisions alone. Read-only and fail-open: any error here
        /// just means "no forced refresh", never a blocked sync.
        /// </summary>
        private string FindPendingDownloadReason()
        {
            try
            {
                var tierNow = _security.GetCurrentTier();
                bool verified = _security.IsTierVerified;
                var states = _db.GetAllSyncStates();

                // (a) Tier-stale stamps: the defect-② heal will force a re-download.
                foreach (var kvp in states)
                {
                    var s = kvp.Value;
                    if (string.IsNullOrEmpty(s.EntityKey) || s.EntityKey.StartsWith("_")) continue;
                    if (!string.Equals(s.SyncStatus, "SYNCED", StringComparison.OrdinalIgnoreCase)) continue;

                    int? storedWeight = s.TierWeight();

                    if (IngestionSkipPolicy.ShouldForceResync(storedWeight, (int)tierNow, verified))
                        return $"tier-stale rows pending heal ({s.EntityKey}/{s.SourceKey}: " +
                               $"stored '{s.UserTier ?? "NULL"}' → '{tierNow}')";
                }

                // (c) A verified REGION change: EnforceRegion (STEP 3) will truncate the
                //     mismatched tables AFTER the metadata decision was already made, so their
                //     re-download must be anticipated HERE — otherwise the purged tables stay
                //     empty until the next sync (the TTL-cached registry has no URLs). Mirrors
                //     EnforceRegion's own comparison exactly (null baseline = first run, no-op).
                if (verified)
                {
                    string storedRegion = _db.GetSyncState(ReconciliationExecutor.RegionStateKey)?.SourceVersion;
                    string currentRegion = _reconciler.GetCurrentUserRegion();
                    if (!string.IsNullOrEmpty(storedRegion) &&
                        !string.Equals(storedRegion, currentRegion, StringComparison.OrdinalIgnoreCase))
                        return $"verified region change pending enforcement ('{storedRegion}' → '{currentRegion}')";
                }

                // (b) A visible ACTIVE source with no SYNCED state needs its FIRST download (e.g.
                //     after the ReplaceAll-coherence cleanup) — impossible without a live URL.
                var syncedPairs = new HashSet<string>(
                    states.Values
                        .Where(v => string.Equals(v.SyncStatus, "SYNCED", StringComparison.OrdinalIgnoreCase))
                        .Select(v => ReconciliationExecutor.FormatPair(v.EntityKey, v.SourceKey)),
                    StringComparer.OrdinalIgnoreCase);

                foreach (var ctx in _registry.GetVisible(tierNow))
                    foreach (var src in ctx.Sources)
                        if (src.IS_ACTIVE && string.IsNullOrEmpty(src.SOURCE_URI) &&
                            !syncedPairs.Contains(ReconciliationExecutor.FormatPair(ctx.EntityKey, src.SOURCE_KEY)))
                            return $"'{ctx.EntityKey}/{src.SOURCE_KEY}' has never synced and the cached registry has no URL for it";

                return null;
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Heal-pending pre-check failed: {ex.Message}", SourceName);
                return null;
            }
        }

        private async Task<MetadataOutcome> LoadMetadataFallbackAsync()
        {
            try
            {
                bool loaded = await Task.Run(() => _metaOrchestrator.LoadFromSqlite()).ConfigureAwait(false);
                // Fallback loaded the LAST-KNOWN metadata from SQLite: usable for reads, but NOT a
                // fresh server truth — so reconciliation must not treat it as authoritative (no
                // orphan deletion). Returning Stale (not Fresh) is what enforces that downstream.
                if (loaded) _log.LogWarning("Fallback: loaded from SQLite (stale metadata).", SourceName);
                return loaded ? MetadataOutcome.Stale : MetadataOutcome.Failed;
            }
            catch (Exception fallbackEx)
            {
                // Never swallow the fallback failure: SQLite corruption / disk / permission errors
                // must be observable, otherwise this returns the same value as a handled failure and
                // root-cause analysis becomes impossible.
                _log.LogError("Fallback LoadFromSqlite also failed.", fallbackEx, SourceName);
                return MetadataOutcome.Failed;
            }
        }

        // ============================================================
        // STEP 4: INGEST
        // ============================================================

        private async Task<EntitySyncResult> IngestEntitySafeAsync(
                    TableMetadataContext context, IStatusScope scope, bool isUserAction = false,
                    bool metadataLive = false, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();

            // ── Per-entity sync (diagnostics go to the developer log) ──
            {
                // ── Validation ──
                var report = _validator.ValidateContext(context);

                // ── Surface each validation finding to the developer log ──
                // ValidateContext catches CROSS-entity issues that single-entity Validate()
                // cannot (e.g. a column mapping referencing a missing data source); each finding
                // is written to the dev log via the shared ValidationLogBridge.
                LogValidationFindings(report, context.EntityKey);

                if (!report.IsValid)
                {
                    _log.LogWarning(
                        $"Entity '{context.EntityKey}' failed validation with {report.ErrorCount} error(s) and {report.WarningCount} warning(s) — sync skipped.",
                        SourceName);

                    return new EntitySyncResult
                    {
                        EntityKey = context.EntityKey,
                        Skipped = true,
                        FailReason = $"Validation: {report.ErrorCount} error(s)"
                    };
                }

                if (report.WarningCount > 0)
                    _log.LogWarning(
                        $"Entity '{context.EntityKey}' passed validation with {report.WarningCount} warning(s).",
                        SourceName);

                try
                {
                    _log.LogDebug($"Starting ingestion for '{context.EntityKey}' " +
                        $"({context.Sources.Count} source(s), {context.Columns.Count} column(s)).", SourceName);

                    var results = await _ingestion
                        .IngestEntityAsync(context, scope, forceSync: false, isUserAction: isUserAction, ct: ct)
                        .ConfigureAwait(false);

                    sw.Stop();

                    if (results == null || results.Count == 0)
                    {
                        _log.LogDebug("No sources available for ingestion.", SourceName);
                        return new EntitySyncResult
                        {
                            EntityKey = context.EntityKey,
                            Skipped = true,
                            FailReason = "No sources.",
                            Duration = sw.Elapsed
                        };
                    }

                    // ── Log each source result to the developer log ──
                    foreach (var r in results)
                    {
                        if (r.IsSkipped)
                        {
                            string reason = r.SkipReason == SkipReason.Unchanged
                                ? $"Source '{r.SourceKey}' unchanged (version match)."
                                : r.SkipReason == SkipReason.LicenseInsufficient
                                    ? $"Source '{r.SourceKey}' blocked: license insufficient."
                                    : r.SkipReason == SkipReason.RegionMismatch
                                        ? $"Source '{r.SourceKey}' blocked: region mismatch."
                                        : r.SkipReason == SkipReason.Inactive
                                            ? $"Source '{r.SourceKey}' skipped: IS_ACTIVE=false."
                                            : $"Source '{r.SourceKey}' skipped: {r.ErrorMessage}";

                            _log.LogDebug(reason, SourceName);
                        }
                        else if (r.Success)
                        {
                            _log.LogDebug($"Source '{r.SourceKey}' ingested {r.RowsIngested} row(s).", SourceName);
                        }
                        else
                        {
                            _log.LogWarning($"Source '{r.SourceKey}' failed: {r.ErrorMessage}", SourceName);
                        }
                    }

                    var classified = ClassifyResults(context.EntityKey, results, sw.Elapsed, metadataLive);

                    _log.LogDebug(
                        $"Ingestion complete for '{context.EntityKey}': " +
                        $"{classified.SourcesSynced} synced, {classified.SourcesUnchanged} unchanged, " +
                        $"{classified.SourcesBlocked} blocked, {classified.SourcesFailed} failed, " +
                        $"{classified.RowsIngested} total rows.", SourceName);

                    return classified;
                }
                catch (OperationCanceledException)
                {
                    // Not an entity failure — record the interruption in this entity's session and
                    // let RunAsync's cancellation handler report the whole run as "Cancelled".
                    sw.Stop();
                    throw;
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    _log.LogError($"Ingestion threw for '{context.EntityKey}'.", ex, SourceName);

                    return new EntitySyncResult
                    {
                        EntityKey = context.EntityKey,
                        Success = false,
                        FailReason = ex.Message,
                        Duration = sw.Elapsed
                    };
                }
            }
        }
        private static EntitySyncResult ClassifyResults(
            string entityKey, List<IngestionResult> results, TimeSpan duration, bool metadataLive)
        {
            int synced = results.Count(r => r.Success && !r.IsSkipped && !r.IsTeaser);
            int failed = results.Count(r => !r.Success && !r.IsSkipped);
            int unchanged = results.Count(r => r.IsSkipped && r.SkipReason == SkipReason.Unchanged);
            int blocked = results.Count(r => r.IsSkipped &&
                (r.SkipReason == SkipReason.LicenseInsufficient || r.SkipReason == SkipReason.RegionMismatch));
            int inactive = results.Count(r => r.IsSkipped && r.SkipReason == SkipReason.Inactive);
            int notDue = results.Count(r => r.IsSkipped && r.SkipReason == SkipReason.NotDue);
            int deferred = results.Count(r => r.IsSkipped && r.SkipReason == SkipReason.DeferredNoUrl);
            int teaser = results.Count(r => r.IsTeaser);

            // What the first-run setup waits on (issue #30, ruling 3A): failures and deferrals a retry could
            // fix. A source missing on the server still counts as failed above, for the Data button.
            int retryable = SourceRetryPolicy.CountRetryable(
                results.Select(r => new SourceRetryFacts(
                    failed: !r.Success && !r.IsSkipped,
                    permanentFailure: r.IsPermanentFailure,
                    deferredNoUrl: r.IsSkipped && r.SkipReason == SkipReason.DeferredNoUrl)),
                metadataLive);

            bool allSkipped = synced == 0 && failed == 0 && teaser == 0;

            return new EntitySyncResult
            {
                EntityKey = entityKey,
                Success = failed == 0,
                Skipped = allSkipped,
                IsTeaser = teaser > 0 && synced == 0 && failed == 0,
                RowsIngested = results.Sum(r => r.RowsIngested),
                FailReason = failed > 0
                    ? string.Join(" | ", results.Where(r => !r.Success && !r.IsSkipped).Select(r => r.ErrorMessage))
                    : allSkipped
                        ? string.Join(" | ", results.Where(r => r.IsSkipped).Select(r => r.ErrorMessage))
                        : null,
                Duration = duration,
                SourcesTotal = results.Count,
                SourcesSynced = synced,
                SourcesFailed = failed,
                SourcesUnchanged = unchanged,
                SourcesBlocked = blocked,
                SourcesInactive = inactive,
                SourcesNotDue = notDue,
                SourcesDeferred = deferred,
                SourcesRetryable = retryable
            };
        }

        // ============================================================
        // OFFLINE
        // ============================================================

        private async Task<bool> TryOfflineLoadAsync()
        {
            try
            {
                return await Task.Run(() => _metaOrchestrator.LoadFromSqlite()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Offline load failed: {ex.Message}", SourceName);
                return false;
            }
        }

        // ============================================================
        // HELPERS
        // ============================================================

        /// <summary>
        /// Writes each per-entity ValidationReport finding (produced by
        /// ValidationOrchestrator.ValidateContext during sync) to the developer log via the
        /// shared ValidationLogBridge. Never throws — validation diagnostics must not affect
        /// pipeline correctness. Empty reports short-circuit.
        /// </summary>
        private void LogValidationFindings(ValidationReport report, string entityKey)
        {
            if (report == null || report.Results == null || report.Results.Count == 0) return;
            if (string.IsNullOrWhiteSpace(entityKey)) return;

            try
            {
                // One mapping ValidationResult → developer log, shared with MetadataOrchestrator's bridge.
                foreach (var result in report.Results)
                    ValidationLogBridge.Raise(_log, entityKey, null, result, SourceName);
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"LogValidationFindings failed for entity '{entityKey}': {ex.Message}.",
                    SourceName);
            }
        }
    }
}