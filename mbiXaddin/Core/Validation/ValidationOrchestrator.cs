/* ========================================================================================================
 * FILE: ValidationOrchestrator.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * Central entry point for all validation operations in the system.
 *
 * CONTAINS:
 *   1. ValidationOrchestrator  — main coordinator (DI Singleton)
 *   2. ValidationReportLogger  — sends ValidationReport results to LoggerService
 *   3. EntityBatchSummary      — summary for batch entity validation
 *
 * PUBLIC API:
 *   ValidateEntity<T>(entity)                       — single entity implementing IValidatableEntity
 *   ValidateBatch<T>(entities)                      — collection of entities of the same type
 *   ValidateRawRow(entityKey, row, schema, rowIdx)  — raw TSV/Excel row before DB insert
 *   ValidateContext(context)                        — TableMetadataContext completeness check
 *
 * LOG FORMAT:
 *   ━━ BEGIN / END markers    → INFO  — operation boundaries (always visible)
 *   ✓ field ........ value   → TRACE — field accepted (DEBUG build only)
 *   ✗ field ........ value   → WARN/ERROR — field rejected with full reason + action taken
 *   Top failing fields        → WARN  — batch summary to pinpoint systemic data entry mistakes
 *
 * DEPENDS ON:
 *   ValidationResult  (struct)    — Validation.cs
 *   ValidationReport  (class)     — Validation.cs
 *   ValidationContext (class)     — Validation.cs
 *   IValidatableEntity            — Validation.cs
 *   SmartConverter                — Core.Utils  (replaces raw TryParse — handles Arabic numerals,
 *                                                European separators, multi-format dates)
 *   SystemConstants.ErrorCodes    — SystemConstants.cs
 *
 * WHY SmartConverter INSTEAD OF raw TryParse?
 *   decimal.TryParse(InvariantCulture) rejects: Arabic ١٢٣٤, European 1.234,56, ﷼ 1,200
 *   SmartConverter.ToDecimal() handles ALL of the above consistently.
 *   Using the SAME converter here as DataIngestionService guarantees validation and
 *   ingestion always agree — a value that passes validation will never fail ingestion.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Utils;              // SmartConverter — replaces all raw TryParse calls
using mbiXaddin.Core.Logging;
// System.Globalization removed — SmartConverter handles all culture-aware parsing internally

namespace mbiXaddin.Core.Validation
{
    // ============================================================
    // SECTION 1: ORCHESTRATOR
    // ============================================================

    /// <summary>
    /// Central entry point for all validation operations.
    /// Registered as a Singleton in AddinServices via RegisterByConvention.
    /// </summary>
    public class ValidationOrchestrator
    {
        private readonly ILoggerService _logger;
        private readonly ValidationReportLogger _reportLogger;

        // Short source tag used in every log line — matches the preview format agreed with the team.
        private const string Source = "Validator";

        // Fixed dot-padding width for field name columns in log lines.
        // Example: "UNIT_PRICE ........." — makes log files scannable at a glance.
        private const int FieldWidth = 22;

        public ValidationOrchestrator(ILoggerService logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _reportLogger = new ValidationReportLogger(logger);
        }

        // ============================================================
        // SECTION 2: ValidateEntity
        // ============================================================

        /// <summary>
        /// Validates a single entity that implements IValidatableEntity.Validate().
        /// Logs a clear BEGIN/END block so every operation is traceable in the log file.
        /// Each validation problem is logged immediately — the user sees it in real time
        /// without waiting for the full batch to finish.
        /// </summary>
        public ValidationReport ValidateEntity<T>(
            T entity,
            ValidationContext context = null) where T : IValidatableEntity
        {
            // ── NULL guard ────────────────────────────────────────────────────
            if (entity == null)
            {
                _logger.LogWarning(
                    "━━ BEGIN ValidateEntity ▸ received NULL entity — aborting immediately.",
                    Source);

                var nullReport = new ValidationReport("NULL_ENTITY");
                nullReport.Add(ValidationResult.Critical(
                    "entity",
                    "[ERR_NULL] Entity instance is null. " +
                    "Caller passed a null reference — check the calling code.",
                    SystemConstants.ErrorCodes.NullOrEmpty));
                nullReport.Complete();
                return nullReport;
            }

            // ── Setup ─────────────────────────────────────────────────────────
            string entityKey = ExtractEntityKey(entity);
            string entityType = entity.GetType().Name;
            context = context ?? ValidationContext.Default;

            var report = new ValidationReport(entityKey);

            _logger.LogInfo(
                string.Format("━━ BEGIN ValidateEntity ▸ {0} ▸ key='{1}'",
                    entityType, entityKey),
                Source);

            // ── Run entity's own Validate() ───────────────────────────────────
            foreach (var result in entity.Validate())
            {
                report.Add(result);

                // Log each problem immediately in real time — the ONE line for this finding (#700).
                if (!result.IsValid)
                    _reportLogger.LogSingleResult(entityKey, result, context.SourceTable);

                if (context.StopOnCritical &&
                    result.Severity == ValidationSeverity.Critical)
                {
                    // Not a second line about the finding (it was just logged at Critical): only why the
                    // remaining checks of this row did not run.
                    _logger.LogDebug(
                        string.Format(
                            "'{0}': stopped after the critical finding on {1}; the row's other checks were not run.",
                            entityKey, result.FieldName),
                        Source);
                    break;
                }
            }

            // ── END marker ────────────────────────────────────────────────────
            report.Complete();

            LogEndMarker("ValidateEntity", entityKey, report,
                "CRITICAL", "FAILED", "PASSED WITH WARNINGS", "PASSED");

            // Final verdict lines (ERROR/CRITICAL level) via report logger.
            // skipDetails=true because each field was already logged above in real time.
            string outcome = context.CriticalOutcome != null && !ConfigRowRule.Keeps(report.Results, context.DropIgnoresFields)
                ? context.CriticalOutcome
                : context.FailureOutcome;
            _reportLogger.Log(report, skipDetails: true, outcome: outcome, sourceTable: context.SourceTable);
            return report;
        }

        // ============================================================
        // SECTION 3: ValidateBatch
        // ============================================================

        /// <summary>
        /// Validates a collection of entities of the same type.
        /// Produces a per-entity BEGIN/END log block and a batch summary with
        /// top failing fields — so the user can pinpoint systemic data entry mistakes fast.
        /// </summary>
        public EntityBatchSummary ValidateBatch<T>(
            IEnumerable<T> entities,
            ValidationContext context = null) where T : IValidatableEntity
        {
            var list = entities?.ToList() ?? new List<T>();
            string tName = typeof(T).Name;
            var summary = new EntityBatchSummary(tName);

            // ── Empty guard ───────────────────────────────────────────────────
            if (list.Count == 0)
            {
                _logger.LogWarning(
                    string.Format(
                        "━━ BatchValidate ▸ {0} — called with empty collection. Nothing to validate.",
                        tName),
                    Source);
                return summary;
            }

            // ── BEGIN ─────────────────────────────────────────────────────────
            _logger.LogInfo(
                string.Format(
                    "━━ BEGIN BatchValidate ▸ {0} ▸ total rows: {1}",
                    tName, list.Count),
                Source);

            context = context ?? ValidationContext.Default;

            foreach (var entity in list)
                summary.Add(ValidateEntity(entity, context));

            // ── END + summary ─────────────────────────────────────────────────
            int totalWarnings = summary.Reports.Sum(r => r.WarningCount);

            _logger.LogInfo(
                string.Format(
                    "━━ END   BatchValidate ▸ {0} ▸ " +
                    "Passed={1}  Failed={2}  Critical={3}  Warnings={4}",
                    tName, summary.Passed, summary.Failed,
                    summary.Critical, totalWarnings),
                Source);

            // Top failing fields — helps the user find systemic data entry mistakes fast
            var failingFields = summary.FailedReports
                .SelectMany(r => r.GetErrors().Select(e => e.FieldName))
                .Where(f => !string.IsNullOrEmpty(f))
                .GroupBy(f => f, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count())
                .Take(5)
                .ToList();

            if (failingFields.Any())
            {
                string topFields = string.Join(", ",
                    failingFields.Select(g =>
                        string.Format("'{0}' ×{1}", g.Key, g.Count())));

                _logger.LogWarning(
                    string.Format("  Top failing fields: {0}", topFields),
                    Source);

                // First 10 failed entity keys — user knows exactly which rows to fix
                var failedKeys = summary.FailedReports
                    .Select(r => r.OperationName)
                    .Take(10)
                    .ToList();

                _logger.LogWarning(
                    string.Format("  Failed rows: {0}{1}",
                        string.Join(", ", failedKeys),
                        summary.Failed > 10
                            ? string.Format(" ... and {0} more", summary.Failed - 10)
                            : string.Empty),
                    Source);
            }

            return summary;
        }

        // ============================================================
        // SECTION 4: ValidateRawRow
        // ============================================================

        /// <summary>
        /// Validates a raw data row (Dictionary string→string) before it is written to SQLite.
        ///
        /// Logs a ✓ or ✗ line for EVERY column so the user can see exactly:
        ///   — which values were accepted and what SmartConverter parsed them to
        ///   — which values were rejected, why, and what will happen to the row
        ///
        /// This is the most detailed log in the system because human data entry errors
        /// in the five main tables are the hardest bugs to detect after the fact.
        /// </summary>
        public ValidationReport ValidateRawRow(
            string entityKey,
            Dictionary<string, string> row,
            IEnumerable<SchemaRuleEntity> schema,
            int? rowIndex = null,
            string failureOutcome = null)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            if (schema == null) throw new ArgumentNullException(nameof(schema));

            string opName = rowIndex.HasValue
                ? string.Format("{0}[{1}]", entityKey, rowIndex.Value)
                : entityKey;

            var report = new ValidationReport(opName);
            var columns = schema.ToList();

            _logger.LogInfo(
                string.Format(
                    "━━ BEGIN ValidateRawRow ▸ {0}  (columns to check: {1})",
                    opName, columns.Count),
                Source);

            foreach (var col in columns)
            {
                string fieldLabel = PadField(col.ATTRIBUTE_KEY);
                string value;
                row.TryGetValue(col.ATTRIBUTE_KEY, out value);
                bool hasValue = !string.IsNullOrWhiteSpace(value);

                // ── Case 1: mandatory field is empty (the sample only reports) ─
                if (col.IS_MANDATORY && !hasValue)
                {
                    string msg = string.Format(
                        "[{0}] Column '{1}' is IS_MANDATORY=true but value is empty. " +
                        "Fix this cell in the source and re-sync.",
                        SystemConstants.ErrorCodes.NullOrEmpty, col.ATTRIBUTE_KEY);

                    _logger.LogTrace(
                        string.Format(
                            "  ✗ {0} (empty)  [{1}, IS_MANDATORY=true — ERR_NULL] " +
                            "Required field missing.",
                            fieldLabel, col.DATA_TYPE),
                        Source);

                    report.Add(ValidationResult.Fail(col.ATTRIBUTE_KEY, msg,
                        SystemConstants.ErrorCodes.NullOrEmpty));
                    continue;
                }

                // ── Case 2: optional field is empty → stored as NULL ──────────
                if (!hasValue)
                {
                    _logger.LogTrace(
                        string.Format(
                            "  ✓ {0} (empty)  [{1}, optional — stored as NULL]",
                            fieldLabel, col.DATA_TYPE),
                        Source);
                    continue;
                }

                // ── Case 3: value present → validate via SmartConverter ────────
                string parsedDisplay;
                ValidationResult? typeResult =
                    ValidateDataTypeWithDetail(col, value, out parsedDisplay);

                if (typeResult.HasValue)
                {
                    // Rejected — log the problem with full context
                    _logger.LogTrace(
                        string.Format(
                            "  ✗ {0} '{1}'  [{2} — {3}] {4}",
                            fieldLabel,
                            Truncate(value, 40),
                            col.DATA_TYPE,
                            typeResult.Value.ErrorCode,
                            typeResult.Value.Message),
                        Source);

                    report.Add(typeResult.Value);
                }
                else
                {
                    // Accepted — log what SmartConverter actually parsed
                    // so the user can verify the normalization was correct
                    _logger.LogTrace(
                        string.Format(
                            "  ✓ {0} '{1}'  [{2}]",
                            fieldLabel,
                            Truncate(value, 40),
                            parsedDisplay),
                        Source);
                }
            }

            // ── END marker ────────────────────────────────────────────────────
            report.Complete();

            LogEndMarker("ValidateRawRow", opName, report,
                "CRITICAL", "FAILED", "PASSED WITH WARNINGS", "PASSED");

            // skipDetails=true — every field was already logged line-by-line above (at Trace; the caller,
            // DataIngestionService.ValidateRawSample, records each finding). The caller states the outcome.
            _reportLogger.Log(report, skipDetails: true, outcome: failureOutcome);
            return report;
        }

        // ============================================================
        // SECTION 5: ValidateContext
        // ============================================================

        /// <summary>
        /// Validates TableMetadataContext completeness before any sync or query.
        ///
        /// Logs a detailed breakdown of everything the system read from the Google Sheet:
        ///   — entity definition (type, license tier, storage strategy)
        ///   — column inventory (visible, hidden, mandatory, derived, PK)
        ///   — active sources and their regions / license requirements
        ///   — profile→mapping counts
        ///   — semantic roles found (tells the user which column CostEngine will use)
        ///
        /// This lets the user confirm the system read the sheet correctly BEFORE sync starts.
        /// </summary>
        /// <param name="failureOutcome">What the caller does when the context fails (e.g. SyncManager skips
        /// the table's data sync), stated in the verdict line. The validator decides nothing (#700).</param>
        public ValidationReport ValidateContext(TableMetadataContext context, string failureOutcome = null)
        {
            // ── NULL guard ────────────────────────────────────────────────────
            if (context == null)
            {
                _logger.LogWarning(
                    "━━ BEGIN ValidateContext ▸ received NULL context — aborting.",
                    Source);

                var nullReport = new ValidationReport("NULL_CONTEXT");
                nullReport.Add(ValidationResult.Critical(
                    "context",
                    "[ERR_NULL] TableMetadataContext is null. " +
                    "MetadataRegistry may not have been initialized yet. " +
                    "Ensure SyncMetadataAsync() completed successfully before calling ValidateContext().",
                    SystemConstants.ErrorCodes.NullOrEmpty));
                nullReport.Complete();
                return nullReport;
            }

            // ── BEGIN ─────────────────────────────────────────────────────────
            _logger.LogInfo(
                string.Format(
                    "━━ BEGIN ValidateContext ▸ {0}  " +
                    "[Cols={1}  Sources={2}  Profiles={3}]",
                    context.EntityKey,
                    context.Columns.Count,
                    context.Sources.Count,
                    context.Maps.Count),
                Source);

            // ── Definition summary ────────────────────────────────────────────
            _logger.LogTrace(
                string.Format(
                    "  ✓ Definition ....... " +
                    "ENTITY_KEY={0}  ENTITY_TYPE={1}  " +
                    "LICENSE_TIER={2}  IS_ACTIVE={3}  STORAGE_STRATEGY={4}",
                    context.EntityKey,
                    context.Definition.ENTITY_TYPE?.ToString()
                        ?? "(none — engine may skip this table)",
                    context.Definition.LICENSE_TIER,
                    context.IsActive,
                    context.Definition.STORAGE_STRATEGY),
                Source);

            // ── Columns summary ───────────────────────────────────────────────
            var pkCol = context.PrimaryKeyColumn;
            int visible = context.VisibleColumns.Count();
            int hidden = context.Columns.Count - visible;
            int mandatory = context.Columns.Count(c => c.IS_MANDATORY);
            int derived = context.Columns.Count(c => c.IS_DERIVED);

            string pkNote = pkCol != null
                ? string.Format("'{0}' [{1}]", pkCol.ATTRIBUTE_KEY, pkCol.DATA_TYPE)
                : "⚠ NONE — MergeUpsert will not work correctly";

            _logger.LogTrace(
                string.Format(
                    "  ✓ Columns .......... {0} total — " +
                    "{1} visible, {2} hidden, {3} mandatory, {4} derived  |  PK: {5}",
                    context.Columns.Count,
                    visible, hidden, mandatory, derived, pkNote),
                Source);

            // ── Sources summary ───────────────────────────────────────────────
            if (context.Sources.Any())
            {
                string srcList = string.Join(", ",
                    context.Sources.Select(s => string.Format(
                        "'{0}' [region={1} license={2}]",
                        s.PROFILE_KEY,
                        string.IsNullOrWhiteSpace(s.SOURCE_REGION)
                            ? "GLOBAL"
                            : s.SOURCE_REGION,
                        s.MIN_LICENSE_REQ)));

                _logger.LogTrace(
                    string.Format("  ✓ Sources .......... {0} active: {1}",
                        context.Sources.Count, srcList),
                    Source);
            }
            else
            {
                _logger.LogTrace(
                    string.Format(
                        "  ✓ Sources .......... 0 active — " +
                        "table '{0}' will appear EMPTY after sync.",
                        context.EntityKey),
                    Source);
            }

            // ── Profile → mapping breakdown ───────────────────────────────────
            foreach (var kv in context.Maps)
            {
                _logger.LogTrace(
                    string.Format(
                        "  ✓ Profile mapping .. '{0}' → {1} column mapping(s)",
                        kv.Key, kv.Value.Count),
                    Source);
            }

            // ── Semantic roles (engine columns) ───────────────────────────────
            var rolesFound = new List<string>();
            foreach (SemanticRole role in Enum.GetValues(typeof(SemanticRole)))
            {
                if (role == SemanticRole.NONE) continue;
                var col = context.GetColumnByRole(role);
                if (col != null)
                    rolesFound.Add(string.Format(
                        "{0}='{1}'", role, col.ATTRIBUTE_KEY));
            }

            _logger.LogTrace(
                rolesFound.Any()
                    ? string.Format(
                        "  ✓ SemanticRoles .... {0}",
                        string.Join("  ", rolesFound))
                    : "  ✓ SemanticRoles .... none — table is reference-only (ENTITY_TYPE=REF)",
                Source);

            // ── Run completeness check (cross-entity FK checks live here) ─────
            var report = context.ValidateCompleteness();
            report.Complete();

            // ── END marker ────────────────────────────────────────────────────
            LogEndMarker("ValidateContext", context.EntityKey, report,
                "BLOCKED — DO NOT SYNC", "FAILED — CHECK ERRORS", "READY FOR SYNC (with warnings)", "READY FOR SYNC");

            // ValidateCompleteness() repeats Definition.Validate(); those findings already have their one
            // line, from the fetch (ValidateBatch) or the cache read-back. Log only the cross-entity ones
            // here, once each (#700; SyncManager does not log them again).
            var definitionFindings = new HashSet<ValidationResult>(context.Definition.Validate());
            foreach (var result in report.Results)
                if (!result.IsValid && !definitionFindings.Contains(result))
                    _reportLogger.LogSingleResult(report.OperationName, result);

            _reportLogger.Log(report, skipDetails: true, outcome: failureOutcome);
            return report;
        }

        // ============================================================
        // SECTION 6: PRIVATE — Type validation with SmartConverter
        // ============================================================

        /// <summary>
        /// Validates a single cell value against the column's declared DATA_TYPE.
        ///
        /// Returns:
        ///   null              → value is valid — parsedDisplay describes what was parsed
        ///   ValidationResult  → value is invalid — parsedDisplay is null
        ///
        /// Uses SmartConverter throughout for consistency with DataIngestionService.
        /// If a value passes this check it will ALWAYS pass ingestion — no surprises.
        /// </summary>
        private static ValidationResult? ValidateDataTypeWithDetail(
            SchemaRuleEntity col,
            string value,
            out string parsedDisplay)
        {
            parsedDisplay = string.Format("{0} — accepted as-is", col.DATA_TYPE);

            switch (col.DATA_TYPE)
            {
                // ── DECIMAL / PERCENTAGE ──────────────────────────────────────
                // SmartConverter handles: 1234.56 / 1,234.56 / 1.234,56 / ١٢٣٤ / ﷼1,200
                case ColumnDataType.DECIMAL:
                case ColumnDataType.PERCENTAGE:
                    {
                        decimal? parsed = SmartConverter.ToDecimal(value);
                        if (!parsed.HasValue)
                        {
                            parsedDisplay = null;
                            return ValidationResult.Fail(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "[{0}] Column '{1}' expects a decimal number. Got: '{2}'. " +
                                    "Check for non-numeric characters or unsupported format. " +
                                    "Accepted examples: 1234.56 / 1,234.56 / 1.234,56 / ١٢٣٤ / ﷼1200. " +
                                    "Cell will be stored as NULL.",
                                    SystemConstants.ErrorCodes.InvalidFormat,
                                    col.ATTRIBUTE_KEY, value),
                                SystemConstants.ErrorCodes.InvalidFormat);
                        }

                        // Tell the user whether normalization occurred (e.g. Arabic digits)
                        string normalNote = string.Equals(
                            value.Trim(),
                            parsed.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            StringComparison.Ordinal)
                            ? "parsed OK"
                            : string.Format("SmartConverter normalized → {0}", parsed.Value);

                        parsedDisplay = string.Format("DECIMAL — {0}", normalNote);
                        return null;
                    }

                // ── INT ───────────────────────────────────────────────────────
                case ColumnDataType.INT:
                    {
                        decimal? parsed = SmartConverter.ToDecimal(value);
                        if (!parsed.HasValue || parsed.Value != Math.Floor(parsed.Value))
                        {
                            parsedDisplay = null;
                            return ValidationResult.Fail(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "[{0}] Column '{1}' expects a whole integer. Got: '{2}'. " +
                                    "Decimal values (e.g. 3.14) are not accepted for INT columns. " +
                                    "Cell will be stored as NULL.",
                                    SystemConstants.ErrorCodes.InvalidFormat,
                                    col.ATTRIBUTE_KEY, value),
                                SystemConstants.ErrorCodes.InvalidFormat);
                        }

                        parsedDisplay = string.Format(
                            "INT — parsed → {0}", (long)parsed.Value);
                        return null;
                    }

                // ── BOOL ──────────────────────────────────────────────────────
                // Delegates to SmartConverter.IsTrue — same logic as DataIngestionService.ApplyToBool()
                // Accepted: 1/0, true/false, yes/no, y/n, نعم/لا, on/off, صح/خطأ
                case ColumnDataType.BOOL:
                    {
                        bool? parsed = SmartConverter.IsTrue(value.Trim());
                        if (!parsed.HasValue)
                        {
                            parsedDisplay = null;
                            return ValidationResult.Fail(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "[{0}] Column '{1}' expects a boolean. Got: '{2}'. " +
                                    "Accepted values: true / false / 1 / 0 / yes / no / y / n / نعم / لا. " +
                                    "Cell will be stored as NULL.",
                                    SystemConstants.ErrorCodes.InvalidFormat,
                                    col.ATTRIBUTE_KEY, value),
                                SystemConstants.ErrorCodes.InvalidFormat);
                        }

                        parsedDisplay = string.Format(
                            "BOOL — parsed → {0} ({1})",
                            parsed.Value ? 1 : 0,
                            parsed.Value ? "true" : "false");
                        return null;
                    }

                // ── DATE / DATETIME ───────────────────────────────────────────
                // SmartConverter.ToDateTime() tries 8 date formats automatically.
                // Falls back to DateTime.TryParse for any format not in the list.
                case ColumnDataType.DATE:
                case ColumnDataType.DATETIME:
                    {
                        DateTime? dtParsed = SmartConverter.ToDateTime(value);
                        if (!dtParsed.HasValue)
                        {
                            parsedDisplay = null;
                            return ValidationResult.Fail(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "[{0}] Column '{1}' expects a valid date. Got: '{2}'. " +
                                    "Accepted formats: yyyy-MM-dd / dd/MM/yyyy / dd-MM-yyyy / " +
                                    "MM/dd/yyyy / dd MMM yyyy. " +
                                    "Arabic digit dates (٢٠٢٥-٠١-١٥) are also accepted. " +
                                    "Cell will be stored as NULL.",
                                    SystemConstants.ErrorCodes.InvalidFormat,
                                    col.ATTRIBUTE_KEY, value),
                                SystemConstants.ErrorCodes.InvalidFormat);
                        }

                        DateTime dt = dtParsed.Value;

                        // A date before 1900 almost always means a data entry typo
                        // (e.g. year typed as "0024" instead of "2024")
                        if (dt.Year < 1900)
                        {
                            parsedDisplay = string.Format(
                                "{0} — parsed → {1:yyyy-MM-dd}  ⚠ before 1900",
                                col.DATA_TYPE, dt);

                            return ValidationResult.Warn(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "[{0}] Column '{1}': date '{2:yyyy-MM-dd}' is before 1900-01-01. " +
                                    "Likely a data entry error (e.g. year typed as '{3}' instead of '{4}'). " +
                                    "Value will be stored but may cause calculation errors.",
                                    SystemConstants.ErrorCodes.InvalidFormat,
                                    col.ATTRIBUTE_KEY, dt,
                                    dt.Year, dt.Year + 2000),
                                SystemConstants.ErrorCodes.InvalidFormat);
                        }

                        parsedDisplay = string.Format(
                            "{0} — parsed → {1:yyyy-MM-dd}", col.DATA_TYPE, dt);
                        return null;
                    }

                // ── GUID ──────────────────────────────────────────────────────
                // Warning only (not error) — value is stored as TEXT;
                // wrong format breaks FK lookups but does not corrupt other data.
                case ColumnDataType.GUID:
                    {
                        Guid g;
                        if (!Guid.TryParse(value, out g))
                        {
                            parsedDisplay = null;
                            return ValidationResult.Warn(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "[{0}] Column '{1}' expects a GUID. Got: '{2}'. " +
                                    "Expected format: xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx. " +
                                    "Value will be stored as TEXT but FK lookups may fail.",
                                    SystemConstants.ErrorCodes.InvalidFormat,
                                    col.ATTRIBUTE_KEY, value),
                                SystemConstants.ErrorCodes.InvalidFormat);
                        }

                        parsedDisplay = string.Format("GUID — parsed OK → {0}", g);
                        return null;
                    }

                // ── TEXT / JSON / BLOB — no type constraint ────────────────────
                default:
                    parsedDisplay = string.Format("{0} — accepted as-is", col.DATA_TYPE);
                    return null;
            }
        }

        // ============================================================
        // SECTION 7: PRIVATE — Utility helpers
        // ============================================================

        /// <summary>
        /// Pads a field name with dots to FieldWidth characters for aligned log output.
        /// Example: PadField("UNIT_PRICE") → "UNIT_PRICE ........."
        /// Makes log files scannable without a dedicated viewer.
        /// </summary>
        private static string PadField(string name)
        {
            string s = (name ?? "?") + " ";
            return s.Length >= FieldWidth
                ? s
                : s.PadRight(FieldWidth, '.');
        }

        /// <summary>
        /// Truncates a string for safe display in log lines.
        /// Prevents extremely long cell values (e.g. pasted JSON) from flooding the log.
        /// </summary>
        private static string Truncate(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s;
            return s.Substring(0, maxLen) + "…";
        }

        /// <summary>
        /// Extracts a human-readable key from any supported entity type.
        /// Used as the OperationName in ValidationReport and all log lines.
        /// Falls back to the CLR type name for unknown entity types.
        /// </summary>
        internal static string ExtractEntityKey(object entity)
        {
            if (entity is TableDefinitionEntity)
                return ((TableDefinitionEntity)entity).ENTITY_KEY
                       ?? "UNKNOWN_DEFINITION";

            if (entity is SchemaRuleEntity)
            {
                var sr = (SchemaRuleEntity)entity;
                return string.Format("{0}.{1}",
                    sr.ENTITY_KEY ?? "?",
                    sr.ATTRIBUTE_KEY ?? "?");
            }

            if (entity is DataSourceEntity)
                return ((DataSourceEntity)entity).SOURCE_KEY
                       ?? "UNKNOWN_SOURCE";

            if (entity is DataMapEntity)
                return ((DataMapEntity)entity).FullKey
                       ?? "UNKNOWN_MAP";

            if (entity is ExportViewEntity)
            {
                var ev = (ExportViewEntity)entity;
                return string.Format("{0}.{1}",
                    ev.ENTITY_KEY ?? "?",
                    ev.VIEW_KEY ?? "?");
            }

            if (entity is RibbonControlEntity)
                return ((RibbonControlEntity)entity).ITEM_KEY ?? "UNKNOWN_RIBBON_ITEM";

            if (entity is RegionEntity)
                return ((RegionEntity)entity).CountryKey ?? "UNKNOWN_REGION";

            return entity.GetType().Name;
        }

        /// <summary>
        /// Emits the single "END" verdict line shared by ValidateEntity/ValidateRawRow/ValidateContext
        /// (DRY). The 4-tier verdict (Critical → Failed → Warnings → Passed) and the exact log template
        /// live here once; each caller passes only its method name, key, and its four verdict labels.
        /// </summary>
        private void LogEndMarker(string method, string key, ValidationReport report,
            string critical, string failed, string warned, string passed)
        {
            string verdict = report.HasCritical
                ? critical
                : !report.IsValid
                    ? failed
                    : report.WarningCount > 0
                        ? warned
                        : passed;

            _logger.LogInfo(
                string.Format(
                    "━━ END   {0} ▸ {1} ▸ {2} — Errors={3} Warnings={4} — {5}ms",
                    method, key, verdict,
                    report.ErrorCount, report.WarningCount,
                    report.Duration.HasValue
                        ? ((long)report.Duration.Value.TotalMilliseconds).ToString()
                        : "?"),
                Source);
        }
    }

    // ============================================================
    // SECTION 8: VALIDATION REPORT LOGGER
    // ============================================================

    /// <summary>
    /// Sends ValidationReport results to LoggerService at the correct log level.
    ///
    /// Two modes controlled by skipDetails:
    ///   skipDetails=true  — caller already logged per-field lines (e.g. ValidateRawRow).
    ///                       This method only emits the final verdict line.
    ///   skipDetails=false — full logging including each failed field detail.
    /// </summary>
    public class ValidationReportLogger
    {
        private readonly ILoggerService _logger;
        private const string Source = "Validator";

        public ValidationReportLogger(ILoggerService logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <param name="outcome">What the caller does with a failing row (ValidationContext.FailureOutcome).
        /// The validator itself never drops a row, so with no outcome the verdict claims none (#700).</param>
        /// <param name="sourceTable">The config tab, named in every line.</param>
        public void Log(ValidationReport report, bool skipDetails = false,
            string outcome = null, string sourceTable = null)
        {
            if (report == null) return;

            // ── Per-field issues (only if not already logged by caller) ────────
            if (!skipDetails)
            {
                foreach (var result in report.Results)
                {
                    if (result.IsValid) continue;
                    LogSingleResult(report.OperationName, result, sourceTable);
                }
            }

            // ── Final verdict line ─────────────────────────────────────────────
            if (report.IsValid && report.WarningCount == 0) return;   // clean pass: BEGIN/END already logged
            string what = string.Format("{0}'{1}'", TabPrefix(sourceTable), report.OperationName);
            string then = string.IsNullOrWhiteSpace(outcome) ? string.Empty : " " + outcome.Trim();

            if (report.HasCritical)
            {
                _logger.LogCritical(
                    string.Format("{0} failed validation with a critical finding: {1} error(s), {2} warning(s).{3}",
                        what, report.ErrorCount, report.WarningCount, then),
                    source: Source);
            }
            else if (report.ErrorCount > 0)
            {
                _logger.LogError(
                    string.Format("{0} failed validation: {1} error(s), {2} warning(s).{3}",
                        what, report.ErrorCount, report.WarningCount, then),
                    source: Source);
            }
            else if (report.WarningCount > 0)
            {
                _logger.LogWarning(
                    string.Format("{0} passed validation with {1} warning(s); the data was accepted.",
                        what, report.WarningCount),
                    Source);
            }
            // Clean pass — BEGIN/END already logged at INFO level by the orchestrator methods.
        }

        /// <summary>
        /// The one shape of a finding's log line: the tab, the key, the field, the message, then the code
        /// at the end ([GUIDE] Log.md §2.6). <paramref name="outcome"/>, when given, goes before the code.
        /// Shared by the fetch (here) and the cache read-back (MetadataOrchestrator.ReadEntities), #700.
        /// </summary>
        public static string FormatFinding(string sourceTable, string key, ValidationResult result, string outcome = null) =>
            string.Format("{0}{1}{2}{3}{4}",
                ConfigCell.Name(sourceTable, key, result.FieldName),
                ConfigCell.Arrow,
                result.Message,
                string.IsNullOrWhiteSpace(outcome) ? string.Empty : "; " + outcome.Trim(),
                FindingCodes.Suffix(result.ErrorCode));

        private static string TabPrefix(string sourceTable) =>
            string.IsNullOrWhiteSpace(sourceTable) ? string.Empty : sourceTable + ": ";

        /// <summary>
        /// Logs a single ValidationResult at the correct log level.
        /// Public — called directly by ValidateEntity() for real-time per-field logging.
        /// </summary>
        public void LogSingleResult(string opName, ValidationResult result, string sourceTable = null)
        {
            if (result.IsValid) return;

            // The level is the finding's own (#706 answer A).
            string msg = FormatFinding(sourceTable, opName, result);

            switch (result.Severity)
            {
                case ValidationSeverity.Warning:
                    _logger.LogWarning(msg, Source);
                    break;
                case ValidationSeverity.Error:
                    _logger.LogError(msg, source: Source);
                    break;
                case ValidationSeverity.Critical:
                    _logger.LogCritical(msg, source: Source);
                    break;
                default:
                    _logger.LogInfo(msg, Source);
                    break;
            }
        }
    }

    // ============================================================
    // SECTION 9: ENTITY BATCH SUMMARY
    // ============================================================

    /// <summary>
    /// Summary of a ValidateBatch operation on a collection of IValidatableEntity objects.
    /// Holds all individual ValidationReports for downstream inspection.
    /// </summary>
    public class EntityBatchSummary
    {
        private readonly List<ValidationReport> _reports = new List<ValidationReport>();

        public string BatchType { get; private set; }
        public int Total => _reports.Count;
        public int Passed => _reports.Count(r => r.IsValid);
        public int Failed => _reports.Count(r => !r.IsValid);
        public int Critical => _reports.Count(r => r.HasCritical);
        public bool AllValid => Failed == 0;

        public IReadOnlyList<ValidationReport> Reports
            => _reports;

        public IReadOnlyList<ValidationReport> FailedReports
            => _reports.Where(r => !r.IsValid).ToList();

        public EntityBatchSummary(string batchType)
        {
            BatchType = string.IsNullOrWhiteSpace(batchType) ? "Unknown" : batchType;
        }

        public void Add(ValidationReport report)
        {
            if (report != null) _reports.Add(report);
        }

        public override string ToString() =>
            string.Format(
                "[EntityBatch:{0}] Total={1} | Passed={2} | Failed={3} | Critical={4}",
                BatchType, Total, Passed, Failed, Critical);
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — ValidationOrchestrator
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * REGISTRATION:
 *   Automatic via RegisterByConvention — namespace mbiXaddin.Infrastructure
 *   Or manually: services.AddSingleton<ValidationOrchestrator>();
 *
 * ── SECTION 1: ValidateEntity ────────────────────────────────────────────────────────────────────
 *
 *   // Validate a table definition read from SYS_DEFINITIONS
 *   var report = _validator.ValidateEntity(tableDefinition);
 *
 *   // Validate with strict mode (treats warnings as errors)
 *   var report = _validator.ValidateEntity(schemaRule, ValidationContext.Strict);
 *
 *   if (!report.IsValid)
 *       foreach (var err in report.GetErrors()) { ... }
 *
 * ── SECTION 2: ValidateBatch ─────────────────────────────────────────────────────────────────────
 *
 *   var summary = _validator.ValidateBatch(definitions);
 *
 *   if (!summary.AllValid)
 *       foreach (var r in summary.FailedReports) { ... }
 *
 * ── SECTION 3: ValidateRawRow ────────────────────────────────────────────────────────────────────
 *
 *   // Used in DataIngestionService before BulkInsert:
 *   var row = new Dictionary<string, string>
 *   {
 *       ["ITEM_CODE"]  = "MAT-001",
 *       ["UNIT_PRICE"] = "١٬٢٣٤٫٥٦",   // Arabic numerals — accepted by SmartConverter
 *       ["IS_ACTIVE"]  = "نعم",          // Arabic boolean — accepted by SmartConverter.IsTrue
 *       ["CURRENCY"]   = "",             // optional field — stored as NULL, no error
 *   };
 *
 *   var report = _validator.ValidateRawRow(
 *       "T_MATERIAL_PRICES", row, context.PersistedColumns, rowIndex: 23);
 *
 *   if (report.HasCritical || !report.IsValid)
 *       continue; // skip row — already logged with full explanation
 *
 * ── SECTION 4: ValidateContext ───────────────────────────────────────────────────────────────────
 *
 *   // Used in SyncManager before IngestEntityAsync:
 *   var report = _validator.ValidateContext(context);
 *   if (!report.IsValid) return; // already logged — no extra handling needed
 *
 * ── DATA TYPE COVERAGE ───────────────────────────────────────────────────────────────────────────
 *
 *   DECIMAL / PERCENTAGE  → SmartConverter.ToDecimal()
 *                           Accepts: 1234.56 / 1,234.56 / 1.234,56 / ١٢٣٤ / ﷼1,200
 *
 *   INT                   → SmartConverter.ToDecimal() + Math.Floor check
 *                           Accepts same formats as DECIMAL, rejects 3.14
 *
 *   BOOL                  → SmartConverter.IsTrue()
 *                           Accepts: true/false / 1/0 / yes/no / y/n / نعم/لا / on/off
 *
 *   DATE / DATETIME       → SmartConverter.ToDateTime() — 8 auto-detected formats
 *                           + year < 1900 warning (likely data entry error)
 *
 *   GUID                  → Guid.TryParse() — warning only (not error)
 *
 *   TEXT / JSON / BLOB    → no type validation (free-form)
 *
 * ── ERROR CODES (SystemConstants.ErrorCodes) ─────────────────────────────────────────────────────
 *
 *   ERR_NULL    → field missing or empty when IS_MANDATORY=true
 *   ERR_FORMAT  → value present but cannot be parsed to the declared DATA_TYPE
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */