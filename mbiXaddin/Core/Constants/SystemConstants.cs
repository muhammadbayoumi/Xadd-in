/* ========================================================================================================
 * FILE: SystemConstants.cs
 * NAMESPACE: mbiXaddin.Core.Constants
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة: القاموس المركزي للنظام.
 * لا Magic Strings في أي مكان آخر — كل نص ثابت يُعرَّف هنا ويُستخدم بالاسم.
 *
 * SECTIONS:
 *   1. Tables             → الجداول الحاكمة الستة (TIER 1)
 *   2. EngineTables       → جداول محرك الحسابات (TIER 2)
 *   3. OperationalTables  → جداول البيانات التشغيلية (TIER 3)
 *   4. EntityTypes        → أنواع الكيانات في SYS_DEFINITIONS
 *   5. SemanticRoles      → أدوار الأعمدة في SYS_SCHEMA_RULES
 *   6. DataTypes          → أنواع البيانات المدعومة
 *   7. SourceTypes        → أنواع مصادر البيانات في SYS_DATA_MAP
 *   8. MatchModes         → أوضاع المطابقة في SYS_DATA_MAP
 *   9. RelationTypes      → أنواع العلاقات في SYS_DATA_MODEL
 *  10. TargetBags         → حقائب JSON في SYS_CONFIG_PRESETS
 *  11. ConfigKeys         → مفاتيح موحدة داخل حقائب JSON
 *  12. Transforms         → أوامر تنظيف البيانات في DataSanitizer
 *  13. Formats            → تنسيقات التاريخ والأرقام الموحدة
 *  14. ErrorCodes         → أكواد الأخطاء لنظام التحقق
 *  15. LogLevels          → مستويات السجل (تعكس LoggerService الموجود)
 * ======================================================================================================== */

namespace mbiXaddin.Core.Constants
{
    /// <summary>
    /// القاموس المركزي للنظام.
    /// استخدم هذا الملف دائماً بدلاً من كتابة النصوص الثابتة مباشرة في الكود.
    /// </summary>
    public static class SystemConstants
    {
        // ============================================================
        // SECTION 1: TIER 1 — الجداول الحاكمة الستة (لا تتغير أبداً)
        // ============================================================

        /// <summary>أسماء الجداول الحاكمة التي تُعرِّف هيكل النظام كاملاً.</summary>
        public static class Tables
        {
            /// <summary>سجل كل كيان في النظام — العمود الفقري.</summary>
            public const string Definitions = "SYS_DEFINITIONS";

            /// <summary>مواصفات أعمدة كل كيان — القواعد والأنواع والأدوار.</summary>
            public const string SchemaRules = "SYS_SCHEMA_RULES";

            /// <summary>بوابة مصادر البيانات — روابط التحميل والسياق.</summary>
            public const string DataSources = "SYS_DATA_SOURCES";

            /// <summary>خريطة ترجمة الأعمدة — يربط المصدر الخارجي بالهيكل الداخلي.</summary>
            public const string DataMap = "SYS_DATA_MAP";

            /// <summary>نموذج العلاقات — يحدد كيفية ربط الجداول وحساب النتائج.</summary>
            public const string DataModel = "SYS_DATA_MODEL";

            /// <summary>مستودع القوالب الجاهزة — لإعادة استخدام إعدادات JSON.</summary>
            public const string ConfigPresets = "SYS_CONFIG_PRESETS";
        }

        // ============================================================
        // SECTION 2: TIER 2 — جداول محرك الحسابات
        // ============================================================

        /// <summary>الجداول التي يستدعيها المحرك أثناء عمليات الحساب والتحويل.</summary>
        public static class EngineTables
        {
            // محرك التحويل
            public const string ExchangeRates = "SYS_EXCHANGE_RATES";
            public const string UnitConversions = "SYS_UNIT_CONVERSIONS";
            public const string Geography = "SYS_GEOGRAPHY";
            public const string MaterialClasses = "SYS_MATERIAL_CLASSES";
            public const string TradeAgreements = "SYS_TRADE_AGREEMENTS";

            // محرك التكلفة
            public const string CostComponents = "SYS_COST_COMPONENTS";
            public const string LogisticsMatrix = "SYS_LOGISTICS_MATRIX";
            public const string CustomsTariffs = "SYS_CUSTOMS_TARIFFS";
            public const string PortCharges = "SYS_PORT_CHARGES";
            public const string InsuranceRates = "SYS_INSURANCE_RATES";

            // محرك التجميع
            public const string AssemblyMethods = "SYS_ASSEMBLY_METHODS";
            public const string LaborCategories = "SYS_LABOR_CATEGORIES";
            public const string EquipmentRates = "SYS_EQUIPMENT_RATES";
            public const string ProductivityFactors = "SYS_PRODUCTIVITY_FACTORS";

            // محرك التدقيق
            public const string AuditLog = "SYS_AUDIT_LOG";
            public const string PriceTrace = "SYS_PRICE_TRACE";
            public const string PriceSnapshots = "SYS_PRICE_SNAPSHOTS";
        }

        // ============================================================
        // SECTION 3: TIER 3 — جداول البيانات التشغيلية
        // ============================================================

        /// <summary>الجداول التي تحمل البيانات الفعلية اليومية للمشاريع والأسعار.</summary>
        public static class OperationalTables
        {
            // مراجع ثابتة
            public const string Materials = "T_MATERIALS";
            public const string Labor = "T_LABOR";
            public const string Equipment = "T_EQUIPMENT";
            public const string Vendors = "T_VENDORS";
            public const string Assemblies = "STD_ASSEMBLIES";

            // أسعار حية
            public const string VendorPrices = "T_VENDOR_PRICES";
            public const string LaborRates = "T_LABOR_RATES";
            public const string ExchangeLive = "T_EXCHANGE_RATES_LIVE";

            // بيانات المشروع
            public const string Projects = "T_PROJECTS";
            public const string ProjectParams = "T_PROJECT_PARAMS";

            // نتائج
            public const string BoqBreakdown = "T_BOQ_BREAKDOWN";
            public const string ComparisonMatrix = "T_COMPARISON_MATRIX";
        }

        // ============================================================
        // SECTION 4: أنواع الكيانات (EntityType في SYS_DEFINITIONS)
        // ============================================================

        /// <summary>قيم حقل ENTITY_TYPE في SYS_DEFINITIONS.</summary>
        public static class EntityTypes
        {
            /// <summary>جدول تكلفة — يحتوي على أسعار أو معدلات مالية.</summary>
            public const string Cost = "COST";

            /// <summary>جدول أداء — معدلات إنتاجية وأوقات تنفيذ.</summary>
            public const string Performance = "PERF";

            /// <summary>جدول مرجعي — بيانات ثابتة للبحث والربط.</summary>
            public const string Reference = "REF";

            /// <summary>جدول مقارنة — يجمع بيانات من مصادر متعددة لنفس البند.</summary>
            public const string Comparison = "COMP";

            /// <summary>جدول تحويل — أسعار صرف أو وحدات قياس.</summary>
            public const string Conversion = "CONVERSION";

            /// <summary>جدول محرك التكلفة — يُستخدم مباشرة في الحسابات.</summary>
            public const string CostEngine = "COST_ENG";

            /// <summary>جدول التدقيق — تتبع العمليات والتغييرات.</summary>
            public const string Audit = "AUDIT";

            /// <summary>جدول التجميع — طرق تنفيذ البنود المركبة.</summary>
            public const string Assembly = "ASSEMBLY";
        }

        // ============================================================
        // SECTION 5: الأدوار الدلالية (SemanticRole في SYS_SCHEMA_RULES)
        // ============================================================

        /// <summary>قيم حقل SEMANTIC_ROLE — يخبر المحرك بوظيفة كل عمود.</summary>
        public static class SemanticRoles
        {
            public const string Price = "PRICE";
            public const string Quantity = "QTY";
            public const string Total = "TOTAL";
            public const string Unit = "UNIT";
            public const string Name = "NAME";
            public const string None = "NONE";

            // أدوار التحويل
            public const string ConvSource = "CONV_SOURCE";
            public const string ConvTarget = "CONV_TARGET";
            public const string ConvFactor = "CONV_FACTOR";
            public const string ConvDateStart = "CONV_DATE_START";
            public const string ConvDateEnd = "CONV_DATE_END";
        }

        // ============================================================
        // SECTION 6: أنواع البيانات (DataType في SYS_SCHEMA_RULES)
        // ============================================================

        /// <summary>قيم حقل DATA_TYPE — النوع المنطقي للعمود.</summary>
        public static class DataTypes
        {
            public const string Decimal = "DECIMAL";
            public const string Integer = "INT";
            public const string Text = "TEXT";
            public const string Boolean = "BOOL";
            public const string Date = "DATE";
            public const string DateTime = "DATETIME";
            public const string Guid = "GUID";
            public const string Json = "JSON";
            public const string Percentage = "PERCENTAGE";
            public const string Blob = "BLOB";
        }

        // ============================================================
        // SECTION 7: أنواع مصادر البيانات (SourceType في SYS_DATA_MAP)
        // ============================================================

        /// <summary>كيف يجد المحرك القيمة في الملف الخارجي.</summary>
        public static class SourceTypes
        {
            /// <summary>يقرأ من عمود في الـ Header بالاسم.</summary>
            public const string Header = "Header";

            /// <summary>يقرأ من موضع (Index) محدد في الصف.</summary>
            public const string Index = "Index";

            /// <summary>يأخذ القيمة من CONTEXT_PROPS في SYS_DATA_SOURCES.</summary>
            public const string Context = "Context";

            /// <summary>قيمة ثابتة مكتوبة في PROCESS_CONFIG.Default.</summary>
            public const string Constant = "Constant";

            /// <summary>معادلة مركّبة تُحسب من أعمدة أخرى.</summary>
            public const string Formula = "Formula";
        }

        // ============================================================
        // SECTION 8: أوضاع المطابقة (MatchMode في SYS_DATA_MAP)
        // ============================================================

        /// <summary>كيف يقارن المحرك اسم العمود الخارجي بالاسم المتوقع.</summary>
        public static class MatchModes
        {
            public const string Exact = "Exact";
            public const string Contains = "Contains";
            public const string StartsWith = "StartsWith";
            public const string Regex = "Regex";
            public const string Fuzzy = "Fuzzy";
        }

        // ============================================================
        // SECTION 9: أنواع العلاقات (RelationType في SYS_DATA_MODEL)
        // ============================================================

        /// <summary>نوع العلاقة بين جدولين في SYS_DATA_MODEL.</summary>
        public static class RelationTypes
        {
            public const string Direct = "DIRECT";
            public const string Polymorphic = "POLYMORPHIC";
            public const string AutoResolve = "AUTO_RESOLVE";
        }

        // ============================================================
        // SECTION 10: حقائب JSON (TargetBag في SYS_CONFIG_PRESETS)
        // ============================================================

        /// <summary>
        /// يحدد أي حقل JSON في الكيان الهدف يذهب إليه هذا الـ Preset.
        /// مثال: {"$preset": "COL_PRICE"} في UX_CONFIG لعمود سعر.
        /// </summary>
        public static class TargetBags
        {
            public const string UxConfig = "UX_CONFIG";
            public const string SysConfig = "SYS_CONFIG";
            public const string LogicConfig = "LOGIC_CONFIG";
            public const string ContextProps = "CONTEXT_PROPS";
            public const string ProcessConfig = "PROCESS_CONFIG";
        }

        // ============================================================
        // SECTION 11: مفاتيح JSON الموحدة (ConfigKeys)
        // ============================================================

        /// <summary>أسماء الخصائص داخل حقائب JSON — يمنع تعارض الأسماء.</summary>
        public static class ConfigKeys
        {
            // UX_CONFIG
            public const string Width = "Width";
            public const string Color = "Color";
            public const string Format = "Format";
            public const string IsVisible = "IsVisible";
            public const string ViewMode = "ViewMode";
            public const string UiGroup = "UiGroup";
            public const string UiOrder = "UiOrder";
            public const string IconKey = "IconKey";

            // SYS_CONFIG
            public const string StorageStrategy = "StorageStrategy";
            public const string UpdateStrategy = "UpdateStrategy";
            public const string LicenseTier = "LicenseTier";
            public const string IsActive = "IsActive";

            // LOGIC_CONFIG
            public const string Formula = "Formula";
            public const string Condition = "Condition";
            public const string LookupTable = "LookupTable";
            public const string LookupKey = "LookupKey";

            // CONTEXT_PROPS
            public const string Currency = "Currency";
            public const string Region = "Region";
            public const string Priority = "Priority";
            public const string ValidFrom = "ValidFrom";
            public const string ValidTo = "ValidTo";
            public const string IsTaxIncluded = "IsTaxIncluded";
            public const string Provider = "Provider";
            public const string SyncFreq = "SyncFreq";

            // PROCESS_CONFIG
            public const string DefaultValue = "Default";
            public const string IsCritical = "Critical";
            public const string CustomRegex = "CustomRegex";
            public const string LookupTableKey = "LookupTableKey";

            // بروتوكول استدعاء Preset
            /// <summary>
            /// مفتاح الاستدعاء: {"$preset": "COL_PRICE"}
            /// يمكن مع Override: {"$preset": "COL_PRICE", "Width": 200}
            /// </summary>
            public const string PresetRef = "$preset";
        }

        // ============================================================
        // SECTION 12: أوامر تنظيف البيانات (Transforms)
        // ============================================================

