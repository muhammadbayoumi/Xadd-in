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
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Core.Security;

namespace mbiXaddin.Infrastructure.Services
{
    // ============================================================
    // RESULT TYPES
    // ============================================================

    public sealed class EntitySyncResult
    {
        public string EntityKey { get; set; }
        public bool Success { get; set; }
        public bool Skipped { get; set; }
        public bool IsTeaser { get; set; }
        public int RowsIngested { get; set; }
        public string FailReason { get; set; }
        public TimeSpan Duration { get; set; }

        public int SourcesTotal { get; set; }
        public int SourcesSynced { get; set; }
        public int SourcesFailed { get; set; }
        public int SourcesUnchanged { get; set; }
        public int SourcesBlocked { get; set; }
        public int SourcesInactive { get; set; }
        public int SourcesNotDue { get; set; }    // schedule not elapsed (and nothing changed)
        public int SourcesDeferred { get; set; }  // deferred — no download URL available yet

        public override string ToString()
        {
            if (!Success && !Skipped) return $"[FAIL] {EntityKey} — {FailReason}";
            if (IsTeaser) return $"[TEASER] {EntityKey}";
            if (Skipped) return $"[SKIP] {EntityKey} — {FailReason}";
            return $"[OK] {EntityKey} — {RowsIngested} rows | " +
                   $"synced={SourcesSynced} unchanged={SourcesUnchanged} notDue={SourcesNotDue} " +
                   $"deferred={SourcesDeferred} blocked={SourcesBlocked} inactive={SourcesInactive} " +
                   $"failed={SourcesFailed} | {Duration.TotalSeconds:F1}s";
        }
    }

    public sealed class SyncReport
    {
        private readonly List<EntitySyncResult> _results = new List<EntitySyncResult>();

        public DateTime StartedAt { get; } = DateTime.Now;
        public DateTime? FinishedAt { get; private set; }
        public bool WasOnline { get; set; }
        public bool MetadataSynced { get; set; }
        public string FailReason { get; set; }

        // Reconciliation stats
        public int OrphansRemoved { get; set; }
        public int LicensePurged { get; set; }
        public int RegionPurged { get; set; }

        // Reconciliation gating — true when destructive steps were SKIPPED because the run was not
        // fully trusted: license not verified this session, and/or metadata served from a stale cache.
        // Surfaced to the user (status bar) so a degraded, data-preserving run is visible, not silent.
        public bool LicenseUnverified { get; set; }
        /// <summary>Unverified but running on the RSA-signed offline proof (grace window) — honest wording for the status bar.</summary>
        public bool LicenseCachedGrace { get; set; }
        public bool MetadataStale { get; set; }

        public IReadOnlyList<EntitySyncResult> Results => _results;

        public int TotalEntities => _results.Count;
        public int Passed => _results.Count(r => r.Success && !r.Skipped && !r.IsTeaser);
        public int Failed => _results.Count(r => !r.Success && !r.Skipped);
        public int Skipped => _results.Count(r => r.Skipped);
        public int Teasers => _results.Count(r => r.IsTeaser);

        public int TotalSources => _results.Sum(r => r.SourcesTotal);
        public int SourcesSynced => _results.Sum(r => r.SourcesSynced);
        public int SourcesFailed => _results.Sum(r => r.SourcesFailed);
        public int SourcesUnchanged => _results.Sum(r => r.SourcesUnchanged);
        public int SourcesBlocked => _results.Sum(r => r.SourcesBlocked);
        public int SourcesInactive => _results.Sum(r => r.SourcesInactive);
        public int SourcesNotDue => _results.Sum(r => r.SourcesNotDue);
        public int SourcesDeferred => _results.Sum(r => r.SourcesDeferred);

        public bool AllDone => Failed == 0 && SourcesFailed == 0;
        public bool IsAborted => !string.IsNullOrEmpty(FailReason);
        public TimeSpan Duration => FinishedAt.HasValue ? FinishedAt.Value - StartedAt : TimeSpan.Zero;

        internal void Add(EntitySyncResult r) { if (r != null) _results.Add(r); }
        internal void Complete() { FinishedAt = DateTime.Now; }

