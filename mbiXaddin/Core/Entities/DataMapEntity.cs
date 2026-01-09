using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Validation;
using mbiXaddin.Core.Utils;

namespace mbiXaddin.Core.Entities
{
    #region Enums (أدوات محرك الربط والترجمة)

    public enum MapSourceType
    {
        Header,     // البحث عن طريق اسم العمود في إكسيل
        Index,      // البحث عن طريق رقم العمود (0, 1, 2...)
        Formula,    // القيمة ناتجة عن معادلة برمجية
        Context,    // القيمة تسحب من إعدادات المصدر (SYS_CONTEXT)
        Constant    // قيمة ثابتة تُكتب كما هي
    }

    public enum MapMatchMode
    {
        Exact,      // تطابق تام
        Contains,   // يحتوي على الكلمة
        Regex,      // تعبير نمطي (متقدم)
        Fuzzy       // مطابقة تقريبية (ذكاء اصطناعي بسيط)
    }

    #endregion

    /// <summary>
    /// [SYS_DATA_MAP]: مترجم البيانات (ETL Translator).
    /// المسؤول عن تحويل البيانات الخام من المصادر الخارجية إلى بيانات مهيكلة داخل النظام.
    /// متوافق تماماً مع C# 7.3.
    /// </summary>
    public class DataMapEntity : IValidatableEntity
    {
        // أوامر التحويل المعتمدة في خط المعالجة (Pipeline)
        private static readonly string[] ValidTransforms = new string[]
        {
            "TRIM", "UPPER", "LOWER", "REMOVE_SYMBOLS", "TO_DECIMAL",
            "TO_DATE", "TO_BOOL", "JSON_EXTRACT", "SUBSTRING", "ABS"
        };

        // ==============================================================================
        // SECTION 1: IDENTITY & MAPPING (هوية الربط)
        // ==============================================================================

        [JsonProperty("PROFILE_KEY")]
        public string ProfileKey { get; set; }

        [JsonProperty("TARGET_ATTRIBUTE_KEY")]
        public string TargetAttributeKey { get; set; }

        [JsonProperty("SOURCE_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public MapSourceType SourceType { get; set; }

        [JsonProperty("MATCH_MODE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public MapMatchMode MatchMode { get; set; }

        [JsonProperty("SOURCE_EXPRESSION")]
        public string SourceExpression { get; set; }

        [JsonProperty("TRANSFORM_CHAIN")]
        public string TransformChain { get; set; }

        [JsonProperty("DEFAULT_VALUE")]
        public string DefaultValue { get; set; }

        [JsonProperty("IS_CRITICAL")]
        public bool IsCritical { get; set; }

        [JsonProperty("IS_ACTIVE")]
        public bool IsActive { get; set; }

        // ==============================================================================
        // SECTION 2: PRESET & CONFIG (نظام القوالب المطور)
        // ==============================================================================

        [JsonProperty("PRESET_KEY")]
        public string PresetKey { get; set; }

        [JsonProperty("UX_CONFIG_OVERRIDE")]
        public MapUxConfig UxConfig { get; set; }

        [JsonProperty("SYS_CONFIG_OVERRIDE")]
        public MapSysConfig SysConfig { get; set; }

        // المشيد لضمان استقرار الكائن في C# 7.3
        public DataMapEntity()
        {
            ProfileKey = string.Empty;
            TargetAttributeKey = string.Empty;
            SourceExpression = string.Empty;
            SourceType = MapSourceType.Header;
            MatchMode = MapMatchMode.Exact;
            IsActive = true;
            UxConfig = new MapUxConfig();
            SysConfig = new MapSysConfig();
        }

        // ==============================================================================
        // SECTION 3: PERFORMANCE CACHE (لزيادة سرعة المحرك)
        // ==============================================================================

        [JsonIgnore]
        public string[] ParsedTransforms { get; private set; }

        /// <summary>
        /// تجهيز سلسلة التحويلات مسبقاً لضمان السرعة القصوى عند معالجة آلاف الصفوف.
        /// </summary>
        public void Compile()
        {
            if (string.IsNullOrWhiteSpace(TransformChain))
            {
                ParsedTransforms = null;
                return;
            }

            ParsedTransforms = TransformChain
                .Split('|')
                .Select(p => p.Trim().ToUpperInvariant())
                .ToArray();
        }

        // ==============================================================================
        // SECTION 4: INTEGRITY VALIDATION (التحقق من السلامة)
        // ==============================================================================

        public IEnumerable<ValidationResult> Validate(ValidationContext context)
        {
            if (string.IsNullOrWhiteSpace(ProfileKey))
                yield return ValidationResult.Error("ProfileKey", null, "PROFILE_KEY is mandatory.");

            if (string.IsNullOrWhiteSpace(TargetAttributeKey))
                yield return ValidationResult.Error("TargetAttributeKey", null, "TARGET_ATTRIBUTE_KEY is required.");

            if (string.IsNullOrWhiteSpace(SourceExpression) && SourceType != MapSourceType.Formula)
                yield return ValidationResult.Error("SourceExpression", null, "Source expression must be defined for type: " + SourceType);

            if (!string.IsNullOrWhiteSpace(TransformChain))
            {
                foreach (string op in TransformChain.Split('|'))
                {
                    if (string.IsNullOrEmpty(op)) continue;
                    string cleanOp = op.Trim().Split('(')[0].ToUpperInvariant();
                    if (!string.IsNullOrEmpty(cleanOp) && !ValidTransforms.Contains(cleanOp))
                    {
                        yield return ValidationResult.Warning("TRANSFORM", op, "Custom transform command detected: " + cleanOp);
                    }
                }
            }

            if (MatchMode == MapMatchMode.Regex && !string.IsNullOrWhiteSpace(SourceExpression))
            {
                if (!IsValidRegex(SourceExpression))
                    yield return ValidationResult.Error("REGEX", SourceExpression, "The provided Regular Expression is invalid.");
            }
        }

        private static bool IsValidRegex(string pattern)
        {
            try { System.Text.RegularExpressions.Regex.Match(string.Empty, pattern); return true; }
            catch { return false; }
        }
    }

    #region Configuration Bags (حقائب الإعدادات الفرعية)

    public sealed class MapUxConfig
    {
        public string HighlightColor { get; set; }
        public string HelpNote { get; set; }
    }

    public sealed class MapSysConfig
    {
        public string DateFormat { get; set; }
        public string CustomRegex { get; set; }
        public string LookupTableKey { get; set; }

        [JsonExtensionData]
        public Dictionary<string, object> ExtraParams { get; set; }

        public MapSysConfig()
        {
            ExtraParams = new Dictionary<string, object>();
        }
    }

    #endregion
}