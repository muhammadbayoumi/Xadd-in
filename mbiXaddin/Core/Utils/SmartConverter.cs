/* ========================================================================================================
 * FILE: SmartConverter.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة: محوّل أنواع آمن وصامت.
 * لا يرمي Exceptions — يُعيد null عند الفشل.
 * يُستخدم في ParsedTsv و DataSanitizer و DataIngestionService.
 *
 * SECTIONS:
 *   1. NormalizeNumericString  → تطبيع الأرقام العربية/الهندية والرموز المالية
 *   2. ChangeType              → تحويل عام لأي نوع مدعوم
 *   3. ParseToDbValue          → تحويل نص خام لقيمة جاهزة للقاعدة
 *   4. IsTrue                  → تحويل نص لـ bool بذكاء
 *   5. ToDecimal               → تحويل نص لـ decimal مع دعم الفواصل والأرقام العربية
 *   6. ToDateTime              → تحويل نص لـ DateTime مع تعدد الصيغ
 *   7. ToGuid                  → تحويل نص لـ Guid
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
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

        // Cached ar-SA culture for the last-chance decimal parse (step 5). Constructed once instead of per
        // call: the constructor overload is kept (useUserOverride:true) so parsing behaviour is unchanged.
        private static readonly CultureInfo ArabicSa = new CultureInfo("ar-SA");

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
        // SECTION 1: NormalizeNumericString — تطبيع الأرقام
        // =============================================================

        /// <summary>
        /// يحول الأرقام العربية/الهندية (٠١٢٣٤٥٦٧٨٩) إلى أرقام إنجليزية (0123456789).
        /// يُزيل رموز العملات والمسافات الزائدة.
        /// يوحّد الفواصل العربية (٫ ٬) إلى الشكل القياسي (. ,).
        /// </summary>
        /// <param name="value">النص المراد تطبيعه.</param>
        /// <returns>نص رقمي موحّد جاهز للتحليل.</returns>
        private static string NormalizeNumericString(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;

            // إزالة رموز العملات الشائعة أولاً
            value = value.Trim().TrimStart('$', '€', '£', '¥', '﷼', '+').Trim();

            var sb = new StringBuilder(value.Length);

            foreach (char c in value)
            {
                if (char.IsDigit(c))
                {
                    // char.GetNumericValue يُعيد double — نحوّله لـ int لضمان الدقة
                    sb.Append((int)char.GetNumericValue(c));
                }
                else if (c == '.' || c == ',' || c == '-' || c == '٫' || c == '٬')
                {
                    sb.Append(c);
                }
                // نتجاهل أي رمز آخر (مسافات، رموز، إلخ)
            }

            // توحيد الفواصل العربية إلى الشكل القياسي
            return sb.ToString().Replace('٫', '.').Replace('٬', ',');
        }

        /// <summary>
        /// Converts Eastern-Arabic / Persian digits to ASCII digits, leaving every other character
        /// (date separators '/' '-' '.', spaces, ':') intact. Used by date parsing — unlike
        /// <see cref="NormalizeNumericString"/>, which strips '/' ':' and spaces and therefore
        /// silently broke every slash- or time-bearing date format (the "/" formats in DateFormats
        /// could never match, and DATETIME values lost their time component).
        /// </summary>
        private static string NormalizeDigitsOnly(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;

            var sb = new StringBuilder(value.Length);
            foreach (char c in value)
                sb.Append(char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c);
            return sb.ToString();
        }

        // =============================================================
        // SECTION 2: ChangeType — تحويل عام
        // =============================================================

        /// <summary>
        /// يحوّل نصاً لأي نوع مدعوم بأمان.
        /// يُعيد null عند الفشل — لا Exception.
        /// </summary>
        /// <param name="value">النص المراد تحويله.</param>
        /// <param name="targetType">النوع الهدف (int, decimal, bool, DateTime, Guid, string, enum).</param>
        /// <returns>القيمة المحوّلة أو null عند الفشل.</returns>
        // Exact-type value converters. String, enum, and the Convert.ChangeType fallback are
        // handled inline in ChangeType because they aren't keyed on an exact runtime Type.
        // Keyed on an exact Type, so entry order is irrelevant (matches are mutually exclusive).
        private static readonly Dictionary<Type, Func<string, object>> TypeConverters =
            new Dictionary<Type, Func<string, object>>
            {
                [typeof(bool)] = clean =>
                {
                    bool? b = IsTrue(clean);
                    return b.HasValue ? (object)b.Value : null;
                },
                [typeof(decimal)] = clean => ToDecimal(clean),
                [typeof(double)] = clean =>
                {
                    decimal? d = ToDecimal(clean);
                    return d.HasValue ? (object)(double)d.Value : null;
                },
                [typeof(float)] = clean =>
                {
                    decimal? d = ToDecimal(clean);
                    return d.HasValue ? (object)(float)d.Value : null;
                },
                [typeof(int)] = ParseIntObject,
                [typeof(long)] = clean =>
                {
                    string normalized = NormalizeNumericString(clean);
                    if (long.TryParse(normalized, NumberStyles.Integer, Invariant, out long l))
                        return l;
                    decimal? d = ToDecimal(clean);
                    return d.HasValue ? (object)(long)Math.Round(d.Value) : null;
                },
                [typeof(short)] = clean =>
                {
                    string normalized = NormalizeNumericString(clean);
                    return short.TryParse(normalized, out short s) ? (object)s : null;
                },
                [typeof(DateTime)] = clean => ToDateTime(clean),
                [typeof(Guid)] = clean => ToGuid(clean),
            };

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

            // 2-6. Exact-type conversions (bool, decimal/double/float, int/long/short,
            // DateTime, Guid) resolved via the dispatch table above.
            if (TypeConverters.TryGetValue(underlying, out var convert))
                return convert(clean);

            // 7. Enum — safe parse with null fallback.
            // Unlike TsvParser which adds NormalizeEnumAlias for Google Sheet metadata,
            // SmartConverter handles user data where exact enum values are expected.
            // The catch block safely returns null — property keeps its declared default.
            if (underlying.IsEnum)
            {
                try { return Enum.Parse(underlying, clean, ignoreCase: true); }
                catch { return null; }
            }
            // 8. Fallback: Convert.ChangeType
            try { return Convert.ChangeType(clean, underlying, Invariant); }
            catch { return null; }
        }

        // =============================================================
        // SECTION 3: ParseToDbValue — تحويل لقيمة جاهزة للقاعدة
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

            // DECIMAL/INT/BOOL/DATE/DATETIME/GUID via the dispatch table; JSON/BLOB/TEXT and any
            // unknown data type fall through to the raw trimmed text (the original default case).
            return DbValueConverters.TryGetValue(dataType, out var convert) ? convert(clean) : clean;
        }

        // DB-value converters keyed on SystemConstants.DataTypes (case-insensitive, matching the
        // original ToUpperInvariant switch). Types absent here map to raw text in ParseToDbValue.
        private static readonly Dictionary<string, Func<string, object>> DbValueConverters =
            new Dictionary<string, Func<string, object>>(StringComparer.OrdinalIgnoreCase)
            {
                ["DECIMAL"] = DecimalToDb,
                ["PERCENTAGE"] = DecimalToDb,
                ["NUMERIC"] = DecimalToDb,
                ["INT"] = ParseIntObject,
                ["INTEGER"] = ParseIntObject,
                ["BOOL"] = BoolToDb,
                ["BOOLEAN"] = BoolToDb,
                ["DATE"] = clean =>
                {
                    DateTime? dt = ToDateTime(clean);
                    return dt.HasValue ? dt.Value.ToString(SystemConstants.Formats.DbDateOnly) : null;
                },
                ["DATETIME"] = clean =>
                {
                    DateTime? dtFull = ToDateTime(clean);
                    return dtFull.HasValue ? dtFull.Value.ToString(SystemConstants.Formats.DbDateTime) : null;
                },
                ["GUID"] = clean =>
                {
                    Guid? g = ToGuid(clean);
                    return g.HasValue ? (object)g.Value.ToString() : null;
                },
            };

        private static object DecimalToDb(string clean)
        {
            decimal? dec = ToDecimal(clean);
            return dec.HasValue ? (object)dec.Value : null;
        }

        // Single string->int parse shared by the ChangeType typeof(int) converter and the ParseToDbValue
        // INT/INTEGER converters (DRY): normalize, integer TryParse, then a rounded-decimal fallback.
        private static object ParseIntObject(string clean)
        {
            string normalized = NormalizeNumericString(clean);
            if (int.TryParse(normalized, NumberStyles.Integer, Invariant, out int i))
                return i;
            decimal? d = ToDecimal(clean);
            return d.HasValue ? (object)(int)Math.Round(d.Value) : null;
        }

        private static object BoolToDb(string clean)
        {
            bool? b = IsTrue(clean);
            // SQLite يخزن Boolean كـ 0/1
            return b.HasValue ? (object)(b.Value ? 1 : 0) : null;
        }

        // =============================================================
        // SECTION 4: IsTrue — تحويل نص لـ bool
        // =============================================================

        /// <summary>
        /// يحوّل نصاً لـ bool بذكاء.
        /// يقبل: 1/0, true/false, yes/no, نعم/لا, on/off, صح/خطأ.
        /// يُعيد null إذا لم يتعرف على القيمة.
        /// </summary>
        public static bool? IsTrue(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            string trimmed = value.Trim();
            if (trimmed.Length == 0) return null;

            if (TrueValues.Contains(trimmed)) return true;
            if (FalseValues.Contains(trimmed)) return false;

            return null;
        }

        // =============================================================
        // SECTION 5: ToDecimal — تحويل نص لـ decimal
        // =============================================================

        /// <summary>
        /// يحوّل نصاً لـ decimal مع دعم كامل:
        /// - الأرقام العربية/الهندية: ١٢٣٤ → 1234
        /// - الفواصل الأوروبية: 1.234,56 → 1234.56
        /// - الفواصل الإنجليزية: 1,234.56 → 1234.56
        /// - رموز العملات: ﷼ 1,200 → 1200
        /// - الفاصلة كفاصل آلاف: 1,200 → 1200 (لا 1.2)
        /// </summary>
        public static decimal? ToDecimal(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            // الخطوة 1: تطبيع الأرقام العربية وإزالة رموز العملات
            string clean = NormalizeNumericString(value);
            if (string.IsNullOrEmpty(clean)) return null;

            // الخطوة 2: محاولة مباشرة (النص نظيف بالفعل)
            if (decimal.TryParse(clean, NumberStyles.Any, Invariant, out decimal result))
                return result;

            // الخطوة 3: معالجة الفواصل المختلطة (نقطة + فاصلة معاً)
            if (clean.Contains(",") && clean.Contains("."))
            {
                int commaIdx = clean.LastIndexOf(',');
                int dotIdx = clean.LastIndexOf('.');

                if (commaIdx > dotIdx)
                {
                    // الفاصلة هي الفاصل العشري (نمط أوروبي: 1.234,56)
                    string normalized = clean.Replace(".", "").Replace(",", ".");
                    if (decimal.TryParse(normalized, NumberStyles.Any, Invariant, out decimal r1))
                        return r1;
                }
                else
                {
                    // النقطة هي الفاصل العشري (نمط إنجليزي: 1,234.56)
                    string normalized = clean.Replace(",", "");
                    if (decimal.TryParse(normalized, NumberStyles.Any, Invariant, out decimal r2))
                        return r2;
                }
            }
            // الخطوة 4: فاصلة وحيدة — نقرر هل هي آلاف أم عشرية
            else if (clean.Contains(",") && !clean.Contains("."))
            {
                int commaIdx = clean.IndexOf(',');
                int digitsAfter = clean.Length - commaIdx - 1;

                if (digitsAfter == 3)
                {
                    // على الأرجح فاصل آلاف (مثل 1,200) → نحذفها
                    string asThousands = clean.Replace(",", "");
                    if (decimal.TryParse(asThousands, NumberStyles.Any, Invariant, out decimal r3))
                        return r3;
                }

                // قد تكون فاصلاً عشرياً (مثل 3,14) → نستبدلها بنقطة
                string asDecimal = clean.Replace(",", ".");
                if (decimal.TryParse(asDecimal, NumberStyles.Any, Invariant, out decimal r4))
                    return r4;
            }

            // الخطوة 5: محاولة أخيرة بالثقافة العربية
            if (decimal.TryParse(clean, NumberStyles.Any, ArabicSa, out decimal resultAr))
                return resultAr;

            return null;
        }

        // =============================================================
        // SECTION 6: ToDateTime — تحويل نص لـ DateTime
        // =============================================================

        /// <summary>
        /// يحوّل نصاً لـ DateTime مع دعم صيغ متعددة والأرقام العربية.
        /// الصيغ المدعومة محددة في حقل DateFormats أعلاه.
        /// </summary>
        public static DateTime? ToDateTime(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            // تطبيع الأرقام العربية في التاريخ (مثل ٢٠٢٥-٠١-٠١) — دون إزالة فواصل التاريخ (/ : مسافة)
            string clean = NormalizeDigitsOnly(value.Trim());
            if (string.IsNullOrEmpty(clean)) return null;

            // Try the explicit formats FIRST so the declared dd/MM-first priority in DateFormats wins.
            // The general invariant parse below is month-first and would otherwise read an ambiguous
            // "05/06/2025" (day <= 12) as MM/dd while "13/06/2025" (day > 12) falls through to dd/MM —
            // the same column parsed two different ways.
            if (DateTime.TryParseExact(clean, DateFormats, Invariant,
                DateTimeStyles.None, out DateTime dtExact))
                return dtExact;

            // Fall back to the general invariant parse for anything not covered by DateFormats
            // (e.g. ISO with a 'T' separator, full month names).
            if (DateTime.TryParse(clean, Invariant, DateTimeStyles.None, out DateTime dt))
                return dt;

            return null;
        }

        // =============================================================
        // SECTION 7: ToGuid — تحويل نص لـ Guid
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