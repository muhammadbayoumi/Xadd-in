/* ========================================================================================================
 * FILE: SystemConstants.cs
 * NAMESPACE: mbiXaddin.Core.Constants
 * --------------------------------------------------------------------------------------------------------
 * Philosophy: The central dictionary of the system.
 * No Magic Strings anywhere else — every constant string is defined here and used by name.
 *
 * SECTIONS:
 *   1. Tables             → The six governing tables (TIER 1)
 *   2. EngineTables       → Calculation engine tables (TIER 2)
 *   3. OperationalTables  → Operational data tables (TIER 3)
 *   4. EntityTypes        → Entity types in SYS_DEFINITIONS
 *   5. SemanticRoles      → Column roles in SYS_SCHEMA_RULES
 *   6. DataTypes          → Supported data types
 *   7. SourceTypes        → Data source types in SYS_DATA_MAP
 *   8. MatchModes         → Matching modes in SYS_DATA_MAP
 *   9. RelationTypes      → Relation types in SYS_DATA_MODEL
 *  10. ConfigKeys         → Unified keys inside JSON bags
 *  12. Transforms         → Data cleaning commands in DataSanitizer
 *  13. Formats            → Unified date and number formats
 *  14. ErrorCodes         → Error codes for the validation system
 *  15. LogLevels          → Log levels (reflect the existing LoggerService)
 * ======================================================================================================== */

namespace mbiXaddin.Core.Constants
{
    /// <summary>
    /// The central dictionary of the system.
    /// Always use this file instead of writing constant strings directly in the code.
    /// </summary>
    public static class SystemConstants
    {
        // ============================================================
        // SECTION 1: TIER 1 — The six governing tables (never change)
        // ============================================================

        /// <summary>Names of the governing tables that define the entire system structure.</summary>
        public static class Tables
        {
            /// <summary>Record of every entity in the system — the backbone.</summary>
            public const string Definitions = "SYS_DEFINITIONS";

            /// <summary>Column specifications for each entity — rules, types, and roles.</summary>
            public const string SchemaRules = "SYS_SCHEMA_RULES";

            /// <summary>Data sources gateway — download links and context.</summary>
            public const string DataSources = "SYS_DATA_SOURCES";

            /// <summary>Column translation map — links the external source to the internal structure.</summary>
            public const string DataMap = "SYS_DATA_MAP";

            /// <summary>Relations model — defines how tables are linked and results are calculated.</summary>
            public const string DataModel = "SYS_DATA_MODEL";
        }

        // ============================================================
        // SECTION 2: TIER 2 — Calculation engine tables
        // ============================================================

        /// <summary>The tables the engine calls during calculation and conversion operations.</summary>
        public static class EngineTables
        {
            // Conversion engine
            public const string ExchangeRates = "SYS_EXCHANGE_RATES";
            public const string UnitConversions = "SYS_UNIT_CONVERSIONS";
            public const string Geography = "SYS_GEOGRAPHY";
            public const string MaterialClasses = "SYS_MATERIAL_CLASSES";
            public const string TradeAgreements = "SYS_TRADE_AGREEMENTS";

            // Cost engine
            public const string CostComponents = "SYS_COST_COMPONENTS";
            public const string LogisticsMatrix = "SYS_LOGISTICS_MATRIX";
            public const string CustomsTariffs = "SYS_CUSTOMS_TARIFFS";
            public const string PortCharges = "SYS_PORT_CHARGES";
            public const string InsuranceRates = "SYS_INSURANCE_RATES";

            // Assembly engine
            public const string AssemblyMethods = "SYS_ASSEMBLY_METHODS";
            public const string LaborCategories = "SYS_LABOR_CATEGORIES";
            public const string EquipmentRates = "SYS_EQUIPMENT_RATES";
            public const string ProductivityFactors = "SYS_PRODUCTIVITY_FACTORS";

            // Audit engine
            public const string AuditLog = "SYS_AUDIT_LOG";
            public const string PriceTrace = "SYS_PRICE_TRACE";
            public const string PriceSnapshots = "SYS_PRICE_SNAPSHOTS";
        }

        // ============================================================
        // SECTION 3: TIER 3 — Operational data tables
        // ============================================================

        /// <summary>The tables that hold the actual daily data for projects and prices.</summary>
        public static class OperationalTables
        {
            // Static references
            public const string Materials = "T_MATERIALS";
            public const string Labor = "T_LABOR";
            public const string Equipment = "T_EQUIPMENT";
            public const string Vendors = "T_VENDORS";
            public const string Assemblies = "STD_ASSEMBLIES";

            // Live prices
            public const string VendorPrices = "T_VENDOR_PRICES";
            public const string LaborRates = "T_LABOR_RATES";
            public const string ExchangeLive = "T_EXCHANGE_RATES_LIVE";

            // Project data
            public const string Projects = "T_PROJECTS";
            public const string ProjectParams = "T_PROJECT_PARAMS";

            // Results
            public const string BoqBreakdown = "T_BOQ_BREAKDOWN";
            public const string ComparisonMatrix = "T_COMPARISON_MATRIX";
        }

        // ============================================================
        // SECTION 4: Entity types (EntityType in SYS_DEFINITIONS)
        // ============================================================

        /// <summary>Values of the ENTITY_TYPE field in SYS_DEFINITIONS.</summary>
        public static class EntityTypes
        {
            /// <summary>Cost table — contains prices or financial rates.</summary>
            public const string Cost = "COST";

            /// <summary>Performance table — productivity rates and execution times.</summary>
            public const string Performance = "PERF";

            /// <summary>Reference table — static data for lookup and linking.</summary>
            public const string Reference = "REF";

            /// <summary>Comparison table — aggregates data from multiple sources for the same item.</summary>
            public const string Comparison = "COMP";

            /// <summary>Conversion table — exchange rates or units of measure.</summary>
            public const string Conversion = "CONVERSION";

            /// <summary>Cost engine table — used directly in calculations.</summary>
            public const string CostEngine = "COST_ENG";

            /// <summary>Audit table — tracks operations and changes.</summary>
            public const string Audit = "AUDIT";

            /// <summary>Assembly table — methods for executing composite items.</summary>
            public const string Assembly = "ASSEMBLY";
        }

        // ============================================================
        // SECTION 5: Semantic roles (SemanticRole in SYS_SCHEMA_RULES)
        // ============================================================

        /// <summary>Values of the SEMANTIC_ROLE field — tells the engine the function of each column.</summary>
        public static class SemanticRoles
        {
            public const string Price = "PRICE";
            public const string Quantity = "QTY";
            public const string Total = "TOTAL";
            public const string Unit = "UNIT";
            public const string Name = "NAME";
            public const string None = "NONE";

            // Conversion roles
            public const string ConvSource = "CONV_SOURCE";
            public const string ConvTarget = "CONV_TARGET";
            public const string ConvFactor = "CONV_FACTOR";
            public const string ConvDateStart = "CONV_DATE_START";
            public const string ConvDateEnd = "CONV_DATE_END";
        }

        // ============================================================
        // SECTION 6: Data types (DataType in SYS_SCHEMA_RULES)
        // ============================================================

        /// <summary>Values of the DATA_TYPE field — the logical type of the column.</summary>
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
        // SECTION 7: Data source types (SourceType in SYS_DATA_MAP)
        // ============================================================

        /// <summary>How the engine finds the value in the external file.</summary>
        public static class SourceTypes
        {
            /// <summary>Reads from a column in the Header by name.</summary>
            public const string Header = "Header";

            /// <summary>Reads from a specific position (Index) in the row.</summary>
            public const string Index = "Index";

            /// <summary>Takes the value from CONTEXT_PROPS in SYS_DATA_SOURCES.</summary>
            public const string Context = "Context";

            /// <summary>A constant value written in PROCESS_CONFIG.Default.</summary>
            public const string Constant = "Constant";

            /// <summary>A composite formula computed from other columns.</summary>
            public const string Formula = "Formula";
        }

        // ============================================================
        // SECTION 8: Matching modes (MatchMode in SYS_DATA_MAP)
        // ============================================================

        /// <summary>How the engine compares the external column name with the expected name.</summary>
        public static class MatchModes
        {
            public const string Exact = "Exact";
            public const string Contains = "Contains";
            public const string StartsWith = "StartsWith";
            public const string Regex = "Regex";
            public const string Fuzzy = "Fuzzy";
        }

        // ============================================================
        // SECTION 9: Relation types (RelationType in SYS_DATA_MODEL)
        // ============================================================

