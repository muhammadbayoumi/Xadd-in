using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Validation;
using mbiXaddin.Core.Utils;

namespace mbiXaddin.Core.Entities
{
    #region Enums (أدوات التحكم في منطق الربط والحساب)

    public enum RelationType
    {
        Direct,         // ربط مباشر (1 إلى متعدد)
        Polymorphic,    // ربط مشروط (إذا كان النوع X اذهب للجدول Y)
        Virtual,        // علاقة وهمية للواجهة فقط
        Recursive       // علاقة ذاتية (مثل الهياكل الشجرية)
    }

    public enum CalcMethod
    {
        None,           // لا يوجد حساب، مجرد ربط بيانات
        Sum,            // جمع بسيط للقيم
        Rollup,         // تجميع تراكمي عبر المستويات (Trees)
        Weighted,       // ضرب (الكمية × السعر)
        Formula,        // استخدام معادلة برمجية مخصصة
        Lookup          // جلب قيمة واحدة فقط (VLOOKUP)
    }

    #endregion

    /// <summary>
    /// [SYS_DATA_MODEL]: محرك الاستدلال والروابط المنطقية.
    /// المسؤول عن بناء الشجر الحسابي وتحديد كيفية تدفق التكاليف بين الجداول.
    /// متوافق تماماً مع C# 7.3.
    /// </summary>
    public class DataModelEntity : IValidatableEntity
    {
        // ==============================================================================
        // SECTION 1: IDENTITY & ARCHITECTURE (هوية العلاقة)
        // ==============================================================================

        [JsonProperty("RELATION_KEY")]
        public string RelationKey { get; set; }

        [JsonProperty("PARENT_ENTITY_KEY")]
        public string ParentEntityKey { get; set; }

        [JsonProperty("CHILD_ENTITY_KEY")]
        public string ChildEntityKey { get; set; }

        [JsonProperty("RELATION_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public RelationType RelationType { get; set; }

        [JsonProperty("PARENT_COL")]
        public string ParentColumn { get; set; }

        [JsonProperty("CHILD_COL")]
        public string ChildColumn { get; set; }

        [JsonProperty("CALC_METHOD")]
        [JsonConverter(typeof(StringEnumConverter))]
        public CalcMethod Method { get; set; }

        [JsonProperty("TARGET_ROLE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public SemanticRole TargetRole { get; set; }

        [JsonProperty("IS_ACTIVE")]
        public bool IsActive { get; set; }

        // ==============================================================================
        // SECTION 2: PRESET & LOGIC (نظام القوالب والمنطق المتقدم)
        // ==============================================================================

        [JsonProperty("PRESET_KEY")]
        public string PresetKey { get; set; }

        [JsonProperty("JOIN_CONTEXT_OVERRIDE")]
        public JoinContextBag JoinContext { get; set; }

        [JsonProperty("UX_CONFIG_OVERRIDE")]
        public RelationUxConfig UxConfig { get; set; }

        // تخزين مؤقت للتوقيع لتحسين الأداء (Memoization)
        private string _cachedSignature;

        // المشيد لضمان استقرار الكائن في C# 7.3
        public DataModelEntity()
        {
            RelationKey = string.Empty;
            ParentEntityKey = string.Empty;
            ChildEntityKey = string.Empty;
            ParentColumn = string.Empty;
            ChildColumn = string.Empty;
            RelationType = RelationType.Direct;
            Method = CalcMethod.None;
            TargetRole = SemanticRole.NONE;
            IsActive = true;
            JoinContext = new JoinContextBag();
            UxConfig = new RelationUxConfig();
        }

        // ==============================================================================
        // SECTION 3: ENGINE HELPERS (مساعدات المحرك الذكي)
        // ==============================================================================

        public bool IsPolymorphic { get { return RelationType == RelationType.Polymorphic; } }

        /// <summary>
        /// توليد "توقيع" فريد للعلاقة لزيادة سرعة البحث في الذاكرة (Caching).
        /// يتم إنتاجه مرة واحدة فقط عند الطلب الأول (Lazy Loading).
        /// </summary>
        public string GetSignature()
        {
            if (_cachedSignature == null)
            {
                _cachedSignature = string.Intern(string.Format("{0}_{1}_{2}",
                    ParentEntityKey, RelationType, ChildEntityKey));
            }
            return _cachedSignature;
        }

        // ==============================================================================
        // SECTION 4: INTEGRITY VALIDATION (التحقق من السلامة المنطقية)
        // ==============================================================================

        public IEnumerable<ValidationResult> Validate(ValidationContext context)
        {
            if (string.IsNullOrWhiteSpace(RelationKey))
            {
                yield return ValidationResult.Error("RelationKey", null, "RELATION_KEY is mandatory.");
                yield break;
            }

            if (string.IsNullOrWhiteSpace(ParentEntityKey) || string.IsNullOrWhiteSpace(ChildEntityKey))
            {
                yield return ValidationResult.Error("Linkage", null, "Relationship must have both a Parent and a Child.");
            }

            if (IsPolymorphic && string.IsNullOrEmpty(JoinContext.DiscriminatorColumn))
            {
                yield return ValidationResult.Error("Discriminator", null, "Polymorphic relationships require a DiscriminatorColumn.");
            }

            if (RelationType != RelationType.Virtual)
            {
                if (string.IsNullOrWhiteSpace(ParentColumn) || string.IsNullOrWhiteSpace(ChildColumn))
                    yield return ValidationResult.Error("Columns", null, "Standard relations must define ParentCol and ChildCol.");
            }

            if (ParentEntityKey == ChildEntityKey && RelationType == RelationType.Direct)
            {
                yield return ValidationResult.Warning("Recursion", RelationKey, "Direct self-reference detected. Ensure safety in your rollup logic.");
            }
        }
    }

    #region Configuration Bags (حقائب الإعدادات المتقدمة)

    public sealed class JoinContextBag
    {
        public string DiscriminatorColumn { get; set; }
        public string DiscriminatorValue { get; set; }
        public string LogicKey { get; set; }

        [JsonExtensionData]
        public Dictionary<string, object> ExtraParameters { get; set; }

        public JoinContextBag()
        {
            ExtraParameters = new Dictionary<string, object>();
        }
    }

    public sealed class RelationUxConfig
    {
        public string Label { get; set; }
        public string Color { get; set; }
        public string Icon { get; set; }
        public bool Expanded { get; set; }
    }

    #endregion
}