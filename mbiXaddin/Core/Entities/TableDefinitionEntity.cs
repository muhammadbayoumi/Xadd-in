using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Validation;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Licensing;

namespace mbiXaddin.Core.Entities
{
    #region Enums (الدعامات الأساسية للنظام)

    public enum EntityType
    {
        COST,   // جداول التكاليف
        PERF,   // جداول الأداء والإنتاجية
        REF,    // جداول مرجعية (أكواد، عملات)
        COMP    // جداول تجمعية (Breakdown)
    }

    public enum BusinessDomain
    {
        MATERIAL,
        LABOR,
        EQUIPMENT,
        GENERAL,
        SUBCONTRACTOR
    }


    public enum UpdateStrategy
    {
        MergeUpsert,
        ReplaceAll,
        Append
    }

    public enum ViewMode
    {
        Table,
        Breakdown,
        Dashboard
    }

    #endregion

    /// <summary>
    /// [SYS_DEFINITIONS]: التعريف الأساسي للجداول في النظام.
    /// متوافق تماماً مع C# 7.3 وبيئة VSTO.
    /// </summary>
    public class TableDefinitionEntity : IValidatableEntity
    {
        // ==============================================================================
        // SECTION 1: CORE IDENTITY (المعارف الأساسية)
        // ==============================================================================

        [JsonProperty("ENTITY_KEY")]
        public string EntityKey { get; set; }

        [JsonProperty("DISPLAY_NAME")]
        public string DisplayName { get; set; }

        [JsonProperty("ENTITY_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public EntityType? EntityType { get; set; }

        [JsonProperty("BUSINESS_DOMAIN")]
        [JsonConverter(typeof(StringEnumConverter))]
        public BusinessDomain? BusinessDomain { get; set; }

        [JsonProperty("PARENT_KEY")]
        public string ParentKey { get; set; }

        [JsonProperty("LICENSE_TIER")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier RequiredTier { get; set; }

        [JsonProperty("STORAGE_STRATEGY")]
        [JsonConverter(typeof(StringEnumConverter))]
        public UpdateStrategy StorageStrategy { get; set; }

        [JsonProperty("VIEW_MODE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public ViewMode ViewMode { get; set; }

        // ==============================================================================
        // SECTION 2: UI & NAVIGATION (واجهة المستخدم)
        // ==============================================================================

        [JsonProperty("UI_GROUP")]
        public string UiGroup { get; set; }

        [JsonProperty("UI_ORDER")]
        public int UiOrder { get; set; }

        [JsonProperty("ICON_KEY")]
        public string IconKey { get; set; }

        [JsonProperty("IS_ACTIVE")]
        public bool IsActive { get; set; }

        // ==============================================================================
        // SECTION 3: CONFIGURATION PRESETS
        // ==============================================================================

        [JsonProperty("UX_PRESET_KEY")]
        public string UxPresetKey { get; set; }

        [JsonProperty("SYS_PRESET_KEY")]
        public string SysPresetKey { get; set; }

        // تخصيص الأوبجكت بـ new الكلاس كاملة ليتوافق مع 7.3
        [JsonProperty("UX_CONFIG_OVERRIDE")]
        public TableUxConfig UxConfig { get; set; }

        [JsonProperty("SYS_CONFIG_OVERRIDE")]
        public TableSysConfig SysConfig { get; set; }

        // المشيد الابتدائي لضمان عدم وجود Null Reference
        public TableDefinitionEntity()
        {
            EntityKey = string.Empty;
            DisplayName = string.Empty;
            RequiredTier = LicenseTier.Free;
            StorageStrategy = UpdateStrategy.MergeUpsert;
            ViewMode = ViewMode.Table;
            IsActive = true;
            UxConfig = new TableUxConfig();
            SysConfig = new TableSysConfig();
        }

        // ==============================================================================
        // SECTION 4: LOGIC & INHERITANCE (منطق الوراثة)
        // ==============================================================================

        public void MergeWithParent(TableDefinitionEntity parent)
        {
            if (parent == null) return;

            // استبدال عامل ??= بـ if التقليدية ليتوافق مع 7.3
            if (!EntityType.HasValue) EntityType = parent.EntityType;
            if (!BusinessDomain.HasValue) BusinessDomain = parent.BusinessDomain;

            if (string.IsNullOrWhiteSpace(UiGroup)) UiGroup = parent.UiGroup;
            if (string.IsNullOrWhiteSpace(IconKey)) IconKey = parent.IconKey;
            if (string.IsNullOrWhiteSpace(UxPresetKey)) UxPresetKey = parent.UxPresetKey;
            if (string.IsNullOrWhiteSpace(SysPresetKey)) SysPresetKey = parent.SysPresetKey;

            if (UiOrder == 0) UiOrder = parent.UiOrder;

            // التصعيد الأمني
            if ((int)parent.RequiredTier > (int)RequiredTier)
                RequiredTier = parent.RequiredTier;

            UxConfig.Merge(parent.UxConfig);
            SysConfig.Merge(parent.SysConfig);
        }

        // ==============================================================================
        // SECTION 5: INTEGRITY VALIDATION
        // ==============================================================================

        public IEnumerable<ValidationResult> Validate(ValidationContext context)
        {
            if (string.IsNullOrWhiteSpace(EntityKey))
                yield return ValidationResult.Error("EntityKey", EntityKey, "ENTITY_KEY is mandatory.");

            if (!string.IsNullOrWhiteSpace(EntityKey))
            {
                string sanitized = DataSanitizer.SanitizeIdentifier(EntityKey);
                if (sanitized != EntityKey)
                    yield return ValidationResult.Warning("EntityKey", EntityKey, "Key format inconsistent. Recommended: " + sanitized);
            }

            if (!string.IsNullOrEmpty(ParentKey) && EntityKey.Equals(ParentKey, StringComparison.OrdinalIgnoreCase))
                yield return ValidationResult.Error("ParentKey", ParentKey, "Circular inheritance detected.");

            if ((int)context.UserTier < (int)RequiredTier)
                yield return ValidationResult.Error("RequiredTier", RequiredTier, "License tier too low.");
        }
    }

    #region Configuration Bags (حقائب الإعدادات)

    public sealed class TableUxConfig
    {
        public string TabColor { get; set; }
        public string Direction { get; set; }
        public string FreezePanes { get; set; }
        public int? ZoomLevel { get; set; }
        public bool? ShowGridlines { get; set; }

        public void Merge(TableUxConfig parent)
        {
            if (parent == null) return;
            if (TabColor == null) TabColor = parent.TabColor;
            if (Direction == null) Direction = parent.Direction;
            if (FreezePanes == null) FreezePanes = parent.FreezePanes;
            if (!ZoomLevel.HasValue) ZoomLevel = parent.ZoomLevel;
            if (!ShowGridlines.HasValue) ShowGridlines = parent.ShowGridlines;
        }
    }

    public sealed class TableSysConfig
    {
        public bool? AllowEdit { get; set; }
        public bool? ExportMode { get; set; }

        public void Merge(TableSysConfig parent)
        {
            if (parent == null) return;
            if (!AllowEdit.HasValue) AllowEdit = parent.AllowEdit;
            if (!ExportMode.HasValue) ExportMode = parent.ExportMode;
        }
    }

    #endregion
}