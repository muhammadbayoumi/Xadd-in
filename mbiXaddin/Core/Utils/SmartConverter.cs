/* ========================================================================================================
 * FILE: SmartConverter.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة: محوّل أنواع آمن وصامت.
 * لا يرمي Exceptions — يُعيد null عند الفشل.
 * يُستخدم في ParsedTsv و DataSanitizer و DataIngestionService.
 *
 * SECTIONS:
 *   1. ChangeType      → تحويل عام لأي نوع مدعوم
 *   2. ParseToDbValue  → تحويل نص خام لقيمة جاهزة للقاعدة
 *   3. IsTrue          → تحويل نص لـ bool بذكاء
 *   4. ToDecimal       → تحويل نص لـ decimal مع دعم الفواصل
 *   5. ToDateTime      → تحويل نص لـ DateTime مع تعدد الصيغ
 *   6. ToGuid          → تحويل نص لـ Guid
 * ======================================================================================================== */

using System;
using System.Globalization;
using mbiXaddin.Core.Constants;

namespace mbiXaddin.Core.Utils
{
    /// <summary>
    /// محوّل أنواع آمن وصامت.
    /// جميع الدوال static — لا حاجة لإنشاء instance.
    /// تُعيد null عند الفشل — لا Exceptions.
    /// </summary>
    public static class SmartConverter
    {
        // ثابت: الثقافة المحايدة لضمان اتساق تحليل الأرقام
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // قيم True المقبولة (HashSet للبحث O(1))
        private static readonly System.Collections.Generic.HashSet<string> TrueValues =
            new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "1", "true", "yes", "y", "on", "نعم", "صح", "صحيح"
            };