        public override string ToString()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"[SyncReport] {(AllDone && !IsAborted ? "SUCCESS" : "PARTIAL")} | ");
            sb.Append($"Sources={TotalSources} Synced={SourcesSynced} Unchanged={SourcesUnchanged} ");
            sb.Append($"Blocked={SourcesBlocked} Failed={SourcesFailed} Teasers={Teasers}");
            if (OrphansRemoved > 0) sb.Append($" Orphans={OrphansRemoved}");
            if (LicensePurged > 0) sb.Append($" LicPurge={LicensePurged}");
            if (RegionPurged > 0) sb.Append($" RegPurge={RegionPurged}");
            sb.Append($" | {Duration.TotalSeconds:F1}s");
            if (IsAborted) sb.Append($" | ABORTED: {FailReason}");
            return sb.ToString();
        }

        public string ToStatusBarString()
        {
            var parts = new System.Text.StringBuilder();
            // Lead with the degraded-mode note so a data-preserving skip is the first thing the user sees.
            if (LicenseCachedGrace) parts.Append("offline entitlement (grace) | ");
            else if (LicenseUnverified) parts.Append("cached — license unverified | ");
            else if (MetadataStale) parts.Append("cached metadata | ");
            if (SourcesSynced > 0) parts.Append(SourcesSynced).Append(" synced | ");
            if (SourcesUnchanged > 0) parts.Append(SourcesUnchanged).Append(" unchanged | ");
            if (SourcesBlocked > 0) parts.Append(SourcesBlocked).Append(" blocked | ");
            if (SourcesNotDue > 0) parts.Append(SourcesNotDue).Append(" not due | ");
            if (SourcesDeferred > 0) parts.Append(SourcesDeferred).Append(" deferred | ");
            if (SourcesFailed > 0) parts.Append(SourcesFailed).Append(" failed | ");
            if (Teasers > 0) parts.Append(Teasers).Append(" teaser | ");
            if (OrphansRemoved > 0) parts.Append(OrphansRemoved).Append(" cleaned | ");
            if (parts.Length > 3) parts.Length -= 3;
            return parts.Length > 0 ? parts.ToString() : "Nothing to sync";
        }
    }

    /// <summary>
    /// Outcome of the metadata phase, in order of decreasing trust:
    ///   • Fresh  — rebuilt from a LIVE server fetch this run (authoritative for orphan deletion).
    ///   • Cached — served from the 24h SQLite TTL cache without a network fetch (defect #1). Usable
    ///              for reads, but NOT authoritative: it must never drive destructive orphan cleanup.
    ///   • Stale  — an OFFLINE SQLite fallback after a failed live fetch (also non-authoritative).
    ///   • Failed — no usable metadata at all.
    /// Only Fresh opens ReconciliationGate.AllowOrphanCleanup; Cached and Stale are kept distinct so
    /// logs/reports can name the real reason ("cached within TTL" vs "offline fallback").
    /// </summary>
    internal enum MetadataOutcome { Fresh, Cached, Stale, Failed }

    /// <summary>
    /// Result of SyncManager.ExecuteAsync — carries the full-sync report OR the per-entity result
    /// (whichever the request produced), plus whether the run observed the device offline and whether
    /// it was rejected by the single-flight guard. The thin RunAsync/SyncEntityAsync shims read the
    /// relevant field; callers that also need the offline signal use ExecuteAsync directly.
    /// </summary>
    public sealed class SyncOutcome
    {
        public SyncReport Report { get; }
        public EntitySyncResult Entity { get; }
        public bool WasOffline { get; }
        public bool WasBusy { get; }

        private SyncOutcome(SyncReport report, EntitySyncResult entity, bool wasOffline, bool wasBusy)
        {
            Report = report;
            Entity = entity;
            WasOffline = wasOffline;
            WasBusy = wasBusy;
        }

        public static SyncOutcome ForFull(SyncReport report, bool wasOffline)
            => new SyncOutcome(report, null, wasOffline, false);

        public static SyncOutcome ForEntity(EntitySyncResult entity, bool wasOffline)
            => new SyncOutcome(null, entity, wasOffline, false);

        /// <summary>
        /// Single-flight rejected the run. Provides the busy-shaped Report or Entity so the shims still
        /// return a non-null value of the expected kind.
        /// </summary>
        public static SyncOutcome Busy(SyncRequest request)
        {
            if (request.Kind == SyncKind.Entity)
            {
                return new SyncOutcome(null, new EntitySyncResult
                {
                    EntityKey = request.EntityKey,
                    Skipped = true,
                    FailReason = "Another sync is already in progress."
                }, false, true);
            }

            var busy = new SyncReport { FailReason = "Another sync is already in progress." };
            busy.Complete();
            return new SyncOutcome(busy, null, false, true);
        }
    }

    // ============================================================
    // SYNC MANAGER
    // ============================================================

    public class SyncManager
    {
        private const string SourceName = "SyncManager";
        private const string LicenseStateKey = "_LICENSE_TIER";
        private const string RegionStateKey = "_USER_REGION";

        private readonly ILoggerService _log;
        private readonly IStatusBarService _statusBar;
        private readonly IAddinState _addinState;
        private readonly INetworkMonitor _network;
        private readonly MetadataOrchestrator _metaOrchestrator;
        private readonly IMetadataRegistry _registry;
        private readonly DataIngestionService _ingestion;
        private readonly ValidationOrchestrator _validator;
        private readonly LocalDbManager _db;
        private readonly PipelineLogger _pipeLog;
        private readonly ISecurityContext _security;
        private readonly DownloadEngine _download;
        private readonly ILicenseService _license;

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
            PipelineLogger pipeLog,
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
            _pipeLog = pipeLog ?? throw new ArgumentNullException(nameof(pipeLog));
            _security = security ?? throw new ArgumentNullException(nameof(security));
            _download = download ?? throw new ArgumentNullException(nameof(download));
            _license = license ?? throw new ArgumentNullException(nameof(license));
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
                    var entityResult = await RunEntitySyncCoreAsync(request.EntityKey, ct).ConfigureAwait(false);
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
            var report = new SyncReport();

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

                        if (!offline)
                        {
                            report.FailReason = "No network and no local data.";
                            scope.Complete("Offline — no data");
                        }
                        else
                        {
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

                    if (metaOutcome == MetadataOutcome.Failed || _registry.Count == 0)
                    {
                        report.FailReason = "Metadata sync failed or empty.";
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

                    scope.Update(SourceName, "Reconciling...");
                    Reconcile(report, gate, tierNow, metaOutcome);

                    ct.ThrowIfCancellationRequested();

                    // ── STEP 4: Ingest ──
                    var contexts = _registry.GetVisible(tierNow);
                    int total = contexts.Count;
                    int done = 0;

                    _log.LogInfo($"Starting ingestion: {total} entities.", SourceName);

                    foreach (var context in contexts)
                    {
                        ct.ThrowIfCancellationRequested();
                        done++;
                        scope.Update(SourceName,
                            $"[{done}/{total}] {context.DisplayName ?? context.EntityKey}");

                        report.Add(await IngestEntitySafeAsync(context, scope, isUserAction, ct).ConfigureAwait(false));
                    }

                    // ── STEP 5: Complete ──
                    _addinState.SetDataSync(
                        report.Failed == 0 ? DataSyncStatus.Succeeded : DataSyncStatus.Failed,
                        report.Failed > 0 ? $"{report.Failed} failed." : null,
                        report);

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

        private async Task<EntitySyncResult> RunEntitySyncCoreAsync(string entityKey, CancellationToken ct)
        {
            // Defect #2: "Update Table" must see the latest PUBLISHED version, not a possibly-stale
            // cached registry. Refresh metadata LIVE first (the SYS_* sheets are interlinked, so the
            // whole registry is rebuilt), THEN look up the entity. Offline/failed refresh falls back
            // to the cached registry inside SyncMetadataAsync, so the button still ingests what it has.
            if (_network.Current.IsOnline)
            {
                using (var metaScope = _statusBar.BeginScope("Refreshing metadata..."))
                    await SyncMetadataAsync(force: true, metaScope).ConfigureAwait(false);
            }

            var context = _registry.Get(entityKey);
            if (context == null)
                return new EntitySyncResult
                { EntityKey = entityKey, Skipped = true, FailReason = "Not in registry." };

            using (var scope = _statusBar.BeginScope(context.DisplayName ?? entityKey))
                return await IngestEntitySafeAsync(context, scope, ct: ct).ConfigureAwait(false);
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

                    int? storedWeight = null;
                    if (!string.IsNullOrEmpty(s.UserTier) &&
                        Enum.TryParse(s.UserTier, true, out LicenseTier storedTier))
                        storedWeight = (int)storedTier;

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
                    string storedRegion = _db.GetSyncState(RegionStateKey)?.SourceVersion;
                    string currentRegion = GetUserRegion();
                    if (!string.IsNullOrEmpty(storedRegion) &&
                        !string.Equals(storedRegion, currentRegion, StringComparison.OrdinalIgnoreCase))
                        return $"verified region change pending enforcement ('{storedRegion}' → '{currentRegion}')";
                }

                // (b) A visible ACTIVE source with no SYNCED state needs its FIRST download (e.g.
                //     after the ReplaceAll-coherence cleanup) — impossible without a live URL.
                var syncedPairs = new HashSet<string>(
                    states.Values
                        .Where(v => string.Equals(v.SyncStatus, "SYNCED", StringComparison.OrdinalIgnoreCase))
                        .Select(v => FormatPair(v.EntityKey, v.SourceKey)),
                    StringComparer.OrdinalIgnoreCase);

                foreach (var ctx in _registry.GetVisible(tierNow))
                    foreach (var src in ctx.Sources)
                        if (src.IS_ACTIVE && string.IsNullOrEmpty(src.SOURCE_URI) &&
                            !syncedPairs.Contains(FormatPair(ctx.EntityKey, src.SOURCE_KEY)))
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
                bool loaded = await _metaOrchestrator.LoadFromSqliteAsync().ConfigureAwait(false);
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
                _log.LogError("Fallback LoadFromSqliteAsync also failed.", fallbackEx, SourceName);
                return MetadataOutcome.Failed;
            }
        }

        // ============================================================
        // STEP 3: RECONCILIATION ENGINE
        // ============================================================

        private void Reconcile(SyncReport report, ReconciliationGate gate, LicenseTier tierNow, MetadataOutcome metaOutcome)
        {
            var sw = Stopwatch.StartNew();
            _log.LogInfo($"Reconciliation starting... {gate}", SourceName);

            using (var session = _pipeLog.BeginSession("_RECONCILIATION"))
            {
                session.LogSyncStart("Reconciliation engine starting.");

                // tierNow is the run-scoped tier captured by RunAsync — no live re-read here, so the
                // gate decision and the enforcement below always see the SAME tier.
                string userRegion = GetUserRegion();

                // Load all sync states ONCE — avoids N+1 queries in the loops below.
                // Pre-loaded snapshot is safe here because Reconcile runs on a single
                // thread and no other sync operation can modify state during this method.
                var allStates = _db.GetAllSyncStates();

                // ── 3a/3b: Orphan cleanup — only when the Registry is authoritative (fresh server fetch).
                //           A stale offline snapshot could be missing server-valid tables and wrongly
                //           flag them as orphans, so we preserve everything on a non-fresh run.
                if (gate.AllowOrphanCleanup)
                {
                    report.OrphansRemoved = CleanOrphanTables() + CleanOrphanStates(allStates, session);
                }
                else
                {
                    // Name the REAL reason: a healthy 24h-TTL cache hit (defect #1) is not the same as
                    // an offline fallback — conflating them in the log hides which one actually fired.
                    string reason = metaOutcome == MetadataOutcome.Cached
                        ? "metadata served from the 24h TTL cache (no live fetch this run)"
                        : "metadata is a stale offline fallback";
                    _log.LogWarning(
                        $"Orphan cleanup SKIPPED: {reason}. " +
                        "Cached tables preserved to avoid deleting server-valid data.", SourceName);
                    session.LogSyncSkip($"Orphan cleanup skipped — {reason}.");
                }

                // ── 3c: License enforcement — only on a verified tier. Never purge on the Free
                //        safe-default that a failed/absent license check leaves behind.
                if (gate.AllowLicenseEnforcement)
                {
                    report.LicensePurged = EnforceLicense(tierNow);
                }
                else
                {
                    _log.LogWarning(
                        "License enforcement SKIPPED: license not verified this session. Cached data " +
                        "preserved until a successful verification confirms a real tier change.", SourceName);
                    session.LogSyncSkip("License enforcement skipped — license unverified this session.");
                }

                // ── 3d: Region enforcement — shares the verified-license precondition (region comes
                //        from the verified user profile).
                if (gate.AllowRegionEnforcement)
                {
                    report.RegionPurged = EnforceRegion(userRegion, allStates);
                }
                else
                {
                    session.LogSyncSkip("Region enforcement skipped — license unverified this session.");
                }

                // ── Advance the license/region watermark ONLY on a verified tier, so an unverified
                //    Free-default can never overwrite the true baseline used by the next comparison.
                if (gate.AllowContextWatermarkSave)
                {
                    SaveUserContext(tierNow, userRegion);
                }
                else
                {
                    _log.LogWarning(
                        "User-context watermark NOT advanced: license unverified — preserving last verified baseline.",
                        SourceName);
                }

                // Log reconciliation summary to pipeline
                if (report.OrphansRemoved > 0)
                    session.LogInfo($"Orphan cleanup: {report.OrphansRemoved} table(s)/state(s) removed.");
                if (report.LicensePurged > 0)
                    session.LogWarning($"License enforcement: {report.LicensePurged} table(s) purged due to tier downgrade.");
                if (report.RegionPurged > 0)
                    session.LogWarning($"Region enforcement: {report.RegionPurged} table(s) purged due to region change.");

                sw.Stop();
                session.LogSyncEnd(true, null,
                    $"Reconciliation complete in {sw.ElapsedMilliseconds}ms: " +
                    $"Orphans={report.OrphansRemoved} LicPurge={report.LicensePurged} RegPurge={report.RegionPurged}.");
            }

            _log.LogInfo(
                $"Reconciliation done ({sw.ElapsedMilliseconds}ms): " +
                $"Orphans={report.OrphansRemoved} LicPurge={report.LicensePurged} " +
                $"RegPurge={report.RegionPurged}", SourceName);
        }

        // ── 3a: ORPHAN TABLES ─────────────────────────────────────

        private int CleanOrphanTables()
        {
            var registryKeys = new HashSet<string>(
                _registry.GetAll().Select(c => c.EntityKey),
                StringComparer.OrdinalIgnoreCase);

            var sqliteTables = _db.GetTableNames()
                .Where(t => !t.StartsWith("_SYS_", StringComparison.OrdinalIgnoreCase) &&
                             !t.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase))
                .ToList();

            int removed = 0;
            foreach (var table in sqliteTables)
            {
                if (!registryKeys.Contains(table))
                {
                    _db.DropTable(table);
                    _db.ClearSyncState(table);
                    _log.LogInfo($"Orphan table removed: '{table}'.", SourceName);
                    removed++;
                }
            }
            return removed;
        }

        // ── 3b: ORPHAN SOURCE STATES ──────────────────────────────

        private int CleanOrphanStates(Dictionary<string, SyncStateRecord> allStates, PipelineSession session)
        {
            // Build valid (entity, source) pairs from Registry
            var validPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var ctx in _registry.GetAll())
            {
                validPairs.Add(FormatPair(ctx.EntityKey, "*"));
                foreach (var src in ctx.Sources)
                    validPairs.Add(FormatPair(ctx.EntityKey, src.SOURCE_KEY));
            }

            // System keys are always valid
            validPairs.Add(FormatPair(LicenseStateKey, "*"));
            validPairs.Add(FormatPair(RegionStateKey, "*"));
            validPairs.Add(FormatPair("_METADATA_SYNC", "*"));
            validPairs.Add(FormatPair("_TIER1_SCHEMA", "*"));   // schema version — must NEVER be cleaned

            // Iterate the pre-loaded snapshot instead of querying per entity (N+1 → 1).
            int removed = 0;
            int rowsRemovedTotal = 0;
            foreach (var kvp in allStates)
            {
                var state = kvp.Value;

                // Internal bookkeeping records use a leading-underscore EntityKey
                // (e.g. _TIER1_SCHEMA, _METADATA_SYNC, _LICENSE_TIER, _USER_REGION).
                // These are NEVER orphan operational data and must never be cleaned.
                // BUG GUARD: deleting _TIER1_SCHEMA erases the stored schema fingerprint,
                // which makes EnsureTier1Tables perform a DESTRUCTIVE TIER-1 rebuild (DROP
                // TABLE) on the next startup — silently wiping all cached data. Offline can
                // never recover from that. Skipping every "_"-prefixed key future-proofs this.
                if (!string.IsNullOrEmpty(state.EntityKey) && state.EntityKey.StartsWith("_"))
                    continue;

                if (!validPairs.Contains(FormatPair(state.EntityKey, state.SourceKey)))
                {
                    _db.DeleteSyncState(state.EntityKey, state.SourceKey);

                    // Defect #8: a removed/deactivated source's ROWS must go too, not just its state.
                    // Targeted, gated (this whole method runs only under AllowOrphanCleanup) delete by
                    // provenance — only rows this source wrote; NULL/legacy rows are never touched. The
                    // "*" schema-anchor state is always in validPairs, so it never reaches here.
                    int orphanRows = _db.DeleteRowsForSource(state.EntityKey, state.SourceKey);
                    if (orphanRows > 0)
                    {
                        rowsRemovedTotal += orphanRows;
                        _log.LogInfo(
                            $"Orphan rows removed: {orphanRows} from '{state.EntityKey}' " +
                            $"(source '{state.SourceKey}' no longer active).", SourceName);
                        // Surface this destructive deletion in the LIVE ETL trace (owner notes 4/5), not
                        // just the dev log — a removed source's rows disappearing must be observable.
                        session?.LogWarning(
                            $"Orphan rows deleted: {orphanRows} row(s) from '{state.EntityKey}' whose source " +
                            $"'{state.SourceKey}' is no longer active.");
                    }

                    _log.LogDebug(
                        $"Orphan state deleted: {state.EntityKey}/{state.SourceKey}.", SourceName);
                    removed++;
                }
            }

            if (rowsRemovedTotal > 0)
                session?.LogInfo($"Orphan-row cleanup: {rowsRemovedTotal} row(s) removed across removed sources.");

            return removed;
        }

        // ── 3c: LICENSE ENFORCEMENT ───────────────────────────────

        private int EnforceLicense(LicenseTier currentTier)
        {
            try
            {
                var stored = _db.GetSyncState(LicenseStateKey);
                string prev = stored?.SourceVersion;

                LicenseTier previousTier;
                if (string.IsNullOrEmpty(prev) || !Enum.TryParse(prev, out previousTier))
                    return 0;

                if (currentTier == previousTier) return 0;

                _log.LogInfo($"License: {previousTier} → {currentTier}.", SourceName);

                // Downgrade or expiry → purge
                if ((int)currentTier < (int)previousTier)
                {
                    int purged = 0;
                    foreach (var ctx in _registry.GetAll())
                    {
                        if ((int)ctx.Definition.LICENSE_TIER > (int)currentTier)
                        {
                            _db.DropTable(ctx.EntityKey);
                            _db.ClearSyncState(ctx.EntityKey);

                            // Any entity with a download-URL role keeps FILES on disk (under
                            // LibraryDir/<display>) — delete them so out-of-license content does not linger,
                            // whether or not the entity is explicitly tagged ENTITY_TYPE=LIBRARY.
                            if (ctx.ColumnByRole.ContainsKey(SemanticRole.MENU_URL) ||
                                ctx.ColumnByRole.ContainsKey(SemanticRole.MENU_DRIVE_URL))
                                _download.DeleteLibraryFiles(ctx.DisplayName);

                            _log.LogInfo(
                                $"License purge: '{ctx.EntityKey}' (needs {ctx.Definition.LICENSE_TIER}).",
                                SourceName);
                            purged++;
                        }
                    }
                    return purged;
                }

                // Upgrade → clear sync states to force re-sync with new columns. Also truncate any leftover
                // TEASER placeholder row: for non-ReplaceAll strategies the re-sync insert is "OR IGNORE",
                // so the dummy teaser PK would silently block the real rows. Truncating (the re-sync
                // repopulates from the server) guarantees the real data replaces the teaser.
                foreach (var ctx in _registry.GetAll())
                {
                    if ((int)ctx.Definition.LICENSE_TIER > (int)previousTier &&
                        (int)ctx.Definition.LICENSE_TIER <= (int)currentTier)
                    {
                        if (_db.TableExists(ctx.EntityKey))
                            _db.TruncateTable(ctx.EntityKey);
                        _db.ClearSyncState(ctx.EntityKey);
                        _log.LogDebug(
                            $"License upgrade: '{ctx.EntityKey}' cleared (state + any teaser row) for re-sync.",
                            SourceName);
                    }
                }

                return 0;
            }
            catch (Exception ex)
            {
                _log.LogWarning($"License enforcement failed: {ex.Message}", SourceName);
                return 0;
            }
        }

        // ── 3d: REGION ENFORCEMENT ────────────────────────────────

        private int EnforceRegion(string currentRegion,
            Dictionary<string, SyncStateRecord> allStates)
        {
            try
            {
                var stored = _db.GetSyncState(RegionStateKey);
                string prevRegion = stored?.SourceVersion;

                if (string.IsNullOrEmpty(prevRegion)) return 0;
                if (string.Equals(prevRegion, currentRegion, StringComparison.OrdinalIgnoreCase))
                    return 0;

                _log.LogInfo($"Region: {prevRegion} → {currentRegion}.", SourceName);

                int purged = 0;
                foreach (var ctx in _registry.GetAll())
                {
                    // Filter the pre-loaded snapshot instead of re-querying per entity.
                    var states = allStates.Values
                        .Where(s => string.Equals(s.EntityKey, ctx.EntityKey,
                            StringComparison.OrdinalIgnoreCase))
                        .Where(s => s.SourceKey != "*" && s.SyncStatus == "SYNCED")
                        .ToList();

                    // Region matching is delegated to the single source of truth (ISecurityContext),
                    // which also handles Admin/Global correctly — no reinvented copy that can diverge.
                    bool hasStaleData = states.Any(s =>
                        !string.IsNullOrEmpty(s.SourceRegion) &&
                        !_security.IsRegionMatch(s.SourceRegion));

                    if (hasStaleData && _db.TableExists(ctx.EntityKey))
                    {
                        _db.TruncateTable(ctx.EntityKey);
                        _db.ClearSyncState(ctx.EntityKey);
                        _log.LogInfo($"Region purge: '{ctx.EntityKey}'.", SourceName);
                        purged++;
                    }
                }

                return purged;
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Region enforcement failed: {ex.Message}", SourceName);
                return 0;
            }
        }

        // ── SAVE/GET USER CONTEXT ─────────────────────────────────

        private void SaveUserContext(LicenseTier tier, string region)
        {
            _db.SetSyncState(new SyncStateRecord
            {
                EntityKey = LicenseStateKey,
                SourceKey = "*",
                SourceVersion = tier.ToString(),
                UserTier = tier.ToString(),
                SyncStatus = "LICENSE_CHECK",
                SyncedAt = DateTime.UtcNow
            });

            _db.SetSyncState(new SyncStateRecord
            {
                EntityKey = RegionStateKey,
                SourceKey = "*",
                SourceVersion = region,
                UserRegion = region,
                SyncStatus = "REGION_CHECK",
                SyncedAt = DateTime.UtcNow
            });
        }

        private string GetUserRegion()
        {
            return _security.IsUserActive
                ? _security.GetCurrentRegion()   // ← "EG" أو "SA" أو "GLOBAL"
                : "GLOBAL";
        }
        // ============================================================
        // STEP 4: INGEST
        // ============================================================

        private async Task<EntitySyncResult> IngestEntitySafeAsync(
                    TableMetadataContext context, IStatusScope scope, bool isUserAction = false,
                    CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            // F0: capture the run start as the cutoff for the stale-alert sweep below — a clean sync
            // then clears only alerts NOT re-raised this run, keeping fresh findings open.
            DateTime syncStartedUtc = DateTime.UtcNow;

            // ── Pipeline session — tracks every event for this entity's sync ──
            using (var session = _pipeLog.BeginSession(context.EntityKey))
            {
                // ── Validation ──
                var report = _validator.ValidateContext(context);

                // ── Bridge: surface validation results as persistent alerts ──
                // Without this bridge, validation results live only in the
                // current PipelineSession (transient). After the session ends
                // they disappear from the ETL Inspector's "Issues" tab. The
                // bridge promotes errors and warnings to _SYS_PERSISTENT_ALERTS
                // so they stay visible until the underlying data is fixed.
                //
                // Note: this duplicates the alert path from PHASE 1.25 in
                // MetadataOrchestrator (which validates entities at fetch time)
                // for the case where ValidateContext finds CROSS-entity issues
                // that single-entity Validate() cannot detect (e.g. a column
                // mapping referencing a missing data source).
                BridgeValidationToAlerts(report, context.EntityKey);

                if (!report.IsValid)
                {
                    session.LogValidate(false, report.ErrorCount, report.WarningCount,
                        $"Entity '{context.EntityKey}' failed validation with {report.ErrorCount} error(s) and {report.WarningCount} warning(s).");
                    session.LogSyncSkip($"Validation failed: {report.ErrorCount} error(s).");

                    return new EntitySyncResult
                    {
                        EntityKey = context.EntityKey,
                        Skipped = true,
                        FailReason = $"Validation: {report.ErrorCount} error(s)"
                    };
                }

                if (report.WarningCount > 0)
                    session.LogValidate(true, 0, report.WarningCount,
                        $"Entity '{context.EntityKey}' passed validation with {report.WarningCount} warning(s).");

                try
                {
                    session.LogSyncStart($"Starting ingestion for '{context.EntityKey}' " +
                        $"({context.Sources.Count} source(s), {context.Columns.Count} column(s)).");

                    var results = await _ingestion
                        .IngestEntityAsync(context, scope, forceSync: false, isUserAction: isUserAction, ct: ct)
                        .ConfigureAwait(false);

                    sw.Stop();

                    if (results == null || results.Count == 0)
                    {
                        session.LogSyncSkip("No sources available for ingestion.");
                        return new EntitySyncResult
                        {
                            EntityKey = context.EntityKey,
                            Skipped = true,
                            FailReason = "No sources.",
                            Duration = sw.Elapsed
                        };
                    }

                    // ── Log each source result to pipeline ──
                    foreach (var r in results)
                    {
                        session.SourceKey = r.SourceKey;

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

                            // Use specific event types for different skip reasons
                            if (r.SkipReason == SkipReason.LicenseInsufficient)
                                session.LogAccessBlocked(r.SourceKey, "License tier insufficient.");
                            else if (r.SkipReason == SkipReason.RegionMismatch)
                                session.LogRegionBlocked(r.SourceKey, "User region does not match source region.");
                            else
                                session.LogSyncSkip(reason);
                        }
                        else if (r.Success)
                        {
                            session.LogIngest(r.RowsIngested, 0, r.RowsIngested, (int)sw.ElapsedMilliseconds);
                        }
                        else
                        {
                            session.LogError($"Source '{r.SourceKey}' failed: {r.ErrorMessage}");
                        }
                    }

                    session.SourceKey = null; // Reset to entity-level

                    var classified = ClassifyResults(context.EntityKey, results, sw.Elapsed);
                    // Resolve only STALE alerts (not re-raised this run) when the sync succeeded, so
                    // per-row data-quality findings just raised stay open until the source is fixed.
                    if (classified.Success && classified.SourcesFailed == 0)
                        _pipeLog.ResolvePersistentAlerts(context.EntityKey, syncStartedUtc);

                    session.LogSyncEnd(classified.Success, classified.RowsIngested,
                        $"Ingestion complete for '{context.EntityKey}': " +
                        $"{classified.SourcesSynced} synced, {classified.SourcesUnchanged} unchanged, " +
                        $"{classified.SourcesBlocked} blocked, {classified.SourcesFailed} failed, " +
                        $"{classified.RowsIngested} total rows.");

                    return classified;
                }
                catch (OperationCanceledException)
                {
                    // Not an entity failure — record the interruption in this entity's session and
                    // let RunAsync's cancellation handler report the whole run as "Cancelled".
                    sw.Stop();
                    session.LogSyncEnd(false, 0, "Cancelled by user.");
                    throw;
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    _log.LogError($"Ingestion threw for '{context.EntityKey}'.", ex, SourceName);
                    session.LogError($"Ingestion crashed for '{context.EntityKey}': {ex.Message}",
                        $"{{\"exception\":\"{ex.GetType().Name}\",\"stack\":\"{ex.StackTrace?.Substring(0, Math.Min(ex.StackTrace?.Length ?? 0, 200))}\"}}");
                    session.LogSyncEnd(false, 0, $"Ingestion CRASHED: {ex.Message}");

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
            string entityKey, List<IngestionResult> results, TimeSpan duration)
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
                SourcesDeferred = deferred
            };
        }

        // ============================================================
        // OFFLINE
        // ============================================================

        private async Task<bool> TryOfflineLoadAsync()
        {
            try
            {
                return await _metaOrchestrator.LoadFromSqliteAsync().ConfigureAwait(false);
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
        /// Translates a per-entity ValidationReport (produced by
        /// ValidationOrchestrator.ValidateContext during sync) into
        /// persistent alerts that survive across sessions.
        /// </summary>
        /// <remarks>
        /// WHY THIS EXISTS:
        ///   ValidateContext is invoked once per entity during sync. Its
        ///   results are written to the active PipelineSession (transient).
        ///   When the session ends those events are still in the DB log,
        ///   but they no longer appear in the ETL Inspector's "Issues" tab
        ///   which only shows the CURRENT session.
        ///
        ///   By forwarding errors and warnings to LogPersistentAlert, we
        ///   ensure they keep showing up in the ETL Inspector until the
        ///   underlying data is fixed and the next sync produces a clean
        ///   report (the dedup logic in LogPersistentAlert handles repeats).
        ///
        /// SAFETY:
        ///   - Never throws — pipeline correctness must not depend on this.
        ///   - Empty-report short-circuits early.
        ///   - _pipeLog is non-null in this path (constructor enforces it).
        /// </remarks>
        private void BridgeValidationToAlerts(ValidationReport report, string entityKey)
        {
            if (report == null || report.Results == null || report.Results.Count == 0) return;
            if (string.IsNullOrWhiteSpace(entityKey)) return;

            try
            {
                // One mapping ValidationResult → alert, shared with MetadataOrchestrator's bridge.
                foreach (var result in report.Results)
                    ValidationAlertBridge.Raise(_pipeLog, entityKey, null, result);
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"BridgeValidationToAlerts failed for entity '{entityKey}': {ex.Message}. " +
                    "Validation results remain in the session log only.",
                    SourceName);
            }
        }

        private static string FormatPair(string entity, string source)
            => $"{entity}|{source}";
    }
}