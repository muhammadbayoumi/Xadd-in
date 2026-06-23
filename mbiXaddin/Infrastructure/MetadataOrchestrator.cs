/* ========================================================================================================
 * FILE: MetadataOrchestrator.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The central coordinator for loading, resolving, and registering all TIER-1 metadata.
 *
 * PIPELINE (6 phases):
 *   Phase 1:   Parallel TSV fetch (6 Google Sheets) — OR load from SQLite (offline)
 *   Phase 1.5: Persist raw entities to SQLite TIER-1 tables (ReplaceAll)
 *   Phase 2:   Build PresetGroups
 *   Phase 2.5: Resolve all _RAW JSON bags via PresetResolver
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
        Task SyncMetadataAsync(bool forceRefresh = false, IStatusScope parentScope = null);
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

        // Columns to EXCLUDE when storing DataSourceEntity (security)
        private static readonly HashSet<string> SourceExcludeCols =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SOURCE_URI" };

        // Validation fields to SKIP when reading DataSourceEntity back from SQLite.
        // MUST stay in sync with SourceExcludeCols: any field we deliberately don't
        // persist cannot participate in post-load validation — otherwise every row
        // from SQLite gets rejected for "missing" SOURCE_URI that we ourselves
        // chose not to save. See the commented invariant in PersistTier1ToSqlite.
        private static readonly HashSet<string> SourceSkipValidationFields =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SOURCE_URI" };

        private readonly ILoggerService _log;
        private readonly IMetadataRegistry _registry;
        private readonly IHttpClientService _http;
        private readonly LocalDbManager _db;
        private readonly SqlBuilderService _sqlBuilder;
        private readonly IStatusBarService _statusBar;

        private bool _tier1TablesReady;
        private readonly PipelineLogger _pipeLog;
        // Validation across all 7 entity types is performed up-front (right
        // after TSV fetch). This is the single place where SchemaRule, DataMap,
        // DataSource, ConfigPreset, ExportView and RibbonControl entities have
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

        public async Task SyncMetadataAsync(bool forceRefresh = false, IStatusScope parentScope = null)
        {
            _log.LogInfo($"SyncMetadataAsync (Force={forceRefresh})", SourceName);

            // Check if recent sync exists (skip network if fresh enough)
            if (!forceRefresh && IsMetadataFresh())
            {
                _log.LogInfo("Metadata is fresh. Loading from SQLite.", SourceName);
                bool loaded = await LoadFromSqliteAsync().ConfigureAwait(false);

                // Safety net: if the offline load succeeded but produced zero usable sources
                // across every registered entity, the local cache is effectively empty
                // (possibly due to schema drift, a field-exclusion regression, or a corrupted
                // TIER-1 table). Don't trust "fresh" — force a network refresh to heal.
                if (loaded && HasNoUsableSources())
                {
                    _log.LogWarning(
                        "Loaded from SQLite but all entities have zero sources. " +
                        "Forcing online fetch to recover.", SourceName);
                    // fall through to RunOnlinePipeline
                }
                else if (loaded)
                {
                    return;
                }
                // Fallthrough to network if SQLite load fails
            }

            await RunOnlinePipeline(forceRefresh, parentScope).ConfigureAwait(false);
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
                EnsureTier1Tables();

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
                var presets = ReadEntities<ConfigPresetEntity>("_SYS_CONFIG_PRESETS");
                var views = ReadEntities<ExportViewEntity>("_SYS_EXPORT_VIEWS");

                BuildAndRegister(defs, cols, sources, maps, presets, views);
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
                var tPresets = FetchTsvAsync<ConfigPresetEntity>(Endpoints.SysConfigPresetUri.AbsoluteUri);
                var tViews = FetchTsvAsync<ExportViewEntity>(Endpoints.SysExportViewsUri.AbsoluteUri);
                var tRibbonControls = FetchTsvAsync<RibbonControlEntity>(Endpoints.SysRibbonControlsUri.AbsoluteUri);

                await Task.WhenAll(tDef, tSchema, tSources, tMaps, tPresets, tViews, tRibbonControls).ConfigureAwait(false); var rawDefs = await tDef;
                var rawCols = await tSchema;
                var rawSources = await tSources;
                var rawMaps = await tMaps;
                var rawPresets = await tPresets;
                var rawViews = await tViews;
                var rawRibbonControls = await tRibbonControls;

                LogFetchErrors("SYS_DEFINITIONS", rawDefs);
                LogFetchErrors("SYS_SCHEMA_RULES", rawCols);
                LogFetchErrors("SYS_DATA_SOURCES", rawSources);
                LogFetchErrors("SYS_DATA_MAP", rawMaps);
                LogFetchErrors("SYS_CONFIG_PRESETS", rawPresets);
                LogFetchErrors("SYS_EXPORT_VIEWS", rawViews);
                LogFetchErrors("SYS_RIBBON_CONTROLS", rawRibbonControls);


                if (rawDefs.Valid.Count == 0)
                    throw new InvalidOperationException("SYS_DEFINITIONS is empty. Cannot build metadata.");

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
                ValidateAndAlertBatch(rawPresets.Valid, "SYS_CONFIG_PRESETS");
                ValidateAndAlertBatch(rawViews.Valid, "SYS_EXPORT_VIEWS");
                ValidateAndAlertBatch(rawRibbonControls.Valid, "SYS_RIBBON_CONTROLS");

                // ═══════════ PHASE 1.5: PERSIST TO SQLite ═══════════
                scope?.Update("Metadata", "Saving metadata locally...");
                PersistTier1ToSqlite(rawDefs.Valid, rawCols.Valid, rawSources.Valid, rawMaps.Valid, rawPresets.Valid, rawViews.Valid, rawRibbonControls.Valid);

                // ═══════════ PHASES 2–4: BUILD & REGISTER ═══════════
                BuildAndRegister(rawDefs.Valid, rawCols.Valid, rawSources.Valid, rawMaps.Valid, rawPresets.Valid, rawViews.Valid, scope);

                // ═══════════ MARK SYNC TIME ═══════════
                _db.SetSyncState(new SyncStateRecord
                {
                    EntityKey = MetaSyncKey,
                    SourceKey = "*",
                    SyncStatus = "SYNCED",
                    SyncedAt = DateTime.UtcNow,
                    DecisionHash = DateTime.UtcNow.ToString("O")
                });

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
            List<ConfigPresetEntity> presets,
            List<ExportViewEntity> views,
            IStatusScope scope = null)
        {
            // ═══════════ PHASE 2: BUILD PRESET GROUPS ═══════════
            scope?.Update("Metadata", "Building presets...");

            var presetGroups = presets
                .Where(p => !string.IsNullOrWhiteSpace(p.PRESET_KEY))
                .GroupBy(p => p.PRESET_KEY, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => new PresetGroup(g.Key, g),
                    StringComparer.OrdinalIgnoreCase);

            // ═══════════ PHASE 3: GRAPH CONSTRUCTION ═══════════
            scope?.Update("Metadata", "Building metadata graph...");

            var contexts = BuildContextGraph(defs, cols, sources, maps, presetGroups, views);

            // ═══════════ PHASE 4: SQLITE SETUP + REGISTRY ═══════════
            scope?.Update("Metadata", $"Setting up {contexts.Count} tables...");

            foreach (var ctx in contexts)
                EnsureOperationalTable(ctx);

            _registry.Clear();
            _registry.RegisterRange(contexts);

            _log.LogInfo(
                $"Registered {contexts.Count} contexts, {presetGroups.Count} presets.", SourceName);
        }

        // ============================================================
        // PHASE 3: GRAPH CONSTRUCTION
        // ============================================================

        private List<TableMetadataContext> BuildContextGraph(
            IEnumerable<TableDefinitionEntity> definitions,
            IEnumerable<SchemaRuleEntity> allColumns,
            IEnumerable<DataSourceEntity> allSources,
            IEnumerable<DataMapEntity> allMaps,
            Dictionary<string, PresetGroup> presetGroups,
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

            var contexts = new List<TableMetadataContext>(defsMap.Count);
            foreach (var def in defsMap.Values)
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

                // ── 4. Maps (deduplicated) ──
                // PROFILE_KEY resolution: null or "DEFAULT" → uses ENTITY_KEY as profile name.
                // This allows SYS_DATA_MAP rows to use the entity name as PROFILE_KEY for simplicity.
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

                // ── 5. RESOLVE PRESETS (Phase 2.5) ──
                // Pass _log so PresetResolver can report missing presets, broken JSON,
                // and successful resolutions — all silent before this fix.
                // Create a pipeline session for preset resolution per entity
                using (var presetSession = _pipeLog?.BeginSession(def.ENTITY_KEY))
                {
                    PresetResolver.ResolveAll(def, resolvedCols.Values, mySources, myMaps, presetGroups, _log, presetSession);
                }
                // ── 6. Collect preset groups for context ──
                var myPresets = CollectPresets(def, resolvedCols.Values, mySources, myMaps, presetGroups);

                // ── 7. Build context ──
                var myViews = viewsByEntity[def.ENTITY_KEY].ToList();
                var ctx = new TableMetadataContext(
                    def, resolvedCols.Values, mySources, myMaps, myPresets, myViews);

                // ── 8. Validate (log only) ──
                var report = ctx.ValidateCompleteness();
                if (!report.IsValid)
                    foreach (var r in report.GetWarnings())
                        _log.LogWarning($"[{def.ENTITY_KEY}] {r.FieldName}: {r.Message}", SourceName);

                contexts.Add(ctx);
            }

            return contexts;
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
        /// Schema version for TIER-1 system tables.
        /// Increment this value whenever DDL changes (new columns, new tables, renamed columns).
        /// EnsureTier1Tables compares this with the stored version and rebuilds if different.
        /// </summary>
        private const int Tier1SchemaVersion = 6;  // v4→v5 SYS_RIBBON_CONTROLS; v5→v6 _SYS_PERSISTENT_ALERTS +COLUMN_KEY/CODE (P4.1)

        /// <summary>
        /// Creates or rebuilds the 6 TIER-1 system tables if schema has changed.
        /// TIER-1 tables are always ReplaceAll — safe to drop and recreate.
        /// Uses _SYS_SYNC_STATE to track schema version.
        /// </summary>
        private void EnsureTier1Tables()
        {
            if (_tier1TablesReady) return;

            try
            {
                // Check stored schema version
                int storedVersion = 0;
                try
                {
                    var state = _db.GetSyncState("_TIER1_SCHEMA");
                    if (state?.RowCount != null)
                        storedVersion = state.RowCount;
                }
                catch { /* [EXPECTED] _SYS_SYNC_STATE table may not exist on first boot → storedVersion=0 triggers full TIER-1 setup. */ }
                if (storedVersion < Tier1SchemaVersion)
                {
                    _log.LogInfo(
                        $"TIER-1 schema upgrade: v{storedVersion} → v{Tier1SchemaVersion}. Rebuilding system tables.",
                        SourceName);

                    // Drop all TIER-1 tables (safe — data is re-fetched from Google Sheets)
                    var tier1Tables = new[]
                                        {
                        "_SYS_DEFINITIONS", "_SYS_SCHEMA_RULES", "_SYS_DATA_SOURCES",
                        "_SYS_DATA_MAP", "_SYS_CONFIG_PRESETS", "_SYS_EXPORT_VIEWS",
                        "_SYS_RIBBON_CONTROLS"
                    };

                    foreach (var table in tier1Tables)
                    {
                        try { _db.ExecuteNonQuery($"DROP TABLE IF EXISTS [{table}];"); }
                        catch (Exception dropEx)
                        {
                            // [CLEANUP] IF EXISTS makes "table not found" impossible; any other
                            // exception (e.g. SQLITE_LOCKED) is logged but does not abort the upgrade.
                            _log.LogDebug($"DROP TABLE [{table}] failed during schema upgrade: {dropEx.Message}", SourceName);
                        }
                    }
                }

                // Create all tables (IF NOT EXISTS — safe for first run)
                string ddl = SqlBuilderService.BuildTier1Setup();
                _db.ExecuteNonQuery(ddl);

                // _SYS_PERSISTENT_ALERTS is NOT in the drop list above (it holds accumulated alerts),
                // so CREATE IF NOT EXISTS cannot add new columns to an existing one — migrate by ALTER.
                EnsureAlertColumns();

                // P4.2/P4.3: dedupe existing unresolved alerts then create the partial UNIQUE index the
                // atomic upsert (LogPersistentAlert) relies on. Guarded — must not block startup.
                try { _db.ExecuteNonQuery(AlertSql.DedupAndIndexSql()); }
                catch (Exception alertEx)
                {
                    _log.LogWarning($"Alert dedup/index migration skipped: {alertEx.Message}", SourceName);
                }

                // Save schema version
                _db.SetSyncState(new SyncStateRecord
                {
                    EntityKey = "_TIER1_SCHEMA",
                    SourceKey = "*",
                    SyncStatus = "CURRENT",
                    RowCount = Tier1SchemaVersion,
                    SyncedAt = DateTime.UtcNow
                });

                _tier1TablesReady = true;
            }
            catch (Exception ex)
            {
                _log.LogError("Failed to create TIER-1 tables.", ex, SourceName);
            }
        }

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
                var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var info = _db.ExecuteDataTable("PRAGMA table_info([_SYS_PERSISTENT_ALERTS]);");
                if (info != null)
                    foreach (System.Data.DataRow r in info.Rows)
                        existing.Add(r["name"].ToString());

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
        /// Stores all 5 entity lists in SQLite (ReplaceAll).
        /// SOURCE_URI is excluded from _SYS_DATA_SOURCES (security).
        /// </summary>
        private void PersistTier1ToSqlite(
            List<TableDefinitionEntity> defs,
            List<SchemaRuleEntity> cols,
            List<DataSourceEntity> sources,
            List<DataMapEntity> maps,
            List<ConfigPresetEntity> presets,
            List<ExportViewEntity> views,
            List<RibbonControlEntity> ribbonControls = null)
        {
            try
            {
                EnsureTier1Tables();

                // ReplaceAll: truncate then insert
                _db.TruncateTable("_SYS_DEFINITIONS");
                _db.TruncateTable("_SYS_SCHEMA_RULES");
                _db.TruncateTable("_SYS_DATA_SOURCES");
                _db.TruncateTable("_SYS_DATA_MAP");
                _db.TruncateTable("_SYS_CONFIG_PRESETS");
                _db.TruncateTable("_SYS_EXPORT_VIEWS");

                if (defs.Count > 0)
                    _db.BulkInsert("_SYS_DEFINITIONS", defs.Select(e => EntityToRow(e)).ToList());

                if (cols.Count > 0)
                    _db.BulkInsert("_SYS_SCHEMA_RULES", cols.Select(e => EntityToRow(e)).ToList());

                if (sources.Count > 0)
                    _db.BulkInsert("_SYS_DATA_SOURCES",
                        sources.Select(e => EntityToRow(e, SourceExcludeCols)).ToList());

                if (maps.Count > 0)
                    _db.BulkInsert("_SYS_DATA_MAP", maps.Select(e => EntityToRow(e)).ToList());

                if (presets.Count > 0)
                    _db.BulkInsert("_SYS_CONFIG_PRESETS", presets.Select(e => EntityToRow(e)).ToList());

                if (views.Count > 0)
                    _db.BulkInsert("_SYS_EXPORT_VIEWS", views.Select(e => EntityToRow(e)).ToList());

                if (ribbonControls != null && ribbonControls.Count > 0)
                {
                    _db.TruncateTable("_SYS_RIBBON_CONTROLS");
                    _db.BulkInsert("_SYS_RIBBON_CONTROLS", ribbonControls.Select(e => EntityToRow(e)).ToList());
                }

                _log.LogInfo(
                                    $"TIER-1 persisted: Defs={defs.Count} Cols={cols.Count} " +
                                    $"Sources={sources.Count} Maps={maps.Count} Presets={presets.Count} " +
                                    $"Views={views.Count} RibbonControls={ribbonControls?.Count ?? 0}", SourceName);

            }
            catch (Exception ex)
            {
                _log.LogError("Failed to persist TIER-1 data.", ex, SourceName);
            }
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

        private static List<PresetGroup> CollectPresets(
            TableDefinitionEntity def,
            IEnumerable<SchemaRuleEntity> cols,
            IEnumerable<DataSourceEntity> sources,
            IEnumerable<DataMapEntity> maps,
            Dictionary<string, PresetGroup> allPresets)
        {
            var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ExtractPresetKey(def.UX_CONFIG_RAW, needed);
            ExtractPresetKey(def.SYS_CONFIG_RAW, needed);
            ExtractPresetKey(def.RIBBON_CONFIG_RAW, needed);
            ExtractPresetKey(def.EXPORT_CONFIG_RAW, needed);

            foreach (var col in cols)
            {
                ExtractPresetKey(col.UX_CONFIG_RAW, needed);
                ExtractPresetKey(col.LOGIC_CONFIG_RAW, needed);
            }

            foreach (var src in sources)
            {
                ExtractPresetKey(src.CONTEXT_PROPS_RAW, needed);
                ExtractPresetKey(src.RIBBON_CONFIG_RAW, needed);
            }
            foreach (var map in maps)
                ExtractPresetKey(map.PROCESS_CONFIG_RAW, needed);

            var result = new List<PresetGroup>(needed.Count);
            foreach (var key in needed)
                if (allPresets.TryGetValue(key, out var pg))
                    result.Add(pg);

            return result;
        }

        private static void ExtractPresetKey(string rawJson, HashSet<string> target)
        {
            if (string.IsNullOrWhiteSpace(rawJson)) return;
            if (!rawJson.Contains("$preset")) return;

            int idx = rawJson.IndexOf("$preset", StringComparison.Ordinal);
            if (idx < 0) return;

            int colon = rawJson.IndexOf(':', idx);
            if (colon < 0) return;

            int q1 = rawJson.IndexOf('"', colon + 1);
            if (q1 < 0) return;

            int q2 = rawJson.IndexOf('"', q1 + 1);
            if (q2 < 0) return;

            string key = rawJson.Substring(q1 + 1, q2 - q1 - 1).Trim();
            if (!string.IsNullOrWhiteSpace(key))
                target.Add(key);
        }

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

                    foreach (var result in report.Results)
                    {
                        // Skip Info-level results — they aren't problems and
                        // would clutter the alerts panel.
                        if (result.Severity == ValidationSeverity.Info) continue;

                        // Pick the alert descriptor based on the result's
                        // severity. Critical and Error both use ValidationFail
                        // (blocking-style red badge); Warning uses ValidationWarn.
                        var descriptor = SeverityMapper.IsBlocking(result.Severity)
                            ? AlertCatalog.ValidationFail
                            : AlertCatalog.ValidationWarn;

                        // Build a message that names the offending field so
                        // the user can find it in their Sheet quickly.
                        string field = string.IsNullOrWhiteSpace(result.FieldName)
                            ? "<entity>"
                            : result.FieldName;
                        string msg = $"[{field}] {result.Message}";

                        _pipeLog.RaiseAlert(
                            entityKey: entityKey,
                            descriptor: descriptor,
                            message: msg,
                            sourceKey: sourceTable,
                            severityOverride: SeverityMapper.FromValidation(result.Severity),
                            columnKey: result.FieldName,   // structured identity — was only flattened into msg
                            code: result.ErrorCode);       // was discarded entirely
                    }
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

    public sealed class FetchResult<T>
    {
        public List<T> Valid { get; } = new List<T>();
        public List<FetchRowError> Errors { get; } = new List<FetchRowError>();
        public string FailReason { get; private set; }

        public bool HasData => Valid.Count > 0;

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
                // FIX 1: تجاهل [JsonIgnore] — هذه properties محلولة بواسطة PresetResolver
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
                try
                {
                    // Common aliases that users type in Google Sheets instead of the exact enum value.
                    // Without this map, Enum.Parse throws on "Boolean" because ColumnDataType has "BOOL" not "Boolean".
                    // The catch block handles unknown values safely (returns null → property default applies),
                    // but this map prevents noisy first-chance exceptions in Visual Studio.
                    string normalized = NormalizeEnumAlias(raw);
                    return Enum.Parse(underlying, normalized, ignoreCase: true);
                }
                catch { /* [EXPECTED] Unknown enum value → null → caller uses property default (see block comment above). */ return null; }
            }
            // Class types — تُعالج بواسطة PresetResolver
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