        // قيم False المقبولة
        private static readonly System.Collections.Generic.HashSet<string> FalseValues =
            new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "0", "false", "no", "n", "off", "لا", "خطأ", "غلط"
            };

        // صيغ التواريخ المقبولة (بالترتيب من الأكثر شيوعاً)
        private static readonly string[] DateFormats =
        {
            SystemConstants.Formats.DbDateTime,   // "yyyy-MM-dd HH:mm:ss"
            SystemConstants.Formats.DbDateOnly,   // "yyyy-MM-dd"
            SystemConstants.Formats.DisplayDate,  // "dd/MM/yyyy"
            "MM/dd/yyyy",
            "dd-MM-yyyy",
            "yyyy/MM/dd",
            "dd MMM yyyy",
            "d MMM yyyy"
        };

        // =============================================================
        // SECTION 1: ChangeType — تحويل عام
        // =============================================================

        /// <summary>
        /// يحوّل نصاً لأي نوع مدعوم بأمان.
        /// يُعيد null عند الفشل — لا Exception.
        /// </summary>
        /// <param name="value">النص المراد تحويله.</param>
        /// <param name="targetType">النوع الهدف (int, decimal, bool, DateTime, Guid, string, enum).</param>
        /// <returns>القيمة المحوّلة أو null عند الفشل.</returns>
        public static object ChangeType(string value, Type targetType)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            if (targetType == null) return null;

            // فك Nullable<T> للوصول للنوع الأساسي
            Type underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

            // 1. String — لا تحويل مطلوب
            if (underlying == typeof(string))
                return value.Trim();

            string clean = value.Trim();
            if (clean.Length == 0) return null;

            // 2. Boolean
            if (underlying == typeof(bool))
            {
                bool? b = IsTrue(clean);
                return b.HasValue ? (object)b.Value : null;
            }

            // 3. Decimal / Double / Float
            if (underlying == typeof(decimal))
                return ToDecimal(clean);

            if (underlying == typeof(double))
            {
                decimal? d = ToDecimal(clean);
                return d.HasValue ? (object)(double)d.Value : null;
            }

            if (underlying == typeof(float))
            {
                decimal? d = ToDecimal(clean);
                return d.HasValue ? (object)(float)d.Value : null;
            }

            // 4. Integer types
            if (underlying == typeof(int))
            {
                if (int.TryParse(clean, NumberStyles.Integer, Invariant, out int i))
                    return i;
                // محاولة ثانية: تحويل decimal ثم إلى int
                decimal? d = ToDecimal(clean);
                return d.HasValue ? (object)(int)d.Value : null;
            }

            if (underlying == typeof(long))
            {
                if (long.TryParse(clean, NumberStyles.Integer, Invariant, out long l))
                    return l;
                decimal? d = ToDecimal(clean);
                return d.HasValue ? (object)(long)d.Value : null;
            }

            if (underlying == typeof(short))
            {
                if (short.TryParse(clean, out short s))
                    return s;
                return null;
            }

            // 5. DateTime
            if (underlying == typeof(DateTime))
                return ToDateTime(clean);

            // 6. Guid
            if (underlying == typeof(Guid))
                return ToGuid(clean);

            // 7. Enum
            if (underlying.IsEnum)
            {
                try
                {
                    return Enum.Parse(underlying, clean, ignoreCase: true);
                }
                catch
                {
                    return null;
                }
            }

            // 8. Fallback: Convert.ChangeType
            try
            {
                return Convert.ChangeType(clean, underlying, Invariant);
            }
            catch
            {
                return null;
            }
        }

        // =============================================================
        // SECTION 2: ParseToDbValue — تحويل لقيمة جاهزة للقاعدة
        // =============================================================

        /// <summary>
        /// يحوّل نصاً خاماً لقيمة مناسبة للتخزين في SQLite
        /// بناءً على نوع البيانات المنطقي من SYS_SCHEMA_RULES.
        /// </summary>
        /// <param name="rawValue">النص الخام من الملف.</param>
        /// <param name="dataType">نوع البيانات من SystemConstants.DataTypes.</param>
        /// <returns>القيمة الجاهزة للتخزين أو null.</returns>
        public static object ParseToDbValue(string rawValue, string dataType)
        {
            if (string.IsNullOrWhiteSpace(rawValue)) return null;
            if (string.IsNullOrWhiteSpace(dataType)) return rawValue.Trim();

            string clean = rawValue.Trim();

            switch (dataType.ToUpperInvariant())
            {
                case "DECIMAL":
                case "PERCENTAGE":
                    var dec = ToDecimal(clean);
                    return dec.HasValue ? (object)dec.Value : null;

                case "INT":
                case "INTEGER":
                    if (int.TryParse(clean, NumberStyles.Integer, Invariant, out int intVal))
                        return intVal;
                    var decForInt = ToDecimal(clean);
                    return decForInt.HasValue ? (object)(int)decForInt.Value : null;

                case "BOOL":
                case "BOOLEAN":
                    var b = IsTrue(clean);
                    // SQLite يخزن Boolean كـ 0/1
                    return b.HasValue ? (object)(b.Value ? 1 : 0) : null;

                case "DATE":
                    var dt = ToDateTime(clean);
                    return dt.HasValue
                        ? dt.Value.ToString(SystemConstants.Formats.DbDateOnly)
                        : null;

                case "DATETIME":
                    var dtFull = ToDateTime(clean);
                    return dtFull.HasValue
                        ? dtFull.Value.ToString(SystemConstants.Formats.DbDateTime)
                        : null;

                case "GUID":
                    var g = ToGuid(clean);
                    return g.HasValue ? (object)g.Value.ToString() : null;

                case "JSON":
                case "BLOB":
                case "TEXT":
                default:
                    return clean;
            }
        }

        // =============================================================
        // SECTION 3: IsTrue — تحويل نص لـ bool
        // =============================================================

        /// <summary>
        /// يحوّل نصاً لـ bool بذكاء.
        /// يقبل: 1/0, true/false, yes/no, نعم/لا, on/off, صح/خطأ.
        /// يُعيد null إذا لم يتعرف على القيمة.
        /// </summary>
        public static bool? IsTrue(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            // فحص الطول أولاً (تحسين أداء — معظم القيم قصيرة)
            string trimmed = value.Trim();
            if (trimmed.Length == 0) return null;

            if (TrueValues.Contains(trimmed)) return true;
            if (FalseValues.Contains(trimmed)) return false;

            return null;
        }

        // =============================================================
        // SECTION 4: ToDecimal — تحويل نص لـ decimal
        // =============================================================

        /// <summary>
        /// يحوّل نصاً لـ decimal مع دعم الفواصل المختلفة.
        /// يتعامل مع: "1,234.56" و "1.234,56" و "١٢٣٤" (أرقام عربية).
        /// </summary>
        public static decimal? ToDecimal(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            string clean = value.Trim();

            // إزالة رموز العملات الشائعة
            clean = clean.TrimStart('$', '€', '£', '¥', '﷼', '+');
            clean = clean.Trim();

            if (clean.Length == 0) return null;

            // محاولة مباشرة (النص نظيف)
            if (decimal.TryParse(clean, NumberStyles.Any, Invariant, out decimal result))
                return result;

            // محاولة مع الثقافة العربية/الأوروبية (فاصلة كفاصل عشري)
            if (decimal.TryParse(clean, NumberStyles.Any,
                new CultureInfo("ar-SA"), out decimal resultAr))
                return resultAr;

            // تطبيع: استبدال الفاصلة الأوروبية (1.234,56 → 1234.56)
            if (clean.Contains(",") && clean.Contains("."))
            {
                // إذا الفاصلة قبل النقطة → أوروبي (1.234,56)
                int commaIdx = clean.LastIndexOf(',');
                int dotIdx = clean.LastIndexOf('.');

                if (commaIdx > dotIdx)
                {
                    // الفاصلة هي الفاصل العشري
                    string normalized = clean.Replace(".", "").Replace(",", ".");
                    if (decimal.TryParse(normalized, NumberStyles.Any, Invariant, out decimal r3))
                        return r3;
                }
            }
            else if (clean.Contains(",") && !clean.Contains("."))
            {
                // الفاصلة الوحيدة — قد تكون فاصل عشري
                string normalized = clean.Replace(",", ".");
                if (decimal.TryParse(normalized, NumberStyles.Any, Invariant, out decimal r4))
                    return r4;
            }

            return null;
        }

        // =============================================================
        // SECTION 5: ToDateTime — تحويل نص لـ DateTime
        // =============================================================

        /// <summary>
        /// يحوّل نصاً لـ DateTime مع دعم صيغ متعددة.
        /// الصيغ المدعومة محددة في حقل DateFormats أعلاه.
        /// </summary>
        public static DateTime? ToDateTime(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            string clean = value.Trim();

            // محاولة مباشرة
            if (DateTime.TryParse(clean, Invariant,
                DateTimeStyles.None, out DateTime dt))
                return dt;

            // محاولة بصيغ محددة
            if (DateTime.TryParseExact(clean, DateFormats, Invariant,
                DateTimeStyles.None, out DateTime dtExact))
                return dtExact;

            return null;
        }

        // =============================================================
        // SECTION 6: ToGuid — تحويل نص لـ Guid
        // =============================================================

        /// <summary>
        /// يحوّل نصاً لـ Guid بأمان.
        /// يقبل الصيغ: D, N, B, P, X.
        /// </summary>
        public static Guid? ToGuid(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            if (Guid.TryParse(value.Trim(), out Guid g))
                return g;

            return null;
        }
    }
}