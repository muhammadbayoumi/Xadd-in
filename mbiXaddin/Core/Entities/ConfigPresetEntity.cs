using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Validation;
using mbiXaddin.Core.Utils;

namespace mbiXaddin.Core.Entities
{
    #region Enums (تصنيفات القوالب وأنواع القيم)

    public enum PresetCategory
    {
        UX,         // إعدادات المظهر
        LOGIC,      // إعدادات المنطق والحساب
        SECURITY,   // إعدادات الصلاحيات
        SYSTEM      // إعدادات النظام الداخلية
    }

    public enum PropertyValueType
    {
        String,
        Number,
        Boolean,
        Color,      // Hex Code
        Json        // نص JSON معقد
    }

    #endregion

    /// <summary>
    /// [SYS_CONFIG_PRESETS]: مخزن القوالب المركزية.
    /// يهدف لإلغاء تكرار كتابة الـ JSON في الجداول الأخرى وتسهيل الإدارة المركزية.
    /// متوافق تماماً مع C# 7.3.
    /// </summary>
    public class ConfigPresetEntity : IValidatableEntity
    {
        // ==============================================================================
        // SECTION 1: IDENTITY & VALUE (الهوية والقيمة)
        // ==============================================================================

        [JsonProperty("PRESET_KEY")]
        public string PresetKey { get; set; }

        [JsonProperty("PROP_KEY")]
        public string PropertyKey { get; set; }

        [JsonProperty("PROP_VALUE")]
        public string PropertyValue { get; set; }

        [JsonProperty("VAL_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public PropertyValueType ValueType { get; set; }

        [JsonProperty("CATEGORY")]
        [JsonConverter(typeof(StringEnumConverter))]
        public PresetCategory Category { get; set; }

        [JsonProperty("DESCRIPTION")]
        public string Description { get; set; }

        // المشيد لضمان استقرار الكائن وتجنب NullReferenceException
        public ConfigPresetEntity()
        {
            PresetKey = string.Empty;
            PropertyKey = string.Empty;
            PropertyValue = string.Empty;
            Description = string.Empty;
            ValueType = PropertyValueType.String;
            Category = PresetCategory.UX;
        }

        // ==============================================================================
        // SECTION 2: INTEGRITY VALIDATION (التحقق من السلامة)
        // ==============================================================================

        public IEnumerable<ValidationResult> Validate(ValidationContext context)
        {
            // 1. التحقق من الحقول الإجبارية
            if (string.IsNullOrWhiteSpace(PresetKey))
                yield return ValidationResult.Error("PresetKey", null, "Preset Key is required for configuration.");

            if (string.IsNullOrWhiteSpace(PropertyKey))
                yield return ValidationResult.Error("PropertyKey", null, "Property Key (Sub-key) is required.");

            // 2. تنظيف المفتاح آلياً وضمان جودته البرمجية
            if (!string.IsNullOrWhiteSpace(PresetKey))
            {
                string sanitizedPreset = DataSanitizer.SanitizeIdentifier(PresetKey);
                if (sanitizedPreset != PresetKey)
                {
                    yield return ValidationResult.Warning("PresetKey", PresetKey,
                        "Key style inconsistent. Recommended: " + sanitizedPreset);
                }
            }

            // 3. التحقق من منطق القيم (إذا كانت القيمة يجب أن تكون لوناً مثلاً)
            if (ValueType == PropertyValueType.Color && !string.IsNullOrWhiteSpace(PropertyValue))
            {
                if (!PropertyValue.StartsWith("#"))
                    yield return ValidationResult.Warning("PropertyValue", PropertyValue, "Color values usually start with # (Hex format).");
            }
        }
    }
}