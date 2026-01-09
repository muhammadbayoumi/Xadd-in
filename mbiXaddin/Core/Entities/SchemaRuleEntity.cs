using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Validation;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Licensing; // لضمان الوصول للرتب

namespace mbiXaddin.Core.Entities
{
    #region Enums (العمود الفقري لمنطق الأعمدة)

    public enum SemanticRole
    {
        NONE,
        ID,
        NAME,
        PRICE,
        QTY,
        TOTAL,
        UNIT,
        DATE,
        NOTE,
        STATUS,
        CURRENCY
    }

    public enum SqlDataType
    {
        TEXT,
        INTEGER,
        DECIMAL,
        DOUBLE,
        BOOLEAN,
        DATETIME,
        GUID,
        JSON,
        PERCENTAGE
    }

    public enum SummaryMethod
    {
        None,
        Sum,
        Avg,
        Count,
        Min,
        Max
    }

    #endregion

    /// <summary>
    /// [SYS_SCHEMA_RULES]: المخطط التفصيلي للأعمدة وسلوكها البرمجي والحسابي.
    /// متوافق مع C# 7.3.
    /// </summary>
    public class SchemaRuleEntity : IValidatableEntity
    {
        // ==============================================================================
        // SECTION 1: IDENTITY & ROLE (الهوية والدور)
        // ==============================================================================

        [JsonProperty("ENTITY_KEY")]
        public string EntityKey { get; set; }

        [JsonProperty("ATTRIBUTE_KEY")]
        public string AttributeKey { get; set; }

        [JsonProperty("DISPLAY_HEADER")]
        public string DisplayHeader { get; set; }

        [JsonProperty("ORDINAL_POS")]
        public int OrdinalPosition { get; set; }

        [JsonProperty("SEMANTIC_ROLE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public SemanticRole Role { get; set; }

        [JsonProperty("DATA_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public SqlDataType DataType { get; set; }

        // ==============================================================================
        // SECTION 2: FLAGS & VISIBILITY (الأعلام والظهور)
        // ==============================================================================

        [JsonProperty("IS_PK")]
        public bool IsPrimaryKey { get; set; }

        [JsonProperty("IS_MANDATORY")]
        public bool IsMandatory { get; set; }

        [JsonProperty("IS_VIRTUAL")]
        public bool IsVirtual { get; set; }

        [JsonProperty("IS_VISIBLE")]
        public bool IsVisible { get; set; }

        [JsonProperty("IS_DERIVED")]
        public bool IsDerived { get; set; }

        // ==============================================================================
        // SECTION 3: CALCULATION & ACCESS (الحسابات والصلاحيات)
        // ==============================================================================

        [JsonProperty("DEFAULT_VALUE")]
        public string DefaultValue { get; set; }

        [JsonProperty("EXCEL_FORMULA")]
        public string ExcelFormula { get; set; }

        [JsonProperty("SUMMARY_METHOD")]
        [JsonConverter(typeof(StringEnumConverter))]
        public SummaryMethod SummaryMethod { get; set; }

        [JsonProperty("DROPDOWN_VALS")]
        public string DropdownValues { get; set; }

        [JsonProperty("LICENSE_TIER")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier RequiredTier { get; set; }

        // ==============================================================================
        // SECTION 4: PRESET & OVERRIDES
        // ==============================================================================

        [JsonProperty("PRESET_KEY")]
        public string PresetKey { get; set; }

        [JsonProperty("UX_CONFIG_OVERRIDE")]
        public ColumnUxConfig UxConfig { get; set; }

        [JsonProperty("SYS_PROPS_OVERRIDE")]
        public ColumnSysProps SysProps { get; set; }

        // المشيد لضمان استقرار الكائنات في 7.3
        public SchemaRuleEntity()
        {
            EntityKey = string.Empty;
            AttributeKey = string.Empty;
            DisplayHeader = string.Empty;
            Role = SemanticRole.NONE;
            DataType = SqlDataType.TEXT;
            IsVisible = true;
            RequiredTier = LicenseTier.Free;
            UxConfig = new ColumnUxConfig();
            SysProps = new ColumnSysProps();
        }

        // ==============================================================================
        // SECTION 5: DOMAIN HELPERS (المساعدات الوظيفية)
        // ==============================================================================

        public bool IsNumeric()
        {
            return DataType == SqlDataType.INTEGER ||
                   DataType == SqlDataType.DECIMAL ||
                   DataType == SqlDataType.DOUBLE ||
                   DataType == SqlDataType.PERCENTAGE;
        }

        public bool IsPricingRelated()
        {
            return Role == SemanticRole.PRICE ||
                   Role == SemanticRole.QTY ||
                   Role == SemanticRole.TOTAL;
        }

        // ==============================================================================
        // SECTION 6: INTEGRITY VALIDATION (التحقق الذكي)
        // ==============================================================================

        public IEnumerable<ValidationResult> Validate(ValidationContext context)
        {
            if (string.IsNullOrWhiteSpace(EntityKey))
                yield return ValidationResult.Error("EntityKey", null, "Parent Entity Key is required.");

            if (string.IsNullOrWhiteSpace(AttributeKey))
                yield return ValidationResult.Error("AttributeKey", null, "Attribute Key (Column Name) is required.");

            if (!string.IsNullOrWhiteSpace(AttributeKey))
            {
                string sanitized = DataSanitizer.SanitizeIdentifier(AttributeKey);
                if (sanitized != AttributeKey)
                    yield return ValidationResult.Warning("AttributeKey", AttributeKey, "Consistency: Attribute key should be " + sanitized);
            }

            if ((int)context.UserTier < (int)RequiredTier)
                yield return ValidationResult.Warning("RequiredTier", RequiredTier, "Column '" + AttributeKey + "' requires higher tier.");

            if (IsDerived && string.IsNullOrWhiteSpace(ExcelFormula))
                yield return ValidationResult.Error("ExcelFormula", null, "Derived columns must have an Excel Formula.");

            if (Role == SemanticRole.PRICE && !IsNumeric())
                yield return ValidationResult.Error("DataType", DataType, "PRICE role requires a numeric DataType.");
        }
    }

    #region Configuration Bags (حقائب الإعدادات الفرعية)

    public sealed class ColumnUxConfig
    {
        public int? Width { get; set; }
        public string Align { get; set; }
        public string Format { get; set; }
        public string Color { get; set; }
        public bool? Wrap { get; set; }
        public string Tooltip { get; set; }
    }

    public sealed class ColumnSysProps
    {
        public List<string> DependsOn { get; set; }
        public int CalcStage { get; set; }
        public string CustomLogicKey { get; set; }

        public ColumnSysProps()
        {
            DependsOn = new List<string>();
            CalcStage = 0;
        }
    }

    #endregion
}