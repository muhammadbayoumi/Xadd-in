/* ========================================================================================================
 * FILE: Validation.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * المكونات:
 *   1. ValidationSeverity      → enum: درجة الخطورة
 *   2. ValidationResult        → struct: نتيجة حقل واحد (لا Heap allocation)
 *   3. IValidatableEntity      → interface: عقد التحقق لكل كيان
 *   4. ValidationContext       → class: سياق التحقق (صرامة، توقف عند الحرج)
 *   5. ValidationReport        → class: تقرير عملية تحقق كاملة
 *   6. BatchValidationSummary  → class: ملخص تحقق جماعي على آلاف الكيانات
 *
 * القاعدة:
 *   ValidationResult  = نتيجة حقل واحد   (struct — خفيفة)
 *   ValidationReport  = نتيجة عملية كاملة (class — تُمرَّر بالمرجع)
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Constants;

namespace mbiXaddin.Core.Validation
{
    // ============================================================
    // 1. درجة الخطورة
    // ============================================================

    /// <summary>
    /// درجة خطورة نتيجة التحقق.
    /// الترتيب مهم: كل قيمة أعلى من السابقة في الخطورة.
    /// </summary>
    public enum ValidationSeverity
    {
        /// <summary>معلومة — لا تأثير على العملية.</summary>
        Info = 0,

        /// <summary>تحذير — العملية تكمل لكن يُنصح بالمراجعة.</summary>
        Warning = 1,

        /// <summary>خطأ — البيانات غير صالحة لكن يمكن المتابعة مع الحذر.</summary>
        Error = 2,

        /// <summary>حرج — يوقف العملية كلياً.</summary>
        Critical = 3
    }

    // ============================================================
    // 2. نتيجة حقل واحد (struct — خفيفة الوزن)
    // ============================================================

    /// <summary>
    /// نتيجة التحقق على حقل واحد.
    /// struct لأنها تُنشأ بالآلاف — لا Heap allocation.
    /// </summary>
    public struct ValidationResult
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

        /// <summary>نتيجة ناجحة.</summary>
        public static ValidationResult Ok() =>
            new ValidationResult(true, ValidationSeverity.Info,
                string.Empty, string.Empty, string.Empty);

        /// <summary>تحذير — العملية تكمل.</summary>
        public static ValidationResult Warn(string fieldName, string message,
            string errorCode = SystemConstants.ErrorCodes.InvalidFormat) =>
            new ValidationResult(false, ValidationSeverity.Warning,
                errorCode, message, fieldName);

        /// <summary>خطأ — البيانات غير صالحة.</summary>
        public static ValidationResult Fail(string fieldName, string message,
            string errorCode = SystemConstants.ErrorCodes.InvalidFormat) =>
            new ValidationResult(false, ValidationSeverity.Error,
                errorCode, message, fieldName);

        /// <summary>خطأ حرج — يوقف العملية.</summary>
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
    // 3. عقد التحقق
    // ============================================================

    /// <summary>
    /// كل كيان يريد دعم التحقق يُنفِّذ هذه الواجهة.
    /// </summary>
    public interface IValidatableEntity
    {
        /// <summary>
        /// يُجري التحقق الكامل على حقول الكيان.
        /// نتيجة فارغة = كل شيء صحيح.
        /// </summary>
        IEnumerable<ValidationResult> Validate();
    }

    // ============================================================
    // 4. سياق التحقق
    // ============================================================

    /// <summary>
    /// معلومات إضافية تُمرَّر للـ ValidationOrchestrator.
    /// </summary>
    public class ValidationContext
    {
        /// <summary>هل نعامل التحذيرات كأخطاء؟</summary>
        public bool IsStrict { get; set; } = false;

        /// <summary>هل نوقف عند أول خطأ حرج؟</summary>
        public bool StopOnCritical { get; set; } = true;

        /// <summary>اسم العملية الحالية للتسجيل في اللوج.</summary>
        public string OperationName { get; set; } = "Validation";

        public static ValidationContext Default =>
            new ValidationContext();

        public static ValidationContext Strict =>
            new ValidationContext { IsStrict = true };
    }

    // ============================================================
    // 5. تقرير العملية الكاملة
    // ============================================================

    /// <summary>
    /// تقرير تحقق كامل لعملية واحدة أو مجموعة كيانات.
    /// class لأنه يُنشأ مرة واحدة ويُمرَّر بالمرجع.
    /// </summary>
    public class ValidationReport
    {
        // --- الخصائص ---
        public string OperationName { get; }
        public DateTime StartedAt { get; } = DateTime.UtcNow;
        public DateTime? CompletedAt { get; private set; }

        public IReadOnlyList<ValidationResult> Results => _results;

        // --- الخصائص المحسوبة ---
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

        // --- الحالة الداخلية ---
        private readonly List<ValidationResult> _results = new List<ValidationResult>();

        // --- Constructor ---
        public ValidationReport(string operationName = "Validation")
        {
            OperationName = string.IsNullOrWhiteSpace(operationName)
                ? "Validation" : operationName;
        }

        // --- إضافة النتائج ---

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

        // --- استخراج النتائج ---

        public IEnumerable<ValidationResult> GetErrors() =>
            _results.Where(r => !r.IsValid && r.Severity >= ValidationSeverity.Error);

        public IEnumerable<ValidationResult> GetWarnings() =>
            _results.Where(r => r.Severity == ValidationSeverity.Warning);

        public IEnumerable<ValidationResult> GetCriticals() =>
            _results.Where(r => r.Severity == ValidationSeverity.Critical);

        public IEnumerable<ValidationResult> GetByField(string fieldName) =>
            _results.Where(r => string.Equals(r.FieldName, fieldName,
                StringComparison.OrdinalIgnoreCase));

        // --- ملخص ---

        /// <summary>
        /// مثال: "[Sync] ✅ Valid | Errors: 0 | Warnings: 2 | Duration: 5ms"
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

    // ============================================================
    // 6. ملخص التحقق الجماعي
    // ============================================================

    /// <summary>
    /// ملخص عملية تحقق على مجموعة كيانات (Batch).
    /// يُستخدم في DataIngestionService عند معالجة آلاف الصفوف.
    /// </summary>
    public class BatchValidationSummary
    {
        public int TotalChecked { get; private set; }
        public int ValidCount { get; private set; }
        public int InvalidCount { get; private set; }
        public int WarnCount { get; private set; }

        /// <summary>أسماء الحقول الأكثر فشلاً (للتشخيص السريع).</summary>
        public Dictionary<string, int> FailuresByField { get; } =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        /// <summary>هل النتيجة مقبولة للإدراج في قاعدة البيانات؟</summary>
        public bool IsAcceptable => InvalidCount == 0;

        /// <summary>إضافة تقرير كيان واحد للملخص.</summary>
        public void Absorb(ValidationReport report)
        {
            if (report == null) return;

            TotalChecked++;

            if (report.HasCritical || report.ErrorCount > 0)
            {
                InvalidCount++;
                foreach (var err in report.GetErrors())
                {
                    if (string.IsNullOrEmpty(err.FieldName)) continue;
                    if (FailuresByField.ContainsKey(err.FieldName))
                        FailuresByField[err.FieldName]++;
                    else
                        FailuresByField[err.FieldName] = 1;
                }
            }
            else if (report.WarningCount > 0)
            {
                WarnCount++;
                ValidCount++;
            }
            else
            {
                ValidCount++;
            }
        }

        public override string ToString() =>
            $"Batch: Total={TotalChecked} | " +
            $"Valid={ValidCount} | " +
            $"Invalid={InvalidCount} | " +
            $"Warnings={WarnCount}";
    }
}