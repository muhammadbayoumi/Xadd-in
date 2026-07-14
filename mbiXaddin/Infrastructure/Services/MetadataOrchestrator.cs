/* ========================================================================================================
 * FILE: MetadataOrchestrator.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The central coordinator for loading, resolving, and registering all TIER-1 metadata.
 *
 * PIPELINE (6 phases):
 *   Phase 1:   Parallel TSV fetch (6 Google Sheets) — OR load from SQLite (offline)
 *   Phase 1.5: Persist raw entities to SQLite TIER-1 tables (ReplaceAll)
 *   Phase 2:   Resolve all _RAW JSON bags via ConfigResolver
 *   Phase 3:   Graph construction (inheritance + linking)
 *   Phase 4:   SQLite operational table setup + MetadataRegistry registration
 *
 * DATA FLOW:
 *   Online:  Google Sheets → TSV → Parse → SQLite TIER-1 → Graph → Registry
 *   Offline: SQLite TIER-1 → Parse → Graph → Registry
 *
 * SECURITY:
 *   SOURCE_URI is NEVER stored in SQLite — stays in RAM only during online session.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.UI;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Web.UI.WebControls;

namespace mbiXaddin.Infrastructure.Services
{
    // ============================================================
    // INTERFACES
    // ============================================================

    public interface IMetadataOrchestrator
    {
        Task<MetadataOrigin> SyncMetadataAsync(bool forceRefresh = false, IStatusScope parentScope = null);
        Task<bool> LoadFromSqliteAsync();
    }

    public interface IMetadataRegistry
    {
        void Register(TableMetadataContext context);
        void RegisterRange(IEnumerable<TableMetadataContext> contexts);
        void Clear();
        TableMetadataContext Get(string entityKey);
        bool Contains(string entityKey);
        IReadOnlyList<TableMetadataContext> GetAll();
        IReadOnlyList<TableMetadataContext> GetVisible(LicenseTier userTier);
        IReadOnlyList<TableMetadataContext> GetByType(EntityType type);
        IReadOnlyList<TableMetadataContext> GetByGroup(string group);
        IReadOnlyList<TableMetadataContext> GetByDomain(BusinessDomain domain);
        IReadOnlyList<TableMetadataContext> GetConversionTables();
        IReadOnlyList<TableMetadataContext> GetCostTables();
        IReadOnlyList<string> GetAllKeys();
        int Count { get; }
        string GetDiagnostics();
        event Action OnRegistryRebuilt;
        void Dispose();
    }

    // ============================================================
    // ORCHESTRATOR
    // ============================================================

    public class MetadataOrchestrator : IMetadataOrchestrator
    {
        private const string SourceName = "MetaOrch";
        private const string MetaSyncKey = "_METADATA_SYNC";
        private static readonly TimeSpan MetaTtl = TimeSpan.FromHours(24);

        // Columns to EXCLUDE when storing DataSourceEntity (security). Sourced from SchemaGuardMap —
        // the single source of truth — so the schema guard, the persistence exclusion, and the
        // validation skip below can never disagree.
        private static readonly HashSet<string> SourceExcludeCols =
            new HashSet<string>(
                SchemaGuardMap.Entries.First(e => e.TableName == "_SYS_DATA_SOURCES").ExcludedColumns,
                StringComparer.OrdinalIgnoreCase);

        // Validation fields to SKIP when reading DataSourceEntity back from SQLite.
        // Aliased to SourceExcludeCols (strongest possible sync): any field we deliberately don't
        // persist cannot participate in post-load validation — otherwise every row from SQLite
        // gets rejected for "missing" SOURCE_URI that we ourselves chose not to save.
        private static readonly HashSet<string> SourceSkipValidationFields = SourceExcludeCols;

        private readonly ILoggerService _log;
        private readonly IMetadataRegistry _registry;
        private readonly IHttpClientService _http;
        private readonly LocalDbManager _db;
        private readonly SqlBuilderService _sqlBuilder;
        private readonly IStatusBarService _statusBar;

        private bool _tier1TablesReady;
        private readonly PipelineLogger _pipeLog;
        // Validation across all 6 entity types is performed up-front (right
        // after TSV fetch). This is the single place where SchemaRule, DataMap,
        // DataSource, ExportView and RibbonControl entities have
        // their Validate() methods invoked at sync time. Without this, 55 of
        // the 60 declared validation rules would remain dormant.
        private readonly ValidationOrchestrator _validator;

        // --------------------------------------------------------
        // CONSTRUCTOR
        // --------------------------------------------------------

        public MetadataOrchestrator(
            ILoggerService log,
            IMetadataRegistry registry,
            IHttpClientService http,
            LocalDbManager db,
            SqlBuilderService sqlBuilder,
            IStatusBarService statusBar,
            PipelineLogger pipeLog,
            ValidationOrchestrator validator)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _sqlBuilder = sqlBuilder ?? throw new ArgumentNullException(nameof(sqlBuilder));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _pipeLog = pipeLog;  // nullable — may not be available during early boot
            // Validator is required: the orchestrator is responsible for
            // surfacing user-data issues to the ETL Inspector, and that
            // pipeline goes through the validator.
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));

        }

        // ============================================================
        // PUBLIC API
        // ============================================================

        public async Task<MetadataOrigin> SyncMetadataAsync(bool forceRefresh = false, IStatusScope parentScope = null)
        {
            _log.LogInfo($"SyncMetadataAsync (Force={forceRefresh})", SourceName);

            // Gather the cache-vs-live facts. The TTL cache is only consulted when no refresh is
            // forced (skip the DB read entirely under force).
            bool cacheFresh = !forceRefresh && IsMetadataFresh();
            bool cacheLoaded = false;
            bool cacheHasUsableSources = false;

            if (cacheFresh)
            {
                _log.LogInfo("Metadata is fresh. Loading from SQLite.", SourceName);
                cacheLoaded = await LoadFromSqliteAsync().ConfigureAwait(false);

                // Safety net: if the offline load succeeded but produced zero usable sources
                // across every registered entity, the local cache is effectively empty
                // (possibly due to schema drift, a field-exclusion regression, or a corrupted
                // TIER-1 table). Don't trust "fresh" — heal via a network refresh below.
                cacheHasUsableSources = cacheLoaded && !HasNoUsableSources();
            }

            // Single, unit-tested provenance decision (defect #1): the TTL cache is authoritative
            // enough to SERVE reads (Origin=Cache) only when it was fresh, loaded, and non-empty.
            // A Cache origin must NOT drive destructive orphan cleanup downstream — SyncManager maps
            // it to MetadataOutcome.Cached, which closes ReconciliationGate.AllowOrphanCleanup.
            var origin = MetadataFreshnessPolicy.DetermineOrigin(
                forceRefresh, cacheFresh, cacheLoaded, cacheHasUsableSources);

            if (origin == MetadataOrigin.Cache)
                return MetadataOrigin.Cache;

            if (cacheFresh && cacheLoaded)
                _log.LogWarning(
                    "Loaded from SQLite but all entities have zero sources. " +
                    "Forcing online fetch to recover.", SourceName);
            // (cacheFresh && !cacheLoaded → SQLite load failed → fall through to network as before.)

            await RunOnlinePipeline(forceRefresh, parentScope).ConfigureAwait(false);
            return MetadataOrigin.Live;
        }

        /// <summary>
        /// True when every registered entity has zero sources — a strong signal that
        /// the SQLite cache is unusable even if LoadFromSqliteAsync reported success.
        /// </summary>
        private bool HasNoUsableSources()
        {
            try
            {
                var all = _registry.GetAll();
                if (all == null || all.Count == 0) return true;
                return all.All(ctx => ctx.Sources == null || ctx.Sources.Count == 0);
            }
            catch
            {
                // Defensive: if we can't determine state, don't force a network fetch —
                // let the caller proceed as if the cache were valid.
                return false;
            }
        }
        public async Task<bool> LoadFromSqliteAsync()
        {
            _log.LogInfo("LoadFromSqliteAsync (Offline)", SourceName);
            try
            {
                // Offline/fallback path: never allow a destructive TIER-1 rebuild here — we cannot
                // re-fetch from the server, so a drop would leave the cache unrecoverable.
                EnsureTier1Tables(allowDestructiveRebuild: false);

                var defs = ReadEntities<TableDefinitionEntity>("_SYS_DEFINITIONS");
                if (defs.Count == 0)
                {
                    _log.LogWarning("No metadata in SQLite. Offline load failed.", SourceName);
                    return false;
                }

                var cols = ReadEntities<SchemaRuleEntity>("_SYS_SCHEMA_RULES");
                // SOURCE_URI is excluded from persistence for security (see SourceExcludeCols),
                // so we must skip validating it on readback — otherwise every row gets rejected.
                var sources = ReadEntities<DataSourceEntity>(
                    "_SYS_DATA_SOURCES",
                    skipValidationFields: SourceSkipValidationFields);
                var maps = ReadEntities<DataMapEntity>("_SYS_DATA_MAP");
                var views = ReadEntities<ExportViewEntity>("_SYS_EXPORT_VIEWS");

                BuildAndRegister(defs, cols, sources, maps, views);
                _log.LogInfo($"Offline load complete. Entities={defs.Count}", SourceName);
                return true;
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Offline load failed: {ex.Message}", SourceName);
                return false;
            }
        }

        // ============================================================
        // ONLINE PIPELINE
        // ============================================================

        private async Task RunOnlinePipeline(bool forceRefresh, IStatusScope parentScope)
        {
            IStatusScope scope = parentScope;
            bool ownScope = false;

            if (scope == null)
            {
                scope = _statusBar?.BeginScope("Initializing System");
                ownScope = true;
            }

            try
            {
                // ═══════════ PHASE 1: PARALLEL TSV FETCH ═══════════
                scope?.Update("Metadata", "Fetching metadata...");

                var tDef = FetchTsvAsync<TableDefinitionEntity>(Endpoints.SysDefinitionsUri.AbsoluteUri);
                var tSchema = FetchTsvAsync<SchemaRuleEntity>(Endpoints.SysSchemaRulesUri.AbsoluteUri);
                var tSources = FetchTsvAsync<DataSourceEntity>(Endpoints.SysDataSourcesUri.AbsoluteUri);
                var tMaps = FetchTsvAsync<DataMapEntity>(Endpoints.SysDataMapUri.AbsoluteUri);
                var tViews = FetchTsvAsync<ExportViewEntity>(Endpoints.SysExportViewsUri.AbsoluteUri);
                var tRibbonControls = FetchTsvAsync<RibbonControlEntity>(Endpoints.SysRibbonControlsUri.AbsoluteUri);

                await Task.WhenAll(tDef, tSchema, tSources, tMaps, tViews, tRibbonControls).ConfigureAwait(false); var rawDefs = await tDef;
                var rawCols = await tSchema;
                var rawSources = await tSources;
                var rawMaps = await tMaps;
                var rawViews = await tViews;
                var rawRibbonControls = await tRibbonControls;

                LogFetchErrors("SYS_DEFINITIONS", rawDefs);
                LogFetchErrors("SYS_SCHEMA_RULES", rawCols);
                LogFetchErrors("SYS_DATA_SOURCES", rawSources);
                LogFetchErrors("SYS_DATA_MAP", rawMaps);
                LogFetchErrors("SYS_EXPORT_VIEWS", rawViews);
                LogFetchErrors("SYS_RIBBON_CONTROLS", rawRibbonControls);

                // ═══════════ PHASE 1.1: COMPLETENESS GATE (D3/D6) ═══════════
                // One coherent generation or none: the 4 REGISTRY-CRITICAL sheets must all be
                // positively fresh before anything is persisted — a partial fetch must never
                // truncate good cached tables. Failures throw a TYPED exception carrying the REAL
                // cause (the old "SYS_DEFINITIONS is empty" hid a network timeout behind a
                // data-shaped message); SyncManager catches it and falls back to the SQLite cache.
                // Two degenerate shapes both abort:
                //   • transport failure (FetchFailed — FailReason set by FetchTsvAsync), and
                //   • "HTTP 200 but zero valid rows" while the cached table is NON-empty (an HTML
                //     interstitial or a fully-unparseable sheet must not wipe a good cache).
                var criticalFailures = new List<string>();
                CollectCriticalFailure(criticalFailures, "SYS_DEFINITIONS", "_SYS_DEFINITIONS", rawDefs);
                CollectCriticalFailure(criticalFailures, "SYS_SCHEMA_RULES", "_SYS_SCHEMA_RULES", rawCols);
                CollectCriticalFailure(criticalFailures, "SYS_DATA_SOURCES", "_SYS_DATA_SOURCES", rawSources);
                CollectCriticalFailure(criticalFailures, "SYS_DATA_MAP", "_SYS_DATA_MAP", rawMaps);

                if (criticalFailures.Count > 0)
                    throw new MetadataFetchException(criticalFailures);

                // Genuinely-empty definitions with an equally-empty cache: nothing to protect and
                // nothing to build — a true server-side configuration problem, named as such.
                if (rawDefs.Valid.Count == 0)
                    throw new MetadataFetchException(new[]
                    {
                        rawDefs.Errors.Count > 0
                            ? $"SYS_DEFINITIONS fetched OK but ALL {rawDefs.Errors.Count} row(s) were rejected by parsing/validation."
                            : "SYS_DEFINITIONS fetched OK but the published sheet contains 0 rows (server-side configuration)."
                    });

                // OPTIONAL sheets (views/ribbon) degrade independently: on a failed fetch this run
                // keeps the last-known cached rows (registry + SQLite untouched) instead of aborting
                // the whole generation or wiping them.
                bool viewsFresh = !rawViews.FetchFailed;
                bool ribbonFresh = !rawRibbonControls.FetchFailed;
                var effectiveViews = viewsFresh
                    ? rawViews.Valid
                    : ReadEntities<ExportViewEntity>("_SYS_EXPORT_VIEWS");
                if (!viewsFresh)
                    _log.LogWarning(
                        $"SYS_EXPORT_VIEWS fetch failed ({rawViews.FailReason}) — keeping {effectiveViews.Count} cached view(s).",
                        SourceName);
                if (!ribbonFresh)
                    _log.LogWarning(
                        $"SYS_RIBBON_CONTROLS fetch failed ({rawRibbonControls.FailReason}) — cached ribbon controls preserved.",
                        SourceName);

                // ═══════════ PHASE 1.25: ENTITY VALIDATION ═══════════
                // Run each entity's own Validate() method (declared via
                // IValidatableEntity) and surface failures as persistent
                // alerts in the ETL Inspector. Without this phase, 55 of
                // the 60 declared validation rules would never execute at
                // sync time — only TableDefinitionEntity rules ran via
                // SyncManager's per-entity validation, the other 6 entity
                // types had their Validate() methods written but never called.
                scope?.Update("Metadata", "Validating metadata...");
                ValidateAndAlertBatch(rawDefs.Valid, "SYS_DEFINITIONS");
                ValidateAndAlertBatch(rawCols.Valid, "SYS_SCHEMA_RULES");
                ValidateAndAlertBatch(rawSources.Valid, "SYS_DATA_SOURCES");
                ValidateAndAlertBatch(rawMaps.Valid, "SYS_DATA_MAP");
                ValidateAndAlertBatch(rawViews.Valid, "SYS_EXPORT_VIEWS");
                ValidateAndAlertBatch(rawRibbonControls.Valid, "SYS_RIBBON_CONTROLS");

                // ═══════════ PHASE 1.5: PERSIST TO SQLite (transactional) ═══════════
                // Optional sheets pass NULL on a failed fetch → their cached tables are left
                // untouched instead of being truncated-and-not-refilled.
                scope?.Update("Metadata", "Saving metadata locally...");
                bool persisted = PersistTier1ToSqlite(
                    rawDefs.Valid, rawCols.Valid, rawSources.Valid, rawMaps.Valid,
                    viewsFresh ? rawViews.Valid : null,
                    ribbonFresh ? rawRibbonControls.Valid : null);

                // ═══════════ PHASES 2–4: BUILD & REGISTER ═══════════
                // Always runs on the fresh in-memory data (plus cached optional views), so the
                // session stays fully functional even when the persist rolled back — the SQLite
                // cache simply remains last-known-good for the next offline boot.
                BuildAndRegister(rawDefs.Valid, rawCols.Valid, rawSources.Valid, rawMaps.Valid, effectiveViews, scope);

                // ═══════════ MARK SYNC TIME ═══════════
                // Only after a COMMITTED persist: IsMetadataFresh must never vouch for a cache
                // that was never actually refreshed.
                if (persisted)
                {
                    _db.SetSyncState(new SyncStateRecord
                    {
                        EntityKey = MetaSyncKey,
                        SourceKey = "*",
                        SyncStatus = "SYNCED",
                        SyncedAt = DateTime.UtcNow,
                        DecisionHash = DateTime.UtcNow.ToString("O")
                    });
                }
                else
                {
                    _log.LogWarning(
                        "Metadata freshness marker NOT advanced: local persist did not commit " +
                        "(cache is still the previous generation).", SourceName);
                }

                _log.LogInfo($"Online pipeline complete. Entities={rawDefs.Valid.Count}", SourceName);
                if (ownScope) scope?.Complete();
            }
            catch (Exception ex)
            {
                _log.LogError("Pipeline failed.", ex, SourceName);
                if (ownScope) scope?.Complete("Metadata sync failed");
                throw;
            }
            finally
            {
                if (ownScope) scope?.Dispose();
            }
        }

        // ============================================================
        // CORE: BUILD & REGISTER (shared by online + offline)
        // ============================================================

        private void BuildAndRegister(
            List<TableDefinitionEntity> defs,
            List<SchemaRuleEntity> cols,
            List<DataSourceEntity> sources,
            List<DataMapEntity> maps,
            List<ExportViewEntity> views,
            IStatusScope scope = null)
        {
            // ═══════════ PHASE 2: GRAPH CONSTRUCTION ═══════════
            scope?.Update("Metadata", "Building metadata graph...");

            var contexts = BuildContextGraph(defs, cols, sources, maps, views);

            // ═══════════ PHASE 4: SQLITE SETUP + REGISTRY ═══════════
            scope?.Update("Metadata", $"Setting up {contexts.Count} tables...");

            foreach (var ctx in contexts)
                EnsureOperationalTable(ctx);

            _registry.Clear();
            _registry.RegisterRange(contexts);

            _log.LogInfo(
                $"Registered {contexts.Count} contexts.", SourceName);

            // L4 link guard — needs the full registry, so it runs right after registration (both paths).
            RunLinkIntegrityCheck();
        }

        /// <summary>
        /// Validates every linked-entity reference (entity EXPORT_CONFIG + per-view VIEW_CONFIG) against
        /// the freshly built registry: the linked entity must exist, and a linked ViewKey must be one of
        /// THAT entity's active views — exactly what ExportEngine.RenderLinkedEntities resolves at export
        /// time (a miss there silently exports the full table). Findings flow through the same
        /// ValidationAlertBridge as every other validation result.
        /// </summary>
        private void RunLinkIntegrityCheck()
        {
            try
            {
                var entityKeys = new HashSet<string>(_registry.GetAllKeys());
                int broken = 0;

                foreach (var ctx in _registry.GetAll())
                {
                    var entityLinks = ctx.Definition?.EXPORT_CONFIG?.LinkedEntities;
                    if (entityLinks != null)
                        foreach (var link in entityLinks)
                            foreach (var finding in ConfigValidator.ValidateLink(
                                "EXPORT_CONFIG.LinkedEntities", link, entityKeys, ActiveViewKeys(link.EntityKey)))
                            {
                                broken++;
                                _log.LogWarning($"[LINK GUARD] {ctx.EntityKey}: {finding.Message}", SourceName);
                                ValidationAlertBridge.Raise(_pipeLog, ctx.EntityKey, "LINK_GUARD", finding);
                            }

                    foreach (var view in ctx.ExportViews)
                    {
                        var viewLinks = view.LinkedViews;
                        if (viewLinks == null) continue;
                        foreach (var link in viewLinks)
                            foreach (var finding in ConfigValidator.ValidateLink(
                                $"view {view.VIEW_KEY} · VIEW_CONFIG", link, entityKeys, ActiveViewKeys(link.EntityKey)))
                            {
                                broken++;
                                _log.LogWarning($"[LINK GUARD] {ctx.EntityKey}: {finding.Message}", SourceName);
                                ValidationAlertBridge.Raise(_pipeLog, ctx.EntityKey, "LINK_GUARD", finding);
                            }
                    }
                }

                if (broken > 0)
                    _log.LogWarning($"[LINK GUARD] {broken} broken linked-entity reference(s) found.", SourceName);
                else
                    _log.LogDebug("[LINK GUARD] All linked-entity references resolve.", SourceName);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[LINK GUARD] Check skipped: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// The linked entity's OWN active export-view keys, case-insensitive — matching
        /// TableMetadataContext.GetExportView, so the guard predicts export resolution exactly.
        /// null when the entity is not registered (ValidateLink then skips the ViewKey side).
        /// </summary>
        private ISet<string> ActiveViewKeys(string entityKey)
        {
            var linkedCtx = _registry.Get(entityKey);
            return linkedCtx != null
                ? new HashSet<string>(linkedCtx.ExportViews.Select(v => v.VIEW_KEY), StringComparer.OrdinalIgnoreCase)
                : null;
        }

        // ============================================================
        // PHASE 3: GRAPH CONSTRUCTION
        // ============================================================

        private List<TableMetadataContext> BuildContextGraph(
            IEnumerable<TableDefinitionEntity> definitions,
            IEnumerable<SchemaRuleEntity> allColumns,
            IEnumerable<DataSourceEntity> allSources,
            IEnumerable<DataMapEntity> allMaps,
            List<ExportViewEntity> allViews)
        {

            var allDefs = definitions
            .Where(d => d != null && !string.IsNullOrWhiteSpace(d.ENTITY_KEY))
            .ToList();

            var activeDefs = allDefs.Where(d => d.IS_ACTIVE).ToList();

            if (allDefs.Count != activeDefs.Count)
            {
                _log.LogWarning(
                    $"[MetaOrch] {allDefs.Count - activeDefs.Count} definition(s) skipped — IS_ACTIVE=false: " +
                    string.Join(", ", allDefs
                        .Where(d => !d.IS_ACTIVE)
                        .Select(d => $"'{d.ENTITY_KEY}'")),
                    SourceName);
            }

            // ── Fast-lookup indexes ──
            // Detect duplicate ENTITY_KEYs before building the dictionary.
            // Without this check, ToDictionary throws on duplicates (or last-wins silently).
            // We log which rows are dropped so the data entry team can fix the Google Sheet.
            var activeDefsRaw = definitions
                .Where(d => d != null && d.IS_ACTIVE && !string.IsNullOrWhiteSpace(d.ENTITY_KEY))
                .ToList();

            var defsMap = new Dictionary<string, TableDefinitionEntity>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in activeDefsRaw)
            {
                if (defsMap.ContainsKey(d.ENTITY_KEY))
                {
                    _log.LogWarning(
                        $"[DUPLICATE] ENTITY_KEY '{d.ENTITY_KEY}' appears more than once in SYS_DEFINITIONS. " +
                        $"Only the first occurrence is used — this duplicate row (DISPLAY_NAME='{d.DISPLAY_NAME}') is ignored. " +
                        $"Fix: remove the duplicate row from the Google Sheet.",
                        SourceName);
                    continue;
                }
                defsMap[d.ENTITY_KEY] = d;
            }
            var colsByEntity = allColumns
                .Where(c => c != null && !string.IsNullOrWhiteSpace(c.ENTITY_KEY))
                .GroupBy(c => c.ENTITY_KEY, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var sourcesByEntity = allSources
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.TARGET_ENTITY_KEY))
                .ToLookup(s => s.TARGET_ENTITY_KEY, StringComparer.OrdinalIgnoreCase);

            var mapsByProfile = allMaps
                .Where(m => m != null && !string.IsNullOrWhiteSpace(m.PROFILE_KEY))
                .ToLookup(m => m.PROFILE_KEY, StringComparer.OrdinalIgnoreCase);

            var viewsByEntity = (allViews ?? new List<ExportViewEntity>())
                .Where(v => v != null && v.IS_ACTIVE && !string.IsNullOrWhiteSpace(v.ENTITY_KEY))
                .ToLookup(v => v.ENTITY_KEY, StringComparer.OrdinalIgnoreCase);

            // Cross-reference validations (orphan columns/sources, profiles without mappings).
            LogCrossReferenceWarnings(defsMap, colsByEntity, allSources, mapsByProfile);

            var contexts = new List<TableMetadataContext>(defsMap.Count);
            foreach (var def in defsMap.Values)
            {
                contexts.Add(AssembleContext(
                    def, defsMap, colsByEntity, sourcesByEntity, mapsByProfile, viewsByEntity));
            }

            return contexts;
        }

        // ── Cross-reference validations: warn about rows that will silently do nothing ──
        // (orphan columns/sources whose ENTITY_KEY has no active definition, and profiles
        // that resolve to no data-map rows). Log-only; does not affect the produced graph.
        private void LogCrossReferenceWarnings(
            Dictionary<string, TableDefinitionEntity> defsMap,
            Dictionary<string, List<SchemaRuleEntity>> colsByEntity,
            IEnumerable<DataSourceEntity> allSources,
            ILookup<string, DataMapEntity> mapsByProfile)
        {
            // ── Cross-reference: orphan columns (SCHEMA_RULES → DEFINITIONS) ──
            // Columns whose ENTITY_KEY does not match any active definition are wasted rows.
            foreach (var entityKey in colsByEntity.Keys)
            {
                if (!defsMap.ContainsKey(entityKey))
                    _log.LogWarning(
                        $"[ORPHAN_COLS] SYS_SCHEMA_RULES has {colsByEntity[entityKey].Count} column(s) " +
                        $"for ENTITY_KEY='{entityKey}' but no matching active entity exists in SYS_DEFINITIONS. " +
                        $"These columns are ignored. Fix: check ENTITY_KEY spelling or add the entity to SYS_DEFINITIONS.",
                        SourceName);
            }

            // ── Cross-reference: orphan sources (DATA_SOURCES → DEFINITIONS) ──
            // Sources pointing to a non-existent entity will never sync.
            var allSourceKeys = allSources
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.TARGET_ENTITY_KEY))
                .Select(s => s.TARGET_ENTITY_KEY)
                .Distinct(StringComparer.OrdinalIgnoreCase);

            foreach (var entityKey in allSourceKeys)
            {
                if (!defsMap.ContainsKey(entityKey))
                    _log.LogWarning(
                        $"[ORPHAN_SRC] SYS_DATA_SOURCES has source(s) targeting ENTITY_KEY='{entityKey}' " +
                        $"but no matching active entity exists in SYS_DEFINITIONS. " +
                        $"These sources will never sync. Fix: check TARGET_ENTITY_KEY spelling.",
                        SourceName);
            }

            // ── Cross-reference: profiles without mappings ──
            // A source with a PROFILE_KEY that has no rows in SYS_DATA_MAP produces an empty table.
            foreach (var src in allSources.Where(s => s != null && s.IS_ACTIVE))
            {
                string profile = src.PROFILE_KEY;
                if (!string.IsNullOrWhiteSpace(profile) && !mapsByProfile[profile].Any())
                    _log.LogWarning(
                        $"[NO_MAPPING] Source '{src.SOURCE_KEY}' uses PROFILE_KEY='{profile}' " +
                        $"but SYS_DATA_MAP has no mappings for this profile. " +
                        $"Table '{src.TARGET_ENTITY_KEY}' will be empty after sync. " +
                        $"Fix: add mapping rows to SYS_DATA_MAP with PROFILE_KEY='{profile}'.",
                        SourceName);
            }

            // ── Cross-reference: duplicate SOURCE_KEY (data-safety for the #8 row provenance) ──
            // SOURCE_KEY uniquely identifies a source — it keys _SYS_SYNC_STATE and the _SRC per-row
            // provenance. A duplicate makes BOTH ambiguous: removing one source could then delete the
            // other's rows. Surface it as a persistent ETL alert (Error) so the master sheet gets fixed;
            // the sync is not aborted (existing rows are left intact).
            var duplicateSourceKeys = allSources
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.SOURCE_KEY))
                .GroupBy(s => s.SOURCE_KEY.Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .ToList();

            foreach (var dup in duplicateSourceKeys)
            {
                var targets = dup
                    .Select(s => string.IsNullOrWhiteSpace(s.TARGET_ENTITY_KEY) ? "(no target)" : s.TARGET_ENTITY_KEY)
                    .ToList();

                string msg =
                    $"SOURCE_KEY '{dup.Key}' appears {dup.Count()} times in SYS_DATA_SOURCES " +
                    $"(targets: {string.Join(", ", targets)}). SOURCE_KEY must be UNIQUE — it keys the " +
                    "sync state and per-row provenance, so a duplicate can make a removed source delete " +
                    "another source's rows. Fix: give each source a distinct SOURCE_KEY.";

                _log.LogError($"[DUPLICATE_SOURCE_KEY] {msg}", null, SourceName);
                ValidationAlertBridge.Raise(
                    _pipeLog,
                    targets.FirstOrDefault() ?? "SYS_DATA_SOURCES",
                    dup.Key,
                    ValidationResult.Fail("SOURCE_KEY", msg));
            }
        }

        // ── Assemble one TableMetadataContext for a definition: resolve inheritance,
        // local column overrides, sources, profile-scoped maps, inline JSON config, then
        // validate completeness (log-only). ──
        private TableMetadataContext AssembleContext(
            TableDefinitionEntity def,
            Dictionary<string, TableDefinitionEntity> defsMap,
            Dictionary<string, List<SchemaRuleEntity>> colsByEntity,
            ILookup<string, DataSourceEntity> sourcesByEntity,
            ILookup<string, DataMapEntity> mapsByProfile,
            ILookup<string, ExportViewEntity> viewsByEntity)
        {
            // ── PARENT_KEY cross-reference check ─────────────────────────────────────
            // Runs before inheritance so the user is warned immediately if the key is wrong.
            if (!string.IsNullOrWhiteSpace(def.PARENT_KEY) &&
                !defsMap.ContainsKey(def.PARENT_KEY))
            {
                _log.LogWarning(
                    $"[ERR_REF] Table '{def.ENTITY_KEY}' has PARENT_KEY='{def.PARENT_KEY}' " +
                    $"but no matching ENTITY_KEY was found in SYS_DEFINITIONS. " +
                    $"Inheritance will be skipped — '{def.ENTITY_KEY}' will be treated as a root entity. " +
                    $"Fix: check the PARENT_KEY spelling in the Google Sheet.",
                    SourceName);
            }
            // ── 1. Inheritance ──
            var resolvedCols = new Dictionary<string, SchemaRuleEntity>(
                StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(def.PARENT_KEY) &&
                defsMap.TryGetValue(def.PARENT_KEY, out var parentDef))
            {
                def.MergeWithParent(parentDef);

                if (colsByEntity.TryGetValue(def.PARENT_KEY, out var parentCols))
                    foreach (var c in parentCols)
                        resolvedCols[c.ATTRIBUTE_KEY] = c;
            }

            // ── 2. Local columns override parent ──
            if (colsByEntity.TryGetValue(def.ENTITY_KEY, out var localCols))
                foreach (var c in localCols)
                    resolvedCols[c.ATTRIBUTE_KEY] = c;

            // ── 3. Sources ──
            var mySources = sourcesByEntity[def.ENTITY_KEY].ToList();

            // ── 4. Maps (deduplicated), profile-key resolved ──
            var myMaps = ResolveEntitySourceMaps(def, mySources, mapsByProfile);

            // ── 5. RESOLVE inline _RAW JSON bags (Phase 2.5) ──
            // Pass _log so ConfigResolver can report broken JSON and successful resolutions.
            using (var presetSession = _pipeLog?.BeginSession(def.ENTITY_KEY))
            {
                ConfigResolver.ResolveAll(def, resolvedCols.Values, mySources, myMaps, _log, presetSession);
            }

            // ── 6. Build context ──
            var myViews = viewsByEntity[def.ENTITY_KEY].ToList();
            var ctx = new TableMetadataContext(
                def, resolvedCols.Values, mySources, myMaps, myViews);

            // ── 8. Validate (log only) ──
            var report = ctx.ValidateCompleteness();
            if (!report.IsValid)
                foreach (var r in report.GetWarnings())
                    _log.LogWarning($"[{def.ENTITY_KEY}] {r.FieldName}: {r.Message}", SourceName);

            return ctx;
        }

        // ── Resolve a definition's profile-scoped, de-duplicated data maps. PROFILE_KEY of
        // null or "DEFAULT" resolves to the ENTITY_KEY. Log-only diagnostics on resolution. ──
        private List<DataMapEntity> ResolveEntitySourceMaps(
            TableDefinitionEntity def,
            List<DataSourceEntity> mySources,
            ILookup<string, DataMapEntity> mapsByProfile)
        {
            var seenSigs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var myMaps = new List<DataMapEntity>();

            foreach (var src in mySources)
            {
                string profile = src.PROFILE_KEY;
                string profileOrigin;   // ← tracks how profile was resolved

                if (string.IsNullOrWhiteSpace(profile))
                {
                    profile = def.ENTITY_KEY;
                    profileOrigin = "auto";     // فارغ → النظام حلّها
                }
                else if (string.Equals(profile, "DEFAULT", StringComparison.OrdinalIgnoreCase))
                {
                    profile = def.ENTITY_KEY;
                    profileOrigin = "default";  // كتب DEFAULT → النظام حوّلها
                }
                else
                {
                    profileOrigin = "custom";   // عيّن profile مخصص
                }

                // Log profile resolution
                switch (profileOrigin)
                {
                    case "auto":
                        _log.LogDebug(
                            $"[PROFILE] Source '{src.SOURCE_KEY}': PROFILE_KEY is empty — " +
                            $"auto-resolved to '{profile}' (=ENTITY_KEY).", SourceName);
                        break;
                    case "default":
                        _log.LogDebug(
                            $"[PROFILE] Source '{src.SOURCE_KEY}': PROFILE_KEY='DEFAULT' — " +
                            $"mapped to '{profile}' (=ENTITY_KEY).", SourceName);
                        break;
                    case "custom":
                        _log.LogDebug(
                            $"[PROFILE] Source '{src.SOURCE_KEY}': custom PROFILE_KEY='{profile}'.",
                            SourceName);
                        break;
                }

                foreach (var map in mapsByProfile[profile])
                {
                    string sig = $"{profile}|{map.TARGET_ATTRIBUTE_KEY}|{map.SOURCE_EXPRESSION}";
                    if (seenSigs.Add(sig)) myMaps.Add(map);
                }
            }

            return myMaps;
        }

        // ============================================================
        // PHASE 4: ENSURE OPERATIONAL TABLE
        // ============================================================

        private void EnsureOperationalTable(TableMetadataContext ctx)
        {
            try
            {
                if (_db.TableExists(ctx.EntityKey)) return;

                string setupSql = _sqlBuilder.BuildFullSetupScript(ctx);
                if (!string.IsNullOrWhiteSpace(setupSql))
                {
                    _db.ExecuteNonQuery(setupSql);
                    _log.LogInfo($"Created table '{ctx.EntityKey}'.", SourceName);
                }
            }
            catch (Exception ex)
            {
                _log.LogError($"Failed to create table '{ctx.EntityKey}'.", ex, SourceName);
            }
        }

        // ============================================================
        // TIER-1 SQLite STORAGE
        // ============================================================

        /// <summary>
        /// Optional FORCE lever for TIER-1 rebuilds. The rebuild trigger is the schema FINGERPRINT —
        /// a SHA-256 of the full TIER-1 DDL text — so any edit to BuildTier1Setup() (table/column
        /// added, removed or renamed) triggers the rebuild automatically. Bump this only to force a
        /// rebuild WITHOUT a DDL change (the value is folded into the fingerprint text).
        /// History: v4→v5 SYS_RIBBON_CONTROLS; v5→v6 alerts +COLUMN_KEY/CODE; v6→v7 VIEW_CONFIG bag;
        /// v7→v8 switch to fingerprint-based detection (this bump forces the one migration rebuild).
        /// </summary>
        private const int Tier1SchemaVersion = 8;

        /// <summary>
        /// Creates or rebuilds the entity-backed TIER-1 system tables (SchemaGuardMap) when their
        /// structure changed. Detection is DYNAMIC: the SHA-256 fingerprint of the current DDL is
        /// compared with the one stored in _SYS_SYNC_STATE[_TIER1_SCHEMA].SchemaHash — mirroring the
        /// TIER-2 EnsurePhysicalSchema pattern (the old manual RowCount version compare is retired).
        /// TIER-1 is a pure metadata cache — safe to drop; data is re-fetched from the master source.
        /// Runs once per process; called from both the online (PersistTier1Data) and offline
        /// (LoadFromSqliteAsync) paths.
        /// <paramref name="allowDestructiveRebuild"/> guards the DROP-and-recreate path: it is only
        /// true on the online persist path (where fresh data will immediately repopulate the tables).
        /// Offline/fallback callers pass false so a schema-drift never wipes the cache with no way to
        /// re-fetch — the real migration is deferred to the next online sync.
        /// </summary>
        private void EnsureTier1Tables(bool allowDestructiveRebuild)
        {
            if (_tier1TablesReady) return;

            try
            {
                string ddl = SqlBuilderService.BuildTier1Setup();
                string currentHash = HashUtility.Sha256Hex(ddl + "|v" + Tier1SchemaVersion);

                string storedHash = null;
                bool anchorTableExists = false;
                try
                {
                    storedHash = _db.GetSyncState("_TIER1_SCHEMA")?.SchemaHash;
                    anchorTableExists = _db.TableExists("_SYS_DEFINITIONS");
                }
                catch { /* [EXPECTED] _SYS_SYNC_STATE may not exist on first boot → fresh-install path below. */ }

                if (storedHash == currentHash)
                {
                    // Structure unchanged. CREATE IF NOT EXISTS is cheap insurance against a manually
                    // dropped table; the additive alert migrations are idempotent.
                    _db.ExecuteNonQuery(ddl);
                    EnsureAlertColumns();
                    EnsureAlertDedupIndex();
                }
                else if (storedHash == null && !anchorTableExists)
                {
                    // Fresh install — nothing to drop.
                    _log.LogInfo("TIER-1 fresh install: creating system tables.", SourceName);
                    _db.ExecuteNonQuery(ddl);
                    EnsureAlertColumns();
                    EnsureAlertDedupIndex();
                    SaveTier1Fingerprint(currentHash, "SCHEMA_CREATED");
                }
                else if (!allowDestructiveRebuild)
                {
                    // Drift detected, but a destructive rebuild is UNSAFE here (offline / SQLite fallback):
                    // dropping the system tables would leave them empty with no way to re-fetch from the
                    // master source — an unrecoverable offline wipe. Keep the existing tables readable
                    // (BuildTier1Setup is CREATE IF NOT EXISTS — additive, never drops), do NOT advance the
                    // fingerprint, and do NOT mark ready, so the next ONLINE sync performs the real
                    // migration once fresh data is available to repopulate.
                    _log.LogWarning(
                        $"TIER-1 schema drift detected offline (stored=[{Trunc8(storedHash)}] -> current=[{Trunc8(currentHash)}]). " +
                        "Deferring destructive rebuild until the next online sync; cached system tables preserved.",
                        SourceName);
                    _db.ExecuteNonQuery(ddl);
                    EnsureAlertColumns();
                    EnsureAlertDedupIndex();
                    return;
                }
                else
                {
                    // Structure drifted (online path) — or a legacy DB from the RowCount-version era (no
                    // fingerprint stored yet): one atomic rebuild migrates it to the fingerprint scheme.
                    // Safe here because fresh TIER-1 data repopulates the tables immediately after.
                    _log.LogInfo(
                        $"TIER-1 schema drift: stored=[{Trunc8(storedHash)}] -> current=[{Trunc8(currentHash)}]. Rebuilding system tables.",
                        SourceName);
                    RebuildTier1Tables(ddl, currentHash, storedHash);
                }

                // Belt and suspenders: the fingerprint sees DDL changes; this sees the OTHER drift
                // direction — an entity changed without a DDL change (the HEADER_TEXT crash class).
                RunSchemaIntegrityCheck();

                _tier1TablesReady = true;
            }
            catch (Exception ex)
            {
                _log.LogError("Failed to create TIER-1 tables.", ex, SourceName);
            }
        }

        /// <summary>
        /// Drift audit over every SchemaGuardMap table: compares the entity's serialized columns
        /// (exactly what BulkInsert will emit) with the live table columns, logging each finding and
        /// raising a persistent alert through the ONE validation bridge (visible in the ETL console).
        /// MISSING_COLUMN = the next sync INSERT would crash; DEAD_COLUMN = never populated.
        /// Never throws — an audit failure must not block startup.
        /// </summary>
        private void RunSchemaIntegrityCheck()
        {
            try
            {
                int errors = 0, warnings = 0;

                foreach (var entry in SchemaGuardMap.Entries)
                {
                    var entityColumns = SchemaIntegrityCheck.GetEntityColumns(entry.EntityType, entry.ExcludedColumns);
                    var tableColumns = _db.GetTableColumnNames(entry.TableName);

                    foreach (var finding in SchemaIntegrityCheck.Compare(entry.TableName, entityColumns, tableColumns))
                    {
                        if (finding.Severity >= ValidationSeverity.Error)
                        {
                            errors++;
                            _log.LogError($"[SCHEMA GUARD] {finding.Message}", null, SourceName);
                        }
                        else
                        {
                            warnings++;
                            _log.LogWarning($"[SCHEMA GUARD] {finding.Message}", SourceName);
                        }

                        // Same bridge every validation finding uses (null pipeLog tolerated inside).
                        ValidationAlertBridge.Raise(_pipeLog, entry.TableName, "SCHEMA_GUARD", finding);
                    }
                }

                if (errors + warnings > 0)
                    _log.LogWarning(
                        $"[SCHEMA GUARD] Drift detected across system tables: {errors} error(s), {warnings} warning(s).",
                        SourceName);
                else
                    _log.LogDebug("[SCHEMA GUARD] Model and DDL are in sync for all system tables.", SourceName);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[SCHEMA GUARD] Check skipped: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Drops and recreates the entity-backed TIER-1 tables inside ONE transaction: a crash
        /// mid-rebuild rolls back to the previous schema AND the previous fingerprint, so the rebuild
        /// simply retries on the next startup. The drop list is SchemaGuardMap (single source) — the
        /// three operational tables (_SYS_PERSISTENT_ALERTS, _SYS_PIPELINE_LOG, _SYS_SYNC_STATE) are
        /// never dropped. TIER-1 data is re-fetched on the next online sync (existing behavior: an
        /// offline boot right after a schema change sees empty metadata until that sync).
        /// </summary>
        private void RebuildTier1Tables(string ddl, string currentHash, string storedHash)
        {
            if (!_db.BeginTransaction())
                throw new InvalidOperationException("TIER-1 rebuild aborted: could not begin transaction.");

            try
            {
                foreach (var entry in SchemaGuardMap.Entries)
                    _db.ExecuteNonQuery($"DROP TABLE IF EXISTS [{entry.TableName}];");

                _db.ExecuteNonQuery(ddl);
                EnsureAlertColumns();   // additive ALTER on the non-dropped alerts table
                SaveTier1Fingerprint(currentHash, "SCHEMA_REBUILT");

                if (!_db.Commit())
                    throw new InvalidOperationException("TIER-1 rebuild commit failed (rolled back).");
            }
            catch
            {
                _db.Rollback();   // no-op when Commit already rolled back
                throw;
            }

            EnsureAlertDedupIndex();

            // Forensic pipeline record — same SCHEMA_DRIFT event TIER-2 uses (pipeLog is nullable
            // during early boot; skip silently then).
            if (_pipeLog != null)
                using (var driftSession = _pipeLog.BeginSession("_TIER1_SCHEMA"))
                    driftSession.LogSchemaDrift(Trunc8(storedHash), Trunc8(currentHash), SchemaGuardMap.Entries.Count);
        }

        /// <summary>Stores the TIER-1 schema fingerprint (mirrors TIER-2's SCHEMA_CREATED/SCHEMA_REBUILT states).</summary>
        private void SaveTier1Fingerprint(string hash, string status)
        {
            _db.SetSyncState(new SyncStateRecord
            {
                EntityKey = "_TIER1_SCHEMA",
                SourceKey = "*",
                SchemaHash = hash,
                SyncStatus = status,
                SyncedAt = DateTime.UtcNow
            });
        }

        /// <summary>
        /// P4.2/P4.3: dedupe existing unresolved alerts then ensure the partial UNIQUE index the
        /// atomic upsert (LogPersistentAlert) relies on. Guarded — must not block startup.
        /// </summary>
        private void EnsureAlertDedupIndex()
        {
            try { _db.ExecuteNonQuery(AlertSql.DedupAndIndexSql()); }
            catch (Exception alertEx)
            {
                _log.LogWarning($"Alert dedup/index migration skipped: {alertEx.Message}", SourceName);
            }
        }

        /// <summary>First 8 hex chars of a fingerprint for log lines; "NULL" when absent.</summary>
        private static string Trunc8(string hash) =>
            string.IsNullOrEmpty(hash) ? "NULL" : hash.Substring(0, Math.Min(8, hash.Length));

        /// <summary>
        /// Idempotently adds the P4 structured-identity columns (COLUMN_KEY, CODE) to
        /// _SYS_PERSISTENT_ALERTS on existing databases — the table is never dropped on schema upgrade,
        /// so ALTER is the only way. No-op when the columns already exist (fresh DBs get them from
        /// BuildTier1Setup). Never throws — a failed migration must not block startup.
        /// </summary>
        private void EnsureAlertColumns()
        {
            try
            {
                var existing = _db.GetTableColumnNames("_SYS_PERSISTENT_ALERTS");

                if (existing.Count == 0) return; // table absent (fresh DB already handled by CREATE)

                if (!existing.Contains("COLUMN_KEY"))
                    _db.ExecuteNonQuery("ALTER TABLE [_SYS_PERSISTENT_ALERTS] ADD COLUMN COLUMN_KEY TEXT;");
                if (!existing.Contains("CODE"))
                    _db.ExecuteNonQuery("ALTER TABLE [_SYS_PERSISTENT_ALERTS] ADD COLUMN CODE TEXT;");
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Alert column migration skipped: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Collects an abort reason for a REGISTRY-CRITICAL sheet: transport failure (FailReason)
        /// or a degenerate "200 OK / zero valid rows" fetch while the cached table still has rows
        /// (persisting that would silently destroy a good cache).
        /// </summary>
        private void CollectCriticalFailure<T>(
            List<string> failures, string label, string cacheTable, FetchResult<T> result)
        {
            if (result.FetchFailed)
            {
                failures.Add($"{label}: {result.FailReason}");
                return;
            }

            if (result.Valid.Count == 0 && CachedTableHasRows(cacheTable))
            {
                failures.Add(
                    $"{label}: fetch returned 0 valid rows (raw errors: {result.Errors.Count}) while the " +
                    "local cache is non-empty — refusing to overwrite a good cache with nothing.");
            }
        }

        private bool CachedTableHasRows(string tableName)
        {
            try
            {
                if (!_db.TableExists(tableName)) return false;
                object count = _db.ExecuteScalar($"SELECT COUNT(*) FROM [{tableName}];");
                return count != null && count != DBNull.Value && Convert.ToInt64(count) > 0;
            }
            catch
            {
                // Unknowable cache state → don't block the pipeline on the degenerate-fetch guard.
                return false;
            }
        }

        /// <summary>
        /// Stores the fetched TIER-1 lists in SQLite — ALL-OR-NOTHING inside one transaction, so a
        /// mid-persist crash/failure can never leave a table truncated-but-empty for the next
        /// offline boot (the previous generation stays intact on rollback).
        /// Pass NULL for an optional list (views/ribbon) to leave its cached table untouched.
        /// SOURCE_URI is excluded from _SYS_DATA_SOURCES (security).
        /// Returns true only when the transaction COMMITTED.
        /// </summary>
        private bool PersistTier1ToSqlite(
            List<TableDefinitionEntity> defs,
            List<SchemaRuleEntity> cols,
            List<DataSourceEntity> sources,
            List<DataMapEntity> maps,
            List<ExportViewEntity> views,
            List<RibbonControlEntity> ribbonControls = null)
        {
            // Never proceed non-transactionally: if another component holds the shared connection's
            // transaction, skipping this persist keeps the cache last-known-good — strictly better
            // than risking the truncate-without-insert corruption this method exists to prevent.
            if (!_db.BeginTransaction())
            {
                _log.LogError(
                    "TIER-1 persist SKIPPED: could not own a transaction (another one is active). " +
                    "Cache left at the previous generation.", null, SourceName);
                return false;
            }

            try
            {
                // Fresh TIER-1 data is in hand, so a destructive rebuild is safe — and being inside
                // the transaction, even a crash between rebuild and refill rolls back cleanly.
                EnsureTier1Tables(allowDestructiveRebuild: true);

                PersistTable("_SYS_DEFINITIONS", defs.Select(e => EntityToRow(e)).ToList());
                PersistTable("_SYS_SCHEMA_RULES", cols.Select(e => EntityToRow(e)).ToList());
                PersistTable("_SYS_DATA_SOURCES", sources.Select(e => EntityToRow(e, SourceExcludeCols)).ToList());
                PersistTable("_SYS_DATA_MAP", maps.Select(e => EntityToRow(e)).ToList());

                if (views != null)
                    PersistTable("_SYS_EXPORT_VIEWS", views.Select(e => EntityToRow(e)).ToList());
                if (ribbonControls != null)
                    PersistTable("_SYS_RIBBON_CONTROLS", ribbonControls.Select(e => EntityToRow(e)).ToList());

                if (!_db.Commit())
                    throw new InvalidOperationException("SQLite commit failed (already rolled back).");

                _log.LogInfo(
                    $"TIER-1 persisted: Defs={defs.Count} Cols={cols.Count} " +
                    $"Sources={sources.Count} Maps={maps.Count} " +
                    $"Views={(views == null ? "cached" : views.Count.ToString())} " +
                    $"RibbonControls={(ribbonControls == null ? "cached" : ribbonControls.Count.ToString())}",
                    SourceName);
                return true;
            }
            catch (Exception ex)
            {
                _db.Rollback();
                _log.LogError(
                    "Failed to persist TIER-1 data — transaction rolled back, cache left at the " +
                    "previous generation.", ex, SourceName);
                return false;
            }
        }

        /// <summary>
        /// Truncate-then-refill one TIER-1 table inside the ambient transaction, verifying each
        /// step: TruncateTable/BulkInsert swallow their own internal exceptions, so their return
        /// values are the ONLY corruption signal. A zero-row insert for a non-empty list is a hard
        /// failure (would commit an empty table); a PARTIAL count is logged but tolerated — the
        /// insert is OR IGNORE, so legitimately-duplicate PKs in a sheet row must not nuke the run.
        /// </summary>
        private void PersistTable(string tableName, List<Dictionary<string, object>> rows)
        {
            if (!_db.TruncateTable(tableName))
                throw new InvalidOperationException($"Truncate failed for '{tableName}'.");

            if (rows.Count == 0) return;

            int inserted = _db.BulkInsert(tableName, rows);
            if (inserted == 0)
                throw new InvalidOperationException(
                    $"BulkInsert wrote 0/{rows.Count} rows into '{tableName}'.");

            if (inserted < rows.Count)
                _log.LogWarning(
                    $"[{tableName}] Partial insert: {inserted}/{rows.Count} rows (duplicates ignored by PK).",
                    SourceName);
        }

        /// <summary>
        /// Checks if metadata was synced recently enough to skip network.
        /// </summary>
        private bool IsMetadataFresh()
        {
            try
            {
                var state = _db.GetSyncState(MetaSyncKey);
                if (state == null || !state.SyncedAt.HasValue) return false;

                return (DateTime.UtcNow - state.SyncedAt.Value) < MetaTtl;
            }
            catch
            {
                return false;
            }
        }

        // ============================================================
        // ENTITY ↔ SQLITE CONVERSION
        // ============================================================

        /// <summary>
        /// Converts any entity to a Dictionary for BulkInsert.
        /// Uses JObject.FromObject to respect [JsonProperty] names.
        /// Handles: bool → 0/1, null → DBNull, enum → string.
        /// </summary>
        private static Dictionary<string, object> EntityToRow(
            object entity,
            HashSet<string> excludeColumns = null)
        {
            var json = JObject.FromObject(entity);
            var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

            foreach (var prop in json.Properties())
            {
                if (excludeColumns != null && excludeColumns.Contains(prop.Name))
                    continue;

                switch (prop.Value.Type)
                {
                    case JTokenType.Null:
                    case JTokenType.Undefined:
                        dict[prop.Name] = DBNull.Value;
                        break;

                    case JTokenType.Boolean:
                        dict[prop.Name] = prop.Value.Value<bool>() ? 1 : 0;
                        break;

                    case JTokenType.Integer:
                        dict[prop.Name] = prop.Value.Value<long>();
                        break;

                    case JTokenType.Float:
                        dict[prop.Name] = prop.Value.Value<decimal>();
                        break;

                    case JTokenType.Object:
                    case JTokenType.Array:
                        // Nested JSON → store as string
                        dict[prop.Name] = prop.Value.ToString(Newtonsoft.Json.Formatting.None);
                        break;

                    default:
                        dict[prop.Name] = prop.Value.ToString();
                        break;
                }
            }

            return dict;
        }

        /// <summary>
        /// Reads entities from a SQLite TIER-1 table.
        /// Converts each DataRow → JObject → Entity (respects [JsonProperty] + [JsonConverter]).
        ///
        /// Post-deserialization validation (v2):
        ///   If entity implements IValidatableEntity, Validate() is called after deserialization.
        ///   - Critical errors → entity REJECTED (not added to results) + logged
        ///   - Non-critical errors → entity ACCEPTED + warnings logged
        ///   This catches silent deserialization failures (e.g., column name mismatch,
        ///   null PKs, invalid enums) that JObject.ToObject swallows silently.
        ///
        /// <paramref name="skipValidationFields"/> suppresses validation errors for the
        /// listed field names. Required for columns that are deliberately excluded from
        /// persistence (e.g. SOURCE_URI for security) — the entity's Validate() would
        /// otherwise mark them as Critical on every offline load and cause mass rejection.
        /// </summary>
        private List<T> ReadEntities<T>(
            string tableName,
            HashSet<string> skipValidationFields = null) where T : class, new()
        {
            var results = new List<T>();
            try
            {
                var dt = _db.ExecuteDataTable($"SELECT * FROM [{tableName}];");
                if (dt == null || dt.Rows.Count == 0) return results;

                int accepted = 0;
                int rejected = 0;
                int warned = 0;

                foreach (DataRow row in dt.Rows)
                {
                    try
                    {
                        var json = new JObject();
                        foreach (DataColumn col in dt.Columns)
                        {
                            var val = row[col];
                            if (val == DBNull.Value || val == null) continue;

                            // INTEGER booleans (0/1) → keep as int, let JsonConverter handle
                            json[col.ColumnName] = JToken.FromObject(val);
                        }

                        var entity = json.ToObject<T>();
                        if (entity == null)
                        {
                            rejected++;
                            continue;
                        }

                        // ── Post-deserialization validation ──
                        if (entity is IValidatableEntity validatable)
                        {
                            // Filter out errors for fields that were deliberately not persisted
                            // (e.g. SOURCE_URI for DataSourceEntity). Without this filter, any
                            // such field flagged as Critical in Validate() would cause the row
                            // to be rejected on every offline read.
                            var errors = validatable.Validate()
                                .Where(e => skipValidationFields == null ||
                                            !skipValidationFields.Contains(e.FieldName))
                                .ToList();

                            if (errors.Count > 0)
                            {
                                bool hasCritical = errors.Any(e =>
                                    e.Severity == ValidationSeverity.Critical);

                                if (hasCritical)
                                {
                                    // الكيان يحتوي خطأ حرج (مثل PK فارغ) — رفضه
                                    rejected++;
                                    _log.LogWarning(
                                        $"[{tableName}] Row rejected (critical validation error): " +
                                        string.Join("; ", errors.Where(e =>
                                            e.Severity == ValidationSeverity.Critical)
                                            .Select(e => e.Message)),
                                        SourceName);
                                    continue;
                                }

                                // تحذيرات غير حرجة — قبول الكيان مع تسجيل
                                warned++;
                                _log.LogDebug(
                                    $"[{tableName}] Row accepted with {errors.Count} warning(s): " +
                                    string.Join("; ", errors.Take(3).Select(e => e.Message)) +
                                    (errors.Count > 3 ? $" (+{errors.Count - 3} more)" : ""),
                                    SourceName);
                            }
                        }

                        results.Add(entity);
                        accepted++;
                    }
                    catch (Exception ex)
                    {
                        rejected++;
                        _log.LogWarning(
                            $"Failed to deserialize row from '{tableName}': {ex.Message}", SourceName);
                    }
                }

                // ── Summary log (only if issues found) ──
                if (rejected > 0 || warned > 0)
                {
                    _log.LogInfo(
                        $"[{tableName}] ReadEntities complete: {accepted} accepted, " +
                        $"{rejected} rejected, {warned} with warnings (total rows: {dt.Rows.Count}).",
                        SourceName);
                }
            }
            catch (Exception ex)
            {
                _log.LogError($"ReadEntities failed for '{tableName}'.", ex, SourceName);
            }
            return results;
        }

        // ============================================================
        // HELPERS
        // ============================================================

        // ============================================================
        // NETWORK FETCH
        // ============================================================

        private async Task<FetchResult<T>> FetchTsvAsync<T>(string url) where T : class, new()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(url))
                    return FetchResult<T>.Empty("No URL configured.");

                string tsv = await _http.DownloadStringAsync(url).ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(tsv))
                    return FetchResult<T>.Empty("Empty response from server.");

                return await Task.Run(() => TsvParser.Parse<T>(tsv)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Fetch failed for '{typeof(T).Name}': {ex.Message}", SourceName);
                return FetchResult<T>.Empty($"Network error: {ex.Message}");
            }
        }

        private void LogFetchErrors<T>(string label, FetchResult<T> result)
        {
            if (result.Errors.Count == 0) return;

            foreach (var err in result.Errors)
                _log.LogWarning(
                    $"[{label}] Row {err.RowIndex}: {err.Message}", SourceName);

            _log.LogInfo(
                $"[{label}] Valid={result.Valid.Count} | Errors={result.Errors.Count}", SourceName);
        }

        // ============================================================
        // VALIDATION HELPER — bridges ValidationOrchestrator to alerts
        // ============================================================

        /// <summary>
        /// Runs ValidateBatch on a collection of entities and converts every
        /// failed result into a persistent alert visible in ETL Inspector.
        /// </summary>
        /// <typeparam name="T">Entity type implementing IValidatableEntity.</typeparam>
        /// <param name="entities">Entities just read from TSV — unfiltered.</param>
        /// <param name="sourceTable">Logical source table name (e.g. "SYS_DATA_SOURCES").
        /// Stored in alert's SOURCE_KEY so the ETL Inspector can group by sheet.</param>
        /// <remarks>
        /// SAFETY:
        ///   - Never throws. Validation failures are non-fatal at this stage —
        ///     they surface as alerts, but the sync continues. Hard validation
        ///     happens later in SyncManager (per-entity, with rejection).
        ///   - _pipeLog is nullable during early boot. We tolerate that and
        ///     fall back to writing only to the regular log.
        /// 
        /// SEVERITY MAPPING:
        ///   Critical / Error in Validation → AlertCatalog.ValidationFail (ERROR)
        ///   Warning                         → AlertCatalog.ValidationWarn (WARN)
        ///   Info                            → not surfaced (too noisy)
        /// </remarks>
        private void ValidateAndAlertBatch<T>(IEnumerable<T> entities, string sourceTable)
            where T : IValidatableEntity
        {
            if (entities == null) return;

            try
            {
                var summary = _validator.ValidateBatch(entities);

                if (summary == null || summary.Failed == 0)
                {
                    // No failures — log a single info line so the operator
                    // can see in the log that validation actually ran.
                    _log.LogInfo(
                        $"[VALIDATE/{sourceTable}] {summary?.Total ?? 0} entities validated, all passed.",
                        SourceName);
                    return;
                }

                _log.LogWarning(
                    $"[VALIDATE/{sourceTable}] {summary.Failed}/{summary.Total} entities failed validation. " +
                    $"Surfacing as persistent alerts.",
                    SourceName);

                if (_pipeLog == null) return;  // boot path — alerts will flow on next sync

                foreach (var report in summary.FailedReports)
                {
                    if (report == null || report.Results == null) continue;

                    // OperationName carries the entity key (set by
                    // ValidationOrchestrator.ExtractEntityKey when the
                    // report was created). Fallback if it's empty.
                    string entityKey = string.IsNullOrWhiteSpace(report.OperationName)
                        ? "UNKNOWN"
                        : report.OperationName;

                    // One mapping ValidationResult → alert, shared with SyncManager's bridge.
                    foreach (var result in report.Results)
                        ValidationAlertBridge.Raise(_pipeLog, entityKey, sourceTable, result);
                }
            }
            catch (Exception ex)
            {
                // Validation must never crash the sync. Log and swallow.
                _log.LogWarning(
                    $"[VALIDATE/{sourceTable}] Batch validation failed unexpectedly: {ex.Message}. " +
                    "Sync will continue without alerts for this batch.",
                    SourceName);
            }
        }
    }

    // ============================================================
    // SUPPORTING TYPES
    // ============================================================

    /// <summary>
    /// Thrown when the metadata generation cannot be trusted: a registry-critical sheet failed to
    /// fetch (transport) or came back degenerate (zero valid rows over a non-empty cache). The
    /// message carries the REAL causes — never a data-shaped guess like the old
    /// "SYS_DEFINITIONS is empty". SyncManager catches it and falls back to the SQLite cache.
    /// </summary>
    public sealed class MetadataFetchException : Exception
    {
        public MetadataFetchException(IEnumerable<string> failures)
            : base("Metadata fetch incomplete: " + string.Join(" | ", failures))
        {
        }
    }

    public sealed class FetchResult<T>
    {
        public List<T> Valid { get; } = new List<T>();
        public List<FetchRowError> Errors { get; } = new List<FetchRowError>();
        public string FailReason { get; private set; }

        public bool HasData => Valid.Count > 0;

        /// <summary>Transport/degenerate failure — the sheet was never actually received.</summary>
        public bool FetchFailed => !string.IsNullOrEmpty(FailReason);

        public static FetchResult<T> FromCache(List<T> items)
        {
            var r = new FetchResult<T>();
            if (items != null) r.Valid.AddRange(items);
            return r;
        }

        public static FetchResult<T> Empty(string reason = null)
            => new FetchResult<T> { FailReason = reason };
    }

    public sealed class FetchRowError
    {
        public int RowIndex { get; set; }
        public string Message { get; set; }
        public string RawValue { get; set; }
    }

    // ============================================================
    // TSV PARSER
    // ============================================================

    public static class TsvParser
    {
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,
            Dictionary<int, System.Reflection.PropertyInfo>>
            _mapCache = new System.Collections.Concurrent.ConcurrentDictionary<string,
                Dictionary<int, System.Reflection.PropertyInfo>>();

        public static FetchResult<T> Parse<T>(string tsv) where T : class, new()
        {
            var result = new FetchResult<T>();
            if (string.IsNullOrWhiteSpace(tsv)) return result;

            var lines = tsv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            if (lines.Length < 2) return result;

            var rawHeaders = lines[0].Split('\t');
            var headers = new string[rawHeaders.Length];
            for (int i = 0; i < rawHeaders.Length; i++)
                headers[i] = rawHeaders[i]?.Trim() ?? string.Empty;
            string cacheKey = typeof(T).FullName + "|" + string.Join("\t", headers);
            var propMap = _mapCache.GetOrAdd(cacheKey, _ => BuildPropertyMap<T>(headers));

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    var cells = line.Split('\t');
                    var obj = new T();

                    for (int j = 0; j < headers.Length && j < cells.Length; j++)
                    {
                        System.Reflection.PropertyInfo prop;
                        if (!propMap.TryGetValue(j, out prop)) continue;

                        string raw = cells[j]?.Trim();
                        if (string.IsNullOrEmpty(raw)) continue;

                        try
                        {
                            object converted = ConvertValue(raw, prop.PropertyType);
                            if (converted != null) prop.SetValue(obj, converted);
                        }
                        catch
                        {
                            result.Errors.Add(new FetchRowError
                            {
                                RowIndex = i,
                                Message = $"Cannot convert '{raw}' to {prop.PropertyType.Name} for {prop.Name}",
                                RawValue = raw
                            });
                        }
                    }

                    result.Valid.Add(obj);
                }
                catch (Exception ex)
                {
                    result.Errors.Add(new FetchRowError
                    { RowIndex = i, Message = ex.Message, RawValue = line });
                }
            }

            return result;
        }

        private static Dictionary<int, System.Reflection.PropertyInfo> BuildPropertyMap<T>(string[] headers)
        {
            var props = typeof(T).GetProperties(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            var byName = new Dictionary<string, System.Reflection.PropertyInfo>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var prop in props)
            {
                // FIX 1: تجاهل [JsonIgnore] — هذه properties محلولة بواسطة ConfigResolver
                if (prop.GetCustomAttributes(typeof(Newtonsoft.Json.JsonIgnoreAttribute), false).Length > 0)
                    continue;

                var attr = prop.GetCustomAttributes(typeof(Newtonsoft.Json.JsonPropertyAttribute), false)
                               .OfType<Newtonsoft.Json.JsonPropertyAttribute>()
                               .FirstOrDefault();

                string name = attr?.PropertyName ?? prop.Name;
                byName[name] = prop;
            }

            var map = new Dictionary<int, System.Reflection.PropertyInfo>();
            for (int i = 0; i < headers.Length; i++)
            {
                string header = headers[i]?.Trim();
                if (!string.IsNullOrWhiteSpace(header) && byName.TryGetValue(header, out var p))
                    map[i] = p;
            }

            return map;
        }

        private static object ConvertValue(string raw, Type targetType)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;

            Type underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

            if (underlying == typeof(string)) return raw;

            if (underlying == typeof(bool))
            {
                // Delegate to SmartConverter.IsTrue — same logic used in DataIngestionService
                // and ValidationOrchestrator. Accepts: 1/0, true/false, yes/no, y/n, نعم/لا, on/off
                bool? parsed = SmartConverter.IsTrue(raw);
                if (parsed.HasValue) return parsed.Value;

                // Value not recognised as boolean — return null so the entity
                // constructor default applies (e.g. IS_ACTIVE defaults to true)
                return null;
            }

            if (underlying == typeof(int))
                return int.TryParse(raw, out int i) ? (object)i : null;

            if (underlying == typeof(decimal))
                return decimal.TryParse(raw,
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out decimal d) ? (object)d : null;

            if (underlying == typeof(DateTime))
                return DateTime.TryParse(raw, out DateTime dt) ? (object)dt : null;

            // Enum — return null on parse failure so the entity property
            // keeps its declared default (e.g. MergeUpsert, Free, NONE) instead of
            // silently falling back to enum value 0 which can be dangerous:
            //   STORAGE_STRATEGY 0 = ReplaceAll  → deletes all data!
            //   ENTITY_TYPE      0 = COST        → wrong engine processing
            //   BUSINESS_DOMAIN  0 = MATERIAL    → wrong classification
            //   LICENSE_TIER     0 = Free        → opens access to everyone
            if (underlying.IsEnum)
            {
                // Common aliases that users type in Google Sheets instead of the exact enum value
                // (e.g. "Boolean" → "BOOL"). The alias map keeps valid-but-informal values working.
                string normalized = NormalizeEnumAlias(raw);
                // A genuinely invalid value is NOT swallowed here: Enum.Parse throws, and Parse<T>'s
                // per-cell catch records it in FetchResult.Errors (surfaced by the caller). The property
                // is then left at its safe declared default (e.g. MergeUpsert) — same end state as the old
                // silent null, but now the bad data-entry value is observable instead of vanishing.
                return Enum.Parse(underlying, normalized, ignoreCase: true);
            }
            // Class types — تُعالج بواسطة ConfigResolver
            if (underlying.IsClass)
                return null;

            try { return Convert.ChangeType(raw, underlying); }
            catch { /* [EXPECTED] Final fallback for unconvertible TSV values → null → caller uses default. */ return null; }
        }

        /// <summary>
        /// Maps common user-typed aliases to the exact enum value name.
        /// Prevents Enum.Parse from throwing on known misspellings or alternative names.
        /// Add new aliases here as they appear in Google Sheet data entry errors.
        /// </summary>
        private static string NormalizeEnumAlias(string raw)
        {
            // ── ColumnDataType aliases ──
            // Users type "Boolean" / "String" / "Integer" / "Number" / "Float" instead of BOOL / TEXT / INT / DECIMAL
            switch (raw.ToUpperInvariant())
            {
                case "BOOLEAN": return "BOOL";
                case "STRING": return "TEXT";
                case "INTEGER": return "INT";
                case "NUMBER": return "DECIMAL";
                case "FLOAT": return "DECIMAL";
                case "DOUBLE": return "DECIMAL";
                case "VARCHAR": return "TEXT";
                case "NVARCHAR": return "TEXT";
                case "NUMERIC": return "DECIMAL";
                case "BIT": return "BOOL";
                case "CHAR": return "TEXT";

                // ── UpdateStrategy aliases ──
                case "REPLACE": return "ReplaceAll";
                case "UPSERT": return "MergeUpsert";
                case "MERGE": return "MergeUpsert";
                case "INSERT": return "Append";

                // ── No match — return original, let Enum.Parse try it ──
                default: return raw;
            }
        }
    }
}