        /// <summary>The type of relation between two tables in SYS_DATA_MODEL.</summary>
        public static class RelationTypes
        {
            public const string Direct = "DIRECT";
            public const string Polymorphic = "POLYMORPHIC";
            public const string AutoResolve = "AUTO_RESOLVE";
        }

        // ============================================================
        // SECTION 10: Unified JSON keys (ConfigKeys)
        // ============================================================

        /// <summary>Names of the properties inside JSON bags — prevents name conflicts.</summary>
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

        }

        // ============================================================
        // SECTION 12: Data cleaning commands (Transforms)
        // ============================================================

        /// <summary>
        /// TRANSFORM_CHAIN commands in SYS_DATA_MAP.
        /// DataSanitizer understands them and applies them in the written order.
        /// Example: "TRIM|UPPER|TO_DECIMAL"
        /// </summary>
        public static class Transforms
        {
            // Textual
            public const string Trim = "TRIM";
            public const string Upper = "UPPER";
            public const string Lower = "LOWER";

            // Type conversion
            public const string ToDecimal = "TO_DECIMAL";
            public const string ToInt = "TO_INT";
            public const string ToDate = "TO_DATE";
            public const string ToBool = "TO_BOOL";

            // Arithmetic
            public const string Abs = "ABS";

            // Advanced textual
            public const string Substring = "SUBSTRING";
            public const string JsonExtract = "JSON_EXTRACT";

            /// <summary>The separator between commands in TRANSFORM_CHAIN.</summary>
            public const string ChainSeparator = "|";
        }

        // ============================================================
        // SECTION 13: Unified date and number formats
        // ============================================================

        /// <summary>
        /// The unified formats for dates and numbers.
        /// Use them everywhere that deals with dates to ensure consistency.
        /// </summary>
        public static class Formats
        {
            /// <summary>Database format (full ISO 8601) — matching LocalDbManager.</summary>
            public const string DbDateTime = "yyyy-MM-dd HH:mm:ss";

            /// <summary>Date-only format for the database.</summary>
            public const string DbDateOnly = "yyyy-MM-dd";

            /// <summary>Display format for the user.</summary>
            public const string DisplayDate = "dd/MM/yyyy";

            /// <summary>Display format with time.</summary>
            public const string DisplayDateTime = "dd/MM/yyyy HH:mm";

            /// <summary>Number format with thousands separator and two decimal places.</summary>
            public const string NumberWithComma = "#,##0.00";
        }

        // ============================================================
        // SECTION 14: Error codes (ErrorCodes)
        // ============================================================

        /// <summary>
        /// A unified code for each type of error in the validation and logging system.
        /// Facilitates searching the logs and classifying errors programmatically.
        /// </summary>
        public static class ErrorCodes
        {
            // Data errors
            public const string InvalidFormat = "ERR_FORMAT";
            public const string NullOrEmpty = "ERR_NULL";
            public const string ValueTooLong = "ERR_LENGTH";
            public const string InvalidReference = "ERR_REF";
            public const string DuplicateKey = "ERR_DUPLICATE";

            // System errors
            public const string TierTooLow = "ERR_TIER";
            public const string CircularInheritance = "ERR_CIRCULAR";
            public const string MissingRequired = "ERR_REQUIRED";
            public const string InvalidPreset = "ERR_PRESET";
            public const string InvalidFormula = "ERR_FORMULA";
            public const string UnknownTransform = "ERR_TRANSFORM";

            // Database errors
            public const string DbWriteFailed = "ERR_DB_WRITE";
            public const string DbReadFailed = "ERR_DB_READ";
            public const string SchemaMismatch = "ERR_SCHEMA";

            // Calculation engine errors
            public const string NoExchangeRate = "ERR_NO_RATE";
            public const string NoUnitConversion = "ERR_NO_UNIT";
            public const string CalcOverflow = "ERR_OVERFLOW";
            public const string MissingCostData = "ERR_NO_COST";
        }

        // ============================================================
        // SECTION 15: Log levels (LogLevels)
        // ============================================================

        /// <summary>
        /// Reflects the levels used in the LoggerService that exists in the project.
        /// Use them when building log messages programmatically or filtering the logs.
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
            /// A fixed width for aligning the log level in the log files.
            /// Use it with PadRight when formatting the line:
            /// <c>level.PadRight(LogLevels.PaddedWidth)</c>
            /// </summary>
            public const int PaddedWidth = 5;
        }
    }
}