using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Validation;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Licensing; // لضمان الوصول للرتب الموحدة

namespace mbiXaddin.Core.Entities
{
    #region Enums (أنواع الإجراءات المتاحة للواجهة)

    public enum NavActionType
    {
        OPEN_TABLE,       // فتح جدول معين (مثل جداول التكاليف)
        RUN_PROCEDURE,    // تشغيل وظيفة برمجية (مثل محرك الحساب)
        GENERATE_REPORT,  // إنشاء تصدير أو تقرير
        SYNC_DATA,        // تحديث البيانات من Google Sheets
        NAVIGATE_URL      // فتح رابط خارجي (موقع المورد مثلاً)
    }

    #endregion

    /// <summary>
    /// [SYS_UI_NAVIGATION]: مهندس القوائم والأزرار.
    /// المسؤول عن بناء الـ Ribbon أو القوائم المنسدلة ديناميكياً بناءً على بيانات الجدول.
    /// متوافق تماماً مع C# 7.3.
    /// </summary>
    public class UiNavigationEntity : IValidatableEntity
    {
        // ==============================================================================
        // SECTION 1: IDENTITY & STRUCTURE (هوية الزر ومكانه)
        // ==============================================================================

        [JsonProperty("NAV_KEY")]
        public string NavKey { get; set; }

        [JsonProperty("PARENT_KEY")] // المعرف الأب لعمل قوائم متداخلة
        public string ParentKey { get; set; }

        [JsonProperty("DISPLAY_NAME")]
        public string DisplayName { get; set; }

        [JsonProperty("ICON_KEY")]
        public string IconKey { get; set; }

        [JsonProperty("UI_ORDER")]
        public int UiOrder { get; set; }

        // ==============================================================================
        // SECTION 2: ACTIONS & SECURITY (الإجراءات والأمان)
        // ==============================================================================

        [JsonProperty("ACTION_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public NavActionType ActionType { get; set; }

        [JsonProperty("TARGET_ENTITY")] // الجدول المستهدف أو كود الوظيفة
        public string TargetEntity { get; set; }

        [JsonProperty("VISIBILITY_LEVEL")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier VisibilityLevel { get; set; }

        [JsonProperty("ACTION_CONFIG")]
        public NavigationActionConfig ActionConfig { get; set; }

        // المشيد لضمان استقرار الكائن وتجنب NullReferenceException
        public UiNavigationEntity()
        {
            NavKey = string.Empty;
            DisplayName = string.Empty;
            ParentKey = string.Empty;
            IconKey = string.Empty;
            TargetEntity = string.Empty;
            ActionType = NavActionType.OPEN_TABLE;
            VisibilityLevel = LicenseTier.Free;
            UiOrder = 0;
            ActionConfig = new NavigationActionConfig();
        }

        // ==============================================================================
        // SECTION 3: INTEGRITY VALIDATION (التحقق من السلامة)
        // ==============================================================================

        public IEnumerable<ValidationResult> Validate(ValidationContext context)
        {
            // 1. التحقق من البيانات الإجبارية للواجهة
            if (string.IsNullOrWhiteSpace(NavKey))
                yield return ValidationResult.Error("NavKey", null, "Navigation Key is mandatory for UI construction.");

            if (string.IsNullOrWhiteSpace(DisplayName))
                yield return ValidationResult.Error("DisplayName", null, "Display Name must be provided for the button/menu.");

            // 2. التحقق من مستوى الرؤية (Visibility Check)
            if ((int)context.UserTier < (int)VisibilityLevel)
            {
                // إعطاء معلومة (Info) بأن هذا العنصر لن يظهر لهذا المستخدم
                yield return ValidationResult.Info("VisibilityLevel", VisibilityLevel, "Item '" + DisplayName + "' is hidden for current tier.");
            }

            // 3. التحقق من منطق الهدف
            if (ActionType == NavActionType.OPEN_TABLE && string.IsNullOrWhiteSpace(TargetEntity))
            {
                yield return ValidationResult.Error("TargetEntity", null, "TargetEntity must be defined when ActionType is OPEN_TABLE.");
            }
        }
    }

    /// <summary>
    /// إعدادات إضافية ترسل للإجراء عند الضغط على الزر.
    /// </summary>
    public sealed class NavigationActionConfig
    {
        public string FilterCriteria { get; set; }
        public bool? OpenInNewWindow { get; set; }
        public Dictionary<string, string> Parameters { get; set; }

        public NavigationActionConfig()
        {
            FilterCriteria = string.Empty;
            Parameters = new Dictionary<string, string>();
        }
    }
}