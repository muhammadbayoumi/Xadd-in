using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities; // للوصول إلى SqlDataType المحدث

namespace mbiXaddin.Core.Utils
{
    /// <summary>
    /// [THE INTERPRETER]: المترجم الذكي المسؤول عن تحويل النصوص الخام إلى قيم برمجية مهيكلة.
    /// متوافق مع C# 7.3 وبيئة VSTO لضمان استقرار 100% على كافة الأجهزة.
    /// </summary>
    public static class SmartConverter
    {
        private static readonly CultureInfo _culture = CultureInfo.InvariantCulture;

        // ==============================================================================
        // SECTION 1: DATABASE CONVERSION (String -> SqlDataType)
        // ==============================================================================

        /// <summary>
        /// يحول النص القادم من إكسيل إلى كائن (Object) متوافق مع نوع البيانات المستهدف في SQL.
        /// </summary>
        public static object ParseToDbValue(string rawValue, SqlDataType targetType)
        {
            if (string.IsNullOrWhiteSpace(rawValue)) return null;

            // تحسين الأداء: تنظيف المسافات مرة واحدة فقط في البداية
            string v = rawValue.Trim();

            switch (targetType)
            {
                case SqlDataType.INTEGER:
                    long lRes;
                    if (long.TryParse(v, NumberStyles.Integer, _culture, out lRes)) return lRes;

                    // دعم ملفات إكسيل التي ترسل الأرقام كـ "1.0"
                    double dInt;
                    if (double.TryParse(v, NumberStyles.Float | NumberStyles.AllowThousands, _culture, out dInt)) return (long)dInt;

                    return IsTrueInternal(v) ? 1L : 0L;

                case SqlDataType.DECIMAL:
                case SqlDataType.PERCENTAGE:
                    decimal dDec;
                    if (decimal.TryParse(v, NumberStyles.Number, _culture, out dDec)) return dDec;
                    return 0.0m;

                case SqlDataType.DOUBLE:
                    double dDouble;
                    if (double.TryParse(v, NumberStyles.Float | NumberStyles.AllowThousands, _culture, out dDouble)) return dDouble;
                    return 0.0d;

                case SqlDataType.BOOLEAN:
                    // تخزين القيم المنطقية كـ 0 أو 1 لضمان التوافق مع SQLite والأنظمة الأخرى
                    return IsTrueInternal(v) ? 1L : 0L;

                case SqlDataType.DATETIME:
                    // 1. محاولة الصيغة الموحدة للنظام أولاً (أسرع)
                    DateTime dtExact;
                    if (DateTime.TryParseExact(v, SystemConstants.Formats.DbDateTime, _culture, DateTimeStyles.None, out dtExact))
                        return dtExact;

                    // 2. محاولة الصيغة العامة (في حال أدخل المستخدم تاريخاً يدوياً)
                    DateTime dt;
                    if (DateTime.TryParse(v, _culture, DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeLocal, out dt))
                        return dt;

                    return null;

                case SqlDataType.GUID:
                    Guid g;
                    if (Guid.TryParse(v, out g)) return g.ToString().ToUpperInvariant();
                    return null;

                case SqlDataType.JSON:
                case SqlDataType.TEXT:
                default:
                    return v;
            }
        }

        // ==============================================================================
        // SECTION 2: BOOLEAN LOGIC (محرك المنطق السريع)
        // ==============================================================================

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsTrue(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            return IsTrueInternal(value.Trim());
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsTrueInternal(string v)
        {
            // تحسين الأداء: الفحص حسب الطول هو الأسرع
            if (v.Length == 0 || v.Length > 5) return false;

            // فحص الأرقام (1 = True)
            if (v.Length == 1 && v[0] == '1') return true;

            // فحص الكلمات الشائعة (OrdinalIgnoreCase يضمن السرعة والدقة)
            return string.Equals(v, "TRUE", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(v, "YES", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(v, "ON", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(v, "Y", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(v, "T", StringComparison.OrdinalIgnoreCase);
        }

        // ==============================================================================
        // SECTION 3: REFLECTION CONVERSION (التحويل الديناميكي للأوبجكت)
        // ==============================================================================

        /// <summary>
        /// يحول القيمة من نوع إلى نوع آخر برمجياً (Mapping Helper).
        /// </summary>
        public static object ChangeType(object value, Type conversionType)
        {
            if (value == null || value == DBNull.Value) return null;

            // 1. التعامل مع الأنواع القابلة للفراغ Nullable<T>
            Type tempType = Nullable.GetUnderlyingType(conversionType);
            Type underlyingType = tempType != null ? tempType : conversionType;

            // 2. التعامل المطور مع الـ Enums
            if (underlyingType.IsEnum)
            {
                // إذا كانت القيمة رقماً، حولها مباشرة (أسرع بـ 10 أضعاف)
                if (value is int || value is long || value is byte || value is short)
                    return Enum.ToObject(underlyingType, value);

                string s = value as string;
                if (s != null)
                {
                    if (string.IsNullOrWhiteSpace(s)) return null;

                    // حاول تحويل النص إلى رقم أولاً ("10" -> 10 -> Enum)
                    long lVal;
                    if (long.TryParse(s, NumberStyles.Integer, _culture, out lVal))
                        return Enum.ToObject(underlyingType, lVal);

                    // إذا فشل، حاول التحويل كنص ("Premium" -> Enum)
                    try { return Enum.Parse(underlyingType, s, true); }
                    catch { return null; }
                }
            }

            // 3. التعامل مع الـ Guid
            if (underlyingType == typeof(Guid))
            {
                Guid g;
                if (Guid.TryParse(value.ToString(), out g)) return g;
                return Guid.Empty;
            }

            // 4. التحويل القياسي لـ .NET
            try { return Convert.ChangeType(value, underlyingType, _culture); }
            catch { return null; }
        }
    }

    /// <summary>
    /// حقيبة مغلفة لنتائج العمليات (مثل التحويل أو جلب البيانات).
    /// تمنع توقف البرنامج عند حدوث أخطاء وتوفر تقارير دقيقة.
    /// </summary>
    public struct ConversionResult<T>
    {
        public bool IsSuccess { get; private set; }
        public T Value { get; private set; }
        public string ErrorCode { get; private set; }
        public string Message { get; private set; }

        private ConversionResult(bool isSuccess, T value, string errorCode, string message)
        {
            IsSuccess = isSuccess;
            Value = value;
            ErrorCode = errorCode;
            Message = message;
        }

        public static ConversionResult<T> Success(T value)
        {
            return new ConversionResult<T>(true, value, null, null);
        }

        public static ConversionResult<T> Failure(string errorCode, string message)
        {
            return new ConversionResult<T>(false, default(T), errorCode, message);
        }

        // يسمح لك باستخدام النتيجة مباشرة في جملة if
        // مثال: if (result) { ... }
        public static implicit operator bool(ConversionResult<T> result)
        {
            return result.IsSuccess;
        }
    }
}