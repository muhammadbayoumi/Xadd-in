using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.CompilerServices;
using mbiXaddin.Core.Constants;

namespace mbiXaddin.Core.Utils
{
    /// <summary>
    /// [THE WASHING MACHINE]: المسؤول عن تنظيف وتجهيز البيانات قبل دخولها للنظام.
    /// متوافق مع C# 7.3 ومشاريع VSTO.
    /// </summary>
    public static class DataSanitizer
    {
        // استخدام Regex محمل مسبقاً لضمان السرعة القصوى
        private static readonly Regex NumericCleanerRegex = new Regex(@"[^0-9.\-]", RegexOptions.Compiled);
        private static readonly Regex IdentifierRegex = new Regex(@"[^a-zA-Z0-9]", RegexOptions.Compiled);

        // ==============================================================================
        // SECTION 1: CORE PIPELINE (محرك المعالجة المتسلسلة)
        // ==============================================================================

        /// <summary>
        /// ينفذ سلسلة من عمليات التنظيف المحددة في جدول الخرائط.
        /// تم تحويله لـ Classic Switch ليناسب C# 7.3
        /// </summary>
        public static string ApplyTransformChain(string input, string chain)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            if (string.IsNullOrWhiteSpace(chain)) return Clean(input);

            string[] steps = chain.Split('|');
            string result = input;

            foreach (string step in steps)
            {
                string cmd = step.Trim().ToUpperInvariant();

                switch (cmd)
                {
                    case SystemConstants.Transforms.Trim:
                        result = Clean(result);
                        break;
                    case SystemConstants.Transforms.Upper:
                        result = result?.ToUpperInvariant();
                        break;
                    case SystemConstants.Transforms.Lower:
                        result = result?.ToLowerInvariant();
                        break;
                    case SystemConstants.Transforms.CleanId:
                        result = SanitizeIdentifier(result);
                        break;
                    case SystemConstants.Transforms.ToDecimal:
                        result = SanitizeNumeric(result);
                        break;
                    case SystemConstants.Transforms.RemoveSymbols:
                        result = RemoveSpecialCharacters(result);
                        break;
                    default:
                        // لا يوجد تغيير
                        break;
                }
            }

            return result;
        }

        // ==============================================================================
        // SECTION 2: BASIC CLEANERS (عمليات التنظيف الأساسية)
        // ==============================================================================

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string Clean(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            return input.Trim();
        }

        public static string SanitizeIdentifier(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "INVALID_ID";

            string cleaned = input.Trim().ToUpperInvariant();
            string result = IdentifierRegex.Replace(cleaned, "_");

            while (result.Contains("__"))
            {
                result = result.Replace("__", "_");
            }

            return result.Trim('_');
        }

        public static string SanitizeNumeric(string input)
        {
            string cleaned = Clean(input);
            if (cleaned == null) return null;
            return NumericCleanerRegex.Replace(cleaned, "");
        }

        public static string RemoveSpecialCharacters(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            return Regex.Replace(input, @"[^\w\s]", "");
        }

        // ==============================================================================
        // SECTION 3: LOGIC HELPERS (مساعدات المنطق)
        // ==============================================================================

        public static bool FlexibleMatch(string value, string target)
        {
            if (value == null && target == null) return true;
            if (value == null || target == null) return false;
            return string.Equals(value.Trim(), target.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsBlank(string input) => string.IsNullOrWhiteSpace(input);

        public static T ParseEnumRobust<T>(string value, T defaultValue = default(T)) where T : struct
        {
            // ملاحظة: Enum.TryParse يحتاج T أن تكون struct في C# 7.3
            string cleaned = Clean(value);
            if (cleaned == null) return defaultValue;

            T result;
            if (Enum.TryParse<T>(cleaned, true, out result))
            {
                return result;
            }
            return defaultValue;
        }
    }
}