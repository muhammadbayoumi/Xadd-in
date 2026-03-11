/* ========================================================================================================
 * FILE: DataSanitizer.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة: منفذ سلسلة التحويلات (TRANSFORM_CHAIN) الواردة من SYS_DATA_MAP.
 * يأخذ نصاً خاماً + سلسلة أوامر → يُعيد القيمة النظيفة.
 *
 * مثال:
 *   input:  "  1,234.56 $ "
 *   chain:  "TRIM|TO_DECIMAL"
 *   output: 1234.56 (decimal)
 *
 * SECTIONS:
 *   1. ApplyTransformChain  → المدخل الرئيسي: يُفكك السلسلة ويُطبق كل أمر
 *   2. ApplySingle          → يُطبق أمراً واحداً
 *   3. Transform Methods    → تنفيذ كل أمر على حدة
 *   4. SubstringConfig      → إعداد أمر SUBSTRING
 * ======================================================================================================== */

using System;
using System.Globalization;
using System.Text.RegularExpressions;
using mbiXaddin.Core.Constants;

namespace mbiXaddin.Core.Utils
{
    /// <summary>
    /// منفذ سلسلة التحويلات (TRANSFORM_CHAIN).
    /// Static — لا حاجة لإنشاء instance.
    /// </summary>
    public static class DataSanitizer
    {
        // ثوابت داخلية
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // Regex مُجمَّعة مسبقاً (Compiled) لأداء أعلى
        private static readonly Regex JsonKeyRegex = new Regex(
            @"""([^""]+)""\s*:\s*""?([^"",}\]]+)""?",
            RegexOptions.Compiled | RegexOptions.Singleline);

        // =============================================================
        // SECTION 1: المدخل الرئيسي
        // =============================================================

        /// <summary>
        /// يُفكك TRANSFORM_CHAIN ويُطبق كل أمر بالترتيب على القيمة.
        /// </summary>
        /// <param name="rawValue">النص الخام من المصدر الخارجي.</param>
        /// <param name="transformChain">
        ///   سلسلة أوامر مفصولة بـ "|".
        ///   مثال: "TRIM|UPPER" أو "TRIM|TO_DECIMAL" أو "SUBSTRING:0:5"
        /// </param>
        /// <param name="unknownCommandCallback">
        ///   Callback اختياري عند مصادفة أمر غير معروف.
        ///   يستقبل: (commandName, currentValue) → object
        ///   إذا أعاد null → تُستخدم القيمة الحالية بدون تغيير.
        /// </param>
        /// <returns>القيمة بعد تطبيق جميع الأوامر، أو null عند الفشل.</returns>
        public static object ApplyTransformChain(
            string rawValue,
            string transformChain,
            Func<string, object, object> unknownCommandCallback = null)
        {
            // إذا لا توجد أوامر → أعد القيمة كما هي
            if (string.IsNullOrWhiteSpace(transformChain))
                return rawValue;

            // القيمة الحالية تتغير مع كل أمر
            object current = rawValue;

            // تقسيم السلسلة إلى أوامر
            string[] commands = transformChain.Split(
                new[] { SystemConstants.Transforms.ChainSeparator },
                StringSplitOptions.RemoveEmptyEntries);

            foreach (string cmd in commands)
            {
                string trimmedCmd = cmd.Trim();
                if (string.IsNullOrEmpty(trimmedCmd)) continue;

                current = ApplySingle(trimmedCmd, current, unknownCommandCallback);
            }

            return current;
        }

        // =============================================================
        // SECTION 2: تطبيق أمر واحد
        // =============================================================

        /// <summary>
        /// يُطبق أمراً واحداً على القيمة الحالية.
        /// </summary>
        private static object ApplySingle(
            string command,
            object current,
            Func<string, object, object> unknownCallback)
        {
            // استخراج اسم الأمر والمعاملات (مثل SUBSTRING:0:5)
            string cmdUpper = command.ToUpperInvariant();
            string cmdName = cmdUpper.Contains(":")
                ? cmdUpper.Substring(0, cmdUpper.IndexOf(':'))
                : cmdUpper;

            switch (cmdName)
            {
                // --- نصية ---
                case "TRIM":
                    return ApplyTrim(current);

                case "UPPER":
                    return ApplyUpper(current);

                case "LOWER":
                    return ApplyLower(current);

                // --- تحويل النوع ---
                case "TO_DECIMAL":
                    return ApplyToDecimal(current);

                case "TO_INT":
                    return ApplyToInt(current);

                case "TO_DATE":
                    return ApplyToDate(current);

                case "TO_BOOL":
                    return ApplyToBool(current);

                // --- حسابية ---
                case "ABS":
                    return ApplyAbs(current);

                // --- نصية متقدمة ---
                case "SUBSTRING":
                    return ApplySubstring(command, current);

                case "JSON_EXTRACT":
                    return ApplyJsonExtract(command, current);

                // --- غير معروف ---
                default:
                    if (unknownCallback != null)
                    {
                        object result = unknownCallback(cmdName, current);
                        return result ?? current;
                    }
                    // أبلغ عن الأمر غير المعروف في Debug
                    System.Diagnostics.Debug.WriteLine(
                        $"[DataSanitizer] {SystemConstants.ErrorCodes.UnknownTransform}: '{cmdName}'");
                    return current;
            }
        }

        // =============================================================
        // SECTION 3: تنفيذ كل أمر
        // =============================================================

        // --- TRIM ---
        private static object ApplyTrim(object value)
        {
            if (value is string s) return s.Trim();
            return value;
        }

        // --- UPPER ---
        private static object ApplyUpper(object value)
        {
            if (value is string s) return s.ToUpperInvariant();
            return value;
        }

        // --- LOWER ---
        private static object ApplyLower(object value)
        {
            if (value is string s) return s.ToLowerInvariant();
            return value;
        }

        // --- TO_DECIMAL ---
        private static object ApplyToDecimal(object value)
        {
            if (value == null) return null;

            // إذا كانت بالفعل decimal
            if (value is decimal d) return d;

            // تحويل من نص
            string str = value.ToString();
            decimal? result = SmartConverter.ToDecimal(str);
            return result.HasValue ? (object)result.Value : null;
        }

        // --- TO_INT ---
        private static object ApplyToInt(object value)
        {
            if (value == null) return null;

            if (value is int i) return i;
            if (value is decimal dec) return (int)dec;

            string str = value.ToString().Trim();
            if (int.TryParse(str, NumberStyles.Integer, Invariant, out int parsed))
                return parsed;

            // محاولة عبر decimal أولاً
            decimal? d = SmartConverter.ToDecimal(str);
            return d.HasValue ? (object)(int)d.Value : null;
        }

        // --- TO_DATE ---
        private static object ApplyToDate(object value)
        {
            if (value == null) return null;

            if (value is DateTime dt) return dt;

            string str = value.ToString().Trim();
            DateTime? result = SmartConverter.ToDateTime(str);

            // يُعيد النص بصيغة قاعدة البيانات
            return result.HasValue
                ? result.Value.ToString(SystemConstants.Formats.DbDateOnly)
                : null;
        }

        // --- TO_BOOL ---
        private static object ApplyToBool(object value)
        {
            if (value == null) return null;

            if (value is bool b) return b;
            if (value is int iVal) return iVal != 0;

            string str = value.ToString().Trim();
            bool? result = SmartConverter.IsTrue(str);

            // SQLite يخزن Bool كـ 0/1
            return result.HasValue ? (object)(result.Value ? 1 : 0) : null;
        }

        // --- ABS ---
        private static object ApplyAbs(object value)
        {
            if (value == null) return null;

            if (value is decimal dec) return Math.Abs(dec);
            if (value is int i) return Math.Abs(i);
            if (value is double dbl) return Math.Abs(dbl);
            if (value is float flt) return Math.Abs(flt);
            if (value is long lng) return Math.Abs(lng);

            // محاولة التحويل من نص
            string str = value.ToString().Trim();
            decimal? d = SmartConverter.ToDecimal(str);
            return d.HasValue ? (object)Math.Abs(d.Value) : value;
        }

        // --- SUBSTRING ---
        // صيغة الأمر: "SUBSTRING:start" أو "SUBSTRING:start:length"
        // مثال: "SUBSTRING:0:3" يأخذ أول 3 أحرف
        private static object ApplySubstring(string command, object value)
        {
            if (value == null) return null;

            string str = value.ToString();
            if (str.Length == 0) return str;

            var config = ParseSubstringConfig(command);
            if (config == null) return value;

            int start = Math.Max(0, Math.Min(config.Start, str.Length));

            if (config.Length.HasValue)
            {
                int length = Math.Min(config.Length.Value, str.Length - start);
                return length > 0 ? str.Substring(start, length) : string.Empty;
            }

            return str.Substring(start);
        }

        // --- JSON_EXTRACT ---
        // صيغة الأمر: "JSON_EXTRACT:keyName"
        // مثال: "JSON_EXTRACT:Currency" يستخرج قيمة مفتاح "Currency" من JSON
        private static object ApplyJsonExtract(string command, object value)
        {
            if (value == null) return null;

            string json = value.ToString().Trim();
            if (json.Length < 3) return null;

            // استخراج اسم المفتاح من الأمر
            string key = null;
            int colonIdx = command.IndexOf(':');
            if (colonIdx >= 0 && colonIdx < command.Length - 1)
                key = command.Substring(colonIdx + 1).Trim();

            if (string.IsNullOrWhiteSpace(key)) return null;

            // بحث بسيط بدون مكتبة JSON خارجية
            // يبحث عن: "key": "value" أو "key": value
            string pattern = $@"""(?i){Regex.Escape(key)}""\s*:\s*""?([^"",}}\]]+)""?";
            var match = Regex.Match(json, pattern, RegexOptions.IgnoreCase);

            if (match.Success && match.Groups.Count > 1)
                return match.Groups[1].Value.Trim().Trim('"');

            return null;
        }

        // =============================================================
        // SECTION 4: إعداد SUBSTRING
        // =============================================================

        private sealed class SubstringConfig
        {
            public int Start { get; set; }
            public int? Length { get; set; }
        }

        /// <summary>يُحلل أمر SUBSTRING ويُعيد الإعداد.</summary>
        private static SubstringConfig ParseSubstringConfig(string command)
        {
            // صيغة: "SUBSTRING:0" أو "SUBSTRING:0:5"
            string[] parts = command.Split(':');

            if (parts.Length < 2) return null;

            if (!int.TryParse(parts[1].Trim(), out int start))
                return null;

            var config = new SubstringConfig { Start = start };

            if (parts.Length >= 3 && int.TryParse(parts[2].Trim(), out int length))
                config.Length = length;

            return config;
        }
    }
}