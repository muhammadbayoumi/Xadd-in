/* ========================================================================================================
 * FILE: SyncManager.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * PIPELINE:
 *   RunAsync()
 *     ├─ STEP 1: Network check
 *     ├─ STEP 2: SyncMetadata (MetadataOrchestrator)
 *     ├─ STEP 3: DetectLicenseChange → PurgeDowngradedData (if downgrade)
 *     └─ STEP 4: foreach visible context
 *          ├─ ValidateContext
 *          └─ IngestEntityAsync (DataIngestionService)
 *
 * FIXES APPLIED:
 *   P1-7 → CancellationToken support throughout the pipeline
 *   P1-8 → PurgeDowngradedData clears _SYS_SYNC_STATE for purged entities
 *   NEW  → Uses _SYS_SYNC_STATE for license tracking (replaces _Sys_Versions)
 *   NEW  → Uses LoadFromSqliteAsync instead of LoadFromCacheAsync
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using SecurityContext = mbiXaddin.Core.Security.SecurityContext;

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

        public override string ToString()
        {
            if (!Success && !Skipped)
                return $"[FAIL] {EntityKey} — {FailReason}";
            if (IsTeaser)
                return $"[TEASER] {EntityKey}";
            if (Skipped)
                return $"[SKIP] {EntityKey} — {FailReason}";
            return $"[OK] {EntityKey} — {RowsIngested} rows | " +
                   $"synced={SourcesSynced} unchanged={SourcesUnchanged} " +
                   $"blocked={SourcesBlocked} inactive={SourcesInactive} " +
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
        public bool LicenseChanged { get; set; }
        public string FailReason { get; set; }

        public IReadOnlyList<EntitySyncResult> Results => _results;

        // Entity-level stats
        public int TotalEntities => _results.Count;
        public int Passed => _results.Count(r => r.Success && !r.Skipped && !r.IsTeaser);
        public int Failed => _results.Count(r => !r.Success && !r.Skipped);
        public int Skipped => _results.Count(r => r.Skipped);
        public int Teasers => _results.Count(r => r.IsTeaser);

        // Source-level stats (aggregated)
        public int TotalSources => _results.Sum(r => r.SourcesTotal);
        public int SourcesSynced => _results.Sum(r => r.SourcesSynced);
        public int SourcesFailed => _results.Sum(r => r.SourcesFailed);
        public int SourcesUnchanged => _results.Sum(r => r.SourcesUnchanged);
        public int SourcesBlocked => _results.Sum(r => r.SourcesBlocked);
        public int SourcesInactive => _results.Sum(r => r.SourcesInactive);

        public bool AllDone => Failed == 0 && SourcesFailed == 0;
        public bool IsAborted => !string.IsNullOrEmpty(FailReason);
        public TimeSpan Duration => FinishedAt.HasValue ? FinishedAt.Value - StartedAt : TimeSpan.Zero;

        internal void Add(EntitySyncResult r) { if (r != null) _results.Add(r); }
        internal void Complete() { FinishedAt = DateTime.Now; }

        public override string ToString()
        {
            return $"[SyncReport] {(AllDone && !IsAborted ? "SUCCESS" : "PARTIAL")} | " +
                   $"Sources={TotalSources} Synced={SourcesSynced} Unchanged={SourcesUnchanged} " +
                   $"Blocked={SourcesBlocked} Inactive={SourcesInactive} Failed={SourcesFailed} " +
                   $"Teasers={Teasers} | {Duration.TotalSeconds:F1}s" +
                   (IsAborted ? " | ABORTED: " + FailReason : string.Empty);
        }

        public string ToStatusBarString()
        {
            var parts = new System.Text.StringBuilder();
            if (SourcesSynced > 0) parts.Append(SourcesSynced).Append(" synced | ");
            if (SourcesUnchanged > 0) parts.Append(SourcesUnchanged).Append(" unchanged | ");
            if (SourcesBlocked > 0) parts.Append(SourcesBlocked).Append(" blocked | ");
            if (SourcesInactive > 0) parts.Append(SourcesInactive).Append(" inactive | ");
            if (SourcesFailed > 0) parts.Append(SourcesFailed).Append(" failed | ");
            if (Teasers > 0) parts.Append(Teasers).Append(" teaser | ");
            if (parts.Length > 3) parts.Length -= 3;
            return parts.Length > 0 ? parts.ToString() : "Nothing to sync";
        }
    }

    // ============================================================
    // SYNC MANAGER
    // ============================================================

    public class SyncManager
    {
        private const string SourceName = "SyncManager";
        private const string LicenseStateKey = "_LICENSE_TIER";

        private readonly ILoggerService _log;
        private readonly IStatusBarService _statusBar;
        private readonly IAddinState _addinState;
        private readonly INetworkMonitor _network;
        private readonly MetadataOrchestrator _metaOrchestrator;
        private readonly MetadataRegistry _registry;
        private readonly DataIngestionService _ingestion;
        private readonly ValidationOrchestrator _validator;
        private readonly LocalDbManager _db;

        private int _isRunning = 0;

        public SyncManager(
            ILoggerService log,
            IStatusBarService statusBar,
            IAddinState addinState,
            INetworkMonitor network,
            MetadataOrchestrator metaOrchestrator,
            MetadataRegistry registry,
            DataIngestionService ingestion,
            ValidationOrchestrator validator,
            LocalDbManager db)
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
        }

        // ============================================================
        // PUBLIC API
        // ============================================================

        /// <summary>
        /// Full sync cycle. Safe to call from UI thread.
        /// </summary>
        public async Task<SyncReport> RunAsync(
            bool forceMetaRefresh = false,
            CancellationToken ct = default)
        {
            if (Interlocked.CompareExchange(ref _isRunning, 1, 0) != 0)
            {
                _log.LogWarning("Sync already running. Ignored.", SourceName);
                var busy = new SyncReport { FailReason = "Another sync is already in progress." };
                busy.Complete();
                return busy;
            }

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
                            report.FailReason = "No network and no local data available.";
                            scope.Complete("Offline — no data");
                        }
                        else
                        {
                            scope.Complete("Loaded from local storage (offline)");
                        }

                        return report;
                    }

                    ct.ThrowIfCancellationRequested();

                    // ── STEP 2: Metadata ──
                    scope.Update(SourceName, "Syncing metadata...");
                    bool metaOk = await SyncMetadataAsync(forceMetaRefresh, scope).ConfigureAwait(false);
                    report.MetadataSynced = metaOk;

                    if (!metaOk || _registry.Count == 0)
                    {
                        report.FailReason = "Metadata sync failed or empty.";
                        scope.Complete("Metadata unavailable");
                        return report;
                    }

                    ct.ThrowIfCancellationRequested();

                    // ── STEP 3: License change ──
                    scope.Update(SourceName, "Checking license...");
                    var tierNow = SecurityContext.GetCurrentTier();
                    report.LicenseChanged = DetectAndHandleLicenseChange(tierNow);

                    if (report.LicenseChanged)
                        _log.LogInfo($"License change handled. Tier={tierNow}.", SourceName);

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

                        var entityResult = await IngestEntitySafeAsync(context, scope).ConfigureAwait(false);
                        report.Add(entityResult);
                    }

                    // ── STEP 5: Complete ──
                    _addinState.SetDataSync(
                        report.Failed == 0 ? DataSyncStatus.Succeeded : DataSyncStatus.Failed,
                        report.Failed > 0 ? $"{report.Failed} entity/entities failed." : null);

                    scope.Complete($"Done ({report.Duration.TotalSeconds:F1}s) — {report.ToStatusBarString()}");
                    _log.LogInfo(report.ToString(), SourceName);
                }
                catch (OperationCanceledException)
                {
                    report.FailReason = "Sync cancelled.";
                    _addinState.SetDataSync(DataSyncStatus.Failed, "Cancelled");
                    _log.LogInfo("Sync cancelled by request.", SourceName);
                    scope.Complete("Sync cancelled");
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
                    Interlocked.Exchange(ref _isRunning, 0);
                }
            }

            return report;
        }

        /// <summary>
        /// Single entity sync (partial update).
        /// </summary>
        public async Task<EntitySyncResult> SyncEntityAsync(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            var context = _registry.Get(entityKey);
            if (context == null)
            {
                _log.LogWarning($"SyncEntity: '{entityKey}' not found.", SourceName);
                return new EntitySyncResult
                {
                    EntityKey = entityKey,
                    Skipped = true,
                    FailReason = "Not found in registry."
                };
            }

            using (var scope = _statusBar.BeginScope(context.DisplayName ?? entityKey))
                return await IngestEntitySafeAsync(context, scope).ConfigureAwait(false);
        }

        // ============================================================
        // STEP 2: METADATA SYNC
        // ============================================================

        private async Task<bool> SyncMetadataAsync(bool force, IStatusScope scope)
        {
            try
            {
                await _metaOrchestrator.SyncMetadataAsync(force, scope).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex)
            {
                _log.LogError("MetadataOrchestrator failed.", ex, SourceName);

                // Fallback: load from SQLite
                try
                {
                    bool loaded = await _metaOrchestrator.LoadFromSqliteAsync().ConfigureAwait(false);
                    if (loaded)
                        _log.LogWarning("Metadata loaded from SQLite (fallback).", SourceName);
                    return loaded;
                }
                catch
                {
                    return false;
                }
            }
        }

        // ============================================================
        // STEP 3: LICENSE CHANGE DETECTION
        // ============================================================

        /// <summary>
        /// Detects license tier changes using _SYS_SYNC_STATE.
        /// Downgrade → purge high-tier tables + clear their sync states.
        /// Upgrade → do nothing (DataIngestionService rebuilds on next sync).
        /// </summary>
        private bool DetectAndHandleLicenseChange(LicenseTier currentTier)
        {
            try
            {
                var stored = _db.GetSyncState(LicenseStateKey);
                string storedTierStr = stored?.SourceVersion;

                LicenseTier previousTier = LicenseTier.Free;
                bool hadPrevious = !string.IsNullOrEmpty(storedTierStr) &&
                                   Enum.TryParse(storedTierStr, out previousTier);

                // Always save current tier
                _db.SetSyncState(new SyncStateRecord
                {
                    EntityKey = LicenseStateKey,
                    SourceKey = "*",
                    SourceVersion = currentTier.ToString(),
                    UserTier = currentTier.ToString(),
                    SyncStatus = "LICENSE_CHECK",
                    SyncedAt = DateTime.UtcNow
                });

                if (!hadPrevious) return false;
                if (currentTier == previousTier) return false;

                _log.LogInfo($"License change: {previousTier} → {currentTier}.", SourceName);

                if ((int)currentTier < (int)previousTier)
                    PurgeDowngradedData(currentTier);

                return true;
            }
            catch (Exception ex)
            {
                _log.LogWarning($"License change check failed: {ex.Message}", SourceName);
                return false;
            }
        }

        /// <summary>
        /// Drops tables above the new license tier.
        /// P1-8 FIX: Also clears _SYS_SYNC_STATE for purged entities.
        /// </summary>
        private void PurgeDowngradedData(LicenseTier newTier)
        {
            _log.LogInfo($"Purging data above tier '{newTier}'...", SourceName);
            int purged = 0;

            foreach (var context in _registry.GetAll())
            {
                if ((int)context.Definition.LICENSE_TIER > (int)newTier)
                {
                    if (_db.DropTable(context.EntityKey))
                    {
                        // P1-8 FIX: Clear sync state so re-sync happens correctly
                        _db.ClearSyncState(context.EntityKey);

                        _log.LogInfo(
                            $"Purged '{context.EntityKey}' (Required={context.Definition.LICENSE_TIER}).",
                            SourceName);
                        purged++;
                    }
                }
            }

            _log.LogInfo($"Purge complete: {purged} table(s) removed.", SourceName);
        }

        // ============================================================
        // STEP 4: INGEST SINGLE ENTITY (with validation)
        // ============================================================

        private async Task<EntitySyncResult> IngestEntitySafeAsync(
            TableMetadataContext context,
            IStatusScope scope)
        {
            var sw = Stopwatch.StartNew();

            // Validation gate
            var validationReport = _validator.ValidateContext(context);
            if (!validationReport.IsValid)
            {
                _log.LogWarning(
                    $"'{context.EntityKey}' failed validation. Errors={validationReport.ErrorCount}.",
                    SourceName);

                return new EntitySyncResult
                {
                    EntityKey = context.EntityKey,
                    Skipped = true,
                    FailReason = $"Validation failed ({validationReport.ErrorCount} error(s))"
                };
            }

            try
            {
                var ingestionResults = await _ingestion
                    .IngestEntityAsync(context, scope)
                    .ConfigureAwait(false);

                sw.Stop();

                if (ingestionResults == null || ingestionResults.Count == 0)
                {
                    return new EntitySyncResult
                    {
                        EntityKey = context.EntityKey,
                        Skipped = true,
                        FailReason = "No active sources.",
                        Duration = sw.Elapsed
                    };
                }

                return ClassifyIngestionResults(context.EntityKey, ingestionResults, sw.Elapsed);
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

        /// <summary>
        /// Classifies a list of IngestionResults into a single EntitySyncResult.
        /// </summary>
        private static EntitySyncResult ClassifyIngestionResults(
            string entityKey,
            List<IngestionResult> results,
            TimeSpan duration)
        {
            int synced = results.Count(r => r.Success && !r.IsSkipped && !r.IsTeaser);
            int failed = results.Count(r => !r.Success && !r.IsSkipped);
            int unchanged = results.Count(r => r.IsSkipped && r.SkipReason == SkipReason.Unchanged);
            int blocked = results.Count(r => r.IsSkipped &&
                (r.SkipReason == SkipReason.LicenseInsufficient || r.SkipReason == SkipReason.RegionMismatch));
            int inactive = results.Count(r => r.IsSkipped && r.SkipReason == SkipReason.Inactive);
            int teaser = results.Count(r => r.IsTeaser);
            int totalRows = results.Sum(r => r.RowsIngested);

            bool allSkipped = synced == 0 && failed == 0 && teaser == 0;
            bool anyFail = failed > 0;
            bool allTeaser = teaser > 0 && synced == 0 && failed == 0;

            string failMsg = anyFail
                ? string.Join(" | ", results.Where(r => !r.Success && !r.IsSkipped).Select(r => r.ErrorMessage))
                : null;

            string skipMsg = allSkipped
                ? string.Join(" | ", results.Where(r => r.IsSkipped).Select(r => r.ErrorMessage))
                : null;

            return new EntitySyncResult
            {
                EntityKey = entityKey,
                Success = !anyFail,
                Skipped = allSkipped,
                IsTeaser = allTeaser,
                RowsIngested = totalRows,
                FailReason = allSkipped ? skipMsg : failMsg,
                Duration = duration,
                SourcesTotal = results.Count,
                SourcesSynced = synced,
                SourcesFailed = failed,
                SourcesUnchanged = unchanged,
                SourcesBlocked = blocked,
                SourcesInactive = inactive
            };
        }

        // ============================================================
        // OFFLINE FALLBACK
        // ============================================================

        private async Task<bool> TryOfflineLoadAsync()
        {
            try
            {
                _log.LogInfo("Attempting offline load from SQLite.", SourceName);
                return await _metaOrchestrator.LoadFromSqliteAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Offline load failed: {ex.Message}", SourceName);
                return false;
            }
        }
    }
}