/* ========================================================================================================
 * FILE: MetadataOrchestrator.Tier1Schema.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Partial of MetadataOrchestrator (god-class decomposition #10): the TIER-1 SQLite persistence + schema
 * layer, split out of the main file so the fetch/graph/registry pipeline and the storage layer stay
 * separately readable. This is the SAME class — every field (_db/_sqlBuilder/_log/_pipeLog), const
 * (SourceName/Tier1SchemaVersion/MetaTtl) and sibling method it uses lives in the main file; a partial
 * split keeps behaviour identical by construction (no dependency threading, no call-site changes).
 *
 * Holds: EnsureOperationalTable, the Tier-1 table setup / fingerprint-based rebuild / integrity check,
 * the alert dedup-index + column ensures, PersistTier1ToSqlite / PersistTable / RestoreCarriedRows,
 * IsMetadataFresh, and the entity<->row mapping (EntityToRow / ReadEntities).
 * ======================================================================================================== */

using mbiXaddin.Core;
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

namespace mbiXaddin.Infrastructure.Services
{
    public partial class MetadataOrchestrator
    {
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
        /// a SHA-256 over the CREATE TABLE bodies of the SchemaGuardMap tables only (comments and
        /// whitespace normalized away by Tier1DdlFingerprint), so a column added, removed, renamed or
        /// retyped in a table the rebuild recreates triggers it automatically, while a comment edit or a
        /// change to a never-dropped table does not. Bump this only to force a rebuild WITHOUT a schema
        /// change (the value is folded into the fingerprint text).
        /// History: v4→v5 SYS_RIBBON_CONTROLS; v5→v6 alerts +COLUMN_KEY/CODE; v6→v7 VIEW_CONFIG bag;
        /// v7→v8 switch to fingerprint-based detection (this bump forces the one migration rebuild).
        /// </summary>
        private const int Tier1SchemaVersion = 8;

        /// <summary>
        /// Creates or rebuilds the entity-backed TIER-1 system tables (SchemaGuardMap) when their
        /// structure changed. Detection is DYNAMIC: the SHA-256 fingerprint of the guarded tables' DDL is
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
        /// <param name="insideCallerTransaction">
        /// True when the caller already owns the shared connection's transaction (PersistTier1ToSqlite).
        /// The rebuild then JOINS that transaction instead of opening its own — LocalDbManager has a single
        /// non-reentrant transaction, so demanding a second one always failed. It also makes a rebuild
        /// failure propagate, because the caller's rollback is the only thing that can undo a partial drop.
        /// </param>
        private void EnsureTier1Tables(bool allowDestructiveRebuild, bool insideCallerTransaction = false)
        {
            if (_tier1TablesReady) return;

            try
            {
                string ddl = SqlBuilderService.BuildTier1Setup();

                // Fingerprint ONLY the tables the rebuild actually drops and recreates. Hashing the whole
                // DDL text meant a comment edit, a re-indent, or a change to a table the rebuild never drops
                // (then the retired pipeline log's two tables, removed from the DDL by #703) triggered a
                // destructive rebuild that could not fix anything. Falling back to the full text when extraction fails is deliberate: an extra
                // rebuild is wasteful, but hashing a subset that quietly lost a table would hide real drift.
                var guardedTables = new List<string>();
                foreach (var entry in SchemaGuardMap.Entries)
                    guardedTables.Add(entry.TableName);

                string fingerprintText;
                List<string> missingTables;
                if (!Tier1DdlFingerprint.TryBuildGuardedSchemaText(
                        ddl, guardedTables, out fingerprintText, out missingTables))
                {
                    _log.LogWarning(
                        "[SCHEMA] Could not isolate the guarded TIER-1 DDL " +
                        $"(not found: {string.Join(", ", missingTables)}). Falling back to the full DDL text — " +
                        "drift detection stays correct but may over-trigger.", SourceName);
                    fingerprintText = ddl;
                }

                string currentHash = HashUtility.Sha256Hex(fingerprintText + "|v" + Tier1SchemaVersion);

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
                    // dropped table; dropping the retired log tables is a no-op once they are gone.
                    _db.ExecuteNonQuery(ddl);
                    DropRetiredLogTables();
                }
                else if (storedHash == null && !anchorTableExists)
                {
                    // Fresh install — nothing to drop.
                    _log.LogInfo("TIER-1 fresh install: creating system tables.", SourceName);
                    _db.ExecuteNonQuery(ddl);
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
                    DropRetiredLogTables();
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
                    RebuildTier1Tables(ddl, currentHash, storedHash, insideCallerTransaction);
                }

                // Belt and suspenders: the fingerprint sees DDL changes; this sees the OTHER drift
                // direction — an entity changed without a DDL change (the HEADER_TEXT crash class).
                RunSchemaIntegrityCheck();

                _tier1TablesReady = true;
            }
            catch (Exception ex)
            {
                _log.LogError("Failed to create TIER-1 tables.", ex, SourceName);

                // When the caller owns the transaction, swallowing here is not an option: execution would
                // continue and COMMIT a half-migrated schema. Let it out so the caller rolls back.
                if (insideCallerTransaction) throw;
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
        /// operational table _SYS_SYNC_STATE is never dropped. TIER-1 data is re-fetched on the next online sync (existing behavior: an
        /// offline boot right after a schema change sees empty metadata until that sync).
        /// </summary>
        private void RebuildTier1Tables(string ddl, string currentHash, string storedHash, bool insideCallerTransaction)
        {
            // LocalDbManager.BeginTransaction is NOT reentrant — it returns false when one is already
            // active. The ONLY caller that enables the destructive rebuild (PersistTier1ToSqlite) opens a
            // transaction first, so unconditionally demanding our own made this path fail every single
            // time: offline runs deferred the rebuild and online runs threw, leaving the fingerprint
            // un-advanced and the migration permanently stuck. Joining the caller's transaction is also
            // what that caller already documents — a crash between rebuild and refill rolls back cleanly.
            bool ownTransaction = !insideCallerTransaction;

            if (ownTransaction && !_db.BeginTransaction())
                throw new InvalidOperationException("TIER-1 rebuild aborted: could not begin transaction.");

            try
            {
                foreach (var entry in SchemaGuardMap.Entries)
                    _db.ExecuteNonQuery($"DROP TABLE IF EXISTS [{entry.TableName}];");

                _db.ExecuteNonQuery(ddl);
                SaveTier1Fingerprint(currentHash, "SCHEMA_REBUILT");

                if (ownTransaction && !_db.Commit())
                    throw new InvalidOperationException("TIER-1 rebuild commit failed (rolled back).");
            }
            catch
            {
                // Only roll back what we opened. Rolling back the caller's transaction here would leave it
                // committing against a dead transaction; its own catch owns that.
                if (ownTransaction) _db.Rollback();   // no-op when Commit already rolled back
                throw;
            }

            DropRetiredLogTables();

            // Record the TIER-1 schema rebuild in the developer log.
            _log.LogDebug(
                $"[SCHEMA GUARD] TIER-1 schema rebuilt: {Trunc8(storedHash)}→{Trunc8(currentHash)} " +
                $"across {SchemaGuardMap.Entries.Count} table(s).", SourceName);
        }

        /// <summary>Stores the TIER-1 schema fingerprint (mirrors TIER-2's SCHEMA_CREATED/SCHEMA_REBUILT states).</summary>
        private void SaveTier1Fingerprint(string hash, string status)
            => _db.StampSchemaFingerprint("_TIER1_SCHEMA", hash, status);

        /// <summary>
        /// Drops the two tables of the retired pipeline log (_SYS_PIPELINE_LOG, _SYS_PERSISTENT_ALERTS). Nothing
        /// has written to them since PipelineLogger was removed on 2026-07-15 (1ff07e37); the add-in keeps one
        /// log, ILoggerService (#703, the owner's answer on #706). DROP TABLE also drops their indexes, and IF
        /// EXISTS makes every later start a no-op. Guarded: it must not block startup.
        /// </summary>
        private void DropRetiredLogTables()
        {
            foreach (string table in RetiredLogTables)
            {
                try { _db.ExecuteNonQuery($"DROP TABLE IF EXISTS [{table}];"); }
                catch (Exception ex)
                {
                    _log.LogWarning($"Could not drop the retired log table {table}: {ex.Message}", SourceName);
                }
            }
        }

        /// <summary>The retired pipeline log's tables, dropped once by <see cref="DropRetiredLogTables"/>.</summary>
        internal static readonly string[] RetiredLogTables = { "_SYS_PIPELINE_LOG", "_SYS_PERSISTENT_ALERTS" };

        /// <summary>First 8 hex chars of a fingerprint for log lines; "NULL" when absent.</summary>
        private static string Trunc8(string hash) =>
            string.IsNullOrEmpty(hash) ? "NULL" : hash.Substring(0, Math.Min(8, hash.Length));

        /// <summary>
        /// Collects an abort reason for a REGISTRY-CRITICAL sheet: transport failure (FailReason)
        /// or a degenerate "200 OK / zero valid rows" fetch while the cached table still has rows
        /// (persisting that would silently destroy a good cache).
        /// </summary>
        private void CollectCriticalFailure<T>(
            List<string> failures, string label, string cacheTable, FetchResult<T> result, int leftOut = 0)
        {
            if (result.FetchFailed)
            {
                failures.Add($"{label}: {result.FailReason}");
                return;
            }

            if (result.Valid.Count == 0 && CachedTableHasRows(cacheTable))
            {
                failures.Add(
                    $"{label}: fetch returned 0 valid rows (raw errors: {result.Errors.Count}, left out for a " +
                    $"critical finding: {leftOut}) while the " +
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
            catch (Exception ex)
            {
                // Unknowable cache state → don't block the pipeline on the degenerate-fetch guard.
                _log.LogWarning(
                    $"{tableName.TrimStart('_')}: could not count the cached rows ({ex.Message}); " +
                    "the empty fetch is accepted without the cache check" + FindingCodes.Suffix(FindingCodes.CfgCacheUnreadable),
                    SourceName);
                return false;
            }
        }

        /// <summary>
        /// Stores the fetched TIER-1 lists in SQLite — ALL-OR-NOTHING inside one transaction, so a
        /// mid-persist crash/failure can never leave a table truncated-but-empty for the next
        /// offline boot (the previous generation stays intact on rollback).
        /// Pass NULL for an optional list (views/ribbon/regions) to keep its cached rows: untouched on a normal run, and carried over by Tier1RowCarryOver when this run rebuilds the schema (#1085).
        /// SOURCE_URI is excluded from _SYS_DATA_SOURCES (security).
        /// Returns true only when the transaction COMMITTED.
        /// </summary>
        private bool PersistTier1ToSqlite(
            List<TableDefinitionEntity> defs,
            List<SchemaRuleEntity> cols,
            List<DataSourceEntity> sources,
            List<DataMapEntity> maps,
            List<ExportViewEntity> views,
            List<RibbonControlEntity> ribbonControls = null,
            List<RegionEntity> regions = null)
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
                // An optional list that is NULL (its fetch failed) is the one a rebuild can empty for
                // good: nothing refills it on this run. Its cached rows are taken before the rebuild,
                // while the read connection still sees the old table, and put back right after it.
                var cachedViews   = views == null          ? Tier1RowCarryOver.Capture(_db, "_SYS_EXPORT_VIEWS")    : null;
                var cachedRibbon  = ribbonControls == null ? Tier1RowCarryOver.Capture(_db, "_SYS_RIBBON_CONTROLS") : null;
                var cachedRegions = regions == null        ? Tier1RowCarryOver.Capture(_db, "_SYS_REGIONS")         : null;

                // Fresh TIER-1 data is in hand, so a destructive rebuild is safe — and being inside
                // the transaction, even a crash between rebuild and refill rolls back cleanly.
                EnsureTier1Tables(allowDestructiveRebuild: true, insideCallerTransaction: true);

                RestoreCarriedRows("_SYS_EXPORT_VIEWS", cachedViews);
                RestoreCarriedRows("_SYS_RIBBON_CONTROLS", cachedRibbon);
                RestoreCarriedRows("_SYS_REGIONS", cachedRegions);

                PersistTable("_SYS_DEFINITIONS", defs.Select(e => EntityToRow(e)).ToList());
                PersistTable("_SYS_SCHEMA_RULES", cols.Select(e => EntityToRow(e)).ToList());
                PersistTable("_SYS_DATA_SOURCES", sources.Select(e => EntityToRow(e, SourceExcludeCols)).ToList());
                PersistTable("_SYS_DATA_MAP", maps.Select(e => EntityToRow(e)).ToList());

                if (views != null)
                    PersistTable("_SYS_EXPORT_VIEWS", views.Select(e => EntityToRow(e)).ToList());
                if (ribbonControls != null)
                    PersistTable("_SYS_RIBBON_CONTROLS", ribbonControls.Select(e => EntityToRow(e)).ToList());
                if (regions != null)
                    PersistTable("_SYS_REGIONS", regions.Select(e => EntityToRow(e)).ToList());

                if (!_db.Commit())
                    throw new InvalidOperationException("SQLite commit failed (already rolled back).");

                _log.LogInfo(
                    $"TIER-1 persisted: Defs={defs.Count} Cols={cols.Count} " +
                    $"Sources={sources.Count} Maps={maps.Count} " +
                    $"Views={(views == null ? "cached" : views.Count.ToString())} " +
                    $"RibbonControls={(ribbonControls == null ? "cached" : ribbonControls.Count.ToString())} " +
                    $"Regions={(regions == null ? "cached" : regions.Count.ToString())}",
                    SourceName);
                return true;
            }
            catch (Exception ex)
            {
                _db.Rollback();
                // The rollback may have undone a rebuild: re-check the schema on the next persist (#1085).
                _tier1TablesReady = false;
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
        /// Puts an optional table's cached rows back after a schema rebuild (#1100), in the same
        /// transaction as the rebuild. Tier1RowCarryOver writes nothing when there is nothing to carry
        /// or the table was not emptied, and throws when the table could not be refilled: the throw is
        /// left out, so the catch of PersistTier1ToSqlite rolls the whole persist back.
        /// </summary>
        private void RestoreCarriedRows(string tableName, List<Dictionary<string, object>> rows)
        {
            int n = Tier1RowCarryOver.Restore(_db, tableName, rows);
            if (n > 0)
                _log.LogInfo($"{tableName.TrimStart('_')}: the schema rebuild kept {n} cached row(s); this run's fetch failed.", SourceName);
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
        ///   - Critical errors → entity REJECTED (not added to results); non-critical → ACCEPTED.
        ///   - Each finding logged at Warning, once per session (CacheReadBackReview).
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
                int rowNumber = 0;
                string tab = tableName.TrimStart('_');

                foreach (DataRow row in dt.Rows)
                {
                    rowNumber++;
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
                            _log.LogWarning(
                                $"{tab}: cached row {rowNumber} read back as nothing; it is skipped" +
                                FindingCodes.Suffix(FindingCodes.CfgCacheRowUnreadable),
                                SourceName);
                            continue;
                        }

                        // ── Post-deserialization validation ──
                        // Fields deliberately not persisted (e.g. SOURCE_URI) are skipped, or every offline
                        // read would reject the row. CacheReadBackReview logs each finding once per session.
                        if (entity is IValidatableEntity validatable)
                        {
                            if (!_readBackReview.Review(validatable, tab, skipValidationFields, _log, SourceName,
                                    out bool hadFindings))
                            {
                                rejected++;
                                continue;
                            }
                            if (hadFindings) warned++;
                        }

                        results.Add(entity);
                        accepted++;
                    }
                    catch (Exception ex)
                    {
                        rejected++;
                        _log.LogWarning(
                            $"{tab}: cached row {rowNumber} could not be read ({ex.Message}); it is skipped" +
                            FindingCodes.Suffix(FindingCodes.CfgCacheRowUnreadable),
                            SourceName);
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
    }
}
