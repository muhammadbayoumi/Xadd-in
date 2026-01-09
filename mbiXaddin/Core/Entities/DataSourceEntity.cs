using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Validation;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Licensing; // لضمان الوصول للرتب الموحدة

namespace mbiXaddin.Core.Entities
{
    #region Enums (أدوات التحكم في تدفق البيانات)

    public enum DataSourceType
    {
        TSV,
        EXCEL_LOCAL,
        SQL_DB,
        WEB_API,
        INTERNAL
    }

    public enum SyncFrequency
    {
        MANUAL,
        ON_BOOT,
        HOURLY,
        DAILY,
        LIVE
    }

    #endregion

    /// <summary>
    /// [SYS_DATA_SOURCES]: بوابة البيانات الخارجية وتحديد أصلها الإقليمي والزمني.
    /// متوافق تماماً مع C# 7.3.
    /// </summary>
    public class DataSourceEntity : IValidatableEntity
    {
        // ==============================================================================
        // SECTION 1: IDENTITY & ARCHITECTURE (الهوية الهيكلية)
        // ==============================================================================

        [JsonProperty("SOURCE_KEY")]
        public string SourceKey { get; set; }

        [JsonProperty("TARGET_ENTITY_KEY")]
        public string TargetEntityKey { get; set; }

        [JsonProperty("PROFILE_KEY")]
        public string ProfileKey { get; set; }

        [JsonProperty("SOURCE_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public DataSourceType SourceType { get; set; }

        [JsonProperty("REGION")]
        public string RegionCode { get; set; }

        [JsonProperty("VERSION_TAG")]
        public string VersionTag { get; set; }

        [JsonProperty("SOURCE_URI")]
        public string SourceUri { get; set; }

        [JsonProperty("DISPLAY_LABEL")]
        public string DisplayLabel { get; set; }

        [JsonProperty("IS_ACTIVE")]
        public bool IsActive { get; set; }

        [JsonProperty("MIN_LICENSE_REQ")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier RequiredTier { get; set; }

        // ==============================================================================
        // SECTION 2: PRESET & OVERRIDES (نظام القوالب والضبط)
        // ==============================================================================

        [JsonProperty("PRESET_KEY")]
        public string PresetKey { get; set; }

        [JsonProperty("UX_CONFIG_OVERRIDE")]
        public SourceUxConfig UxConfig { get; set; }

        [JsonProperty("SYS_CONTEXT_OVERRIDE")]
        public SourceContextBag Context { get; set; }

        // المشيد لضمان استقرار الكائنات في C# 7.3
        public DataSourceEntity()
        {
            SourceKey = string.Empty;
            TargetEntityKey = string.Empty;
            ProfileKey = string.Empty;
            DisplayLabel = string.Empty;
            SourceType = DataSourceType.TSV;
            IsActive = true;
            RequiredTier = LicenseTier.Free;
            UxConfig = new SourceUxConfig();
            Context = new SourceContextBag();
        }

        // ==============================================================================
        // SECTION 3: ANALYTICAL HELPERS (المساعدات التحليلية)
        // ==============================================================================

        public bool IsValidForDate(DateTime referenceDate)
        {
            bool startOk = !Context.ValidFrom.HasValue || referenceDate >= Context.ValidFrom.Value;
            bool endOk = !Context.ValidTo.HasValue || referenceDate <= Context.ValidTo.Value;
            return startOk && endOk;
        }

        // ==============================================================================
        // SECTION 4: INTEGRITY VALIDATION
        // ==============================================================================

        public IEnumerable<ValidationResult> Validate(ValidationContext context)
        {
            if (string.IsNullOrWhiteSpace(SourceKey))
                yield return ValidationResult.Error("SourceKey", null, "SOURCE_KEY is required.");

            if (string.IsNullOrWhiteSpace(TargetEntityKey))
                yield return ValidationResult.Error("TargetEntityKey", null, "TARGET_ENTITY_KEY is required.");

            if (!string.IsNullOrWhiteSpace(SourceKey))
            {
                string sanitized = DataSanitizer.SanitizeIdentifier(SourceKey);
                if (sanitized != SourceKey)
                    yield return ValidationResult.Warning("SourceKey", SourceKey, "Source Key format inconsistent. Recommended: " + sanitized);
            }

            if (Context.ValidFrom.HasValue && Context.ValidTo.HasValue && Context.ValidFrom.Value > Context.ValidTo.Value)
            {
                yield return ValidationResult.Error("TemporalRange", Context.ValidFrom, "Start date cannot be after end date.");
            }

            if ((int)context.UserTier < (int)RequiredTier)
            {
                yield return ValidationResult.Error("RequiredTier", RequiredTier, "Your license tier does not allow access to this source.");
            }
        }
    }

    #region Configuration Bags (حقائب الإعدادات الفرعية)

    public sealed class SourceUxConfig
    {
        public string Color { get; set; }
        public string Icon { get; set; }
        public string Description { get; set; }
        public string Group { get; set; }
    }

    public sealed class SourceContextBag
    {
        public DateTime? ValidFrom { get; set; }
        public DateTime? ValidTo { get; set; }

        public string Currency { get; set; }
        public int Priority { get; set; }
        public bool? IsTaxIncluded { get; set; }
        public string Provider { get; set; }

        [JsonProperty("SyncFreq")]
        [JsonConverter(typeof(StringEnumConverter))]
        public SyncFrequency RefreshRate { get; set; }

        [JsonExtensionData]
        public Dictionary<string, object> ExtraParams { get; set; }

        public SourceContextBag()
        {
            Currency = "USD";
            Priority = 99;
            RefreshRate = SyncFrequency.MANUAL;
            ExtraParams = new Dictionary<string, object>();
        }
    }

    #endregion
}