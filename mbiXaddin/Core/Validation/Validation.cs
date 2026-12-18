/* ========================================================================================================
 * FILE: Validation.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * Components:
 *   1. ValidationSeverity      → enum: severity level
 *   2. ValidationResult        → struct: single-field result (no Heap allocation)
 *   3. IValidatableEntity      → interface: validation contract for each entity
 *   4. ValidationContext       → class: validation context (strictness, stop on critical)
 *   5. ValidationReport        → class: report for a complete validation operation
 *
 * The rule:
 *   ValidationResult  = single-field result   (struct — lightweight)
 *   ValidationReport  = complete-operation result (class — passed by reference)
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Constants;

namespace mbiXaddin.Core.Validation
{
    // ============================================================
    // 1. Severity level
    // ============================================================

    /// <summary>
    /// Severity level of a validation result.
    /// Order matters: each value is higher in severity than the previous one.
    /// </summary>
    public enum ValidationSeverity
    {
        /// <summary>Info — no effect on the operation.</summary>
        Info = 0,

        /// <summary>Warning — the operation completes but review is recommended.</summary>
        Warning = 1,

        /// <summary>Error — the data is invalid but processing can continue with caution.</summary>
        Error = 2,

        /// <summary>Critical — halts the operation entirely.</summary>
        Critical = 3
    }

    // ============================================================
    // 2. Single-field result (struct — lightweight)
    // ============================================================

    /// <summary>
    /// Validation result for a single field.
    /// struct because they are created by the thousands — no Heap allocation.
    /// </summary>
    // 'readonly struct': the type is already immutable (get-only members only). The modifier makes the
    // immutability compiler-enforced and, since these are created by the thousands, lets the JIT elide
    // defensive copies on every member access.
    public readonly struct ValidationResult
    {
        public bool IsValid { get; }
        public ValidationSeverity Severity { get; }
        public string ErrorCode { get; }
        public string Message { get; }
        public string FieldName { get; }

        private ValidationResult(bool isValid, ValidationSeverity severity,
            string errorCode, string message, string fieldName)
        {
            IsValid = isValid;
            Severity = severity;
            ErrorCode = errorCode ?? string.Empty;
            Message = message ?? string.Empty;
            FieldName = fieldName ?? string.Empty;
        }

        // --- Factory Methods ---

        /// <summary>Successful result.</summary>
        public static ValidationResult Ok() =>
            new ValidationResult(true, ValidationSeverity.Info,
                string.Empty, string.Empty, string.Empty);

        /// <summary>Warning — the operation completes.</summary>
        public static ValidationResult Warn(string fieldName, string message,
            string errorCode = SystemConstants.ErrorCodes.InvalidFormat) =>
            new ValidationResult(false, ValidationSeverity.Warning,
                errorCode, message, fieldName);

        /// <summary>Error — the data is invalid.</summary>
        public static ValidationResult Fail(string fieldName, string message,
            string errorCode = SystemConstants.ErrorCodes.InvalidFormat) =>
            new ValidationResult(false, ValidationSeverity.Error,
                errorCode, message, fieldName);

        /// <summary>Critical error — halts the operation.</summary>
        public static ValidationResult Critical(string fieldName, string message,
            string errorCode = SystemConstants.ErrorCodes.MissingRequired) =>
            new ValidationResult(false, ValidationSeverity.Critical,
                errorCode, message, fieldName);

        public override string ToString() =>
            IsValid
                ? $"[OK] {FieldName}"
                : $"[{Severity}] {FieldName}: {Message} ({ErrorCode})";
    }

    // ============================================================
    // 3. Validation contract
    // ============================================================

    /// <summary>
    /// Every entity that wants to support validation implements this interface.
    /// </summary>
    public interface IValidatableEntity
    {
        /// <summary>
        /// Performs full validation on the entity's fields.
        /// Empty result = everything is valid.
        /// </summary>
        IEnumerable<ValidationResult> Validate();
    }

    // ============================================================
    // 4. Validation context
    // ============================================================

    /// <summary>
    /// Additional information passed to the ValidationOrchestrator.
    /// </summary>
    public class ValidationContext
    {
        /// <summary>Do we treat warnings as errors?</summary>
        public bool IsStrict { get; set; } = false;

        /// <summary>Do we stop at the first critical error?</summary>
        public bool StopOnCritical { get; set; } = true;

        /// <summary>Name of the current operation, for logging.</summary>
        public string OperationName { get; set; } = "Validation";

        /// <summary>The config tab the entity came from (e.g. "SYS_DEFINITIONS"), named in each finding's log line.</summary>
        public string SourceTable { get; set; }

        /// <summary>
        /// What the CALLER does with a row that fails, stated in the verdict line (e.g. "The row is still saved
        /// and registered."). Null states no outcome: the validator never decides what happens to the row (#700).
        /// </summary>
        public string FailureOutcome { get; set; }

        /// <summary>
        /// What the caller does with a row that has a Critical finding, when that differs from
        /// <see cref="FailureOutcome"/> (the metadata fetch leaves such a row out, #729). Null: FailureOutcome.
        /// </summary>
        public string CriticalOutcome { get; set; }

        /// <summary>
        /// Fields whose Critical findings do not leave a row out (ConfigRowRule.Keeps): SOURCE_URI, which is never
        /// cached, so the read-back cannot check it and the fetch must not drop on it either (#729). The finding
        /// is still logged. Null: every field counts.
        /// </summary>
        public ICollection<string> DropIgnoresFields { get; set; }

        public static ValidationContext Default =>
            new ValidationContext();

        public static ValidationContext Strict =>
            new ValidationContext { IsStrict = true };
    }

    // ============================================================
    // 5. Full operation report
    // ============================================================

    /// <summary>
    /// Full validation report for a single operation or a set of entities.
    /// class because it is created once and passed by reference.
    /// </summary>
    public class ValidationReport
    {
        // --- Properties ---
        public string OperationName { get; }
        public DateTime StartedAt { get; } = DateTime.UtcNow;
        public DateTime? CompletedAt { get; private set; }

        public IReadOnlyList<ValidationResult> Results => _results;

        // --- Computed properties ---
        public bool IsValid =>
            !_results.Any(r => !r.IsValid && r.Severity >= ValidationSeverity.Error);

        public bool HasCritical =>
            _results.Any(r => r.Severity == ValidationSeverity.Critical);

        public int ErrorCount =>
            _results.Count(r => !r.IsValid && r.Severity >= ValidationSeverity.Error);

        public int WarningCount =>
            _results.Count(r => r.Severity == ValidationSeverity.Warning);

        public TimeSpan? Duration =>
            CompletedAt.HasValue ? CompletedAt.Value - StartedAt : (TimeSpan?)null;

        // --- Internal state ---
        private readonly List<ValidationResult> _results = new List<ValidationResult>();

        // --- Constructor ---
        public ValidationReport(string operationName = "Validation")
        {
            OperationName = string.IsNullOrWhiteSpace(operationName)
                ? "Validation" : operationName;
        }

        // --- Adding results ---

        public void Add(ValidationResult result)
        {
            _results.Add(result);
        }

        public void AddRange(IEnumerable<ValidationResult> results)
        {
            if (results == null) return;
            _results.AddRange(results);
        }

        public void Complete()
        {
            CompletedAt = DateTime.UtcNow;
        }

        // --- Extracting results ---

        public IEnumerable<ValidationResult> GetErrors() =>
            _results.Where(r => !r.IsValid && r.Severity >= ValidationSeverity.Error);

        public IEnumerable<ValidationResult> GetWarnings() =>
            _results.Where(r => r.Severity == ValidationSeverity.Warning);

        public IEnumerable<ValidationResult> GetCriticals() =>
            _results.Where(r => r.Severity == ValidationSeverity.Critical);

        public IEnumerable<ValidationResult> GetByField(string fieldName) =>
            _results.Where(r => string.Equals(r.FieldName, fieldName,
                StringComparison.OrdinalIgnoreCase));

        // --- Summary ---

        /// <summary>
        /// Example: "[Sync] ✅ Valid | Errors: 0 | Warnings: 2 | Duration: 5ms"
        /// </summary>
        public override string ToString()
        {
            string status = IsValid ? "✅ Valid" : "❌ Invalid";
            string duration = Duration.HasValue
                ? $"{Duration.Value.TotalMilliseconds:F0}ms"
                : "In Progress";

            return $"[{OperationName}] {status} | " +
                   $"Errors: {ErrorCount} | " +
                   $"Warnings: {WarningCount} | " +
                   $"Duration: {duration}";
        }
    }

}