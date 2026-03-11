/* ========================================================================================================
 * FILE: ValidationOrchestrator.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * نقطة الدخول الموحدة لكل عمليات التحقق في المنظومة.
 *
 * يحتوي على:
 *   1. ValidationOrchestrator  → المُنسِّق الرئيسي (DI Singleton)
 *   2. ValidationReportLogger  → يُرسل نتائج ValidationReport للـ LoggerService
 *   3. BatchValidationSummary  → ملخص التحقق من مجموعة كيانات
 *
 * API المُتاح:
 *   ValidateEntity<T>(entity)                 → كيان واحد يُطبِّق IValidatableEntity
 *   ValidateBatch<T>(entities)                → مجموعة كيانات من نفس النوع
 *   ValidateRawRow(entityKey, row, schema)    → صف بيانات خام من TSV/Excel
 *
 * يعتمد على:
 *   ValidationResult  (struct)  — من Validation.cs
 *   ValidationReport  (class)   — من Validation.cs
 *   ValidationContext (class)   — من Validation.cs
 *   IValidatableEntity          — من Validation.cs (Validate() بدون parameters)
 *   ColumnDataType              — من SchemaRuleEntity.cs
 *   SystemConstants.ErrorCodes  — من SystemConstants.cs
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Core.Validation
{
    // ============================================================
    // ORCHESTRATOR
    // ============================================================

    /// <summary>
    /// نقطة الدخول الموحدة لكل عمليات التحقق.
    /// يُسجَّل كـ Singleton في AddinServices عبر RegisterByConvention.
    /// </summary>
    public class ValidationOrchestrator
    {
        private readonly ILoggerService _logger;
        private readonly ValidationReportLogger _reportLogger;

        private const string Source = "ValidationOrchestrator";

        public ValidationOrchestrator(ILoggerService logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _reportLogger = new ValidationReportLogger(logger);
        }

        // ============================================================
        // SECTION 1: Entity Validator
        // ============================================================

        /// <summary>
        /// يتحقق من كيان واحد يُطبِّق IValidatableEntity.Validate().
        /// يُعيد ValidationReport يحتوي على كل النتائج.
        /// </summary>
        public ValidationReport ValidateEntity<T>(
            T entity,
            ValidationContext context = null) where T : IValidatableEntity
        {
            if (entity == null)
            {
                var nullReport = new ValidationReport("NULL_ENTITY");
                nullReport.Add(ValidationResult.Critical(
                    "entity",
                    "Entity instance is null.",
                    SystemConstants.ErrorCodes.NullOrEmpty));
                return nullReport;
            }

            string entityKey = ExtractEntityKey(entity);
            var report = new ValidationReport(entityKey);
            context = context ?? ValidationContext.Default;

            _logger.LogDebug(
                string.Format("[{0}] Validating '{1}'", Source, entityKey),
                Source);

            // تشغيل Validate() الخاصة بالكيان (IValidatableEntity.Validate())
            foreach (var result in entity.Validate())
            {
                report.Add(result);

                // وقف مبكر إذا طُلب ذلك
                if (context.StopOnCritical &&
                    result.Severity == ValidationSeverity.Critical)
                    break;
            }

            _reportLogger.Log(report);
            return report;
        }

        // ============================================================
        // SECTION 2: Batch Validator
        // ============================================================

        /// <summary>
        /// يتحقق من مجموعة كيانات من نفس النوع.
        /// يُعيد EntityBatchSummary يحتوي على كل التقارير.
        /// </summary>
        public EntityBatchSummary ValidateBatch<T>(
            IEnumerable<T> entities,
            ValidationContext context = null) where T : IValidatableEntity
        {
            var list = entities?.ToList() ?? new List<T>();
            var summary = new EntityBatchSummary(typeof(T).Name);

            if (list.Count == 0)
            {
                _logger.LogWarning(
                    string.Format("[{0}] ValidateBatch called with empty collection of {1}.",
                        Source, typeof(T).Name),
                    Source);
                return summary;
            }

            _logger.LogInfo(
                string.Format("[{0}] Starting batch validation: {1} × {2}",
                    Source, list.Count, typeof(T).Name),
                Source);

            context = context ?? ValidationContext.Default;

            foreach (var entity in list)
            {
                var report = ValidateEntity(entity, context);
                summary.Add(report);
            }

            _logger.LogInfo(
                string.Format("[{0}] Batch done — Passed={1} | Failed={2} | Critical={3}",
                    Source, summary.Passed, summary.Failed, summary.Critical),
                Source);

            return summary;
        }

        // ============================================================
        // SECTION 3: Raw Row Validator  (TSV / Excel rows)
        // ============================================================

        /// <summary>
        /// يتحقق من صف بيانات خام (Dictionary string → string) قبل إدخاله للقاعدة.
        /// يستخدم SchemaRuleEntity لتحديد القواعد (mandatory, data type).
        /// </summary>
        public ValidationReport ValidateRawRow(
            string entityKey,
            Dictionary<string, string> row,
            IEnumerable<SchemaRuleEntity> schema,
            int? rowIndex = null)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            if (schema == null) throw new ArgumentNullException(nameof(schema));

            string opName = rowIndex.HasValue
                ? string.Format("{0}[{1}]", entityKey, rowIndex.Value)
                : entityKey;

            var report = new ValidationReport(opName);
            var columns = schema.ToList();

            foreach (var col in columns)
            {
                string value;
                row.TryGetValue(col.ATTRIBUTE_KEY, out value);

                // IS_MANDATORY
                if (col.IS_MANDATORY && string.IsNullOrWhiteSpace(value))
                {
                    report.Add(ValidationResult.Fail(
                        col.ATTRIBUTE_KEY,
                        string.Format("Required field '{0}' is missing or empty.", col.ATTRIBUTE_KEY),
                        SystemConstants.ErrorCodes.NullOrEmpty));
                    continue;
                }

                // القيمة فارغة وغير إلزامية → لا فحص إضافي
                if (string.IsNullOrWhiteSpace(value)) continue;

                // DATA_TYPE
                ValidationResult? typeResult = ValidateDataType(col, value);
                if (typeResult.HasValue)
                    report.Add(typeResult.Value);
            }

            _reportLogger.Log(report);
            return report;
        }

        // ============================================================
        // SECTION 4: Context Validator  (TableMetadataContext)
        // ============================================================

        /// <summary>
        /// يتحقق من اكتمال TableMetadataContext قبل أي sync أو query.
        /// يستدعي context.ValidateCompleteness() ويُسجِّل النتيجة.
        /// </summary>
        public ValidationReport ValidateContext(TableMetadataContext context)
        {
            if (context == null)
            {
                var nullReport = new ValidationReport("NULL_CONTEXT");
                nullReport.Add(ValidationResult.Critical(
                    "context",
                    "TableMetadataContext is null.",
                    SystemConstants.ErrorCodes.NullOrEmpty));
                return nullReport;
            }

            var report = context.ValidateCompleteness();
            _reportLogger.Log(report);
            return report;
        }

        // ============================================================
        // PRIVATE HELPERS
        // ============================================================

        /// <summary>
        /// فحص DATA_TYPE — يُعيد null إذا كانت القيمة صحيحة.
        /// يستخدم ColumnDataType المُعرَّف في SchemaRuleEntity.
        /// </summary>
        private static ValidationResult? ValidateDataType(SchemaRuleEntity col, string value)
        {
            switch (col.DATA_TYPE)
            {
                case ColumnDataType.DECIMAL:
                case ColumnDataType.PERCENTAGE:
                    {
                        decimal d;
                        if (!decimal.TryParse(value,
                                NumberStyles.Any,
                                CultureInfo.InvariantCulture, out d))
                            return ValidationResult.Fail(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "'{0}' expects a decimal number. Got: '{1}'",
                                    col.ATTRIBUTE_KEY, value),
                                SystemConstants.ErrorCodes.InvalidFormat);
                        break;
                    }

                case ColumnDataType.INT:
                    {
                        long l;
                        if (!long.TryParse(value, out l))
                            return ValidationResult.Fail(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "'{0}' expects an integer. Got: '{1}'",
                                    col.ATTRIBUTE_KEY, value),
                                SystemConstants.ErrorCodes.InvalidFormat);
                        break;
                    }

                case ColumnDataType.BOOL:
                    {
                        var valid = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                        { "true", "false", "1", "0", "yes", "no", "y", "n" };
                        if (!valid.Contains(value.Trim()))
                            return ValidationResult.Fail(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "'{0}' expects boolean (true/false/1/0/yes/no). Got: '{1}'",
                                    col.ATTRIBUTE_KEY, value),
                                SystemConstants.ErrorCodes.InvalidFormat);
                        break;
                    }

                case ColumnDataType.DATE:
                case ColumnDataType.DATETIME:
                    {
                        DateTime dt;
                        if (!DateTime.TryParse(value, out dt))
                            return ValidationResult.Fail(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "'{0}' expects a valid date. Got: '{1}'",
                                    col.ATTRIBUTE_KEY, value),
                                SystemConstants.ErrorCodes.InvalidFormat);

                        // تحذير إذا كان التاريخ قبل 1900
                        if (dt.Year < 1900)
                            return ValidationResult.Warn(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "'{0}' date '{1:yyyy-MM-dd}' is before 1900-01-01.",
                                    col.ATTRIBUTE_KEY, dt));
                        break;
                    }

                case ColumnDataType.GUID:
                    {
                        Guid g;
                        if (!Guid.TryParse(value, out g))
                            return ValidationResult.Warn(
                                col.ATTRIBUTE_KEY,
                                string.Format(
                                    "'{0}' expects a GUID format. Got: '{1}'",
                                    col.ATTRIBUTE_KEY, value));
                        break;
                    }

                // TEXT, JSON, BLOB → no type validation needed
                default:
                    break;
            }

            return null;
        }

        /// <summary>
        /// يستخرج مفتاح الكيان من أي نوع كيان باستخدام type pattern.
        /// يعتمد على UPPER_SNAKE_CASE الموحد لكل الكيانات.
        /// </summary>
        private static string ExtractEntityKey(object entity)
        {
            if (entity is TableDefinitionEntity)
                return ((TableDefinitionEntity)entity).ENTITY_KEY ?? "UNKNOWN_DEFINITION";

            if (entity is SchemaRuleEntity)
            {
                var sr = (SchemaRuleEntity)entity;
                return string.Format("{0}.{1}",
                    sr.ENTITY_KEY ?? "?",
                    sr.ATTRIBUTE_KEY ?? "?");
            }

            if (entity is DataSourceEntity)
                return ((DataSourceEntity)entity).SOURCE_KEY ?? "UNKNOWN_SOURCE";

            if (entity is DataMapEntity)
                return ((DataMapEntity)entity).FullKey ?? "UNKNOWN_MAP";

            if (entity is ConfigPresetEntity)
            {
                var cp = (ConfigPresetEntity)entity;
                return string.Format("{0}.{1}",
                    cp.PRESET_KEY ?? "?",
                    cp.PROP_KEY ?? "?");
            }

            return entity.GetType().Name;
        }
    }

    // ============================================================
    // VALIDATION REPORT LOGGER
    // ============================================================

    /// <summary>
    /// يُرسل محتوى ValidationReport إلى LoggerService بمستويات مناسبة.
    /// </summary>
    public class ValidationReportLogger
    {
        private readonly ILoggerService _logger;
        private const string Source = "Validator";

        public ValidationReportLogger(ILoggerService logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public void Log(ValidationReport report)
        {
            if (report == null) return;

            // سطر ملخص واحد دائماً
            _logger.LogInfo(
                string.Format("[{0}] {1}: Valid={2} | Errors={3} | Warnings={4} | Duration={5}ms",
                    Source,
                    report.OperationName,
                    report.IsValid,
                    report.ErrorCount,
                    report.WarningCount,
                    report.Duration.HasValue
                        ? ((long)report.Duration.Value.TotalMilliseconds).ToString()
                        : "?"),
                Source);

            // سطر لكل issue
            foreach (var result in report.Results)
            {
                if (result.IsValid) continue;
                LogResult(report.OperationName, result);
            }

            // سطر نهائي للحالات الحرجة والأخطاء
            if (report.HasCritical)
                _logger.LogCritical(
                    string.Format("[{0}] CRITICAL failure in '{1}' — operation must be aborted.",
                        Source, report.OperationName),
                    source: Source);
            else if (report.ErrorCount > 0)
                _logger.LogError(
                    string.Format("[{0}] FAILED '{1}' — {2} error(s).",
                        Source, report.OperationName, report.ErrorCount),
                    source: Source);
            else if (report.WarningCount > 0)
                _logger.LogWarning(
                    string.Format("[{0}] PASSED with {1} warning(s) in '{2}'.",
                        Source, report.WarningCount, report.OperationName),
                    Source);
        }

        private void LogResult(string opName, ValidationResult result)
        {
            var sb = new StringBuilder();
            sb.AppendFormat("[{0}]", opName);

            if (!string.IsNullOrEmpty(result.ErrorCode))
                sb.AppendFormat(" [{0}]", result.ErrorCode);

            sb.AppendFormat(" {0} → {1}", result.FieldName, result.Message);

            string msg = sb.ToString();

            switch (result.Severity)
            {
                case ValidationSeverity.Info:
                    _logger.LogInfo(msg, Source);
                    break;
                case ValidationSeverity.Warning:
                    _logger.LogWarning(msg, Source);
                    break;
                case ValidationSeverity.Error:
                    _logger.LogError(msg, source: Source);
                    break;
                case ValidationSeverity.Critical:
                    _logger.LogCritical(msg, source: Source);
                    break;
            }
        }
    }

    // NOTE: BatchValidationSummary is defined in Validation.cs — not duplicated here.

    // ============================================================
    // ENTITY BATCH SUMMARY  (entity-level, used by ValidateBatch<T>)
    // ============================================================

    /// <summary>
    /// ملخص عملية ValidateBatch على مجموعة كيانات (IValidatableEntity).
    /// مختلف عن BatchValidationSummary (الذي يُستخدم لصفوف البيانات الخام).
    /// </summary>
    public class EntityBatchSummary
    {
        private readonly List<ValidationReport> _reports
            = new List<ValidationReport>();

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
            string.Format("[EntityBatch:{0}] Total={1} | Passed={2} | Failed={3} | Critical={4}",
                BatchType, Total, Passed, Failed, Critical);
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — ValidationOrchestrator
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * REGISTRATION:
 *   تلقائي عبر RegisterByConvention — namespace mbiXaddin.Infrastructure
 *   أو يدوياً: services.AddSingleton<ValidationOrchestrator>();
 *
 * ── SECTION 1: ValidateEntity ────────────────────────────────────────────────
 *   var report = _validator.ValidateEntity(tableDefinition);
 *   var report = _validator.ValidateEntity(schemaRule, ValidationContext.Strict);
 *   if (!report.IsValid) { ... }
 *   foreach (var err in report.GetErrors()) { ... }
 *
 * ── SECTION 2: ValidateBatch ─────────────────────────────────────────────────
 *   var summary = _validator.ValidateBatch(definitions);
 *   if (!summary.AllValid)
 *       foreach (var r in summary.FailedReports) { ... } *
 * ── SECTION 3: ValidateRawRow ────────────────────────────────────────────────
 *   يُستخدم في DataIngestionService قبل BulkInsert:
 *   var row = new Dictionary<string, string> { ["MATERIAL_CODE"] = "ABC" };
 *   var report = _validator.ValidateRawRow("MATERIALS", row, context.PersistedColumns, rowIndex: i);
 *   if (report.HasCritical) continue; // skip row
 *
 * ── SECTION 4: ValidateContext ───────────────────────────────────────────────
 *   يُستخدم في SyncManager قبل IngestEntityAsync:
 *   var report = _validator.ValidateContext(context);
 *   if (!report.IsValid) return SyncResult.Fail(report.ToString());
 *
 * ── COLUMNDATATYPE COVERAGE ──────────────────────────────────────────────────
 *   DECIMAL / PERCENTAGE → decimal.TryParse (InvariantCulture)
 *   INT                  → long.TryParse
 *   BOOL                 → true/false/1/0/yes/no/y/n
 *   DATE / DATETIME      → DateTime.TryParse + year < 1900 warning
 *   GUID                 → Guid.TryParse (warning only)
 *   TEXT / JSON / BLOB   → no validation (free-form)
 *
 * ── ERROR CODES (SystemConstants.ErrorCodes) ─────────────────────────────────
 *   NullOrEmpty    → ERR_NULL  (field missing or empty)
 *   InvalidFormat  → ERR_FORMAT (type mismatch)
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */