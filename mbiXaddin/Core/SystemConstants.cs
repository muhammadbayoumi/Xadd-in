using System;

namespace mbiXaddin.Core.Constants
{
    /// <summary>
    /// [THE DICTIONARY]: المستودع المركزي لجميع الثوابت والمفاتيح في المنظومة.
    /// يضمن هذا الملف عدم تكرار النصوص الصلبة (Magic Strings) في الكود.
    /// </summary>
    public static class SystemConstants
    {
        // ==============================================================================
        // SECTION 1: CORE ENGINE TABLES (الجداول السبعة الأساسية)
        // ==============================================================================
        public static class Tables
        {
            public const string Definitions = "SYS_DEFINITIONS";
            public const string SchemaRules = "SYS_SCHEMA_RULES";
            public const string DataSources = "SYS_DATA_SOURCES";
            public const string DataMap = "SYS_DATA_MAP";
            public const string DataModel = "SYS_DATA_MODEL";
            public const string Presets = "SYS_CONFIG_PRESETS";
            public const string Navigation = "SYS_UI_NAVIGATION";
        }

        // ==============================================================================
        // SECTION 2: SEMANTIC ROLES (أدوار المحرك الحسابي)
        // ==============================================================================
        public static class Roles
        {
            public const string Id = "ID";
            public const string Price = "PRICE";
            public const string Qty = "QTY";
            public const string Total = "TOTAL";
            public const string Unit = "UNIT";
            public const string Name = "NAME";
            public const string Date = "DATE";
            public const string Currency = "CURRENCY";
        }

        // ==============================================================================
        // SECTION 3: JSON PROPERTY KEYS (مفاتيح الحقائب الموحدة)
        // ==============================================================================
        public static class ConfigKeys
        {
            // UX Properties
            public const string Color = "Color";
            public const string Width = "Width";
            public const string Format = "Format";
            public const string Align = "Align";
            public const string Icon = "Icon";
            public const string Visible = "Visible";

            // Logic Properties
            public const string Formula = "Formula";
            public const string Default = "Default";
            public const string Precision = "Precision";
            public const string LogicKey = "LogicKey";
        }

        // ==============================================================================
        // SECTION 4: DATA TRANSFORMS (أوامر تنظيف البيانات)
        // ==============================================================================
        public static class Transforms
        {
            public const string Trim = "TRIM";
            public const string Upper = "UPPER";
            public const string Lower = "LOWER";
            public const string ToDecimal = "TO_DECIMAL";
            public const string ToDate = "TO_DATE";
            public const string RemoveSymbols = "REMOVE_SYMBOLS";
            public const string CleanId = "CLEAN_ID";
        }

        // ==============================================================================
        // SECTION 5: DATABASE & EXCEL (التنسيقات والتواريخ)
        // ==============================================================================
        public static class Formats
        {
            public const string DbDateTime = "yyyy-MM-dd HH:mm:ss";
            public const string DbDateOnly = "yyyy-MM-dd";
            public static readonly DateTime ExcelBaseDate = new DateTime(1899, 12, 30);
            public static readonly DateTime MinDbDate = new DateTime(1900, 1, 1);
        }

        // ==============================================================================
        // SECTION 6: SYSTEM LOGGING (مستويات السجلات)
        // ==============================================================================
        public static class LogLevels
        {
            public const string Trace = "TRACE";
            public const string Debug = "DEBUG";
            public const string Info = "INFO";
            public const string Warn = "WARN";
            public const string Error = "ERROR";
            public const string Fatal = "FATAL";
        }

        // ==============================================================================
        // SECTION 7: ERROR CODES (أكواد الأخطاء الموحدة)
        // ==============================================================================
        public static class ErrorCodes
        {
            public const string InvalidFormat = "ERR_FORMAT";
            public const string OutOfRange = "ERR_RANGE";
            public const string TypeMismatch = "ERR_TYPE";
            public const string NullViolation = "ERR_NULL";
            public const string MappingError = "ERR_MAPPING";
            public const string AccessDenied = "ERR_ACCESS";
            public const string LogicError = "ERR_LOGIC";
        }
    }
}