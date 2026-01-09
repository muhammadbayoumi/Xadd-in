using System;
using System.Collections.Generic;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Licensing; // الربط مع نظام التراخيص الموحد

namespace mbiXaddin.Core.Validation
{
    #region Validation Enums (تصنيفات التحقق)

    public enum ValidationSeverity
    {
        Info,       // معلومة بسيطة
        Warning,    // تحذير (لا يوقف العملية)
        Error       // خطأ جسيم (يمنع الحفظ أو المعالجة)
    }

    public enum ValidationCategory
    {
        Data,       // خطأ في القيم (مثلاً سعر سالب)
        Schema,     // خطأ في الهيكل (مثلاً عمود مفقود)
        Security,   // خطأ في الصلاحيات (مثلاً باقة غير كافية)
        Logic       // خطأ في المنطق (مثلاً علاقة دائرية)
    }

    #endregion

    /// <summary>
    /// سياق التحقق: الحاوية التي تحمل معلومات البيئة المحيطة (المستخدم، التاريخ، الخيارات).
    /// متوافق مع C# 7.3.
    /// </summary>
    public class ValidationContext
    {
        public DateTime ReferenceDate { get; private set; }
        public LicenseTier UserTier { get; private set; }

        private readonly IDictionary<string, object> _options;

        public ValidationContext(LicenseTier userTier = LicenseTier.Free, DateTime? refDate = null)
        {
            UserTier = userTier;
            ReferenceDate = refDate.HasValue ? refDate.Value : DateTime.UtcNow;
            _options = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        }

        public void SetOption(string key, object value)
        {
            _options[key] = value;
        }

        public T GetOption<T>(string key, T defaultValue = default(T))
        {
            object value;
            if (_options.TryGetValue(key, out value) && value is T)
            {
                return (T)value;
            }
            return defaultValue;
        }

        public bool HasOption(string key)
        {
            return _options.ContainsKey(key);
        }
    }

    /// <summary>
    /// هيكل بيانات خفيف (Value Type) يصف نتيجة عملية الفحص بدقة.
    /// تم استبدال init بـ readonly properties ليتوافق مع C# 7.3.
    /// </summary>
    public struct ValidationResult
    {
        public bool IsValid { get { return Severity != ValidationSeverity.Error; } }
        public string Message { get; private set; }
        public string PropertyName { get; private set; }
        public object AttemptedValue { get; private set; }
        public ValidationSeverity Severity { get; private set; }
        public ValidationCategory Category { get; private set; }
        public string ErrorCode { get; private set; }

        public ValidationResult(
            string message,
            string propertyName,
            object attemptedValue,
            ValidationSeverity severity,
            ValidationCategory category,
            string errorCode)
        {
            Message = message;
            PropertyName = propertyName;
            AttemptedValue = attemptedValue;
            Severity = severity;
            Category = category;
            ErrorCode = errorCode;
        }

        // --- محرك الإنشاء السريع (Factory Methods) ---

        public static ValidationResult Error(string propName, object value, string message, string code = null, ValidationCategory category = ValidationCategory.Data)
        {
            return new ValidationResult(message, propName, value, ValidationSeverity.Error, category, code ?? SystemConstants.ErrorCodes.InvalidFormat);
        }

        public static ValidationResult Warning(string propName, object value, string message, string code = null, ValidationCategory category = ValidationCategory.Data)
        {
            return new ValidationResult(message, propName, value, ValidationSeverity.Warning, category, code);
        }

        public static ValidationResult Info(string propName, object value, string message, string code = null, ValidationCategory category = ValidationCategory.Data)
        {
            return new ValidationResult(message, propName, value, ValidationSeverity.Info, category, code);
        }

        public override string ToString()
        {
            return string.Format("[{0}] {1}: {2} (Code: {3})", Severity, PropertyName, Message, ErrorCode);
        }
    }

    /// <summary>
    /// الواجهة البرمجية الموحدة: أي كائن في النظام يريد أن يكون "قابلاً للفحص" يجب أن يرثها.
    /// </summary>
    public interface IValidatableEntity
    {
        IEnumerable<ValidationResult> Validate(ValidationContext context);
    }
}