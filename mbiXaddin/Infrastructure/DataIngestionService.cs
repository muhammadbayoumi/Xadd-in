/* ========================================================================================================
 * FILE: DataIngestionService.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * WORLD-CLASS STANDARD — Final merged version.
 *
 * ARCHITECTURE DECISIONS:
 *   ① Security (3 gates) — Table → Source → Column (SecurityContext, no bypass)
 *   ② Pre-compiled execution plan — O(1) column resolution per row, zero string lookups
 *   ③ Schema drift + license change detection — PRAGMA table_info → DROP+rebuild if mismatch
 *   ④ Teaser mode — unauthorized table gets 1 masked row, preserves UI structure
 *   ⑤ Transactional write — single atomic commit per source
 *   ⑥ Memory discipline — rawTsv = null post-parse, StringBuilder reuse, pre-allocated lists
 *   ⑦ Error throttling — max MaxErrorLogs warnings, then one suppression notice
 *   ⑧ StatusBar integration — scope wraps full pipeline per source
 *
 * PIPELINE (per source):
 *   Gate 1 → Table security     (CanOpenTable)
 *   Gate 2 → Source security    (CanSyncSource)
 *   Step 1 → EnsurePhysicalSchema (drift + license check)
 *   Step 2 → Fetch TSV           (HttpClientService)
 *   Step 3 → Parse               (headers + rows)
 *   Step 4 → BuildExecutionPlan  (compiled once per source)
 *   Step 5 → ExecuteMapping      (transform + cast per row)
 *   Step 6 → WriteToDatabase     (transactional BulkInsert)
 *   Step 7 → SetVersionTag
 *
 * API COMPATIBILITY:
 *   SecurityContext.CanOpenTable(LicenseTier, bool)
 *   SecurityContext.IsColumnAllowed(LicenseTier, bool)
 *   SecurityContext.CanSyncSource(LicenseTier, string region, bool isActive)
 *   SmartConverter.ParseToDbValue(string, string)
 *   DataSanitizer.ApplyTransformChain(string, string)
 *   LocalDbManager.BulkInsert / TruncateTable / ExecuteDataTable / ExecuteNonQuery
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using SecurityContext = mbiXaddin.Core.Security.SecurityContext;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Infrastructure.Services
{
    // ============================================================
    // RESULT TYPE
    // ============================================================

    /// <summary>Structured result for one source ingestion run.</summary>
    /// <summary>
    /// Why a source was intentionally skipped — not a failure.
    /// Used to build granular SyncReport counters.
    /// </summary>
    public enum SkipReason
    {
        None,
        /// <summary>VERSION_TAG + IS_ACTIVE + SOURCE_REGION unchanged → no re-sync needed.</summary>
        Unchanged,
        /// <summary>Source IS_ACTIVE=false in SYS_DATA_SOURCES.</summary>
        Inactive,
        /// <summary>User region does not match SOURCE_REGION.</summary>
        RegionMismatch,
        /// <summary>User license tier is below MIN_LICENSE_REQ.</summary>
        LicenseInsufficient,
    }

    public sealed class IngestionResult
    {
        public string SourceKey { get; set; }
        public string EntityKey { get; set; }
        public bool Success { get; set; }
        public bool IsTeaser { get; set; }
        public bool IsSkipped { get; set; }
        public SkipReason SkipReason { get; set; }
        public int RowsIngested { get; set; }
        public int RowsSkipped { get; set; }
        public string ErrorMessage { get; set; }
        public TimeSpan Duration { get; set; }

        public static IngestionResult Ok(
            string src, string entity, int rows, int skipped, TimeSpan dur, bool teaser = false)
            => new IngestionResult
            {
                SourceKey = src,
                EntityKey = entity,
                Success = true,
                IsTeaser = teaser,
                RowsIngested = rows,
                RowsSkipped = skipped,
                Duration = dur
            };

        public static IngestionResult Fail(string src, string entity, string error)
            => new IngestionResult
            { SourceKey = src, EntityKey = entity, Success = false, ErrorMessage = error };

        public static IngestionResult Skip(string src, string entity, string reason, SkipReason why)
            => new IngestionResult
            {
                SourceKey = src,
                EntityKey = entity,
                Success = true,
                IsSkipped = true,
                SkipReason = why,
                ErrorMessage = reason
            };

        public override string ToString()
        {
            if (IsTeaser) return $"[TEASER] {EntityKey}/{SourceKey} → upgrade required";
            if (IsSkipped) return $"[SKIP:{SkipReason}] {EntityKey}/{SourceKey} → {ErrorMessage}";
            if (!Success) return $"[FAIL]   {EntityKey}/{SourceKey} → {ErrorMessage}";
            return $"[OK]     {EntityKey}/{SourceKey} → {RowsIngested} rows | {RowsSkipped} dropped | {Duration.TotalSeconds:F1}s";
        }
    }

    // ============================================================
    // SERVICE
    // ============================================================

    public class DataIngestionService
    {
        // --------------------------------------------------------
        // CONSTANTS
        // --------------------------------------------------------

        private const string SourceName = "DataIngestionService";
        private const int MaxErrorLogs = 50;
        private const string TeaserText = "🔒 Upgrade Required";
        private const string TeaserPkText = "DEMO-001";
        private const int TeaserPkInt = 1;

        // --------------------------------------------------------
        // FIELDS
        // --------------------------------------------------------

        private readonly ILoggerService _log;
        private readonly IHttpClientService _http;
        private readonly LocalDbManager _db;
        private readonly SqlBuilderService _sql;
        private readonly IStatusBarService _statusBar;

        // --------------------------------------------------------
        // CONSTRUCTOR
        // --------------------------------------------------------

        public DataIngestionService(
            ILoggerService log,
            IHttpClientService http,
            LocalDbManager db,
            SqlBuilderService sql,
            IStatusBarService statusBar)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _sql = sql ?? throw new ArgumentNullException(nameof(sql));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
        }

        // ============================================================
        // PUBLIC API
        // ============================================================

        /// <summary>
        /// Ingests all active sources for one entity.
        /// Returns one IngestionResult per source processed.
        /// </summary>
        public async Task<List<IngestionResult>> IngestEntityAsync(
            TableMetadataContext context,
            IStatusScope parentScope = null)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var results = new List<IngestionResult>();

            // ── GATE 1: Table-level security ──────────────────────────
            // Free tables are always accessible — even with expired license.
            // Paid tables require an active license with sufficient tier.
            bool tableAllowed = context.Definition.LICENSE_TIER == LicenseTier.Free
                ? context.IsActive   // only check table IS_ACTIVE flag, skip license status
                : SecurityContext.CanOpenTable(context.Definition.LICENSE_TIER, context.IsActive);

            if (!tableAllowed)
            {
                _log.LogWarning(
                    $"[{SourceName}] '{context.EntityKey}' blocked. " +
                    $"Required={context.Definition.LICENSE_TIER} | " +
                    $"Current={SecurityContext.GetCurrentTier()}. → Teaser.",
                    SourceName);

                results.Add(await CreateTeaserAsync(context).ConfigureAwait(false));
                return results;
            }

            if (!context.HasActiveSources)
            {
                // All sources were removed from SYS_DATA_SOURCES for this entity.
                // Old data in SQLite would be stale and misleading — truncate it.
                if (_db.TableExists(context.EntityKey))
                {
                    _db.TruncateTable(context.EntityKey);
                    _log.LogWarning(
                        $"[{SourceName}] '{context.EntityKey}' has no active sources. " +
                        $"Table truncated to prevent stale data.", SourceName);
                }
                else
                {
                    _log.LogInfo(
                        $"[{SourceName}] '{context.EntityKey}' has no active sources. Skipped.", SourceName);
                }
                return results;   // empty → SyncManager counts as SKIP
            }

            // ── Schema check once per entity (not per source) ────────
            EnsurePhysicalSchema(context);

            // ── ReplaceAll: truncate ONCE before all sources ──────────
            // ── ReplaceAll: Truncate يحدث فقط مرة واحدة عند أول مصدر سيُزامَن فعلاً
            var replaceState = new ReplaceAllState();

            foreach (var source in context.Sources)
            {
                parentScope?.Update("Sync",
                    $"{context.DisplayName} ← {source.DISPLAY_LABEL ?? source.PROFILE_KEY}");

                var result = await ProcessSourceAsync(context, source,
                    context.Definition.STORAGE_STRATEGY == UpdateStrategy.ReplaceAll,
                    replaceState).ConfigureAwait(false);
                results.Add(result);
                _log.LogInfo(result.ToString(), SourceName);
            }
            return results;
        }

        // ============================================================
        // CORE: SINGLE SOURCE PIPELINE
        // ============================================================

        // ✅ بعد
        private async Task<IngestionResult> ProcessSourceAsync(
            TableMetadataContext context,
            DataSourceEntity source,
            bool isReplaceAll,
            ReplaceAllState replaceState)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();

            // ── GATE 2: Source-level security ─────────────────────────
            // Free sources bypass license IsActive check (expired license ≠ no data)
            bool sourceAllowed = source.MIN_LICENSE_REQ == LicenseTier.Free
                ? source.IS_ACTIVE && IsRegionAllowed(source.SOURCE_REGION)
                : SecurityContext.CanSyncSource(source.MIN_LICENSE_REQ, source.SOURCE_REGION, source.IS_ACTIVE);

            if (!sourceAllowed)
            {
                // Classify skip reason — never report as FAIL (it's intentional)
                SkipReason why;
                string skipReason;
                if (!source.IS_ACTIVE)
                {
                    why = SkipReason.Inactive;
                    skipReason = "Source is inactive (IS_ACTIVE=false).";
                }
                else if (!IsRegionAllowed(source.SOURCE_REGION))
                {
                    why = SkipReason.RegionMismatch;
                    skipReason = $"Region mismatch. Source={source.SOURCE_REGION}.";
                }
                else
                {
                    why = SkipReason.LicenseInsufficient;
                    skipReason = $"License insufficient. Required={source.MIN_LICENSE_REQ}.";
                }

                _log.LogWarning(
                    $"[{SourceName}] [{source.SOURCE_KEY}] Skipped. {skipReason}", SourceName);
                return IngestionResult.Skip(source.SOURCE_KEY, context.EntityKey, skipReason, why);
            }

            // ── FINGERPRINT CHECK ──────────────────────────────────────
            // Re-sync only when VERSION_TAG, IS_ACTIVE, or SOURCE_REGION changed.
            string newFingerprint = BuildFingerprint(source);
            string fpKey = source.SOURCE_KEY + "|fp";
            var (storedFp, _) = _db.GetTableState(fpKey);

            if (storedFp == newFingerprint)
            {
                string upToDate = $"No changes detected (v={source.VERSION_TAG}). Skipped.";
                _log.LogDebug($"[{SourceName}] [{source.SOURCE_KEY}] {upToDate}", SourceName);
                return IngestionResult.Skip(source.SOURCE_KEY, context.EntityKey, upToDate, SkipReason.Unchanged);
            }

            _log.LogDebug(
                $"[{SourceName}] [{source.SOURCE_KEY}] Fingerprint changed → syncing. " +
                $"Old=[{storedFp}] New=[{newFingerprint}]", SourceName);

            using (var scope = _statusBar.BeginScope(context.DisplayName ?? context.EntityKey))
            {


                try
                {
                    // ── ReplaceAll: Truncate مرة واحدة عند أول مصدر ناجح ──
                    if (isReplaceAll && !replaceState.Truncated)
                    {
                        _db.TruncateTable(context.EntityKey);
                        replaceState.Truncated = true;
                        _log.LogInfo($"[{SourceName}] Truncated '{context.EntityKey}' (ReplaceAll).", SourceName);
                    }                    // ── Step 1: Fetch ─────────────────────────────────
                    scope.Update("Sync", "Downloading...");
                    string rawTsv = await _http.DownloadStringAsync(
                        source.SOURCE_URI, scope).ConfigureAwait(false);

                    if (string.IsNullOrWhiteSpace(rawTsv))
                        return IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey,
                            "Empty response from source.");

                    // ── Step 2: Parse ─────────────────────────────────
                    scope.Update("Sync", "Parsing...");
                    int skipRows = source.CONTEXT_PROPS?.SkipRows ?? 0;

                    var parsed = await Task.Run(() =>
                        ParseTsv(rawTsv, skipRows)
                    ).ConfigureAwait(false);
                    rawTsv = null;  // release for GC

                    if (parsed.Rows.Count == 0)
                        return IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey,
                            "Source has no data rows.");

                    // ── Step 3: Load mappings ─────────────────────────
                    var mappings = context.GetMappings(source.PROFILE_KEY);
                    if (mappings == null || mappings.Count == 0)
                        return IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey,
                            $"No mappings for profile '{source.PROFILE_KEY}'.");

                    // ── Step 4: Build execution plan (once per source) ─
                    var culture = GetSourceCulture(source);
                    var plan = BuildExecutionPlan(parsed.Headers, mappings, context, culture);

                    // ── Step 5: Execute mapping ────────────────────────
                    scope.Update("Sync", $"Mapping {parsed.Rows.Count} rows...");
                    var (mapped, skipped) = await Task.Run(() =>
                        ExecuteMapping(parsed.Rows, plan, context.EntityKey)
                    ).ConfigureAwait(false);

                    if (mapped.Count == 0)
                    {
                        _log.LogWarning(
                            $"[{SourceName}] All rows invalid for '{context.EntityKey}'.", SourceName);
                        return IngestionResult.Ok(source.SOURCE_KEY, context.EntityKey,
                            0, skipped, sw.Elapsed);
                    }

                    // ── Step 6: Write to SQLite ────────────────────────
                    scope.Update("Sync", $"Saving {mapped.Count} records...");
                    WriteToDatabase(context, source, mapped);

                    // ── Step 7: Version tag ────────────────────────────
                    SaveVersionTag(context.EntityKey, source, isTeaser: false);

                    sw.Stop();
                    scope.Complete($"Synced {mapped.Count} records");
                    return IngestionResult.Ok(source.SOURCE_KEY, context.EntityKey,
                        mapped.Count, skipped, sw.Elapsed);
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    _log.LogError(
                        $"[{SourceName}] Pipeline failed: '{source.SOURCE_KEY}'.", ex, SourceName);
                    scope.Complete("Sync failed");
                    return IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey, ex.Message);
                }
            }
        }

        // ============================================================
        // STEP 2: PARSE TSV
        // ============================================================

        private sealed class ParsedTsv
        {
            public string[] Headers { get; set; }
            public List<string[]> Rows { get; set; }
        }

        private static ParsedTsv ParseTsv(string tsv, int skipRows)
        {
            var lines = tsv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

            if (lines.Length == 0)
                return new ParsedTsv { Headers = new string[0], Rows = new List<string[]>() };

            string[] headers = lines[0].Split('\t');

            // Apply SkipRows after the header line
            int dataStart = 1 + skipRows;
            var rows = new List<string[]>(Math.Max(0, lines.Length - dataStart));

            for (int i = dataStart; i < lines.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(lines[i]))
                    rows.Add(lines[i].Split('\t'));
            }

            return new ParsedTsv { Headers = headers, Rows = rows };
        }

        // ============================================================
        // STEP 4: BUILD EXECUTION PLAN  (compiled once per source)
        // ============================================================

        /// <summary>
        /// Pre-resolves all header indices, security masks, and criticality flags.
        /// Zero string lookups inside the hot row loop.
        /// </summary>
        private List<MappingAction> BuildExecutionPlan(
            string[] headers,
            IReadOnlyList<DataMapEntity> mappings,
            TableMetadataContext context,
            CultureInfo culture)
        {
            var plan = new List<MappingAction>(mappings.Count);

            foreach (var map in mappings)
            {
                var col = context.GetColumn(map.TARGET_ATTRIBUTE_KEY);

                // GATE 3: Column-level security
                // Free columns are never masked — even if license expired.
                // IsColumnAllowed(LicenseTier requiredTier, bool isColumnVisible)
                bool masked = col != null &&
                              col.LICENSE_TIER != LicenseTier.Free &&
                              !SecurityContext.IsColumnAllowed(col.LICENSE_TIER, col.IS_VISIBLE);

                var action = new MappingAction
                {
                    Map = map,
                    Column = col,
                    SourceIndex = ResolveHeaderIndex(headers, map),
                    IsMasked = masked,
                    IsCritical = col != null && (col.IS_PK || col.IS_MANDATORY),
                    DataTypeName = col?.DATA_TYPE.ToString() ?? string.Empty,
                    Culture = culture
                };

                if (action.SourceIndex < 0 &&
                    map.SOURCE_TYPE == MapSourceType.Header)
                    _log.LogWarning(
                        $"[{SourceName}] Header '{map.SOURCE_EXPRESSION}' not found " +
                        $"for '{map.FullKey}' (Mode={map.MATCH_MODE}).", SourceName);

                plan.Add(action);
            }

            return plan;
        }

        // ============================================================
        // STEP 5: EXECUTE MAPPING  (performance hot path)
        // ============================================================

        private (List<Dictionary<string, object>> rows, int skipped) ExecuteMapping(
            List<string[]> rows,
            List<MappingAction> plan,
            string entityKey)
        {
            var results = new List<Dictionary<string, object>>(rows.Count);
            int skipped = 0;
            int errCount = 0;
            var errBuf = new StringBuilder(); // reused — zero per-row alloc

            foreach (var cells in rows)
            {
                // Fast empty-row detection: first cell before iterating all
                if (cells == null || cells.Length == 0 ||
                    (string.IsNullOrWhiteSpace(cells[0]) &&
                     cells.All(string.IsNullOrWhiteSpace)))
                {
                    skipped++;
                    continue;
                }

                errBuf.Clear();
                var row = MapRow(cells, plan, entityKey, errBuf, ref errCount);

                if (row == null) { skipped++; continue; }

                results.Add(row);
            }

            if (skipped > 0)
                _log.LogInfo(
                    $"[{SourceName}] '{entityKey}': " +
                    $"{results.Count} mapped | {skipped} skipped.", SourceName);

            return (results, skipped);
        }

        private Dictionary<string, object> MapRow(
            string[] cells,
            List<MappingAction> plan,
            string entityKey,
            StringBuilder errBuf,
            ref int errCount)
        {
            // Note: BulkInsert expects plain column names (no "@" prefix)
            var row = new Dictionary<string, object>(plan.Count, StringComparer.OrdinalIgnoreCase);

            foreach (var action in plan)
            {
                string colKey = action.Map.TARGET_ATTRIBUTE_KEY;

                // ── GATE 3 applied: masked column ────────────────────
                if (action.IsMasked)
                {
                    row[colKey] = TeaserText;
                    continue;
                }

                // ── Resolve raw value ─────────────────────────────────
                string raw = ResolveRawValue(cells, action);

                // ── AutoTrim ──────────────────────────────────────────
                var cfg = action.Map.PROCESS_CONFIG;
                if (cfg.AutoTrim && raw != null) raw = raw.Trim();

                // ── Null strategy ─────────────────────────────────────
                if (string.IsNullOrEmpty(raw))
                {
                    switch (cfg.NullStrategy)
                    {
                        case "UseDefault": raw = cfg.DefaultValue; break;
                        case "Fail":
                            if (action.IsCritical)
                            {
                                LogError(errBuf, colKey, "NULL_CRITICAL", entityKey, ref errCount);
                                return null;
                            }
                            break;
                            // "Skip" → stays null
                    }
                }

                // ── Transform chain ───────────────────────────────────
                object value = null;
                if (!string.IsNullOrEmpty(raw))
                {
                    try
                    {
                        value = DataSanitizer.ApplyTransformChain(raw, action.Map.TRANSFORM_CHAIN);
                    }
                    catch
                    {
                        switch (cfg.ErrorStrategy)
                        {
                            case "UseDefault": value = cfg.DefaultValue; break;
                            case "Fail":
                                LogError(errBuf, colKey, "TRANSFORM_FAIL", entityKey, ref errCount);
                                return null;
                                // "Skip" → stays null
                        }
                    }
                }

                // ── Type cast → SQLite-compatible value ───────────────
                if (value != null && !string.IsNullOrEmpty(action.DataTypeName))
                {
                    string strVal = value.ToString();
                    value = SmartConverter.ParseToDbValue(strVal, action.DataTypeName);
                }

                // ── Critical null check ───────────────────────────────
                if (value == null && action.IsCritical)
                {
                    LogError(errBuf, colKey, "NULL_CRITICAL_FINAL", entityKey, ref errCount);
                    return null;
                }

                row[colKey] = value;
            }

            return row.Count > 0 ? row : null;
        }

        // ============================================================
        // STEP 6: WRITE TO DATABASE  (atomic transaction)
        // ============================================================

        private void WriteToDatabase(
            TableMetadataContext context,
            DataSourceEntity source,
            List<Dictionary<string, object>> data)
        {
            bool replace = context.Definition.STORAGE_STRATEGY == UpdateStrategy.MergeUpsert;

            // MergeUpsert → INSERT OR REPLACE
            // Append      → INSERT OR IGNORE
            // ReplaceAll  → table was already truncated in IngestEntityAsync
            _db.BulkInsert(context.EntityKey, data, replace);
        }

        // ============================================================
        // TEASER MODE
        // ============================================================

        private async Task<IngestionResult> CreateTeaserAsync(TableMetadataContext context)
        {
            return await Task.Run(() =>
            {
                try
                {
                    // Ensure table exists with current (possibly reduced) schema
                    EnsurePhysicalSchema(context);
                    _db.TruncateTable(context.EntityKey);

                    var teaserRow = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                    foreach (var col in context.PersistedColumns)
                    {
                        object val;
                        if (col.IS_PK)
                        {
                            val = col.DATA_TYPE == ColumnDataType.INT
                                ? (object)TeaserPkInt
                                : TeaserPkText;
                        }
                        else if (col.DATA_TYPE == ColumnDataType.INT ||
                                 col.DATA_TYPE == ColumnDataType.DECIMAL ||
                                 col.DATA_TYPE == ColumnDataType.PERCENTAGE)
                        {
                            val = 0;
                        }
                        else
                        {
                            val = TeaserText;
                        }
                        teaserRow[col.ATTRIBUTE_KEY] = val;
                    }

                    _db.BulkInsert(context.EntityKey,
                        new List<Dictionary<string, object>> { teaserRow }, false);

                    SaveVersionTag(context.EntityKey, context.Sources.FirstOrDefault(),
                        isTeaser: true);

                    _log.LogInfo(
                        $"[{SourceName}] Teaser row created for '{context.EntityKey}'.", SourceName);

                    return IngestionResult.Ok("TEASER", context.EntityKey, 1, 0,
                        TimeSpan.Zero, teaser: true);
                }
                catch (Exception ex)
                {
                    _log.LogError(
                        $"[{SourceName}] Teaser creation failed for '{context.EntityKey}'.",
                        ex, SourceName);
                    return IngestionResult.Fail("TEASER", context.EntityKey, ex.Message);
                }
            }).ConfigureAwait(false);
        }

        // ============================================================
        // SCHEMA DRIFT + LICENSE CHANGE DETECTION
        // ============================================================

        /// <summary>
        /// Compares the physical SQLite table against the current schema + license.
        ///
        /// Handles two cases atomically:
        ///   Schema Drift   → new/removed columns in Google Sheet definition
        ///   License Change → upgrade adds columns, downgrade REMOVES high-tier columns
        ///
        /// On mismatch: DROP + recreate. Data re-ingested from source on next BulkInsert.
        /// This guarantees no high-tier data leakage on license downgrade.
        /// </summary>
        /// <summary>
        /// Region check for Free-tier sources — independent of license IsActive status.
        /// Delegates to SecurityContext.IsRegionMatch which reads current region snapshot directly.
        /// Expired license → state resets to Global region → always returns true.
        /// </summary>
        private static bool IsRegionAllowed(string sourceRegion)
            => SecurityContext.IsRegionMatch(sourceRegion);

        private void EnsurePhysicalSchema(TableMetadataContext context)
        {
            try
            {
                if (!_db.TableExists(context.EntityKey))
                {
                    string setupSql = _sql.BuildFullSetupScript(context);
                    if (!string.IsNullOrWhiteSpace(setupSql))
                        _db.ExecuteNonQuery(setupSql);
                    return;
                }

                // Current physical columns from SQLite
                DataTable pragma = _db.ExecuteDataTable(
                    $"PRAGMA table_info([{context.EntityKey}]);");
                if (pragma == null || pragma.Rows.Count == 0) return;

                var physicalCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataRow r in pragma.Rows)
                    physicalCols.Add(r["name"]?.ToString() ?? string.Empty);

                // Expected columns = persisted + allowed by current license
                // Free columns are always kept — even if license expired (IsActive=false).
                // IsColumnAllowed(LicenseTier requiredTier, bool isColumnVisible)
                var expectedCols = context.PersistedColumns
                    .Where(c => c.IS_VISIBLE && (
                        c.LICENSE_TIER == LicenseTier.Free ||
                        SecurityContext.IsColumnAllowed(c.LICENSE_TIER, c.IS_VISIBLE)))
                    .Select(c => c.ATTRIBUTE_KEY)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                int added = expectedCols.Count(c => !physicalCols.Contains(c));
                int removed = physicalCols.Count(c => !expectedCols.Contains(c));

                if (added == 0 && removed == 0) return;

                _log.LogInfo(
                    $"[{SourceName}] Schema/license mismatch in '{context.EntityKey}': " +
                    $"+{added} cols / -{removed} cols. Rebuilding...", SourceName);

                _db.DropTable(context.EntityKey);

                // أبطل الـ fingerprint لكل مصدر — يجبر re-sync كامل في الدورة القادمة
                // بدونه: الجدول يُبنى بـ 5 cols لكن expectedCols=4 → DROP مجدداً إلى الأبد
                foreach (var src in context.Sources)
                    InvalidateFingerprint(src.SOURCE_KEY);

                string rebuildSql = _sql.BuildFullSetupScript(context);
                if (!string.IsNullOrWhiteSpace(rebuildSql))
                    _db.ExecuteNonQuery(rebuildSql);
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"[{SourceName}] Schema check failed for '{context.EntityKey}': {ex.Message}",
                    SourceName);
            }
        }

        // ============================================================
        // HEADER RESOLUTION
        // ============================================================

        private static int ResolveHeaderIndex(string[] headers, DataMapEntity map)
        {
            if (map.SOURCE_TYPE != MapSourceType.Header) return -1;
            if (string.IsNullOrWhiteSpace(map.SOURCE_EXPRESSION)) return -1;
            return FindHeader(headers, map.SOURCE_EXPRESSION, map.MATCH_MODE);
        }

        private static int FindHeader(string[] headers, string expr, MapMatchMode mode)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i]?.Trim() ?? string.Empty;
                bool match;

                switch (mode)
                {
                    case MapMatchMode.Contains:
                        match = h.IndexOf(expr, StringComparison.OrdinalIgnoreCase) >= 0;
                        break;
                    case MapMatchMode.StartsWith:
                        match = h.StartsWith(expr, StringComparison.OrdinalIgnoreCase);
                        break;
                    case MapMatchMode.Regex:
                        try { match = Regex.IsMatch(h, expr, RegexOptions.IgnoreCase); }
                        catch { match = false; }
                        break;
                    case MapMatchMode.Fuzzy:
                        match = IsFuzzyMatch(h, expr);
                        break;
                    default: // Exact
                        match = string.Equals(h, expr, StringComparison.OrdinalIgnoreCase);
                        break;
                }

                if (match) return i;
            }
            return -1;
        }

        // Levenshtein distance ≤ 2 (handles minor typos in headers)
        private static bool IsFuzzyMatch(string a, string b, int tolerance = 2)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            a = a.ToUpperInvariant();
            b = b.ToUpperInvariant();
            if (Math.Abs(a.Length - b.Length) > tolerance) return false;

            int[,] d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    d[i, j] = Math.Min(
                        Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                        d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));

            return d[a.Length, b.Length] <= tolerance;
        }

        // ============================================================
        // RAW VALUE RESOLUTION
        // ============================================================

        private static string ResolveRawValue(string[] cells, MappingAction action)
        {
            switch (action.Map.SOURCE_TYPE)
            {
                case MapSourceType.Header:
                    return action.SourceIndex >= 0 && action.SourceIndex < cells.Length
                        ? cells[action.SourceIndex]
                        : null;

                case MapSourceType.Constant:
                    return action.Map.SOURCE_EXPRESSION;

                case MapSourceType.Index:
                    int idx;
                    return int.TryParse(action.Map.SOURCE_EXPRESSION, out idx) && idx < cells.Length
                        ? cells[idx]
                        : null;

                case MapSourceType.Context:
                    return ResolveContextKey(action.Map.SOURCE_EXPRESSION);

                case MapSourceType.Formula:
                    return null; // deferred to CostEngine

                default:
                    return null;
            }
        }

        private static string ResolveContextKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            switch (key.Trim().ToUpperInvariant())
            {
                case "SYNC_DATE":
                case "SYNCTIMESTAMP": return DateTime.Now.ToString("yyyy-MM-dd");
                case "SYNCTIME": return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                case "CURRENTTIER": return SecurityContext.GetCurrentTier().ToString();
                default: return null;
            }
        }

        // ============================================================
        // CULTURE DETECTION
        // ============================================================

        private static CultureInfo GetSourceCulture(DataSourceEntity source)
        {
            string profile = source?.PROFILE_KEY?.ToUpperInvariant();
            if (profile == null) return CultureInfo.InvariantCulture;

            if (profile.Contains("EG")) return new CultureInfo("ar-EG");
            if (profile.Contains("SA") ||
                profile.Contains("KSA")) return new CultureInfo("ar-SA");
            if (profile.Contains("AE") ||
                profile.Contains("UAE")) return new CultureInfo("ar-AE");

            return CultureInfo.InvariantCulture;
        }

        // ============================================================
        // VERSION TAG
        // ============================================================

        private void SaveVersionTag(string entityKey, DataSourceEntity source, bool isTeaser)
        {
            try
            {
                string version = source?.VERSION_TAG;
                if (string.IsNullOrWhiteSpace(version))
                    version = DateTime.Now.ToString("yyyy-MM-dd");

                _db.SetTableState(entityKey, version, isTeaser);

                // Also save fingerprint so next sync knows the exact state we synced with
                if (source != null)
                    _db.SetTableState(source.SOURCE_KEY + "|fp", BuildFingerprint(source));
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"[{SourceName}] Version tag failed for '{entityKey}': {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Builds a compact fingerprint from the source fields that trigger re-sync when changed.
        /// Format: "VERSION_TAG|IS_ACTIVE|SOURCE_REGION"
        /// </summary>
        // License upgrade → tier يتغير → fingerprint يتغير → re-sync تلقائي
        private static string BuildFingerprint(DataSourceEntity source)
        {
            return string.Format("{0}|{1}|{2}|{3}",
                source.VERSION_TAG ?? "0",
                source.IS_ACTIVE ? "1" : "0",
                (source.SOURCE_REGION ?? "").ToUpperInvariant().Trim(),
                ((int)SecurityContext.GetCurrentTier()).ToString());
        }
        /// <summary>
        /// Clears the stored fingerprint for a source key.
        /// Call this to force a re-sync on next run (e.g. after schema rebuild).
        /// </summary>
        private void InvalidateFingerprint(string sourceKey)
        {
            try { _db.SetTableState(sourceKey + "|fp", "INVALIDATED"); }
            catch { /* non-fatal */ }
        }
        // ============================================================
        // ERROR THROTTLING
        // ============================================================

        private void LogError(
            StringBuilder errBuf,
            string colKey,
            string reason,
            string entityKey,
            ref int errCount)
        {
            errBuf.Append(colKey).Append(':').Append(reason).Append(';');
            errCount++;

            if (errCount <= MaxErrorLogs)
                _log.LogWarning(
                    $"[{SourceName}] Row dropped [{entityKey}]: {errBuf}", SourceName);
            else if (errCount == MaxErrorLogs + 1)
                _log.LogWarning(
                    $"[{SourceName}] [{entityKey}] Error logging suppressed " +
                    $"after {MaxErrorLogs} entries.", SourceName);
        }

        // ============================================================
        // INNER DTO: Pre-compiled column instruction
        // ============================================================


        private sealed class ReplaceAllState
        {
            public bool Truncated = false;
        }
        private sealed class MappingAction
        {
            public DataMapEntity Map;
            public SchemaRuleEntity Column;
            public int SourceIndex = -1;
            public bool IsMasked;
            public bool IsCritical;
            public string DataTypeName = string.Empty;
            public CultureInfo Culture = CultureInfo.InvariantCulture;
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — DataIngestionService
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * REGISTRATION:
 *   services.AddSingleton<DataIngestionService>();
 *
 * CALLED BY:
 *   SyncManager → IngestEntityAsync(context, parentScope)
 *
 * ── SECURITY (3 gates) ──────────────────────────────────────────────────────
 *   Gate 1 Table  → CanOpenTable(LICENSE_TIER, IS_ACTIVE)
 *                   Fail → Teaser: 1 masked row in SQLite, UI structure preserved
 *   Gate 2 Source → CanSyncSource(MIN_LICENSE_REQ, SOURCE_REGION, IS_ACTIVE)
 *                   Fail → IngestionResult.Fail (source skipped)
 *   Gate 3 Column → IsColumnAllowed(LICENSE_TIER, IS_VISIBLE)
 *                   Fail → column value = "🔒 Upgrade Required"
 *
 * ── LICENSE CHANGE HANDLING ──────────────────────────────────────────────────
 *   EnsurePhysicalSchema() compares PRAGMA table_info vs expectedCols.
 *   expectedCols = persisted columns WHERE IsColumnAllowed(tier, visible).
 *
 *   UPGRADE   → new columns in expectedCols not in physicalCols
 *               → DROP + recreate → next BulkInsert adds all data with new cols
 *   DOWNGRADE → high-tier cols in physicalCols not in expectedCols
 *               → DROP + recreate → high-tier data physically erased from SQLite
 *               → NO data leakage possible (not just hidden — deleted)
 *
 * ── STORAGE STRATEGIES ───────────────────────────────────────────────────────
 *   ReplaceAll  → TruncateTable (once in IngestEntityAsync) → BulkInsert
 *   MergeUpsert → BulkInsert(replaceOnConflict: true)  → INSERT OR REPLACE
 *   Append      → BulkInsert(replaceOnConflict: false) → INSERT OR IGNORE
 *
 * ── PERFORMANCE ──────────────────────────────────────────────────────────────
 *   BuildExecutionPlan() → compiled once per source, not per row
 *   MappingAction DTO    → holds SourceIndex, mask flag, DataTypeName, Culture
 *   StringBuilder reuse  → zero per-row StringBuilder allocation
 *   Pre-allocated List   → rows.Count capacity from the start
 *   rawTsv = null        → large string released to GC immediately after parse
 *   Error throttling     → max 50 warnings, then silence (no I/O flood)
 *
 * ── EXTEND ───────────────────────────────────────────────────────────────────
 *   New SOURCE_TYPE  → add case to ResolveRawValue()
 *   New context key  → add case to ResolveContextKey()
 *   New MATCH_MODE   → add case to FindHeader()
 *   New culture/region → add to GetSourceCulture()
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */