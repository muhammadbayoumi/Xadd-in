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
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Network;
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
        bool LoadFromSqlite();
    }

    // IMetadataRegistry moved to its own file (Metadata/IMetadataRegistry.cs) so consumers and tests can
    // reference the contract without compiling this orchestrator. The concrete MetadataRegistry lives below.

    // ============================================================
    // ORCHESTRATOR
    // ============================================================

    // Split across files (god-class decomposition #10): the TIER-1 SQLite persistence + schema methods
    // live in MetadataOrchestrator.Tier1Schema.cs. Same class — this file keeps the fetch/graph/registry
    // pipeline; the partial keeps the storage layer.
    public partial class MetadataOrchestrator : IMetadataOrchestrator
    {
        private const string SourceName = "MetaOrch";
        private const string MetaSyncKey = "_METADATA_SYNC";

        /// <summary>
        /// The sync-state record that keeps the last live fetch's left-out keys beside the cache it wrote (#749).
        /// A leading "_" keeps it out of orphan cleanup, like every bookkeeping record.
        /// </summary>
        internal const string LeftOutStateKey = "_CONFIG_LEFT_OUT";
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
        // Validation across all 6 entity types is performed up-front (right
        // after TSV fetch). This is the single place where SchemaRule, DataMap,
        // DataSource, ExportView and RibbonControl entities have
        // their Validate() methods invoked at sync time. Without this, 55 of
        // the 60 declared validation rules would remain dormant.
        private readonly ValidationOrchestrator _validator;
        // Logs each cached finding once per session however often the cache is read back (#700, #723 gate).
        private readonly CacheReadBackReview _readBackReview = new CacheReadBackReview();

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
            ValidationOrchestrator validator)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _sqlBuilder = sqlBuilder ?? throw new ArgumentNullException(nameof(sqlBuilder));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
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
                cacheLoaded = await Task.Run(() => LoadFromSqlite()).ConfigureAwait(false);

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
            catch (Exception ex)
            {
                // Defensive: if we can't determine state, don't force a network fetch —
                // let the caller proceed as if the cache were valid.
                _log.LogWarning(
                    $"Could not check the cached registry for usable sources ({ex.Message}); " +
                    "the cache is used as it is" + FindingCodes.Suffix(FindingCodes.CfgRegistryUnreadable),
                    SourceName);
                return false;
            }
        }
        /// <summary>
        /// Primes the registry from the local SQLite cache. SYNCHRONOUS, and named so.
        ///
        /// <para>
        /// It was <c>async Task&lt;bool&gt; LoadFromSqliteAsync()</c> with no await anywhere in its body,
        /// which meant it ran to completion on the CALLER's thread and handed back an already-finished
        /// Task. The Bootstrapper wrapped that Task in a 15-second bound — a bound over work that had
        /// already happened. Against a database held by a second Excel, by OneDrive syncing the Roaming
        /// AppData folder this cache lives in, or by an antivirus scanner, the boot pipeline stopped at
        /// that line: no lane latched, BootStatus stayed Initializing, and the user got four grey buttons
        /// with no way out but restarting Excel. The comment above the call site had described exactly
        /// that failure and believed it was fixed.
        /// </para>
        /// <para>
        /// The signature now states the truth, so the caller is forced to decide out loud how to get this
        /// off the boot thread (Task.Run) instead of trusting a promise the method never kept. No CS1998
        /// warning was ever emitted for the old shape — FakeAsyncGuardTests is the guard instead.
        /// </para>
        /// </summary>
        public bool LoadFromSqlite()
        {
            _log.LogInfo("LoadFromSqlite (Offline)", SourceName);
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
                LastLeftOut = ReadLeftOutKeys();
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
                var tRegions = FetchTsvAsync<RegionEntity>(Endpoints.SysRegionsUri.AbsoluteUri);

                await Task.WhenAll(tDef, tSchema, tSources, tMaps, tViews, tRibbonControls, tRegions).ConfigureAwait(false); var rawDefs = await tDef;
                var rawCols = await tSchema;
                var rawSources = await tSources;
                var rawMaps = await tMaps;
                var rawViews = await tViews;
                var rawRibbonControls = await tRibbonControls;
                var rawRegions = await tRegions;

                LogFetchErrors("SYS_DEFINITIONS", rawDefs);
                LogFetchErrors("SYS_SCHEMA_RULES", rawCols);
                LogFetchErrors("SYS_DATA_SOURCES", rawSources);
                LogFetchErrors("SYS_DATA_MAP", rawMaps);
                LogFetchErrors("SYS_EXPORT_VIEWS", rawViews);
                LogFetchErrors("SYS_RIBBON_CONTROLS", rawRibbonControls);
                LogFetchErrors("SYS_REGIONS", rawRegions);

                // ═══════════ PHASE 1.05: ENTITY VALIDATION ═══════════
                // Each entity's own Validate() runs here, and a row with a Critical finding is left out
                // before anything is saved or registered — the rule the cache read-back follows too, so a
                // sheet gives the same registry online and after a cache boot (ConfigRowRule, #729).
                // It runs before the completeness gate: a tab whose every row is Critical then counts as
                // a tab with no valid rows, and a good cache is not overwritten with nothing.
                scope?.Update("Metadata", "Validating metadata...");
                LastLeftOut = LeftOutConfigKeys.None;
                var defsLeftOut = KeepRowsWithoutCriticalFindings(rawDefs.Valid, "SYS_DEFINITIONS");
                var colsLeftOut = KeepRowsWithoutCriticalFindings(rawCols.Valid, "SYS_SCHEMA_RULES");
                // SOURCE_URI is never cached, so the read-back skips its check: a blank link must not leave the
                // source out here either, or the online and cache-boot registries differ again (#729).
                var sourcesLeftOut = KeepRowsWithoutCriticalFindings(rawSources.Valid, "SYS_DATA_SOURCES",
                    SourceSkipValidationFields);
                var mapsLeftOut = KeepRowsWithoutCriticalFindings(rawMaps.Valid, "SYS_DATA_MAP");
                KeepRowsWithoutCriticalFindings(rawViews.Valid, "SYS_EXPORT_VIEWS");
                KeepRowsWithoutCriticalFindings(rawRibbonControls.Valid, "SYS_RIBBON_CONTROLS");
                KeepRowsWithoutCriticalFindings(rawRegions.Valid, "SYS_REGIONS");

                // ═══════════ PHASE 1.06: ONE ROW PER KEY (#702) ═══════════
                // A key that repeats in tab 2, 4, 5 or 6 keeps its first row, here, before anything is saved or
                // built, so memory, SQLite and the next offline start all hold the same row (the owner,
                // 2026-12-19: «First row, everywhere»). After the Critical-row rule, so a left-out first row
                // does not take a good later row with it.
                LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawCols, "SYS_SCHEMA_RULES"));
                LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawMaps, "SYS_DATA_MAP"));
                LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawViews, "SYS_EXPORT_VIEWS"));
                LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawRibbonControls, "SYS_RIBBON_CONTROLS"));

                // Left out is not removed: orphan cleanup keeps these rows' local data (owner, #729). Saved beside
                // the cache with the freshness marker below, and read back by LoadFromSqlite.
                LastLeftOut = new LeftOutConfigKeys(
                    defsLeftOut.Select(d => (d.ENTITY_KEY, d.DISPLAY_NAME)),
                    sourcesLeftOut.Select(src => (src.TARGET_ENTITY_KEY, src.SOURCE_KEY)));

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
                CollectCriticalFailure(criticalFailures, "SYS_DEFINITIONS", "_SYS_DEFINITIONS", rawDefs, defsLeftOut.Count);
                CollectCriticalFailure(criticalFailures, "SYS_SCHEMA_RULES", "_SYS_SCHEMA_RULES", rawCols, colsLeftOut.Count);
                CollectCriticalFailure(criticalFailures, "SYS_DATA_SOURCES", "_SYS_DATA_SOURCES", rawSources, sourcesLeftOut.Count);
                CollectCriticalFailure(criticalFailures, "SYS_DATA_MAP", "_SYS_DATA_MAP", rawMaps, mapsLeftOut.Count);

                if (criticalFailures.Count > 0)
                    throw new MetadataFetchException(criticalFailures);

                // Genuinely-empty definitions with an equally-empty cache: nothing to protect and
                // nothing to build — a true server-side configuration problem, named as such.
                if (rawDefs.Valid.Count == 0)
                    throw new MetadataFetchException(new[]
                    {
                        rawDefs.Errors.Count + defsLeftOut.Count > 0
                            ? $"SYS_DEFINITIONS fetched OK but ALL {rawDefs.Errors.Count + defsLeftOut.Count} row(s) were rejected by parsing/validation."
                            : "SYS_DEFINITIONS fetched OK but the published sheet contains 0 rows (server-side configuration)."
                    });

                // OPTIONAL sheets (views/ribbon) degrade independently: on a failed fetch this run
                // keeps the last-known cached rows (registry + SQLite untouched) instead of aborting
                // the whole generation or wiping them.
                bool viewsFresh = !rawViews.FetchFailed;
                bool ribbonFresh = !rawRibbonControls.FetchFailed;
                bool regionsFresh = !rawRegions.FetchFailed;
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
                if (!regionsFresh)
                    _log.LogWarning(
                        $"SYS_REGIONS fetch failed ({rawRegions.FailReason}) — cached regions preserved.",
                        SourceName);

                // ═══════════ PHASE 1.5: PERSIST TO SQLite (transactional) ═══════════
                // Optional sheets pass NULL on a failed fetch → their cached tables are left
                // untouched instead of being truncated-and-not-refilled.
                scope?.Update("Metadata", "Saving metadata locally...");
                bool persisted = PersistTier1ToSqlite(
                    rawDefs.Valid, rawCols.Valid, rawSources.Valid, rawMaps.Valid,
                    viewsFresh ? rawViews.Valid : null,
                    ribbonFresh ? rawRibbonControls.Valid : null,
                    regionsFresh ? rawRegions.Valid : null);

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
                        SyncStatus = SyncStatus.Synced,
                        SyncedAt = DateTime.UtcNow,
                        DecisionHash = DateTime.UtcNow.ToString("O")
                    });

                    // What this generation left out goes with it, so a cache boot of it knows (#749).
                    _db.SetSyncState(new SyncStateRecord
                    {
                        EntityKey = LeftOutStateKey,
                        SourceKey = "*",
                        SyncStatus = SyncStatus.Synced,
                        SyncedAt = DateTime.UtcNow,
                        SourceVersion = LastLeftOut.Serialize()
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
            ConfigResolver.ResolveAll(def, resolvedCols.Values, mySources, myMaps, _log);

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
                // Key resolution is the single shared rule (DataSourceEntity.ResolveProfileKey); the
                // blank/DEFAULT distinction below is only for the log message (how it resolved).
                string profile = src.ResolveProfileKey();

                if (string.IsNullOrWhiteSpace(src.PROFILE_KEY))
                    _log.LogDebug(
                        $"[PROFILE] Source '{src.SOURCE_KEY}': PROFILE_KEY is empty — auto-resolved to '{profile}'.",
                        SourceName);
                else if (string.Equals(src.PROFILE_KEY, "DEFAULT", StringComparison.OrdinalIgnoreCase))
                    _log.LogDebug(
                        $"[PROFILE] Source '{src.SOURCE_KEY}': PROFILE_KEY='DEFAULT' — mapped to '{profile}'.",
                        SourceName);
                else
                    _log.LogDebug(
                        $"[PROFILE] Source '{src.SOURCE_KEY}': custom PROFILE_KEY='{profile}'.", SourceName);

                foreach (var map in mapsByProfile[profile])
                {
                    string sig = $"{profile}|{map.TARGET_ATTRIBUTE_KEY}|{map.SOURCE_EXPRESSION}";
                    if (seenSigs.Add(sig)) myMaps.Add(map);
                }
            }

            return myMaps;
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

                // Layer 1 of the same two-layer defence the USER-data path has had all along
                // (SourceIntegrityGate's own header explains the design; DataIngestionService calls it
                // before parsing). Metadata was the one fetch that had neither layer, which is how an
                // HTML sign-in page served with 200 OK reached TsvParser and came back as blank rows.
                //
                // This layer exists for the MESSAGE as much as the rejection: it names the actual cause,
                // where the parser can only report that nothing matched. Layer 2 is the parser's own
                // "no column recognised" guard, which also catches the wrong sheet and garbled text.
                if (SourceIntegrityGate.LooksLikeMarkup(tsv))
                {
                    _log.LogWarning(
                        $"'{typeof(T).Name}' fetch returned a web page, not TSV. This is what a captive " +
                        "portal (hotel/airport/corporate wifi sign-in) or an expired share link looks " +
                        "like: HTTP 200 with HTML. Keeping the cached metadata.", SourceName);

                    return FetchResult<T>.Empty(
                        "The server returned a web page, not TSV — the link may require sign-in.");
                }

                return await Task.Run(() => TsvParser.Parse<T>(tsv)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Fetch failed for '{typeof(T).Name}': {ex.Message}", SourceName);
                return FetchResult<T>.Empty($"Network error: {ex.Message}");
            }
        }

        // A config mistake the owner fixes in the sheet is Warn ([GUIDE] Log.md §2.4).
        private void LogKeyRepeats(IReadOnlyList<string> lines)
        {
            foreach (var line in lines)
                _log.LogWarning(line, SourceName);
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
        // VALIDATION — one rule for what a finding does to its row (#729)
        // ============================================================

        /// <summary>What happens to a metadata row whose findings are not Critical: it is kept.</summary>
        internal const string MetadataRowKeptOutcome = "The row is kept, saved and registered; fix it in the sheet.";

        /// <summary>What happens to a metadata row with a Critical finding: it is left out (ConfigRowRule, #729).</summary>
        internal const string MetadataRowDroppedOutcome =
            "The row is left out: not saved and not registered; fix it in the sheet.";

        /// <summary>
        /// The config keys this run's live fetch left out for a Critical finding. SyncManager hands them to
        /// reconciliation so orphan cleanup keeps their local data (the owner's answer on #729). Reset at the
        /// start of every online run; meaningful only when that run's metadata is Fresh.
        /// </summary>
        internal LeftOutConfigKeys LastLeftOut { get; private set; } = LeftOutConfigKeys.None;

        /// <summary>
        /// The left-out keys saved with the cache's generation (LeftOutStateKey). An unreadable record gives
        /// none, with one Warn line: the cache itself still loads.
        /// </summary>
        private LeftOutConfigKeys ReadLeftOutKeys()
        {
            try
            {
                return LeftOutConfigKeys.Parse(_db.GetSyncState(LeftOutStateKey)?.SourceVersion);
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"Could not read which config rows the last live fetch left out ({ex.Message}); " +
                    "their tables are not protected this session" + FindingCodes.Suffix(FindingCodes.CfgCacheUnreadable),
                    SourceName);
                return LeftOutConfigKeys.None;
            }
        }

        /// <summary>
        /// Validates the rows just fetched from one config tab and removes, in place, each row with a Critical
        /// finding (ConfigRowRule.LeaveOutCriticalRows), so it is neither saved nor registered: the cache
        /// read-back drops the same rows, so the registry is the same online and after a cache boot (#729).
        /// </summary>
        /// <param name="rows">The fetch's valid rows; rows with a Critical finding are removed from it.</param>
        /// <param name="sourceTable">The tab (e.g. "SYS_DEFINITIONS"), named in each finding's line.</param>
        /// <remarks>
        /// Each finding is logged ONCE, by the validator, at the finding's own level, naming the tab and the
        /// key (#700); its verdict says whether the row is kept or left out. Never throws: when validation
        /// itself fails, the rows are kept as fetched and the failure is logged.
        /// </remarks>
        /// <param name="dropIgnoresFields">Fields whose Critical findings do not leave the row out.</param>
        /// <returns>The rows left out.</returns>
        private List<T> KeepRowsWithoutCriticalFindings<T>(List<T> rows, string sourceTable,
            ICollection<string> dropIgnoresFields = null)
            where T : IValidatableEntity
        {
            try
            {
                var leftOut = ConfigRowRule.LeaveOutCriticalRows(_validator, rows, new ValidationContext
                {
                    SourceTable = sourceTable,
                    FailureOutcome = MetadataRowKeptOutcome,
                    CriticalOutcome = MetadataRowDroppedOutcome,
                    DropIgnoresFields = dropIgnoresFields,
                }, out var summary);

                if (summary == null) return leftOut;
                if (summary.Failed == 0)
                {
                    // No failures — log a single info line so the operator
                    // can see in the log that validation actually ran.
                    _log.LogInfo($"[VALIDATE/{sourceTable}] {summary.Total} entities validated, all passed.", SourceName);
                    return leftOut;
                }

                // A count only: each finding already has its one line, written by the validator above.
                _log.LogWarning(
                    $"[VALIDATE/{sourceTable}] {summary.Failed}/{summary.Total} entities failed validation; " +
                    $"their findings are logged above. {leftOut.Count} with a critical finding left out, " +
                    $"{rows.Count} saved and registered.",
                    SourceName);
                return leftOut;
            }
            catch (Exception ex)
            {
                // Validation must never crash the sync. Log and keep the rows as fetched.
                _log.LogWarning(
                    $"[VALIDATE/{sourceTable}] Batch validation failed unexpectedly: {ex.Message}. " +
                    "The rows are kept as fetched.",
                    SourceName);
                return new List<T>();
            }
        }
    }

    // FetchResult<T> / FetchRowError / MetadataFetchException live in MetadataFetch.cs — extracted for cohesion.

    // TsvParser (the reflection-based TSV→entity parser) lives in TsvParser.cs — extracted for cohesion
    // and unit-testing.
}