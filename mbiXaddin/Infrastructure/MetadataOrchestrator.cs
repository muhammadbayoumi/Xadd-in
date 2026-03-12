/* ========================================================================================================
 * FILE: MetadataOrchestrator.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The central coordinator for loading, resolving, and registering all TIER-1 metadata.
 * Builds TableMetadataContext objects and hands them to MetadataRegistry.
 * Also ensures SQLite tables exist (CREATE TABLE + INDEX) for every active entity.
 *
 * ADAPTED FROM: mbiExcelAddIn.Infrastructure.Services.MetadataOrchestrator
 *   + Kept  : Parallel fetch (Task.WhenAll), cache-first strategy, FetchStrictAsync,
 *             LogBatchErrors, pipeline phases, inheritance logic (MergeWithParent)
 *   + Changed: TableSchema → TableMetadataContext
 *              ISchemaRegistry → IMetadataRegistry
 *              6 endpoints → 5 (SYS_DEFINITIONS/SCHEMA_RULES/DATA_SOURCES/DATA_MAP/CONFIG_PRESETS)
 *              ParsedTsvEngine → TsvParser (inline, tab-separated, header-mapped)
 *              Added: PresetGroup building, SqlBuilderService table setup
 *
 * PIPELINE (4 phases):
 *   Phase 1: Parallel TSV fetch (5 Google Sheets endpoints)
 *   Phase 2: PresetGroup building + PresetResolver pass
 *   Phase 3: Graph construction (inheritance + linking)
 *   Phase 4: SQLite table setup + MetadataRegistry registration
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Caching;
using mbiXaddin.Infrastructure.Database;  // LocalDbManager, SqlBuilderService
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Services
{
    // ============================================================
    // INTERFACES
    // ============================================================

    public interface IMetadataOrchestrator
    {
        /// <summary>
        /// Full sync: fetches from Google Sheets, rebuilds all contexts, updates SQLite.
        /// </summary>
        Task SyncMetadataAsync(bool forceRefresh = false, IStatusScope parentScope = null);

        /// <summary>
        /// Offline load: reads from cache only, skips network.
        /// Returns false if cache is empty.
        /// </summary>
        Task<bool> LoadFromCacheAsync();
    }

    /// <summary>
    /// Minimal contract for the in-memory metadata store.
    /// Full implementation: MetadataRegistry.cs
    /// </summary>
    public interface IMetadataRegistry
    {
        void Register(TableMetadataContext context);
        void RegisterRange(IEnumerable<TableMetadataContext> contexts);
        void Clear();
        TableMetadataContext Get(string entityKey);
        IReadOnlyList<TableMetadataContext> GetAll();
    }

    // ============================================================
    // ORCHESTRATOR
    // ============================================================

    /// <summary>
    /// Central coordinator for all TIER-1 metadata.
    /// Registered as singleton in AddinServices.
    /// </summary>
    public class MetadataOrchestrator : IMetadataOrchestrator
    {
        // --------------------------------------------------------
        // FIELDS
        // --------------------------------------------------------

        private readonly ILoggerService _log;
        private readonly ICacheService _cache;
        private readonly IMetadataRegistry _registry;
        private readonly IHttpClientService _http;
        private readonly LocalDbManager _db;
        private readonly SqlBuilderService _sqlBuilder;
        private readonly IStatusBarService _statusBar;

        private const string SourceName = "MetadataOrchestrator";

        // Cache keys
        private const string CK_DEFINITIONS = "META_SYS_DEFINITIONS";
        private const string CK_SCHEMA = "META_SYS_SCHEMA_RULES";
        private const string CK_SOURCES = "META_SYS_DATA_SOURCES";
        private const string CK_MAPS = "META_SYS_DATA_MAP";
        private const string CK_PRESETS = "META_SYS_CONFIG_PRESETS";

        private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(24);

        // --------------------------------------------------------
        // CONSTRUCTOR
        // --------------------------------------------------------

        public MetadataOrchestrator(
            ILoggerService log,
            ICacheService cache,
            IMetadataRegistry registry,
            IHttpClientService http,
            LocalDbManager db,
            SqlBuilderService sqlBuilder,
            IStatusBarService statusBar)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _sqlBuilder = sqlBuilder ?? throw new ArgumentNullException(nameof(sqlBuilder));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
        }

        // --------------------------------------------------------
        // PUBLIC API
        // --------------------------------------------------------

        public async Task SyncMetadataAsync(bool forceRefresh = false, IStatusScope parentScope = null)
        {
            _log.LogInfo($"[MetadataOrchestrator] SyncMetadataAsync (Force={forceRefresh})", SourceName);
            await RunPipeline(forceRefresh, isInteractive: true, parentScope).ConfigureAwait(false);
        }

        public async Task<bool> LoadFromCacheAsync()
        {
            _log.LogInfo("[MetadataOrchestrator] LoadFromCacheAsync (Offline)", SourceName);
            try
            {
                await RunPipeline(forceRefresh: false, isInteractive: false, parentScope: null)
                    .ConfigureAwait(false);
                return true;
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[MetadataOrchestrator] Offline load failed: {ex.Message}", SourceName);
                return false;
            }
        }

        // --------------------------------------------------------
        // PIPELINE
        // --------------------------------------------------------

        private async Task RunPipeline(bool forceRefresh, bool isInteractive, IStatusScope parentScope)
        {
            IStatusScope scope = parentScope;
            bool ownScope = false;

            if (isInteractive && scope == null)
            {
                scope = _statusBar?.BeginScope("Initializing System");
                ownScope = true;
            }

            try
            {
                // ════════════════════════════════════════════════
                // PHASE 1: PARALLEL FETCH (5 Google Sheets TSVs)
                // ════════════════════════════════════════════════
                scope?.Update("Metadata", "Fetching system metadata...");

                var tDef = FetchAsync<TableDefinitionEntity>(Endpoints.SysDefinitionsUri.AbsoluteUri, CK_DEFINITIONS, forceRefresh);
                var tSchema = FetchAsync<SchemaRuleEntity>(Endpoints.SysSchemaRulesUri.AbsoluteUri, CK_SCHEMA, forceRefresh);
                var tSources = FetchAsync<DataSourceEntity>(Endpoints.SysDataSourcesUri.AbsoluteUri, CK_SOURCES, forceRefresh);
                var tMaps = FetchAsync<DataMapEntity>(Endpoints.SysDataMapUri.AbsoluteUri, CK_MAPS, forceRefresh);
                var tPresets = FetchAsync<ConfigPresetEntity>(Endpoints.SysConfigPresetUri.AbsoluteUri, CK_PRESETS, forceRefresh);

                await Task.WhenAll(tDef, tSchema, tSources, tMaps, tPresets).ConfigureAwait(false);

                var rawDefs = await tDef;
                var rawCols = await tSchema;
                var rawSources = await tSources;
                var rawMaps = await tMaps;
                var rawPresets = await tPresets;

                // Log parse errors
                LogFetchErrors("SYS_DEFINITIONS", rawDefs);
                LogFetchErrors("SYS_SCHEMA_RULES", rawCols);
                LogFetchErrors("SYS_DATA_SOURCES", rawSources);
                LogFetchErrors("SYS_DATA_MAP", rawMaps);
                LogFetchErrors("SYS_CONFIG_PRESETS", rawPresets);

                if (!rawDefs.Valid.Any())
                    throw new InvalidOperationException(
                        "Critical: SYS_DEFINITIONS is empty. Cannot build metadata graph.");

                // ════════════════════════════════════════════════
                // PHASE 2: PRESET GROUP BUILDING
                // ════════════════════════════════════════════════
                scope?.Update("Metadata", "Building preset groups...");

                var presetGroups = rawPresets.Valid
                    .GroupBy(p => p.PRESET_KEY, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        g => g.Key,
                        g => new PresetGroup(g.Key, g),
                        StringComparer.OrdinalIgnoreCase);

                // ════════════════════════════════════════════════
                // PHASE 3: GRAPH CONSTRUCTION
                // ════════════════════════════════════════════════
                scope?.Update("Metadata", "Compiling metadata graph...");

                var contexts = await Task.Run(() =>
                    BuildContextGraph(rawDefs.Valid, rawCols.Valid, rawSources.Valid, rawMaps.Valid, presetGroups)
                ).ConfigureAwait(false);

                // ════════════════════════════════════════════════
                // PHASE 4: SQLite TABLE SETUP + REGISTRY
                // ════════════════════════════════════════════════
                scope?.Update("Metadata", $"Setting up {contexts.Count} tables...");

                foreach (var ctx in contexts)
                {
                    EnsureTableExists(ctx);
                }

                _registry.Clear();
                _registry.RegisterRange(contexts);

                _log.LogInfo(
                    $"[MetadataOrchestrator] Pipeline complete. " +
                    $"Contexts={contexts.Count} | Presets={presetGroups.Count}", SourceName);

                if (ownScope) scope?.Complete();
            }
            catch (Exception ex)
            {
                _log.LogError("[MetadataOrchestrator] Pipeline failed.", ex, SourceName);
                if (ownScope) scope?.Complete("Initialization Failed");
                throw;
            }
            finally
            {
                if (ownScope) scope?.Dispose();
            }
        }

        // --------------------------------------------------------
        // PHASE 3 DETAIL: Graph Construction
        // --------------------------------------------------------

        private List<TableMetadataContext> BuildContextGraph(
            IEnumerable<TableDefinitionEntity> definitions,
            IEnumerable<SchemaRuleEntity> allColumns,
            IEnumerable<DataSourceEntity> allSources,
            IEnumerable<DataMapEntity> allMaps,
            Dictionary<string, PresetGroup> presetGroups)
        {
            // Build fast-lookup indexes — O(1) access throughout the loop

            var defsMap = definitions
                .Where(d => d != null && d.IS_ACTIVE && !string.IsNullOrWhiteSpace(d.ENTITY_KEY))
                .ToDictionary(d => d.ENTITY_KEY, d => d, StringComparer.OrdinalIgnoreCase);

            var colsByEntity = allColumns
                .Where(c => c != null && !string.IsNullOrWhiteSpace(c.ENTITY_KEY))
                .GroupBy(c => c.ENTITY_KEY, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var sourcesByEntity = allSources
                .Where(s => s != null && s.IS_ACTIVE && !string.IsNullOrWhiteSpace(s.TARGET_ENTITY_KEY))
                .ToLookup(s => s.TARGET_ENTITY_KEY, StringComparer.OrdinalIgnoreCase);

            var mapsByProfile = allMaps
                .Where(m => m != null && !string.IsNullOrWhiteSpace(m.PROFILE_KEY))
                .ToLookup(m => m.PROFILE_KEY, StringComparer.OrdinalIgnoreCase);

            var contexts = new List<TableMetadataContext>(defsMap.Count);

            foreach (var def in defsMap.Values)
            {
                // ── 1. Inheritance: merge parent settings + columns ──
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

                // ── 2. Local columns override parent columns ──
                if (colsByEntity.TryGetValue(def.ENTITY_KEY, out var localCols))
                    foreach (var c in localCols)
                        resolvedCols[c.ATTRIBUTE_KEY] = c;

                // ── 3. Collect sources for this entity ──
                var mySources = sourcesByEntity[def.ENTITY_KEY].ToList();

                // ── 4. Collect maps for all profiles of this entity ──
                var myMaps = new List<DataMapEntity>();
                var seenSigs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var src in mySources)
                {
                    string profile = src.PROFILE_KEY ?? "DEFAULT";
                    foreach (var map in mapsByProfile[profile])
                    {
                        string sig = $"{profile}|{map.TARGET_ATTRIBUTE_KEY}|{map.SOURCE_EXPRESSION}";
                        if (seenSigs.Add(sig)) myMaps.Add(map);
                    }
                }

                // ── 5. Collect presets referenced by this entity's JSON bags ──
                var myPresets = CollectPresets(def, resolvedCols.Values, mySources, myMaps, presetGroups);

                // ── 6. Build the context ──
                var ctx = new TableMetadataContext(
                    def,
                    resolvedCols.Values,
                    mySources,
                    myMaps,
                    myPresets);

                // ── 7. Validate completeness (log warnings, don't throw) ──
                var report = ctx.ValidateCompleteness();
                if (!report.IsValid)
                    foreach (var r in report.GetWarnings())
                        _log.LogWarning(
                            $"[{def.ENTITY_KEY}] {r.FieldName}: {r.Message}", SourceName);

                contexts.Add(ctx);
            }

            return contexts;
        }

        // --------------------------------------------------------
        // PHASE 3 HELPER: Collect referenced PresetGroups
        // --------------------------------------------------------

        private static List<PresetGroup> CollectPresets(
            TableDefinitionEntity def,
            IEnumerable<SchemaRuleEntity> cols,
            IEnumerable<DataSourceEntity> sources,
            IEnumerable<DataMapEntity> maps,
            Dictionary<string, PresetGroup> allPresets)
        {
            var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<PresetGroup>();

            // Collect from definition JSON bags
            AddPresetKey(def.UX_CONFIG_RAW, needed);
            AddPresetKey(def.SYS_CONFIG_RAW, needed);

            // Collect from column JSON bags
            foreach (var col in cols)
            {
                AddPresetKey(col.UX_CONFIG_RAW, needed);
                AddPresetKey(col.LOGIC_CONFIG_RAW, needed);
            }

            // Collect from source JSON bags
            foreach (var src in sources)
                AddPresetKey(src.CONTEXT_PROPS_RAW, needed);

            // Collect from map JSON bags
            foreach (var map in maps)
                AddPresetKey(map.PROCESS_CONFIG_RAW, needed);

            foreach (var key in needed)
                if (allPresets.TryGetValue(key, out var pg))
                    result.Add(pg);

            return result;
        }

        private static void AddPresetKey(string rawJson, HashSet<string> target)
        {
            if (string.IsNullOrWhiteSpace(rawJson)) return;
            if (!rawJson.Contains("$preset")) return;

            // Extract the value of "$preset":"KEY" from raw JSON string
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

        // --------------------------------------------------------
        // PHASE 4 DETAIL: Ensure SQLite table exists
        // --------------------------------------------------------

        private void EnsureTableExists(TableMetadataContext ctx)
        {
            try
            {
                if (_db.TableExists(ctx.EntityKey)) return;

                string setupSql = _sqlBuilder.BuildFullSetupScript(ctx);
                if (string.IsNullOrWhiteSpace(setupSql)) return;

                _db.ExecuteNonQuery(setupSql);
                _log.LogInfo($"[MetadataOrchestrator] Created table '{ctx.EntityKey}'.", SourceName);
            }
            catch (Exception ex)
            {
                _log.LogError(
                    $"[MetadataOrchestrator] Failed to create table '{ctx.EntityKey}'.", ex, SourceName);
                // Non-fatal: registry is still updated. SyncManager will retry on next sync.
            }
        }

        // --------------------------------------------------------
        // FETCH HELPER: Cache-first, network fallback, error capture
        // --------------------------------------------------------

        private async Task<FetchResult<T>> FetchAsync<T>(
            string url,
            string cacheKey,
            bool force)
            where T : class, new()
        {
            // 1. Cache-first (skip if force refresh)
            if (!force)
            {
                var cached = await _cache.GetAsync<List<T>>(cacheKey).ConfigureAwait(false);
                if (cached != null && cached.Count > 0)
                    return FetchResult<T>.FromCache(cached);
            }

            // 2. Network fetch
            try
            {
                if (string.IsNullOrWhiteSpace(url))
                    return FetchResult<T>.Empty("No URL configured.");

                string tsv = await _http.DownloadStringAsync(url).ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(tsv))
                    return FetchResult<T>.Empty("Empty response from server.");

                var result = await Task.Run(() => TsvParser.Parse<T>(tsv)).ConfigureAwait(false);

                // Cache valid rows for offline fallback
                if (result.Valid.Count > 0)
                    await _cache.SetAsync(cacheKey, result.Valid, CacheTtl).ConfigureAwait(false);

                return result;
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"[MetadataOrchestrator] Fetch failed for '{cacheKey}': {ex.Message}. " +
                    $"Falling back to cache.", SourceName);

                var cached = await _cache.GetAsync<List<T>>(cacheKey).ConfigureAwait(false);
                var fallback = FetchResult<T>.Empty($"Network error: {ex.Message}");
                if (cached != null) fallback.Valid.AddRange(cached);
                return fallback;
            }
        }

        private void LogFetchErrors<T>(string label, FetchResult<T> result)
        {
            if (result.Errors.Count == 0) return;
            foreach (var err in result.Errors)
                _log.LogWarning($"[{label}] Row {err.RowIndex}: {err.Message} (Raw: '{err.RawValue}')", SourceName);

            _log.LogInfo(
                $"[{label}] Valid={result.Valid.Count} | Errors={result.Errors.Count}", SourceName);
        }
    }

    // ============================================================
    // SUPPORTING TYPES (local to this file)
    // ============================================================

    /// <summary>
    /// Result of a single TSV fetch+parse operation.
    /// </summary>
    public sealed class FetchResult<T>
    {
        public List<T> Valid { get; } = new List<T>();
        public List<FetchRowError> Errors { get; } = new List<FetchRowError>();
        public string FailReason { get; private set; }

        public bool HasData => Valid.Count > 0;
        public bool HasErrors => Errors.Count > 0;

        public static FetchResult<T> FromCache(List<T> items)
        {
            var r = new FetchResult<T>();
            r.Valid.AddRange(items);
            return r;
        }

        public static FetchResult<T> Empty(string reason = null)
        {
            var r = new FetchResult<T>();
            r.FailReason = reason;
            return r;
        }
    }

    public sealed class FetchRowError
    {
        public int RowIndex { get; set; }
        public string Message { get; set; }
        public string RawValue { get; set; }
    }

    // ============================================================
    // TSV PARSER (header-mapped, reflection-based, cached)
    // ============================================================

    /// <summary>
    /// Lightweight TSV parser.
    /// Maps column headers to properties using JsonProperty names (UPPER_SNAKE_CASE).
    /// Property map is built once per (Type + header layout) and cached — zero reflection cost on repeat calls.
    /// </summary>
    public static class TsvParser
    {
        // Cache: "TypeFullName|headerLine" → { columnIndex → PropertyInfo }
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

            // ── Header ───────────────────────────────────────────────────
            var headers = lines[0].Split('\t');

            // Cache key = type + exact header line (unique per sheet layout)
            string cacheKey = typeof(T).FullName + "|" + lines[0];
            var propMap = _mapCache.GetOrAdd(cacheKey, _ => BuildPropertyMap<T>(headers));

            // ── Rows ─────────────────────────────────────────────────────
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
                        if (!propMap.TryGetValue(j, out var prop)) continue;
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
            var type = typeof(T);
            var props = type.GetProperties(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            var map = new Dictionary<int, System.Reflection.PropertyInfo>();

            // Build: jsonPropertyName → PropertyInfo
            var byName = new Dictionary<string, System.Reflection.PropertyInfo>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var prop in props)
            {
                // Try JsonProperty attribute first
                var attr = prop.GetCustomAttributes(typeof(Newtonsoft.Json.JsonPropertyAttribute), false)
                               .OfType<Newtonsoft.Json.JsonPropertyAttribute>()
                               .FirstOrDefault();

                string name = attr?.PropertyName ?? prop.Name;
                byName[name] = prop;
            }

            for (int i = 0; i < headers.Length; i++)
            {
                string header = headers[i]?.Trim();
                if (string.IsNullOrWhiteSpace(header)) continue;
                if (byName.TryGetValue(header, out var p))
                    map[i] = p;
            }

            return map;
        }

        private static object ConvertValue(string raw, Type targetType)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;

            Type underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

            // ── Primitives ───────────────────────────────────────────────
            if (underlying == typeof(string)) return raw;
            if (underlying == typeof(bool)) return raw == "1" || raw.Equals("true", StringComparison.OrdinalIgnoreCase);
            if (underlying == typeof(int)) return int.TryParse(raw, out int i) ? i : (object)null;
            if (underlying == typeof(decimal)) return decimal.TryParse(raw,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out decimal d) ? d : (object)null;
            if (underlying == typeof(DateTime)) return DateTime.TryParse(raw, out DateTime dt) ? dt : (object)null;

            // ── Enum — never throw on unknown values ─────────────────────
            if (underlying.IsEnum)
            {
                try { return Enum.Parse(underlying, raw, ignoreCase: true); }
                catch { return null; }
            }

            // ── Complex class types (e.g. TableUxConfig, MapProcessConfig)
            //    These are stored as JSON strings in the TSV cell.
            if (underlying.IsClass)
            {
                try
                {
                    string trimmed = raw.Trim();
                    if (trimmed == "-" || trimmed.Length == 0) return null;
                    return Newtonsoft.Json.JsonConvert.DeserializeObject(trimmed, underlying);
                }
                catch { return null; }   // malformed JSON → skip silently, keep default
            }

            // ── Fallback for value types ─────────────────────────────────
            try { return Convert.ChangeType(raw, underlying); }
            catch { return null; }
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — MetadataOrchestrator
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * REGISTRATION (AddinServices.cs):
 *   services.AddSingleton<IMetadataOrchestrator, MetadataOrchestrator>();
 *
 * CALLED FROM:
 *   Bootstrapper.InitializeAsync() → SyncMetadataAsync(forceRefresh: false)
 *   Ribbon "Refresh"  button       → SyncMetadataAsync(forceRefresh: true)
 *   Offline startup                → LoadFromCacheAsync()
 *
 * PIPELINE SUMMARY:
 *   Phase 1 → 5 TSV fetches in parallel (Task.WhenAll)
 *              Cache-first: if cache hit and !forceRefresh → skip network
 *              Network fail → fallback to cache automatically
 *
 *   Phase 2 → Build PresetGroups from ConfigPresetEntity records
 *              Grouped by PRESET_KEY → O(1) lookup by PresetResolver
 *
 *   Phase 3 → For each TableDefinitionEntity:
 *              a. Merge parent settings (MergeWithParent)
 *              b. Inherit parent columns, override with local columns
 *              c. Link sources + maps by PROFILE_KEY (dedup by signature)
 *              d. Collect referenced PresetGroups for this entity
 *              e. Build TableMetadataContext
 *              f. ValidateCompleteness → log warnings
 *
 *   Phase 4 → For each context:
 *              a. If table not in SQLite → BuildFullSetupScript → ExecuteNonQuery
 *              b. Register all contexts in MetadataRegistry
 *
 * CACHE STRATEGY:
 *   TTL = 24 hours
 *   Keys: META_SYS_DEFINITIONS / META_SYS_SCHEMA_RULES / META_SYS_DATA_SOURCES
 *         META_SYS_DATA_MAP / META_SYS_CONFIG_PRESETS
 *
 * TSV PARSER:
 *   Header row mapped to JsonProperty names (UPPER_SNAKE_CASE)
 *   Type conversion: string, bool, int, decimal, DateTime, Enum
 *   Errors captured per-row — never throws, always returns partial data
 *
 * EXTENDING:
 *   New TIER-1 endpoint → add FetchAsync call + integrate in BuildContextGraph
 *   New entity type     → add to TsvParser.ConvertValue if new C# type needed
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */