/* ========================================================================================================
 * FILE: PipelineLogger.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Pipeline
 * --------------------------------------------------------------------------------------------------------
 * The forensic recorder of the entire data pipeline.
 * Records every event from download to database: validation, mapping, transforms, ingestion,
 * preset resolution, warnings, errors, defaults used, type conversions, schema drift — everything.
 *
 * DESIGN PRINCIPLES:
 *   1. NEVER THROWS — all methods are try-catch wrapped. Pipeline must never fail because of logging.
 *   2. BATCH WRITES — events are queued in memory and flushed in bulk for performance.
 *   3. SESSION-BASED — each sync run gets a unique SESSION_ID that links all its events.
 *   4. THREAD-SAFE — concurrent writes from multiple services are safe.
 *   5. AUTO-PURGE — old records are deleted automatically (configurable retention).
 *   6. QUERY-READY — built-in methods to read logs for ETL Inspector and DiagnosticsPanel.
 *
 * WHO WRITES:
 *   SyncManager           → SYNC_START, SYNC_END, SYNC_SKIP
 *   MetadataOrchestrator  → VALIDATE, WARNING, INFO
 *   DataIngestionService  → MAP_RESOLVE, MAP_FAIL, INGEST, ROW_DROP, DEFAULT_USED, SCHEMA_DRIFT
 *   DataSanitizer         → TRANSFORM, TRANSFORM_FAIL
 *   SmartConverter        → TYPE_CONVERT
 *   PresetResolver        → PRESET_OK, PRESET_FAIL, PRESET_MISSING
 *   ValidationOrchestrator→ VALIDATE
 *
 * WHO READS:
 *   EtlInspectorView      → last sync report per entity/source
 *   DiagnosticsPanel      → warnings and errors summary
 *   Future: PipelineReportPanel → full interactive report
 *
 * TABLE: _SYS_PIPELINE_LOG (created by SqlBuilderService.BuildTier1Setup)
 *
 * REGISTRATION:
 *   services.AddSingleton<PipelineLogger>();  // in AddinServices.cs
 * ======================================================================================================== */

using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Pipeline
{
    // ════════════════════════════════════════════════════════════
    // EVENT TYPES — every possible pipeline event
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// All possible pipeline event types.
    /// Stored as TEXT in _SYS_PIPELINE_LOG.EVENT_TYPE.
    /// New types can be added here without any DB schema change.
    /// </summary>
    public static class PipelineEvent
    {
        // ── Sync lifecycle ──
        public const string SyncStart = "SYNC_START";        // Source sync begins
        public const string SyncEnd = "SYNC_END";          // Source sync completed (success or failure)
        public const string SyncSkip = "SYNC_SKIP";         // Source skipped (unchanged, blocked, inactive)

        // ── Validation ──
        public const string Validate = "VALIDATE";          // ValidationOrchestrator result
        public const string ValidateWarn = "VALIDATE_WARN";     // Validation warning (non-blocking)
        public const string ValidateFail = "VALIDATE_FAIL";     // Validation failure (blocking)

        // ── Schema ──
        public const string SchemaDrift = "SCHEMA_DRIFT";      // Table structure changed — rebuilding
        public const string SchemaCreate = "SCHEMA_CREATE";     // New table created
        public const string SchemaDrop = "SCHEMA_DROP";       // Old table dropped before rebuild

        // ── Column mapping ──
        public const string MapResolve = "MAP_RESOLVE";       // Column successfully mapped to source header
        public const string MapFail = "MAP_FAIL";          // Column could not be mapped — stays NULL
        public const string MapConstant = "MAP_CONSTANT";      // Column mapped to constant value
        public const string MapContext = "MAP_CONTEXT";       // Column mapped to runtime context value
        public const string MapFormula = "MAP_FORMULA";       // Column mapped to formula expression

        // ── Data transforms ──
        public const string Transform = "TRANSFORM";         // Transform chain applied successfully
        public const string TransformFail = "TRANSFORM_FAIL";    // Transform chain failed — value dropped or defaulted
        public const string TransformStep = "TRANSFORM_STEP";    // Individual transform step detail

        // ── Data ingestion ──
        public const string Ingest = "INGEST";            // Rows inserted/upserted successfully
        public const string RowDrop = "ROW_DROP";          // Row dropped during ingestion (validation failure)
        public const string RowSkip = "ROW_SKIP";         // Row skipped (duplicate in Append mode)

        // ── Default values ──
        public const string DefaultUsed = "DEFAULT_USED";      // Default value substituted for NULL
        public const string NullStored = "NULL_STORED";       // NULL stored because no default configured

        // ── Type conversion ──
        public const string TypeConvert = "TYPE_CONVERT";      // Value type converted successfully
        public const string TypeConvertFail = "TYPE_CONVERT_FAIL"; // Type conversion failed — NULL stored

        // ── Preset resolution ──
        public const string PresetOk = "PRESET_OK";         // Preset resolved successfully
        public const string PresetFail = "PRESET_FAIL";       // Preset JSON parse error
        public const string PresetMissing = "PRESET_MISSING";    // Preset key not found in registry

        // ── General ──
        public const string Warning = "WARNING";           // General warning
        public const string Error = "ERROR";             // General error
        public const string Info = "INFO";              // General information

        // ── Cross-reference ──
        public const string OrphanColumn = "ORPHAN_COLUMN";     // Column in SCHEMA_RULES but no entity in DEFINITIONS
        public const string OrphanSource = "ORPHAN_SOURCE";     // Source in DATA_SOURCES but no entity in DEFINITIONS
        public const string NoMapping = "NO_MAPPING";        // Source profile has no mappings in DATA_MAP
        public const string DuplicateKey = "DUPLICATE_KEY";     // Duplicate ENTITY_KEY or SOURCE_KEY detected

        // ── License / Access ──
        public const string AccessBlocked = "ACCESS_BLOCKED";    // Source blocked by license tier
        public const string AccessTeaser = "ACCESS_TEASER";     // Teaser mode — partial data shown
        public const string RegionBlocked = "REGION_BLOCKED";    // Source blocked by region filter

        // ── Persistent Alert Types ──────────────────────────────────────
        // These constants are now aliases that delegate to AlertCatalog —
        // the single source of truth for alert metadata (badge style,
        // category, severity, description). Existing call sites continue
        // to work unchanged because the underlying string values are
        // preserved (PK_MISSING, MANDATORY_UNMAPPED, etc.).
        //
        // For NEW code, prefer calling _pipeLog.RaiseAlert(entity,
        // AlertCatalog.X, message) instead of LogPersistentAlert with
        // these raw strings — the helper handles severity mapping for you.
        // ───────────────────────────────────────────────────────────────
        public static readonly string AlertPkMissing = AlertCatalog.PkMissing.Type;
        public static readonly string AlertMandatoryUnmapped = AlertCatalog.MandatoryUnmapped.Type;
        public static readonly string AlertOrphanMapping = AlertCatalog.OrphanMapping.Type;
        public static readonly string AlertKeySpaces = AlertCatalog.KeySpaces.Type;
        public static readonly string AlertSchemaChange = AlertCatalog.SchemaChanged.Type;
    }

    /// <summary>
    /// Severity levels for pipeline events.
    /// </summary>
    public static class PipelineSeverity
    {
        public const string Info = "INFO";
        public const string Warn = "WARN";
        public const string Error = "ERROR";
        public const string Critical = "CRITICAL";
    }

    // ════════════════════════════════════════════════════════════
    // PIPELINE LOG ENTRY — single event record
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// A single pipeline event ready for insertion into _SYS_PIPELINE_LOG.
    /// Immutable after creation.
    /// </summary>
    public sealed class PipelineLogEntry
    {
        public string SessionId { get; set; }
        public string EntityKey { get; set; }
        public string SourceKey { get; set; }
        public string EventType { get; set; }
        public string Severity { get; set; } = PipelineSeverity.Info;
        public string Message { get; set; }
        public string ColumnKey { get; set; }
        public string RawValue { get; set; }
        public string ResolvedValue { get; set; }
        public string DetailsJson { get; set; }
        public int? RowCount { get; set; }
        public int? DurationMs { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    // ════════════════════════════════════════════════════════════
    // PIPELINE RUN INFO — one row per run, for the run-history strip
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Read-model for one pipeline run (one SESSION_ID), produced by
    /// <see cref="PipelineLogger.GetSessionHistory"/> for the run-history strip and run selection /
    /// comparison in the observability rebuild. Counts are per-run severity tallies.
    /// </summary>
    public sealed class PipelineRunInfo
    {
        public string SessionId { get; set; }
        public DateTime? StartedAtUtc { get; set; }
        public int? DurationMs { get; set; }
        public int? RowCount { get; set; }
        public int InfoCount { get; set; }
        public int WarnCount { get; set; }
        public int ErrorCount { get; set; }
        public int TotalCount { get; set; }

        /// <summary>True if the run logged a SyncEnd (completed); false if it crashed mid-run.</summary>
        public bool Ended { get; set; }

        /// <summary>True if any error/critical-severity event was recorded in the run.</summary>
        public bool HasErrors => ErrorCount > 0;
    }

    // ════════════════════════════════════════════════════════════
    // PIPELINE SESSION — groups events for one sync run
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Represents one sync execution session.
    /// Created by BeginSession(), ended by EndSession().
    /// All Log*() calls between them share the same SESSION_ID.
    /// </summary>
    public sealed class PipelineSession : IDisposable
    {
        private readonly PipelineLogger _logger;
        private readonly Stopwatch _watch;

        public string SessionId { get; }
        public string EntityKey { get; }
        public string SourceKey { get; set; }
        public bool IsEnded { get; private set; }

        internal PipelineSession(PipelineLogger logger, string entityKey, string sourceKey = null)
        {
            _logger = logger;
            _watch = Stopwatch.StartNew();
            SessionId = Guid.NewGuid().ToString("N").Substring(0, 16);
            EntityKey = entityKey;
            SourceKey = sourceKey;
        }

        // ── Convenience logging methods — automatically fill Session/Entity/Source ──

        public void LogSyncStart(string message = null)
            => Log(PipelineEvent.SyncStart, PipelineSeverity.Info,
                message ?? $"Sync started for '{SourceKey ?? EntityKey}'.");

        public void LogSyncEnd(bool success, int? rowCount = null, string message = null)
        {
            _watch.Stop();
            Log(success ? PipelineEvent.SyncEnd : PipelineEvent.Error,
                success ? PipelineSeverity.Info : PipelineSeverity.Error,
                message ?? (success
                    ? $"Sync completed successfully for '{SourceKey ?? EntityKey}'."
                    : $"Sync FAILED for '{SourceKey ?? EntityKey}'."),
                rowCount: rowCount, durationMs: (int)_watch.ElapsedMilliseconds);
            IsEnded = true;
        }

        public void LogSyncSkip(string reason)
            => Log(PipelineEvent.SyncSkip, PipelineSeverity.Info,
                $"Sync skipped for '{SourceKey ?? EntityKey}': {reason}");

        public void LogValidate(bool passed, int errorCount = 0, int warnCount = 0, string message = null)
            => Log(passed ? PipelineEvent.Validate : PipelineEvent.ValidateFail,
                passed ? PipelineSeverity.Info : (errorCount > 0 ? PipelineSeverity.Error : PipelineSeverity.Warn),
                message ?? $"Validation {(passed ? "PASSED" : "FAILED")}: {errorCount} error(s), {warnCount} warning(s).");

        public void LogSchemaDrift(string oldHash, string newHash, int columnCount)
            => Log(PipelineEvent.SchemaDrift, PipelineSeverity.Warn,
                $"Schema drift detected. OldHash={oldHash ?? "[NULL]"} → NewHash={newHash}. " +
                $"Rebuilding table with {columnCount} columns.",
                detailsJson: $"{{\"oldHash\":\"{oldHash}\",\"newHash\":\"{newHash}\",\"columns\":{columnCount}}}");

        public void LogSchemaCreate(int columnCount)
            => Log(PipelineEvent.SchemaCreate, PipelineSeverity.Info,
                $"Table '{EntityKey}' created with {columnCount} columns.");

        public void LogMapResolve(string column, string sourceExpression, string matchMode, string sourceType)
            => Log(PipelineEvent.MapResolve, PipelineSeverity.Info,
                $"Column '{column}' mapped from '{sourceExpression}' [{sourceType}/{matchMode}].",
                columnKey: column, resolvedValue: sourceExpression,
                detailsJson: $"{{\"matchMode\":\"{matchMode}\",\"sourceType\":\"{sourceType}\"}}");

        public void LogMapFail(string column, string sourceExpression, string reason)
            => Log(PipelineEvent.MapFail, PipelineSeverity.Warn,
                $"Column '{column}' could NOT be mapped. Expression='{sourceExpression}'. Reason: {reason}. Column will be NULL.",
                columnKey: column, rawValue: sourceExpression);

        public void LogMapConstant(string column, string value)
            => Log(PipelineEvent.MapConstant, PipelineSeverity.Info,
                $"Column '{column}' set to constant value '{value}'.",
                columnKey: column, resolvedValue: value);

        public void LogTransform(string column, string chain, string rawValue, string result, int rowIndex = -1)
            => Log(PipelineEvent.Transform, PipelineSeverity.Info,
                $"Transform '{chain}' applied to column '{column}': '{Truncate(rawValue)}' → '{Truncate(result)}'.",
                columnKey: column, rawValue: Truncate(rawValue, 200), resolvedValue: Truncate(result, 200),
                detailsJson: rowIndex >= 0 ? $"{{\"row\":{rowIndex},\"chain\":\"{chain}\"}}" : null);

        public void LogTransformFail(string column, string chain, string rawValue, string error, int rowIndex = -1)
            => Log(PipelineEvent.TransformFail, PipelineSeverity.Warn,
                $"Transform '{chain}' FAILED on column '{column}': '{Truncate(rawValue)}'. Error: {error}.",
                columnKey: column, rawValue: Truncate(rawValue, 200),
                detailsJson: rowIndex >= 0 ? $"{{\"row\":{rowIndex},\"chain\":\"{chain}\",\"error\":\"{Escape(error)}\"}}" : null);

        public void LogIngest(int inserted, int dropped, int totalSource, long durationMs)
            => Log(PipelineEvent.Ingest, PipelineSeverity.Info,
                $"Ingested {inserted}/{totalSource} rows ({dropped} dropped) in {durationMs}ms.",
                rowCount: inserted, durationMs: (int)durationMs,
                detailsJson: $"{{\"inserted\":{inserted},\"dropped\":{dropped},\"total\":{totalSource}}}");

        public void LogRowDrop(int rowIndex, string reason, string pkValue = null)
            => Log(PipelineEvent.RowDrop, PipelineSeverity.Warn,
                $"Row {rowIndex} dropped: {reason}." + (pkValue != null ? $" PK='{pkValue}'." : ""),
                rawValue: pkValue,
                detailsJson: $"{{\"row\":{rowIndex},\"reason\":\"{Escape(reason)}\"}}");

        public void LogDefaultUsed(string column, string defaultValue, int affectedRows, int rowIndex = -1)
            => Log(PipelineEvent.DefaultUsed, PipelineSeverity.Info,
                $"Column '{column}': default value '{defaultValue}' used for {affectedRows} row(s) where source was NULL.",
                columnKey: column, resolvedValue: defaultValue, rowCount: affectedRows,
                detailsJson: rowIndex >= 0 ? $"{{\"row\":{rowIndex}}}" : null);

        public void LogNullStored(string column, int affectedRows)
            => Log(PipelineEvent.NullStored, PipelineSeverity.Info,
                $"Column '{column}': NULL stored for {affectedRows} row(s) — no default configured.",
                columnKey: column, rowCount: affectedRows);

        public void LogTypeConvert(string column, string rawValue, string convertedValue, string dataType, int rowIndex = -1)
            => Log(PipelineEvent.TypeConvert, PipelineSeverity.Info,
                $"Column '{column}': converted '{Truncate(rawValue)}' → {dataType} '{Truncate(convertedValue)}'.",
                columnKey: column, rawValue: Truncate(rawValue, 100), resolvedValue: Truncate(convertedValue, 100));

        public void LogTypeConvertFail(string column, string rawValue, string targetType, string error, int rowIndex = -1)
            => Log(PipelineEvent.TypeConvertFail, PipelineSeverity.Warn,
                $"Column '{column}': cannot convert '{Truncate(rawValue)}' to {targetType}. NULL stored. Error: {error}.",
                columnKey: column, rawValue: Truncate(rawValue, 100),
                detailsJson: $"{{\"row\":{rowIndex},\"targetType\":\"{targetType}\",\"error\":\"{Escape(error)}\"}}");

        public void LogPresetOk(string presetKey, string targetBag, int propertyCount)
            => Log(PipelineEvent.PresetOk, PipelineSeverity.Info,
                $"Preset '{presetKey}' resolved successfully → {targetBag} ({propertyCount} properties).",
                detailsJson: $"{{\"preset\":\"{presetKey}\",\"bag\":\"{targetBag}\",\"props\":{propertyCount}}}");

        public void LogPresetMissing(string presetKey, string referencedFrom)
            => Log(PipelineEvent.PresetMissing, PipelineSeverity.Warn,
                $"Preset '{presetKey}' not found in SYS_CONFIG_PRESETS. Referenced from {referencedFrom}. Default values will be used.",
                detailsJson: $"{{\"preset\":\"{presetKey}\",\"from\":\"{referencedFrom}\"}}");

        public void LogPresetFail(string presetKey, string error)
            => Log(PipelineEvent.PresetFail, PipelineSeverity.Error,
                $"Preset '{presetKey}' failed to resolve: {error}.",
                detailsJson: $"{{\"preset\":\"{presetKey}\",\"error\":\"{Escape(error)}\"}}");

        public void LogOrphanColumn(string entityKey, int columnCount)
            => Log(PipelineEvent.OrphanColumn, PipelineSeverity.Warn,
                $"SYS_SCHEMA_RULES has {columnCount} column(s) for ENTITY_KEY='{entityKey}' " +
                $"but no matching active entity in SYS_DEFINITIONS. Columns are ignored.");

        public void LogOrphanSource(string entityKey)
            => Log(PipelineEvent.OrphanSource, PipelineSeverity.Warn,
                $"SYS_DATA_SOURCES has source(s) targeting ENTITY_KEY='{entityKey}' " +
                $"but no matching active entity in SYS_DEFINITIONS. Sources will never sync.");

        public void LogNoMapping(string sourceKey, string profileKey)
            => Log(PipelineEvent.NoMapping, PipelineSeverity.Warn,
                $"Source '{sourceKey}' uses PROFILE_KEY='{profileKey}' " +
                $"but SYS_DATA_MAP has no mappings for this profile. Table will be empty after sync.");

        public void LogDuplicateKey(string key, string table, string displayName)
            => Log(PipelineEvent.DuplicateKey, PipelineSeverity.Warn,
                $"Duplicate key '{key}' in {table}. Row with DISPLAY_NAME='{displayName}' is ignored — first occurrence is used.");

        public void LogAccessBlocked(string sourceKey, string reason)
            => Log(PipelineEvent.AccessBlocked, PipelineSeverity.Info,
                $"Source '{sourceKey}' blocked: {reason}.");

        public void LogRegionBlocked(string sourceKey, string reason)
            => Log(PipelineEvent.RegionBlocked, PipelineSeverity.Info,
                $"Source '{sourceKey}' blocked by region filter: {reason}.");

        public void LogWarning(string message, string columnKey = null)
            => Log(PipelineEvent.Warning, PipelineSeverity.Warn, message, columnKey: columnKey);

        public void LogError(string message, string details = null)
            => Log(PipelineEvent.Error, PipelineSeverity.Error, message, detailsJson: details);

        public void LogInfo(string message)
            => Log(PipelineEvent.Info, PipelineSeverity.Info, message);

        // ── Core log method ──
        private void Log(string eventType, string severity, string message,
            string columnKey = null, string rawValue = null, string resolvedValue = null,
            string detailsJson = null, int? rowCount = null, int? durationMs = null)
        {
            _logger.Enqueue(new PipelineLogEntry
            {
                SessionId = SessionId,
                EntityKey = EntityKey,
                SourceKey = SourceKey,
                EventType = eventType,
                Severity = severity,
                Message = message,
                ColumnKey = columnKey,
                RawValue = rawValue,
                ResolvedValue = resolvedValue,
                DetailsJson = detailsJson,
                RowCount = rowCount,
                DurationMs = durationMs
            });
        }

        private static string Truncate(string value, int max = 50)
            => value == null ? null : value.Length <= max ? value : value.Substring(0, max) + "...";

        private static string Escape(string value)
            => value?.Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", "");

        public void Dispose()
        {
            if (!IsEnded) LogSyncEnd(false, message: "Session disposed without explicit end — possible crash.");
            _logger.FlushSession(SessionId);
        }
    }

    // ════════════════════════════════════════════════════════════
    // PIPELINE LOGGER — the main service
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Central pipeline event recorder.
    /// Registered as singleton in AddinServices.
    /// Thread-safe. Never throws. Batch-writes for performance.
    /// </summary>
    public sealed class PipelineLogger : IDisposable
    {
        private const string TableName = "_SYS_PIPELINE_LOG";
        private const int FlushThreshold = 50;          // Flush after N events
        private const int RetentionDays = 30;            // Auto-purge after N days
        private const int MaxMessageLength = 2000;       // Truncate long messages
        private const string SourceName = "PipelineLog";

        // ── Retry tuning for SQLite Busy/Locked under contention ──
        // Antivirus scans, OS backup, and concurrent writers can briefly
        // hold the DB lock. Retrying with exponential backoff prevents
        // events from being silently dropped during these windows.
        private const int SqliteMaxRetries = 3;
        private const int SqliteRetryBaseDelayMs = 50;
        // Default page size for GetPersistentAlerts — keeps memory bounded
        // even if the DB accumulates thousands of unresolved alerts.
        private const int DefaultAlertsPageSize = 500;

        private readonly LocalDbManager _db;
        private readonly ILoggerService _log;
        private readonly ConcurrentQueue<PipelineLogEntry> _queue = new ConcurrentQueue<PipelineLogEntry>();
        private readonly object _flushLock = new object();
        private int _isFlushing = 0;
        private bool _disposed = false;
        private bool _purged = false;

        // ────────────────────────────────────────────────────────
        // CONSTRUCTOR
        // ────────────────────────────────────────────────────────

        public PipelineLogger(LocalDbManager db, ILoggerService log)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _log = log;
            // NOTE: Do NOT call PurgeOldRecords() here.
            // _SYS_PIPELINE_LOG table may not exist yet — it's created by
            // SqlBuilderService.BuildTier1Setup() which runs later in the pipeline.
            // Purge is triggered after first successful flush instead.
        }

        // ────────────────────────────────────────────────────────
        // SESSION MANAGEMENT
        // ────────────────────────────────────────────────────────

        /// <summary>
        /// Begins a new pipeline session for tracking events.
        /// Use with `using` for automatic flush on dispose.
        /// 
        /// Example:
        ///   using (var session = pipelineLogger.BeginSession("T_MATERIALS", "T_MATERIALS_DEFAULT"))
        ///   {
        ///       session.LogSyncStart();
        ///       session.LogMapResolve("UNIT_PRICE", "Unit Price", "Contains", "Header");
        ///       session.LogIngest(7, 0, 7, 1400);
        ///       session.LogSyncEnd(true, 7);
        ///   }
        /// </summary>
        public PipelineSession BeginSession(string entityKey, string sourceKey = null)
        {
            return new PipelineSession(this, entityKey, sourceKey);
        }

        // ────────────────────────────────────────────────────────
        // WRITE — enqueue + auto-flush
        // ────────────────────────────────────────────────────────

        /// <summary>
        /// Adds an event to the write queue. Thread-safe.
        /// Auto-flushes when queue reaches FlushThreshold.
        /// </summary>
        internal void Enqueue(PipelineLogEntry entry)
        {
            if (_disposed || entry == null) return;

            try
            {
                // Truncate long messages to prevent DB bloat
                if (entry.Message != null && entry.Message.Length > MaxMessageLength)
                    entry.Message = entry.Message.Substring(0, MaxMessageLength) + "...[truncated]";

                _queue.Enqueue(entry);

                // Auto-flush when threshold reached
                if (_queue.Count >= FlushThreshold)
                    Flush();
            }
            catch (Exception ex)
            {
                // Pipeline logging must NEVER crash the application
                _log?.LogWarning($"PipelineLogger.Enqueue failed: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Flushes all queued events to the database immediately.
        /// Called automatically at threshold, on session dispose, and on shutdown.
        /// </summary>
        public void Flush()
        {
            if (_disposed || _queue.IsEmpty) return;

            // Prevent concurrent flushes
            if (Interlocked.Exchange(ref _isFlushing, 1) == 1) return;

            try
            {
                var batch = new List<Dictionary<string, object>>();

                while (_queue.TryDequeue(out var entry))
                {
                    batch.Add(EntryToRow(entry));

                    // Flush in chunks to avoid memory pressure
                    if (batch.Count >= 200)
                    {
                        WriteBatch(batch);
                        batch.Clear();
                    }
                }

                if (batch.Count > 0)
                    WriteBatch(batch);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"PipelineLogger.Flush failed: {ex.Message}", SourceName);
            }
            finally
            {
                Interlocked.Exchange(ref _isFlushing, 0);
            }
        }

        /// <summary>
        /// Flushes only events belonging to a specific session.
        /// Called by PipelineSession.Dispose().
        /// </summary>
        internal void FlushSession(string sessionId)
        {
            // Flush everything — simpler and ensures no events are lost
            Flush();

            if (!_purged)
            {
                _purged = true;
                PurgeOldRecords();
            }
        }

        /// <summary>
        /// Writes a batch of pipeline events to the DB. Retries on SQLite
        /// Busy/Locked errors which can occur during antivirus scans, OS
        /// backups, or brief contention with another writer.
        /// </summary>
        /// <remarks>
        /// Detection of Busy/Locked is done by message inspection because
        /// LocalDbManager wraps SQLiteException in generic Exception (its
        /// public API does not expose typed exceptions). The fallback for
        /// any non-recoverable error is to log a warning and drop the batch
        /// — pipeline correctness must never depend on logging succeeding.
        /// </remarks>
        private void WriteBatch(List<Dictionary<string, object>> batch)
        {
            if (batch == null || batch.Count == 0) return;

            for (int attempt = 1; attempt <= SqliteMaxRetries; attempt++)
            {
                try
                {
                    _db.BulkInsert(TableName, batch);
                    return;
                }
                catch (Exception ex) when (
                    attempt < SqliteMaxRetries &&
                    IsTransientSqliteError(ex))
                {
                    // Exponential-ish backoff: 50ms, 100ms, 150ms.
                    // Keeps the total wait under 300ms even if all retries
                    // fail — short enough to not stall the UI thread if
                    // the flush happens to run there.
                    // Log at Debug level so we can correlate retries with
                    // antivirus / backup timestamps when investigating.
                    _log?.LogDebug(
                        $"PipelineLogger.WriteBatch attempt {attempt}/{SqliteMaxRetries} " +
                        $"hit transient SQLite error, retrying: {ex.Message}",
                        SourceName);
                    Thread.Sleep(SqliteRetryBaseDelayMs * attempt);
                }
                catch (Exception ex)
                {
                    // Final attempt failed OR non-transient error — give up
                    // cleanly. The events are dropped from this batch but
                    // the queue has already advanced past them, so there
                    // is no double-flush risk.
                    _log?.LogWarning(
                        $"PipelineLogger.WriteBatch failed after {attempt} attempt(s) " +
                        $"({batch.Count} events): {ex.Message}",
                        SourceName);
                    return;
                }
            }
        }

        /// <summary>
        /// Returns true when the exception text indicates a transient SQLite
        /// lock condition that is worth retrying. Matched on substring rather
        /// than exception type because LocalDbManager wraps the inner SQLite
        /// exception, hiding its concrete type from this layer.
        /// </summary>
        private static bool IsTransientSqliteError(Exception ex)
        {
            if (ex == null) return false;

            // Check the whole inner-exception chain — LocalDbManager may wrap.
            for (var current = ex; current != null; current = current.InnerException)
            {
                string msg = current.Message ?? string.Empty;
                if (msg.IndexOf("database is locked", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (msg.IndexOf("database is busy", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (msg.IndexOf("SQLITE_BUSY", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (msg.IndexOf("SQLITE_LOCKED", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }



        private static Dictionary<string, object> EntryToRow(PipelineLogEntry e)
        {
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
            {
                ["SESSION_ID"] = e.SessionId ?? (object)DBNull.Value,
                ["ENTITY_KEY"] = e.EntityKey ?? (object)DBNull.Value,
                ["SOURCE_KEY"] = (object)e.SourceKey ?? DBNull.Value,
                ["EVENT_TYPE"] = e.EventType ?? (object)DBNull.Value,
                ["SEVERITY"] = e.Severity ?? PipelineSeverity.Info,
                ["MESSAGE"] = e.Message ?? (object)DBNull.Value,
                ["COLUMN_KEY"] = (object)e.ColumnKey ?? DBNull.Value,
                ["RAW_VALUE"] = (object)e.RawValue ?? DBNull.Value,
                ["RESOLVED_VALUE"] = (object)e.ResolvedValue ?? DBNull.Value,
                ["DETAILS_JSON"] = (object)e.DetailsJson ?? DBNull.Value,
                ["ROW_COUNT"] = (object)e.RowCount ?? DBNull.Value,
                ["DURATION_MS"] = (object)e.DurationMs ?? DBNull.Value,
                ["CREATED_AT"] = e.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss.fff")
            };
        }

        // ────────────────────────────────────────────────────────
        // READ — query methods for UI panels
        // ────────────────────────────────────────────────────────

        /// <summary>
        /// Resolves the latest SESSION_ID for an entity or source (the newest SyncStart row), or null.
        /// Shared by the "last session" readers; private so run-selection can reuse the same resolution.
        /// </summary>
        private string ResolveLatestSessionId(PipelineQuerySql.Scope scope, string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            return _db.ExecuteScalar(PipelineQuerySql.LatestSessionIdSql(scope),
                new Dictionary<string, object> { ["@key"] = key })?.ToString();
        }

        /// <summary>
        /// Gets all events of a SPECIFIC session by id (any run — not only the latest). Backs run
        /// selection and run-vs-run comparison in the observability rebuild. Returns null on failure.
        /// </summary>
        public DataTable GetSessionEvents(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId)) return null;
            try
            {
                return _db.ExecuteDataTable(PipelineQuerySql.SessionEventsSql(),
                    new Dictionary<string, object> { ["@session"] = sessionId });
            }
            catch (Exception ex)
            {
                _log?.LogDebug($"GetSessionEvents failed: {ex.Message}", SourceName);
                return null;
            }
        }

        /// <summary>
        /// Gets all events for the latest sync session of a specific entity.
        /// Used by: EtlInspectorView → "Last Sync Report" section.
        /// </summary>
        public DataTable GetLastSessionEvents(string entityKey)
        {
            try
            {
                var sessionId = ResolveLatestSessionId(PipelineQuerySql.Scope.Entity, entityKey);
                return string.IsNullOrEmpty(sessionId) ? null : GetSessionEvents(sessionId);
            }
            catch (Exception ex)
            {
                // [CLEANUP] Read query failed — return null so UI falls back to "no data".
                _log?.LogDebug($"GetLastSessionEvents failed: {ex.Message}", SourceName);
                return null;
            }
        }

        /// <summary>
        /// Gets all events for a specific source in its latest session.
        /// Used by: the Console entity view (per-source detail for multi-source entities).
        /// </summary>
        public DataTable GetLastSourceEvents(string sourceKey)
        {
            try
            {
                var sessionId = ResolveLatestSessionId(PipelineQuerySql.Scope.Source, sourceKey);
                return string.IsNullOrEmpty(sessionId) ? null : GetSessionEvents(sessionId);
            }
            catch (Exception ex)
            {
                // [CLEANUP] Read query failed — return null so UI falls back to "no data".
                _log?.LogDebug($"GetLastSourceEvents failed: {ex.Message}", SourceName);
                return null;
            }
        }

        /// <summary>
        /// Gets the most-recent raw pipeline-log rows (newest first), optionally filtered by entity —
        /// backs the ETL Inspector "Raw Log" tab (P8.3). Cross-session; a defensive LIMIT keeps it bounded.
        /// </summary>
        public DataTable GetRecentLog(string entityKey = null, int limit = 500)
        {
            try
            {
                bool byEntity = !string.IsNullOrEmpty(entityKey);
                var p = new Dictionary<string, object>();
                if (byEntity) p["@entity"] = entityKey;

                return _db.ExecuteDataTable($@"
                    SELECT CREATED_AT, ENTITY_KEY, SOURCE_KEY, EVENT_TYPE, SEVERITY, COLUMN_KEY, MESSAGE
                    FROM [{TableName}]
                    {(byEntity ? "WHERE ENTITY_KEY = @entity" : "")}
                    ORDER BY LOG_ID DESC
                    LIMIT {(limit > 0 ? limit : 500)};", p);
            }
            catch (Exception ex)
            {
                _log?.LogDebug($"GetRecentLog failed: {ex.Message}", SourceName);
                return null;
            }
        }

        /// <summary>Fresh zero-seeded severity-count dictionary (INFO/WARN/ERROR/CRITICAL).</summary>
        private static Dictionary<string, int> NewSeverityCounts() =>
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                [PipelineSeverity.Info] = 0,
                [PipelineSeverity.Warn] = 0,
                [PipelineSeverity.Error] = 0,
                [PipelineSeverity.Critical] = 0
            };

        /// <summary>
        /// Severity → count for a SPECIFIC session by id (zero-seeded; null/empty id → all zeros).
        /// Backs run selection / comparison in the observability rebuild. Never throws.
        /// </summary>
        public Dictionary<string, int> GetSessionSummary(string sessionId)
        {
            var result = NewSeverityCounts();
            if (string.IsNullOrEmpty(sessionId)) return result;
            try
            {
                var dt = _db.ExecuteDataTable(PipelineQuerySql.SessionSummarySql(),
                    new Dictionary<string, object> { ["@session"] = sessionId });
                if (dt != null)
                    foreach (DataRow row in dt.Rows)
                        result[row["SEVERITY"].ToString()] = Convert.ToInt32(row["CNT"]);
            }
            catch (Exception ex)
            {
                _log?.LogDebug($"GetSessionSummary failed: {ex.Message}", SourceName);
            }
            return result;
        }

        /// <summary>
        /// Gets summary counts by severity for a specific entity's latest session.
        /// Used by: DiagnosticsPanel → quick health check.
        /// Returns: { "INFO": 12, "WARN": 3, "ERROR": 0 }
        /// </summary>
        public Dictionary<string, int> GetLastSessionSummary(string entityKey)
        {
            try
            {
                var sessionId = ResolveLatestSessionId(PipelineQuerySql.Scope.Entity, entityKey);
                return GetSessionSummary(sessionId);
            }
            catch (Exception ex)
            {
                // [CLEANUP] Aggregate query failed — return zero-seeded dict (callers treat missing keys as 0).
                _log?.LogDebug($"GetLastSessionSummary failed: {ex.Message}", SourceName);
                return NewSeverityCounts();
            }
        }

        /// <summary>
        /// One <see cref="PipelineRunInfo"/> per recent run of an entity (newest first), for the
        /// run-history strip and run selection / comparison. Aggregated in a single grouped query;
        /// never throws (returns whatever parsed).
        /// </summary>
        public List<PipelineRunInfo> GetSessionHistory(string entityKey, int limit = 20)
        {
            var list = new List<PipelineRunInfo>();
            if (string.IsNullOrEmpty(entityKey)) return list;
            if (limit <= 0) limit = 20;
            try
            {
                var dt = _db.ExecuteDataTable(PipelineQuerySql.SessionHistorySql(limit),
                    new Dictionary<string, object> { ["@key"] = entityKey });
                if (dt != null)
                    foreach (DataRow r in dt.Rows)
                        list.Add(new PipelineRunInfo
                        {
                            SessionId = r["SESSION_ID"]?.ToString(),
                            StartedAtUtc = ParseDbDateUtc(r["STARTED_AT"]?.ToString()),
                            DurationMs = AsIntOrNull(r["DURATION_MS"]),
                            RowCount = AsIntOrNull(r["ROW_COUNT"]),
                            InfoCount = AsIntOrNull(r["INFO_CNT"]) ?? 0,
                            WarnCount = AsIntOrNull(r["WARN_CNT"]) ?? 0,
                            ErrorCount = AsIntOrNull(r["ERROR_CNT"]) ?? 0,
                            TotalCount = AsIntOrNull(r["TOTAL_CNT"]) ?? 0,
                            Ended = (AsIntOrNull(r["ENDED"]) ?? 0) == 1
                        });
            }
            catch (Exception ex)
            {
                _log?.LogDebug($"GetSessionHistory failed: {ex.Message}", SourceName);
            }
            return list;
        }

        private static int? AsIntOrNull(object v) =>
            v == null || v == DBNull.Value ? (int?)null : Convert.ToInt32(v);

        private static DateTime? ParseDbDateUtc(string s) =>
            DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal |
                System.Globalization.DateTimeStyles.AdjustToUniversal, out var dt)
                ? dt : (DateTime?)null;

        /// <summary>
        /// Faceted forensic query over the whole trace for the Log explorer (observability rebuild,
        /// phase L). Any combination of entity / source / event-type / severity / time-window; null or
        /// empty facets are omitted. Returns the full forensic column set (incl. RAW/RESOLVED +
        /// DETAILS_JSON) for row-detail drill-in. Generalizes GetRecentLog / GetRecentIssues. Never throws.
        /// </summary>
        public DataTable QueryLog(string entityKey = null, string sourceKey = null,
            string eventType = null, string severity = null, int sinceDays = 0, int limit = 500)
        {
            if (limit <= 0) limit = 500;
            try
            {
                bool byEntity = !string.IsNullOrEmpty(entityKey);
                bool bySource = !string.IsNullOrEmpty(sourceKey);
                bool byType = !string.IsNullOrEmpty(eventType);
                bool bySeverity = !string.IsNullOrEmpty(severity);

                var p = new Dictionary<string, object>();
                if (byEntity) p["@entity"] = entityKey;
                if (bySource) p["@source"] = sourceKey;
                if (byType) p["@type"] = eventType;
                if (bySeverity) p["@severity"] = severity;

                return _db.ExecuteDataTable(
                    PipelineQuerySql.QueryLogSql(byEntity, bySource, byType, bySeverity, sinceDays, limit),
                    p.Count > 0 ? p : null);
            }
            catch (Exception ex)
            {
                _log?.LogDebug($"QueryLog failed: {ex.Message}", SourceName);
                return null;
            }
        }

        /// <summary>
        /// Gets all warnings and errors across all entities from recent syncs.
        /// Used by: DiagnosticsPanel → "Pipeline Issues" section.
        /// </summary>
        public DataTable GetRecentIssues(int maxDays = 7, int maxRows = 100)
        {
            try
            {
                return _db.ExecuteDataTable($@"
                    SELECT ENTITY_KEY, SOURCE_KEY, EVENT_TYPE, SEVERITY, MESSAGE,
                           COLUMN_KEY, CREATED_AT
                    FROM [{TableName}]
                    WHERE SEVERITY IN ('{PipelineSeverity.Warn}', '{PipelineSeverity.Error}', '{PipelineSeverity.Critical}')
                      AND CREATED_AT >= datetime('now', '-{maxDays} days')
                    ORDER BY CREATED_AT DESC
                    LIMIT {maxRows};");
            }
            catch (Exception ex)
            {
                // [CLEANUP] DiagnosticsPanel falls back to "no issues" when null is returned.
                _log?.LogDebug($"GetRecentIssues failed: {ex.Message}", SourceName);
                return null;
            }
        }

        /// <summary>
        /// Gets the total event count in the log table.
        /// Used by: DataPanel → storage info.
        /// </summary>
        public long GetTotalEventCount()
        {
            try
            {
                var result = _db.ExecuteScalar($"SELECT COUNT(*) FROM [{TableName}];");
                return result != null ? Convert.ToInt64(result) : 0;
            }
            catch (Exception ex)
            {
                // [CLEANUP] Count query failed — return 0 so DataPanel shows "—".
                _log?.LogDebug($"GetTotalEventCount failed: {ex.Message}", SourceName);
                return 0;
            }
        }


        // ────────────────────────────────────────────────────────
        // PERSISTENT ALERTS — survive across sync sessions
        // ────────────────────────────────────────────────────────

        private const string AlertsTable = "_SYS_PERSISTENT_ALERTS";

        /// <summary>
        /// Records a persistent alert that remains visible until resolved. If the same alert (by its
        /// structured identity — entity + source + type + column + code) already exists unresolved,
        /// bumps OCCURRENCE + LAST_SEEN and refreshes the stored message instead of duplicating.
        /// </summary>
        /// <remarks>
        /// THREAD SAFETY: a single ATOMIC INSERT … ON CONFLICT (roadmap P4.3) — the DB's partial UNIQUE
        /// index resolves concurrent callers, so no application-level lock is needed. The dedup identity
        /// excludes MESSAGE (the original fragmentation defect). See <see cref="AlertSql"/>.
        /// </remarks>
        public void LogPersistentAlert(string entityKey, string sourceKey,
            string severity, string alertType, string message,
            string columnKey = null, string code = null)
        {
            if (string.IsNullOrEmpty(entityKey) || string.IsNullOrEmpty(message)) return;

            string truncated = message.Length > MaxMessageLength
                ? message.Substring(0, MaxMessageLength)
                : message;

            // P4.3: one ATOMIC INSERT … ON CONFLICT, resolved by the partial UNIQUE index (AlertSql).
            // This replaces the old SELECT-then-INSERT/UPDATE that needed a process-wide lock and
            // deduped on MESSAGE — so the static _alertLock is gone, and dedup is now on the structured
            // identity (entity + source + type + column + code), never the message text.
            // (COLUMN_KEY / CODE are populated by the validation bridge in P4.4; null/empty for now.)
            try
            {
                _db.ExecuteNonQuery(AlertSql.UpsertSql(), new Dictionary<string, object>
                {
                    ["@entity"] = entityKey,
                    ["@source"] = (object)sourceKey ?? DBNull.Value,
                    ["@severity"] = severity ?? PipelineSeverity.Warn,
                    ["@type"] = (object)alertType ?? DBNull.Value,
                    ["@msg"] = truncated,
                    ["@column"] = string.IsNullOrEmpty(columnKey) ? (object)DBNull.Value : columnKey,
                    ["@code"] = string.IsNullOrEmpty(code) ? (object)DBNull.Value : code
                });
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"PipelineLogger.LogPersistentAlert failed: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Convenience overload that takes an <see cref="AlertDescriptor"/>
        /// from <see cref="AlertCatalog"/>. Severity is taken from the
        /// descriptor's <see cref="AlertDescriptor.DefaultSeverity"/> unless
        /// explicitly overridden via <paramref name="severityOverride"/>.
        /// </summary>
        /// <remarks>
        /// PREFERRED entry point for new code. Eliminates the bug class where
        /// callers passed an alert type string that did not exist in the
        /// catalog (resulting in an "UNKNOWN" badge in ETL Inspector).
        /// </remarks>
        public void RaiseAlert(
            string entityKey,
            AlertDescriptor descriptor,
            string message,
            string sourceKey = null,
            string severityOverride = null,
            string columnKey = null,
            string code = null)
        {
            if (descriptor == null)
            {
                _log?.LogWarning(
                    $"PipelineLogger.RaiseAlert called with null descriptor for entity '{entityKey}'. " +
                    "Use AlertCatalog.X to obtain a valid descriptor.",
                    SourceName);
                return;
            }

            LogPersistentAlert(
                entityKey: entityKey,
                sourceKey: sourceKey,
                severity: severityOverride ?? descriptor.DefaultSeverity,
                alertType: descriptor.Type,
                message: message,
                columnKey: columnKey,
                code: code);
        }

        /// <summary>
        /// Gets unresolved alerts, optionally filtered by entity.
        /// Used by: EtlDashboardBuilder, EtlLogBuilder, DiagnosticsPanel.
        /// </summary>
        /// <param name="entityKey">Optional filter — null returns all entities.</param>
        /// <param name="limit">Maximum rows to return (defensive cap to keep
        /// memory bounded when the DB has many unresolved alerts).</param>
        /// <returns>DataTable with explicit columns matching what callers
        /// actually consume (ALERT_ID, ENTITY_KEY, SOURCE_KEY, SEVERITY,
        /// ALERT_TYPE, MESSAGE, FIRST_SEEN, LAST_SEEN, OCCURRENCE).</returns>
        public DataTable GetPersistentAlerts(string entityKey = null, int limit = DefaultAlertsPageSize)
        {
            // Defensive: guard against pathological negative/zero values
            // without throwing — falls back to the configured default.
            if (limit <= 0) limit = DefaultAlertsPageSize;

            try
            {
                // Explicit columns instead of SELECT * — drops 2 columns
                // (IS_RESOLVED always 0 in this query, RESOLVED_AT always
                // NULL) and gives a stable contract that callers can rely on.
                string sql =
                    $"SELECT ALERT_ID, ENTITY_KEY, SOURCE_KEY, SEVERITY, ALERT_TYPE, " +
                    $"       MESSAGE, FIRST_SEEN, LAST_SEEN, OCCURRENCE " +
                    $"FROM [{AlertsTable}] WHERE IS_RESOLVED = 0";

                Dictionary<string, object> parms = null;
                if (!string.IsNullOrEmpty(entityKey))
                {
                    sql += " AND ENTITY_KEY = @entity";
                    parms = new Dictionary<string, object> { ["@entity"] = entityKey };
                }

                // ORDER BY then LIMIT — SQLite applies LIMIT after ORDER BY
                // so the most severe / most recent alerts are kept.
                sql += $" ORDER BY SEVERITY DESC, LAST_SEEN DESC LIMIT {limit};";
                return _db.ExecuteDataTable(sql, parms);
            }
            catch (Exception ex)
            {
                // [CLEANUP] Alerts read failed — return null so UI falls back to "no alerts".
                _log?.LogDebug($"GetPersistentAlerts failed: {ex.Message}", SourceName);
                return null;
            }
        }

        /// <summary>
        /// Gets count of unresolved alerts per entity.
        /// Used by: EtlDashboardBuilder grid (Issues column).
        /// Returns: { "T_DIESEL": 0, "T_LABOR": 3, ... }
        /// </summary>
        public Dictionary<string, int> GetAlertCountsByEntity()
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var dt = _db.ExecuteDataTable(
                    $"SELECT ENTITY_KEY, COUNT(*) as CNT FROM [{AlertsTable}] " +
                    $"WHERE IS_RESOLVED = 0 GROUP BY ENTITY_KEY;");

                if (dt != null)
                    foreach (DataRow row in dt.Rows)
                        result[row["ENTITY_KEY"].ToString()] = Convert.ToInt32(row["CNT"]);
            }
            catch (Exception ex)
            {
                // [CLEANUP] Alert aggregation failed — return empty dict (callers treat missing entity as 0).
                _log?.LogDebug($"GetAlertCountsByEntity failed: {ex.Message}", SourceName);
            }
            return result;
        }

        /// <summary>
        /// Gets count of unresolved alerts by severity.
        /// Used by: EtlDashboardBuilder health summary.
        /// Returns: { "ERROR": 2, "WARN": 5, "INFO": 0, "CRITICAL": 0 }
        /// </summary>
        /// <remarks>
        /// IMPORTANT: Severities are NORMALIZED via SeverityMapper.Normalize
        /// before being placed in the dictionary. This means rows stored with
        /// the legacy default 'WARNING' (from older _SYS_PERSISTENT_ALERTS
        /// schema) are merged into the canonical PipelineSeverity.Warn key.
        /// Without this, the same logical warning in a mix of new and old DB
        /// rows would appear in two separate dictionary entries and the
        /// dashboard would under-report its count.
        /// </remarks>
        public Dictionary<string, int> GetAlertCountsBySeverity()
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                [PipelineSeverity.Error] = 0,
                [PipelineSeverity.Warn] = 0
            };

            try
            {
                var dt = _db.ExecuteDataTable(
                    $"SELECT SEVERITY, COUNT(*) as CNT FROM [{AlertsTable}] " +
                    $"WHERE IS_RESOLVED = 0 GROUP BY SEVERITY;");

                if (dt != null)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        // Normalize so 'WARNING' (legacy default) and 'WARN'
                        // (current code) collapse into the same canonical key.
                        // Same for ERROR/CRITICAL distinctions if needed.
                        string canonical = SeverityMapper.Normalize(
                            row["SEVERITY"]?.ToString());
                        int count = Convert.ToInt32(row["CNT"]);

                        // Aggregate: same canonical key may appear twice
                        // (once for "WARN" rows, once for "WARNING" rows).
                        if (result.ContainsKey(canonical))
                            result[canonical] += count;
                        else
                            result[canonical] = count;
                    }
                }
            }
            catch (Exception ex)
            {
                // [CLEANUP] Alert aggregation failed — return pre-seeded dict with Error=0, Warn=0.
                _log?.LogDebug($"GetAlertCountsBySeverity failed: {ex.Message}", SourceName);
            }
            return result;
        }

        /// <summary>
        /// Resolves all alerts for an entity (marks as resolved).
        /// Called when sync completes successfully with no new errors.
        /// Does NOT delete — keeps history for audit.
        /// </summary>
        public void ResolvePersistentAlerts(string entityKey)
        {
            if (string.IsNullOrEmpty(entityKey)) return;

            try
            {
                int resolved = _db.ExecuteNonQuery(
                    $"UPDATE [{AlertsTable}] SET IS_RESOLVED = 1, " +
                    $"RESOLVED_AT = datetime('now') " +
                    $"WHERE ENTITY_KEY = @entity AND IS_RESOLVED = 0;",
                    new Dictionary<string, object> { ["@entity"] = entityKey });

                if (resolved > 0)
                    _log?.LogInfo(
                        $"PipelineLogger: Resolved {resolved} alert(s) for '{entityKey}'.",
                        SourceName);
            }
            catch (Exception ex)
            {
                _log?.LogWarning(
                    $"PipelineLogger.ResolvePersistentAlerts failed: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Resolves alerts of a specific type for an entity.
        /// Used when a specific issue is fixed (e.g., PK mapping added).
        /// </summary>
        public void ResolvePersistentAlert(string entityKey, string alertType)
        {
            if (string.IsNullOrEmpty(entityKey) || string.IsNullOrEmpty(alertType)) return;

            try
            {
                _db.ExecuteNonQuery(
                    $"UPDATE [{AlertsTable}] SET IS_RESOLVED = 1, " +
                    $"RESOLVED_AT = datetime('now') " +
                    $"WHERE ENTITY_KEY = @entity AND ALERT_TYPE = @type AND IS_RESOLVED = 0;",
                    new Dictionary<string, object>
                    {
                        ["@entity"] = entityKey,
                        ["@type"] = alertType
                    });
            }
            catch (Exception ex)
            {
                // [CLEANUP] Alert resolution is non-critical — the alert will simply remain open.
                _log?.LogDebug($"ResolvePersistentAlert failed for '{entityKey}/{alertType}': {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Purges resolved alerts older than retention period.
        /// Called alongside PurgeOldRecords.
        /// </summary>
        public void PurgeResolvedAlerts(int retentionDays = 90)
        {
            try
            {
                int deleted = _db.ExecuteNonQuery(
                    $"DELETE FROM [{AlertsTable}] " +
                    $"WHERE IS_RESOLVED = 1 AND RESOLVED_AT < datetime('now', '-{retentionDays} days');");

                if (deleted > 0)
                    _log?.LogInfo(
                        $"PipelineLogger: Purged {deleted} resolved alert(s) older than {retentionDays} days.",
                        SourceName);
            }
            catch (Exception ex)
            {
                // [CLEANUP] Maintenance failure — matches PurgeOldRecords which uses LogWarning.
                _log?.LogWarning($"PurgeResolvedAlerts failed: {ex.Message}", SourceName);
            }
        }



        // ────────────────────────────────────────────────────────
        // MAINTENANCE — auto-purge old records
        // ────────────────────────────────────────────────────────

        /// <summary>
        /// Deletes pipeline log records older than RetentionDays.
        /// Called automatically on startup. Can also be called manually.
        /// </summary>
        public void PurgeOldRecords()
        {
            try
            {
                int deleted = _db.ExecuteNonQuery(
                    $"DELETE FROM [{TableName}] WHERE CREATED_AT < datetime('now', '-{RetentionDays} days');");

                if (deleted > 0)
                    _log?.LogInfo($"PipelineLogger: Purged {deleted} log records older than {RetentionDays} days.", SourceName);

                // Also purge resolved alerts (longer retention — 90 days)
                PurgeResolvedAlerts(90);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"PipelineLogger: Purge failed: {ex.Message}", SourceName);
            }
        }
        /// <summary>
        /// Clears ALL pipeline log records. Use with caution.
        /// </summary>
        public void ClearAll()
        {
            try
            {
                _db.ExecuteNonQuery($"DELETE FROM [{TableName}];");
                _log?.LogInfo("PipelineLogger: All records cleared.", SourceName);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"PipelineLogger: ClearAll failed: {ex.Message}", SourceName);
            }
        }

        // ────────────────────────────────────────────────────────
        // DISPOSE
        // ────────────────────────────────────────────────────────

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                // Flush remaining events before shutdown
                Flush();
            }
            catch (Exception ex)
            {
                // [CLEANUP] Dispose must never throw — last-chance log via file logger.
                _log?.LogDebug($"PipelineLogger.Dispose: final flush failed: {ex.Message}", SourceName);
            }
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USAGE EXAMPLES
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ── In SyncManager: ──────────────────────────────────────────────────────────────────────────────
 *
 *   var pipeLog = AddinServices.Get<PipelineLogger>();
 *
 *   using (var session = pipeLog.BeginSession("T_MATERIALS", "T_MATERIALS_DEFAULT"))
 *   {
 *       session.LogSyncStart();
 *
 *       // ... validation ...
 *       session.LogValidate(true, 0, 2);
 *
 *       // ... schema drift ...
 *       session.LogSchemaDrift(oldHash, newHash, 6);
 *
 *       // ... column mapping ...
 *       session.LogMapResolve("UNIT_PRICE", "Unit Price", "Contains", "Header");
 *       session.LogMapResolve("CURRENCY", "SAR", "N/A", "Constant");
 *       session.LogMapFail("DISCOUNT", "Discount %", "No matching TSV header found");
 *
 *       // ... transforms ...
 *       session.LogTransform("UNIT_PRICE", "TRIM|TO_DECIMAL", "1,234.50", "1234.5", rowIndex: 0);
 *       session.LogTransformFail("WEIGHT", "TRIM|TO_DECIMAL", "N/A", "Not a valid number", rowIndex: 3);
 *
 *       // ... defaults ...
 *       session.LogDefaultUsed("DISCOUNT", "0", 3);
 *       session.LogNullStored("NOTES", 5);
 *
 *       // ... ingestion ...
 *       session.LogIngest(7, 0, 7, 1400);
 *
 *       // ... presets ...
 *       session.LogPresetOk("COL_PRICE", "UX_CONFIG", 4);
 *       session.LogPresetMissing("COL_OLD", "T_MATERIALS.UNIT_PRICE.UX_CONFIG");
 *
 *       session.LogSyncEnd(true, 7);
 *   }
 *   // ← Dispose auto-flushes to DB
 *
 * ── In EtlInspectorView (reading): ──────────────────────────────────────────────────────────────
 *
 *   var pipeLog = AddinServices.Get<PipelineLogger>();
 *   var events = pipeLog.GetLastSessionEvents("T_MATERIALS");
 *   var summary = pipeLog.GetLastSessionSummary("T_MATERIALS");
 *   // summary = { "INFO": 12, "WARN": 3, "ERROR": 0, "CRITICAL": 0 }
 *
 * ── In DiagnosticsPanel (reading): ──────────────────────────────────────────────────────────────
 *
 *   var issues = pipeLog.GetRecentIssues(maxDays: 7, maxRows: 50);
 *   // Returns DataTable with all WARN/ERROR/CRITICAL from last 7 days
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * FUTURE ROADMAP
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ── PipelineReportPanel ──────────────────────────────────────────────────────────────────────────
 *   Interactive UI panel that reads from _SYS_PIPELINE_LOG and displays:
 *   - Timeline of events per session
 *   - Column mapping success/fail rates
 *   - Transform success/fail per column
 *   - Default values used summary
 *   - Comparison: last session vs previous session
 *
 * ── Email/Webhook Alerts ─────────────────────────────────────────────────────────────────────────
 *   Future: send alert when CRITICAL events occur:
 *     - Schema drift detected
 *     - All rows dropped
 *     - Source fetch failed
 *
 * ── Analytics Dashboard ──────────────────────────────────────────────────────────────────────────
 *   Future: aggregate pipeline metrics over time:
 *     - Sync frequency per entity
 *     - Average ingestion duration
 *     - Error rate trends
 *     - Most common transform failures
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */