/* ========================================================================================================
 * FILE: SmartConverter.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * Philosophy: a safe and silent type converter.
 * Does not throw Exceptions — returns null on failure.
 * Used in ParsedTsv, DataSanitizer, and DataIngestionService.
 *
 * SECTIONS:
 *   1. NormalizeNumericString  → Normalizes Arabic/Indic digits and financial symbols
 *   2. ChangeType              → General conversion to any supported type
 *   3. ParseToDbValue          → Converts raw text to a database-ready value
 *   4. IsTrue                  → Smartly converts text to bool
 *   5. ToDecimal               → Converts text to decimal with separator and Arabic-digit support
 *   6. ToDateTime              → Converts text to DateTime with multiple formats
 *   7. ToGuid                  → Converts text to Guid
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using mbiXaddin.Core.Constants;

namespace mbiXaddin.Core.Utils
{
    /// <summary>
    /// A safe and silent type converter.
    /// All methods are static — no need to create an instance.
    /// Returns null on failure — no Exceptions.
    /// </summary>
    public static class SmartConverter
    {
        // Constant: the invariant culture to ensure consistent number parsing
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // Cached ar-SA culture for the last-chance decimal parse (step 5). Constructed once instead of per
        // call: the constructor overload is kept (useUserOverride:true) so parsing behaviour is unchanged.
        private static readonly CultureInfo ArabicSa = new CultureInfo("ar-SA");

        // Accepted True values (HashSet for O(1) lookup)
        private static readonly System.Collections.Generic.HashSet<string> TrueValues =
            new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "1", "true", "yes", "y", "on", "نعم", "صح", "صحيح"
            };

        // Accepted False values
        private static readonly System.Collections.Generic.HashSet<string> FalseValues =
            new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "0", "false", "no", "n", "off", "لا", "خطأ", "غلط"
            };

        // Accepted date formats (ordered from most to least common)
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
        // SECTION 1: NormalizeNumericString — Number normalization
        // =============================================================

        /// <summary>
        /// Converts Arabic/Indic digits (٠١٢٣٤٥٦٧٨٩) to English digits (0123456789).
        /// Removes currency symbols and extra whitespace.
        /// Unifies the Arabic separators (٫ ٬) to the standard form (. ,).
        /// </summary>
        /// <param name="value">The text to normalize.</param>
        /// <returns>A unified numeric string ready for parsing.</returns>
        private static string NormalizeNumericString(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;

            // Remove common currency symbols first
            value = value.Trim().TrimStart('$', '€', '£', '¥', '﷼', '+').Trim();

            var sb = new StringBuilder(value.Length);

            foreach (char c in value)
            {
                if (char.IsDigit(c))
                {
                    // char.GetNumericValue returns double — we convert it to int to ensure precision
                    sb.Append((int)char.GetNumericValue(c));
                }
                else if (c == '.' || c == ',' || c == '-' || c == '٫' || c == '٬')
                {
                    sb.Append(c);
                }
                // We ignore any other character (spaces, symbols, etc.)
            }

            // Unify the Arabic separators to the standard form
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
        // SECTION 2: ChangeType — General conversion
        // =============================================================

        /// <summary>
        /// Safely converts text to any supported type.
        /// Returns null on failure — no Exception.
        /// </summary>
        /// <param name="value">The text to convert.</param>
        /// <param name="targetType">The target type (int, decimal, bool, DateTime, Guid, string, enum).</param>
        /// <returns>The converted value or null on failure.</returns>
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

            // Unwrap Nullable<T> to reach the underlying type
            Type underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

            // 1. String — no conversion required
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
        // SECTION 3: ParseToDbValue — Conversion to a database-ready value
        // =============================================================

        /// <summary>
        /// Converts raw text to a value suitable for storage in SQLite
        /// based on the logical data type from SYS_SCHEMA_RULES.
        /// </summary>
        /// <param name="rawValue">The raw text from the file.</param>
        /// <param name="dataType">The data type from SystemConstants.DataTypes.</param>
        /// <returns>The value ready for storage or null.</returns>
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
            // SQLite stores Boolean as 0/1
            return b.HasValue ? (object)(b.Value ? 1 : 0) : null;
        }

        // =============================================================
        // SECTION 4: IsTrue — Convert text to bool
        // =============================================================

        /// <summary>
        /// Smartly converts text to bool.
        /// Accepts: 1/0, true/false, yes/no, نعم/لا, on/off, صح/خطأ.
        /// Returns null if the value is not recognized.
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
        // SECTION 5: ToDecimal — Convert text to decimal
        // =============================================================

        /// <summary>
        /// Converts text to decimal with full support for:
        /// - Arabic/Indic digits: ١٢٣٤ → 1234
        /// - European separators: 1.234,56 → 1234.56
        /// - English separators: 1,234.56 → 1234.56
        /// - Currency symbols: ﷼ 1,200 → 1200
        /// - Comma as a thousands separator: 1,200 → 1200 (not 1.2)
        /// </summary>
        public static decimal? ToDecimal(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            // Step 1: Normalize Arabic digits and remove currency symbols
            string clean = NormalizeNumericString(value);
            if (string.IsNullOrEmpty(clean)) return null;

            // Step 2: Direct attempt (the text is already clean)
            if (decimal.TryParse(clean, NumberStyles.Any, Invariant, out decimal result))
                return result;

            // Step 3: Handle mixed separators (dot + comma together)
            if (clean.Contains(",") && clean.Contains("."))
            {
                int commaIdx = clean.LastIndexOf(',');
                int dotIdx = clean.LastIndexOf('.');

                if (commaIdx > dotIdx)
                {
                    // The comma is the decimal separator (European pattern: 1.234,56)
                    string normalized = clean.Replace(".", "").Replace(",", ".");
                    if (decimal.TryParse(normalized, NumberStyles.Any, Invariant, out decimal r1))
                        return r1;
                }
                else
                {
                    // The dot is the decimal separator (English pattern: 1,234.56)
                    string normalized = clean.Replace(",", "");
                    if (decimal.TryParse(normalized, NumberStyles.Any, Invariant, out decimal r2))
                        return r2;
                }
            }
            // Step 4: Single comma — we decide whether it is thousands or decimal
            else if (clean.Contains(",") && !clean.Contains("."))
            {
                int commaIdx = clean.IndexOf(',');
                int digitsAfter = clean.Length - commaIdx - 1;

                if (digitsAfter == 3)
                {
                    // Most likely a thousands separator (e.g. 1,200) → we remove it
                    string asThousands = clean.Replace(",", "");
                    if (decimal.TryParse(asThousands, NumberStyles.Any, Invariant, out decimal r3))
                        return r3;
                }

                // It may be a decimal separator (e.g. 3,14) → we replace it with a dot
                string asDecimal = clean.Replace(",", ".");
                if (decimal.TryParse(asDecimal, NumberStyles.Any, Invariant, out decimal r4))
                    return r4;
            }

            // Step 5: Last attempt with the Arabic culture
            if (decimal.TryParse(clean, NumberStyles.Any, ArabicSa, out decimal resultAr))
                return resultAr;

            return null;
        }

        // =============================================================
        // SECTION 6: ToDateTime — Convert text to DateTime
        // =============================================================

        /// <summary>
        /// Converts text to DateTime with support for multiple formats and Arabic digits.
        /// The supported formats are defined in the DateFormats field above.
        /// </summary>
        public static DateTime? ToDateTime(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            // Normalize Arabic digits in the date (e.g. ٢٠٢٥-٠١-٠١) — without removing date separators (/ : space)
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
        // SECTION 7: ToGuid — Convert text to Guid
        // =============================================================

        /// <summary>
        /// Safely converts text to Guid.
        /// Accepts the formats: D, N, B, P, X.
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