        /// <summary>
        /// أوامر TRANSFORM_CHAIN في SYS_DATA_MAP.
        /// يفهمها DataSanitizer ويطبقها بالترتيب المكتوب.
        /// مثال: "TRIM|UPPER|TO_DECIMAL"
        /// </summary>
        public static class Transforms
        {
            // نصية
            public const string Trim = "TRIM";
            public const string Upper = "UPPER";
            public const string Lower = "LOWER";

            // تحويل النوع
            public const string ToDecimal = "TO_DECIMAL";
            public const string ToInt = "TO_INT";
            public const string ToDate = "TO_DATE";
            public const string ToBool = "TO_BOOL";

            // حسابية
            public const string Abs = "ABS";

            // نصية متقدمة
            public const string Substring = "SUBSTRING";
            public const string JsonExtract = "JSON_EXTRACT";

            /// <summary>الفاصل بين الأوامر في TRANSFORM_CHAIN.</summary>
            public const string ChainSeparator = "|";
        }

        // ============================================================
        // SECTION 13: تنسيقات التاريخ والأرقام الموحدة
        // ============================================================

        /// <summary>
        /// الصيغ الموحدة للتواريخ والأرقام.
        /// استخدمها في كل مكان يتعامل مع التاريخ لضمان الاتساق.
        /// </summary>
        public static class Formats
        {
            /// <summary>تنسيق قاعدة البيانات (ISO 8601 كامل) — مطابق لـ LocalDbManager.</summary>
            public const string DbDateTime = "yyyy-MM-dd HH:mm:ss";

            /// <summary>تنسيق التاريخ فقط للقاعدة.</summary>
            public const string DbDateOnly = "yyyy-MM-dd";

            /// <summary>تنسيق العرض للمستخدم.</summary>
            public const string DisplayDate = "dd/MM/yyyy";

            /// <summary>تنسيق العرض مع الوقت.</summary>
            public const string DisplayDateTime = "dd/MM/yyyy HH:mm";

            /// <summary>تنسيق الأرقام بفاصل آلاف وخانتين عشريتين.</summary>
            public const string NumberWithComma = "#,##0.00";
        }

        // ============================================================
        // SECTION 14: أكواد الأخطاء (ErrorCodes)
        // ============================================================

        /// <summary>
        /// كود موحد لكل نوع خطأ في نظام التحقق واللوج.
        /// يسهّل البحث في السجلات وتصنيف الأخطاء برمجياً.
        /// </summary>
        public static class ErrorCodes
        {
            // أخطاء البيانات
            public const string InvalidFormat = "ERR_FORMAT";
            public const string NullOrEmpty = "ERR_NULL";
            public const string ValueTooLong = "ERR_LENGTH";
            public const string InvalidReference = "ERR_REF";
            public const string DuplicateKey = "ERR_DUPLICATE";

            // أخطاء النظام
            public const string TierTooLow = "ERR_TIER";
            public const string CircularInheritance = "ERR_CIRCULAR";
            public const string MissingRequired = "ERR_REQUIRED";
            public const string InvalidPreset = "ERR_PRESET";
            public const string InvalidFormula = "ERR_FORMULA";
            public const string UnknownTransform = "ERR_TRANSFORM";
            public const string InvalidTargetBag = "ERR_TARGET_BAG";

            // أخطاء قاعدة البيانات
            public const string DbWriteFailed = "ERR_DB_WRITE";
            public const string DbReadFailed = "ERR_DB_READ";
            public const string SchemaMismatch = "ERR_SCHEMA";

            // أخطاء المحرك الحسابي
            public const string NoExchangeRate = "ERR_NO_RATE";
            public const string NoUnitConversion = "ERR_NO_UNIT";
            public const string CalcOverflow = "ERR_OVERFLOW";
            public const string MissingCostData = "ERR_NO_COST";
        }

        // ============================================================
        // SECTION 15: مستويات السجل (LogLevels)
        // ============================================================

        /// <summary>
        /// تعكس المستويات المستخدمة في LoggerService الموجود في المشروع.
        /// استخدمها عند بناء رسائل اللوج برمجياً أو فلترة السجلات.
        /// </summary>
        public static class LogLevels
        {
            public const string Trace = "TRACE";
            public const string Debug = "DEBUG";
            public const string Info = "INFO";
            public const string Warning = "WARN";
            public const string Error = "ERROR";
            public const string Critical = "FATAL";

            /// <summary>
            /// عرض ثابت لمحاذاة مستوى اللوج في ملفات السجل.
            /// استخدمه مع PadRight عند تنسيق السطر:
            /// <c>level.PadRight(LogLevels.PaddedWidth)</c>
            /// </summary>
            public const int PaddedWidth = 5;
        }
    }
}