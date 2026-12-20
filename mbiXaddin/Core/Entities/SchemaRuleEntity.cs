/* ========================================================================================================
 * FILE: SchemaRuleEntity.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Represents a single record from SYS_SCHEMA_RULES.
 * Defines one COLUMN inside a table: its type, role, visibility, and display settings.
 *
 * ENUMS (defined here):
 *   SemanticRole, ColumnDataType
 *
 * COLUMNS (14 total):
 *   Identity   : ENTITY_KEY, ATTRIBUTE_KEY
 *   Display    : DISPLAY_HEADER, ORDINAL_POS, LICENSE_TIER
 *   Behavior   : SEMANTIC_ROLE, DATA_TYPE, IS_PK
 *   Flags      : IS_MANDATORY, IS_VIRTUAL, IS_DERIVED, IS_VISIBLE
 *   JSON Bags  : UX_CONFIG, LOGIC_CONFIG
 * ======================================================================================================== */

using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Validation;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace mbiXaddin.Core.Entities
{
    // ============================================================
    // ENUMS
    // ============================================================

    /// <summary>
    /// The semantic meaning of this column in engine calculations.
    /// Tells CostEngine, CurrencyConverter, and UnitConverter what this column represents.
    /// Used in: SYS_SCHEMA_RULES.SEMANTIC_ROLE
    /// </summary>
    public enum SemanticRole
    {
        /// <summary>No special role. General data column.</summary>
        NONE,

        /// <summary>Unit price of an item.</summary>
        PRICE,

        /// <summary>Quantity or amount.</summary>
        QTY,

        /// <summary>Total cost = PRICE × QTY.</summary>
        TOTAL,

        /// <summary>Unit of measure (e.g. m², kg, hour).</summary>
        UNIT,

        /// <summary>Item name or description.</summary>
        NAME,

        /// <summary>Source value in a conversion table (e.g. USD in exchange rate).</summary>
        CONV_SOURCE,

        /// <summary>Target value in a conversion table (e.g. SAR in exchange rate).</summary>
        CONV_TARGET,

        /// <summary>Conversion factor (e.g. 3.75 for USD→SAR).</summary>
        CONV_FACTOR,

        /// <summary>Start date of a conversion validity range.</summary>
        CONV_DATE_START,

        /// <summary>End date of a conversion validity range.</summary>
        CONV_DATE_END,

        // ── MENU ROLES (data-driven document-library / dynamic ribbon menus) ──
        // Tag which column of a table feeds each part of a menu item, so the menu
        // builder binds by ROLE not by physical column name (rename-safe).
        // All singular (one column each) EXCEPT MENU_GROUP.

        /// <summary>Unique row key passed to the action (e.g. CodeKey). Falls back to the PK column.</summary>
        MENU_KEY,

        /// <summary>Button text for the row (e.g. document title).</summary>
        MENU_LABEL,

        /// <summary>ScreenTip (tooltip title) for the row.</summary>
        MENU_SCREENTIP,

        /// <summary>SuperTip (tooltip body) for the row.</summary>
        MENU_SUPERTIP,

        /// <summary>Icon key/file/Office-id for the row's button.</summary>
        MENU_ICON,

        /// <summary>Action name routed on click (e.g. Download / Stream / Export).</summary>
        MENU_ACTION,

        /// <summary>Direct-download URL for the row — used as-is.</summary>
        MENU_URL,

        /// <summary>A Google Drive share/view URL — the engine converts it to a direct-download link
        /// (uc?export=download&amp;id=…) before downloading. Use this instead of MENU_URL when the column
        /// holds Drive links rather than ready direct links.</summary>
        MENU_DRIVE_URL,

        /// <summary>File format/type (e.g. PDF, XLSX) — gives the correct extension and the app to open with.</summary>
        MENU_FORMAT,

        /// <summary>Sort order of the row within its deepest group. Lower = first.</summary>
        MENU_ORDER,

        /// <summary>
        /// Grouping column — the ONLY repeatable menu role. Tag MULTIPLE columns with this role to
        /// nest the menu to ANY depth: the builder orders them by ORDINAL_POS and creates one
        /// sub-menu level per column. Example: UIGroup(10) + Discipline(20) + PartTitle(30) → 3 levels.
        /// </summary>
        MENU_GROUP,

        /// <summary>
        /// Grouping column for an EXPORT TREE — the second repeatable role, and the aggregate twin of
        /// <see cref="MENU_GROUP"/>. Tag one or more columns to turn their DISTINCT VALUES into menu
        /// levels, where every node exports the rows beneath it.
        /// <para>
        /// Deliberately separate from MENU_GROUP even though both mean "one nesting level per column".
        /// MENU_GROUP makes folders around rows that are each their own menu item; EXPORT_GROUP makes
        /// menu items out of the values themselves. Keeping them apart lets one table be both a
        /// document library and an export tree, grouped differently.
        /// </para>
        /// <para>
        /// Replaces hand-authored pairs of rows. A category menu used to cost one SYS_EXPORT_VIEWS row
        /// plus one SYS_RIBBON_CONTROLS row per distinct value — 30 rows for a 14-category table, all
        /// of it derivable from SELECT DISTINCT, and all of it silently stale the moment the source
        /// adds a category.
        /// </para>
        /// </summary>
        EXPORT_GROUP,

        /// <summary>
        /// An ATTRIBUTE of a row, not a level of its hierarchy — the column a Faceted menu turns into
        /// tick rows the reader can switch off.
        ///
        /// <para>
        /// The distinction this role exists to draw, found in the live data: T_EUROCODE_LIB has a
        /// Status column reading CURRENT on 50 rows and SUPERSEDED on 13, and the same 13 also carry
        /// UISubGroup = 'Superseded drafts'. That subgroup value spans EIGHT different UIGroup parents
        /// while every other value in that column sits under exactly one — the signature of an
        /// attribute smuggled into a hierarchy column.
        /// </para>
        /// <para>
        /// No arrangement can rescue it, which is why a role was needed rather than another layout:
        /// Nested buries the 13 across 8 folders, Grouped scatters them across 18 separators, and Flat
        /// hides them entirely. A hierarchy answers WHERE a row lives; a facet answers WHAT IT IS, and
        /// a row has exactly one of the first and any number of the second.
        /// </para>
        /// <para>
        /// Repeatable, like the two grouping roles: tag several columns to get several tick blocks.
        /// Ordered by ORDINAL_POS. Untagged is the normal state — a table with no facet column renders
        /// exactly as it does today, and MENU_LAYOUT=Faceted on such a table says so in the log rather
        /// than drawing an empty block.
        /// </para>
        /// </summary>
        MENU_FACET,

        /// <summary>
        /// The edition year of a library row (e.g. CodeLibrary's EditionYear). Each book of a library menu
        /// takes the newest year among its rows and compares it with the book's MENU_LATEST_YEAR: when the
        /// latest edition is newer, the book's line adds " · not in this library" (#707, owner 2026-12-19).
        /// Untagged: no mark is ever shown.
        /// <para>
        /// Ship the reader first, tag the column second: a build that does not know this name refuses the
        /// cell. Tag it only once a release carries this value.
        /// </para>
        /// </summary>
        MENU_EDITION_YEAR,

        /// <summary>
        /// The column whose values are the ISO three-letter key of the countries asset (for example SAU, ARE; #854). When a country is
        /// chosen in the Region list of the RateX tab, an export of the table keeps only that country's rows;
        /// Global keeps every row (#836). One column per table.
        /// <para>
        /// Ship the reader first, tag the column second: a build that does not know this name refuses the
        /// cell. Tag it only once a release carries this value.
        /// </para>
        /// </summary>
        COUNTRY,

        /// <summary>
        /// The name of the newest edition the publisher has issued for this row's book (e.g. CodeLibrary's
        /// LatestEdition). A library menu shows it at the foot of the book's sub-menu (#707, owner 2026-12-19).
        /// <para>
        /// Ship the reader first, tag the column second: a build that does not know this name refuses the
        /// cell. Tag it only once a release carries this value.
        /// </para>
        /// </summary>
        MENU_LATEST_EDITION,

        /// <summary>
        /// The newest edition's year for this row's book (e.g. CodeLibrary's LatestYear). The book's line
        /// adds " · not in this library" when this year is newer than every MENU_EDITION_YEAR in the book
        /// (#707, owner 2026-12-19).
        /// <para>
        /// Ship the reader first, tag the column second: a build that does not know this name refuses the
        /// cell. Tag it only once a release carries this value.
        /// </para>
        /// </summary>
        MENU_LATEST_YEAR

        // ── FUTURE VALUES (add when needed — zero impact on existing data) ──
        // WEIGHT,           // Item weight — used by LogisticsCalculator for shipping cost
        // VOLUME,           // Item volume — used by LogisticsCalculator for container planning
        // CODE,             // Item code/SKU — used by search and cross-reference engines
        // CATEGORY,         // Classification column — used by grouping and reporting engines
        // STATUS,           // Row status (active/discontinued) — used by filtering engines
        // SUPPLIER,         // Supplier identifier — used by ComparisonEngine for vendor matching
        // CURRENCY,         // Currency code column — used by CurrencyConverter to identify source currency
        // DATE_EFFECTIVE,   // Effective date — used by engines to pick the correct price version
    }

    /// <summary>
    /// Data type of the column — used by SqlBuilderService and SmartConverter.
    /// Used in: SYS_SCHEMA_RULES.DATA_TYPE
    /// </summary>
    public enum ColumnDataType
    {
        /// <summary>Plain text. SQLite: TEXT</summary>
        TEXT,

        /// <summary>Decimal number. SQLite: REAL</summary>
        DECIMAL,

        /// <summary>Whole number. SQLite: INTEGER</summary>
        INT,

        /// <summary>True / False. SQLite: INTEGER (0 or 1)</summary>
        BOOL,

        /// <summary>Date only (yyyy-MM-dd). SQLite: TEXT</summary>
        DATE,

        /// <summary>Date and time (yyyy-MM-dd HH:mm:ss). SQLite: TEXT</summary>
        DATETIME,

        /// <summary>Globally unique identifier. SQLite: TEXT</summary>
        GUID,

        /// <summary>JSON object or array. SQLite: TEXT</summary>
        JSON,

        /// <summary>Percentage value (0–100 or 0–1). SQLite: REAL</summary>
        PERCENTAGE,

        /// <summary>Binary data. SQLite: BLOB</summary>
        BLOB
        // ── FUTURE VALUES (add when needed) ──
        // CURRENCY,     // Semantic alias for TEXT — enables auto-formatting with currency symbol
        // EMAIL,        // TEXT with email format validation
        // URL,          // TEXT with URL format validation
        // PHONE,        // TEXT with phone number formatting
    }

    // ============================================================
    // ENTITY CLASS
    // ============================================================

    /// <summary>
    /// A single record from SYS_SCHEMA_RULES.
    /// Defines one column inside a table registered in SYS_DEFINITIONS.
    /// </summary>
    public class SchemaRuleEntity : IValidatableEntity
    {
        // ============================================================
        // SECTION 1: IDENTITY COLUMNS
        // ============================================================

        /// <summary>
        /// Foreign key → SYS_DEFINITIONS.ENTITY_KEY.
        /// Identifies which table this column belongs to.
        /// Example: "T_MATERIAL_PRICES"
        /// </summary>
        [ConfigKey]
        [JsonProperty("ENTITY_KEY")]
        public string ENTITY_KEY { get; set; } = string.Empty;

        /// <summary>
        /// Column identifier — unique within the table.
        /// Example: "UNIT_PRICE", "ITEM_CODE", "CURRENCY"
        /// </summary>
        [ConfigKey]
        [JsonProperty("ATTRIBUTE_KEY")]
        public string ATTRIBUTE_KEY { get; set; } = string.Empty;

        // ============================================================
        // SECTION 2: DISPLAY COLUMNS
        // ============================================================

        /// <summary>
        /// Column header shown in Excel.
        /// Example: "Unit Price", "سعر الوحدة", "Item Code"
        /// </summary>
        [JsonProperty("DISPLAY_HEADER")]
        public string DISPLAY_HEADER { get; set; } = string.Empty;

        /// <summary>
        /// Column position in the sheet. Lower = appears first (leftmost).
        /// Use gaps: 10, 20, 30 for easy reordering later.
        /// </summary>
        [JsonProperty("ORDINAL_POS")]
        public int ORDINAL_POS { get; set; } = 0;

        /// <summary>
        /// Minimum license tier required to see this column.
        /// Inherits table's LICENSE_TIER if not set explicitly.
        /// </summary>
        [JsonProperty("LICENSE_TIER")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier LICENSE_TIER { get; set; } = LicenseTier.Free;

        // ============================================================
        // SECTION 3: BEHAVIOR COLUMNS
        // ============================================================

        /// <summary>
        /// Semantic meaning of this column in engine calculations.
        /// Tells CostEngine what this column represents.
        /// Allowed: NONE|PRICE|QTY|TOTAL|UNIT|NAME|CONV_SOURCE|CONV_TARGET|CONV_FACTOR|...
        /// </summary>
        [JsonProperty("SEMANTIC_ROLE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public SemanticRole SEMANTIC_ROLE { get; set; } = SemanticRole.NONE;

        /// <summary>
        /// Data type of this column.
        /// Used by SqlBuilderService (CREATE TABLE) and SmartConverter (parsing).
        /// Allowed: TEXT|DECIMAL|INT|BOOL|DATE|DATETIME|GUID|JSON|PERCENTAGE|BLOB
        /// </summary>
        [JsonProperty("DATA_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public ColumnDataType DATA_TYPE { get; set; } = ColumnDataType.TEXT;

        /// <summary>
        /// Is this column the primary key of its table?
        /// Only one column per table should have IS_PK = true.
        /// Default: false
        /// </summary>
        [JsonProperty("IS_PK")]
        public bool IS_PK { get; set; } = false;

        // ── FUTURE: IS_AUTO_GENERATED ──
        // When auto-increment INT or auto-generated GUID primary keys are needed,
        // add this property here (on the PK column itself — not in SYS_DEFINITIONS):
        //
        //   [JsonProperty("IS_AUTO_GENERATED")]
        //   public bool IS_AUTO_GENERATED { get; set; } = false;
        //
        // Effect: SqlBuilderService adds AUTOINCREMENT for INT, or generates
        //         Guid.NewGuid() for GUID columns during DataIngestionService INSERT.
        // This replaces the removed PK_TYPE from SYS_DEFINITIONS (TASK-001).

        // ── FUTURE: IS_UNIQUE ──
        // For columns that must have unique values but are NOT the primary key:
        //
        //   [JsonProperty("IS_UNIQUE")]
        //   public bool IS_UNIQUE { get; set; } = false;
        //
        // Effect: SqlBuilderService adds UNIQUE constraint in CREATE TABLE.
        //         DiagnosticsPanel checks for duplicate values.
        //         Validate() warns if IS_UNIQUE + IS_VIRTUAL (conflict).
        // Use for: EMAIL, VENDOR_CODE, NATIONAL_ID — columns where duplicates indicate data errors.

        // ── FUTURE: FK_REF ──
        // Direct foreign key reference — replaces LookupRef from LOGIC_CONFIG JSON:
        //
        //   [JsonProperty("FK_REF")]
        //   public string FK_REF { get; set; }
        //
        //   [JsonIgnore]
        //   public bool IS_FK => !string.IsNullOrWhiteSpace(FK_REF);
        //
        // Format: "ENTITY_KEY.ATTRIBUTE_KEY" (e.g. "REF_CURRENCIES.CODE")
        // Effect: ExportEngine creates Excel Data Validation dropdown.
        //         DataIngestionService validates values against referenced table.
        //         DiagnosticsPanel checks referential integrity.
        // When added: move LookupRef out of ColumnLogicConfig to avoid duplication.


        // ============================================================
        // SECTION 4: FLAG COLUMNS
        // ============================================================

        /// <summary>
        /// Must this column have a value? Validation rejects null/empty if true.
        /// Default: false
        /// </summary>
        [JsonProperty("IS_MANDATORY")]
        public bool IS_MANDATORY { get; set; } = false;

        /// <summary>
        /// Is this column virtual (not stored in the database)?
        /// Virtual columns exist only in the entity class — computed at runtime.
        /// Example: a "FullName" column built from FirstName + LastName.
        /// Default: false
        /// </summary>
        [JsonProperty("IS_VIRTUAL")]
        public bool IS_VIRTUAL { get; set; } = false;

        /// <summary>
        /// Is this column derived from other columns via a formula or calculation?
        /// Derived columns are stored in DB but never sourced from the TSV directly.
        /// Example: TOTAL_PRICE = UNIT_PRICE × QTY × EXCHANGE_RATE
        /// Default: false
        /// </summary>
        [JsonProperty("IS_DERIVED")]
        public bool IS_DERIVED { get; set; } = false;

        /// <summary>
        /// Should this column be shown to the user in Excel?
        /// false = column exists in DB but is hidden from the sheet (used internally).
        /// Default: true
        /// </summary>
        [JsonProperty("IS_VISIBLE")]
        public bool IS_VISIBLE { get; set; } = true;

        // ============================================================
        // SECTION 5: JSON BAGS — HYBRID PATTERN
        // ============================================================

        // --- UX_CONFIG ---

        /// <summary>
        /// Raw JSON stored in DB. Direct JSON only ($preset was retired).
        /// Example: {"Width": 120, "Format": "#,##0.00"}
        /// </summary>
        [JsonProperty("UX_CONFIG")]
        public string UX_CONFIG_RAW { get; set; }

        /// <summary>
        /// Resolved column display settings.
        /// Built once by ConfigResolver — zero parse cost on every read.
        /// </summary>
        [JsonIgnore]
        public ColumnUxConfig UX_CONFIG
        {
            get => _uxConfig ?? (_uxConfig = new ColumnUxConfig());
            set => _uxConfig = value;
        }
        private ColumnUxConfig _uxConfig;

        [JsonIgnore]
        public bool IsUxResolved => _uxConfig != null;

        // --- LOGIC_CONFIG ---

        /// <summary>
        /// Raw JSON stored in DB. Direct JSON only ($preset was retired).
        /// Example: {"Min": 0, "Max": 999999, "Formula": "..."}
        /// </summary>
        [JsonProperty("LOGIC_CONFIG")]
        public string LOGIC_CONFIG_RAW { get; set; }

        /// <summary>
        /// Resolved column validation and calculation rules.
        /// Built once by ConfigResolver — zero parse cost on every read.
        /// </summary>
        [JsonIgnore]
        public ColumnLogicConfig LOGIC_CONFIG
        {
            get => _logicConfig ?? (_logicConfig = new ColumnLogicConfig());
            set => _logicConfig = value;
        }
        private ColumnLogicConfig _logicConfig;

        [JsonIgnore]
        public bool IsLogicResolved => _logicConfig != null;

        // ============================================================
        // SECTION 6: COMPUTED PROPERTIES (not stored in DB)
        // ============================================================

        /// <summary>Composite key: ENTITY_KEY + "." + ATTRIBUTE_KEY</summary>
        [JsonIgnore]
        public string FullKey => $"{ENTITY_KEY}.{ATTRIBUTE_KEY}";

        /// <summary>Is this a conversion-related column?</summary>
        [JsonIgnore]
        public bool IsConversionColumn =>
            SEMANTIC_ROLE == SemanticRole.CONV_SOURCE ||
            SEMANTIC_ROLE == SemanticRole.CONV_TARGET ||
            SEMANTIC_ROLE == SemanticRole.CONV_FACTOR ||
            SEMANTIC_ROLE == SemanticRole.CONV_DATE_START ||
            SEMANTIC_ROLE == SemanticRole.CONV_DATE_END;

        /// <summary>Is this column part of cost calculations?</summary>
        [JsonIgnore]
        public bool IsPriceColumn =>
            SEMANTIC_ROLE == SemanticRole.PRICE ||
            SEMANTIC_ROLE == SemanticRole.TOTAL;

        /// <summary>Should this column be written to the database?</summary>
        [JsonIgnore]
        public bool ShouldPersist => !IS_VIRTUAL;


        // ============================================================
        // SECTION 7: VALIDATION
        // ============================================================

        public IEnumerable<ValidationResult> Validate()
        {
            // 1. ENTITY_KEY — mandatory
            if (string.IsNullOrWhiteSpace(ENTITY_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(ENTITY_KEY),
                    "ENTITY_KEY is mandatory — every column must belong to a table.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            // 2. ATTRIBUTE_KEY — mandatory
            if (string.IsNullOrWhiteSpace(ATTRIBUTE_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(ATTRIBUTE_KEY),
                    $"ATTRIBUTE_KEY is mandatory for table '{ENTITY_KEY}'.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            if (ATTRIBUTE_KEY.Length > 100)
                yield return ValidationResult.Fail(
                    nameof(ATTRIBUTE_KEY),
                    $"ATTRIBUTE_KEY '{ATTRIBUTE_KEY}' exceeds 100 characters.",
                    SystemConstants.ErrorCodes.ValueTooLong);

            // 3. DISPLAY_HEADER — mandatory
            if (string.IsNullOrWhiteSpace(DISPLAY_HEADER))
                yield return ValidationResult.Fail(
                    nameof(DISPLAY_HEADER),
                    $"Column '{FullKey}' is missing a DISPLAY_HEADER.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 4. ORDINAL_POS — must not be negative
            if (ORDINAL_POS < 0)
                yield return ValidationResult.Warn(
                    nameof(ORDINAL_POS),
                    $"Column '{FullKey}' has negative ORDINAL_POS '{ORDINAL_POS}'. Value 0 will be used.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 5. IS_VIRTUAL + IS_DERIVED conflict
            if (IS_VIRTUAL && IS_DERIVED)
                yield return ValidationResult.Warn(
                    nameof(IS_DERIVED),
                    $"Column '{FullKey}' is both VIRTUAL and DERIVED. VIRTUAL takes priority — column will not be stored.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 6. IS_PK + IS_VIRTUAL conflict
            if (IS_PK && IS_VIRTUAL)
                yield return ValidationResult.Fail(
                    nameof(IS_PK),
                    $"Column '{FullKey}' cannot be both a Primary Key and Virtual.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 7. IS_PK + IS_DERIVED conflict
            if (IS_PK && IS_DERIVED)
                yield return ValidationResult.Fail(
                    nameof(IS_PK),
                    $"Column '{FullKey}' cannot be both a Primary Key and Derived.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 8. CONV_FACTOR must be DECIMAL
            if (SEMANTIC_ROLE == SemanticRole.CONV_FACTOR && DATA_TYPE != ColumnDataType.DECIMAL)
                yield return ValidationResult.Warn(
                    nameof(DATA_TYPE),
                    $"Column '{FullKey}' has SEMANTIC_ROLE=CONV_FACTOR but DATA_TYPE='{DATA_TYPE}'. Expected DECIMAL.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 9. Date conversion columns must be DATE or DATETIME
            if ((SEMANTIC_ROLE == SemanticRole.CONV_DATE_START ||
                 SEMANTIC_ROLE == SemanticRole.CONV_DATE_END) &&
                DATA_TYPE != ColumnDataType.DATE &&
                DATA_TYPE != ColumnDataType.DATETIME)
                yield return ValidationResult.Warn(
                    nameof(DATA_TYPE),
                    $"Column '{FullKey}' has a date SEMANTIC_ROLE but DATA_TYPE='{DATA_TYPE}'. Expected DATE or DATETIME.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 10. PK should be mandatory — a null PK breaks MergeUpsert
            if (IS_PK && !IS_MANDATORY)
                yield return ValidationResult.Warn(
                    nameof(IS_MANDATORY),
                    $"Column '{FullKey}' is a Primary Key but IS_MANDATORY=false. " +
                    $"A null PK will cause MergeUpsert to fail. Recommended: set IS_MANDATORY=true.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 11. PRICE/QTY/TOTAL columns should be DECIMAL
            if ((SEMANTIC_ROLE == SemanticRole.PRICE ||
                 SEMANTIC_ROLE == SemanticRole.QTY ||
                 SEMANTIC_ROLE == SemanticRole.TOTAL) &&
                DATA_TYPE != ColumnDataType.DECIMAL &&
                DATA_TYPE != ColumnDataType.INT)
                yield return ValidationResult.Warn(
                    nameof(DATA_TYPE),
                    $"Column '{FullKey}' has SEMANTIC_ROLE={SEMANTIC_ROLE} but DATA_TYPE='{DATA_TYPE}'. " +
                    $"Numeric columns (PRICE/QTY/TOTAL) should be DECIMAL or INT for accurate calculations.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 12. IS_DERIVED without LOGIC_CONFIG.Formula is useless
            if (IS_DERIVED && (LOGIC_CONFIG == null || string.IsNullOrWhiteSpace(LOGIC_CONFIG.Formula)))
                yield return ValidationResult.Warn(
                    nameof(IS_DERIVED),
                    $"Column '{FullKey}' is IS_DERIVED=true but has no Formula in LOGIC_CONFIG. " +
                    $"This column will remain empty — it has no source (not from TSV) and no formula to compute.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 13. Config bags — JSON syntax + unknown keys (silent-typo guard), + color value check.
            foreach (var r in ConfigValidator.ValidateBag<ColumnUxConfig>("UX_CONFIG", UX_CONFIG_RAW)) yield return r;
            foreach (var r in ConfigValidator.ValidateBag<ColumnLogicConfig>("LOGIC_CONFIG", LOGIC_CONFIG_RAW)) yield return r;
            foreach (var r in ConfigValidator.ValidateHexColor("UX_CONFIG", "HeaderColor", UX_CONFIG?.HeaderColor)) yield return r;
        }

        public override string ToString() =>
            $"[{DATA_TYPE}] {FullKey} — {DISPLAY_HEADER} ({SEMANTIC_ROLE})";
    }

    // ============================================================
    // NESTED: ColumnUxConfig
    // ============================================================

    /// <summary>
    /// Resolved column display settings from UX_CONFIG_RAW.
    /// Built once by ConfigResolver.
    /// </summary>
    public sealed class ColumnUxConfig
    {
        /// <summary>Column width in Excel (characters). Example: 15</summary>
        public int? Width { get; set; }

        /// <summary>Number format string. Example: "#,##0.00" or "dd/MM/yyyy"</summary>
        public string Format { get; set; }

        /// <summary>Cell horizontal alignment. Allowed: "Left"|"Center"|"Right"</summary>
        public string Align { get; set; }

        /// <summary>Header background color. Hex: "#4472C4"</summary>
        public string HeaderColor { get; set; }

        /// <summary>Wrap text in cell. Default: false</summary>
        public bool? WrapText { get; set; }

        /// <summary>Auto-fit this column's width to its content (overrides Width). Default: false</summary>
        public bool? AutoFit { get; set; }

        /// <summary>Fills null values from parent/preset config.</summary>
        /// 
        // ── FUTURE PROPERTIES (add as needed — ConfigResolver picks them up automatically) ──
        // public string FontColor { get; set; }          // Cell font color "#FF0000" — negative prices in red
        // public string BackColor { get; set; }          // Cell background color — highlight important columns
        // public bool? Locked { get; set; }              // Protect column from editing (with AllowEdit on table)
        // public bool? Hidden { get; set; }              // Hide column in Excel (alternative to IS_VISIBLE)
        // public string ConditionalFormat { get; set; }  // JSON rules for conditional formatting
        // public string NumberPrefix { get; set; }       // Text before number: "SAR "
        // public string NumberSuffix { get; set; }       // Text after number: " /m²"
        //
        // To add any property (this entity file is the canonical home — always start here):
        //   1. Add the property here + a line in Merge() (parent inheritance).
        //   2. Apply it in ExportEngine / WorksheetRenderer when writing to Excel
        //      (e.g. ApplyColumnFormats / ApplyAutoFit).
        //   3. Surface it in EtlInfoBuilder (BuildColumnUx) so the ETL Inspector shows it.
        //   No changes needed in: ConfigResolver, TsvParser, MetadataOrchestrator, DB schema.

        public void Merge(ColumnUxConfig parent)
        {
            if (parent == null) return;
            if (Width == null) Width = parent.Width;
            if (Format == null) Format = parent.Format;
            if (Align == null) Align = parent.Align;
            if (HeaderColor == null) HeaderColor = parent.HeaderColor;
            if (WrapText == null) WrapText = parent.WrapText;
            if (AutoFit == null) AutoFit = parent.AutoFit;
        }
    }

    // ============================================================
    // NESTED: ColumnLogicConfig
    // ============================================================

    /// <summary>
    /// Resolved column validation and calculation rules from LOGIC_CONFIG_RAW.
    /// Built once by ConfigResolver.
    /// </summary>
    public sealed class ColumnLogicConfig
    {
        /// <summary>Minimum allowed value (for DECIMAL / INT columns).</summary>
        public decimal? Min { get; set; }

        /// <summary>Maximum allowed value (for DECIMAL / INT columns).</summary>
        public decimal? Max { get; set; }

        /// <summary>
        /// Calculation formula for IS_DERIVED columns.
        /// References other ATTRIBUTE_KEYs by name.
        /// Example: "UNIT_PRICE * QTY * EXCHANGE_RATE"
        /// </summary>
        public string Formula { get; set; }

        /// <summary>
        /// Foreign key reference: "ENTITY_KEY.ATTRIBUTE_KEY".
        /// FUTURE — not yet applied by ExportEngine; only ListSource Static/Distinct produce Excel
        /// dropdowns today. Example: "REF_CURRENCY_LIST.CURRENCY_CODE"
        /// </summary>
        public string LookupRef { get; set; }

        /// <summary>Default value when source data is null or missing.</summary>
        public string DefaultVal { get; set; }

        /// <summary>Fills null values from parent/preset config.</summary>
        /// 


        /// <summary>
        /// Source of dropdown list values.
        /// Allowed: null (no list) | "Static" | "Distinct"
        /// Static  = use ListItems comma-separated values
        /// Distinct = auto-extract unique values from column data
        /// </summary>
        public string ListSource { get; set; }

        /// <summary>
        /// Comma-separated values for Static lists.
        /// Example: "Approved,Pending,Rejected"
        /// Ignored when ListSource = "Distinct"
        /// </summary>
        public string ListItems { get; set; }

        /// <summary>
        /// Show error when user enters a value not in the list?
        /// true  = strict (reject invalid values)
        /// false = warning only (allow but warn)
        /// Default: false
        /// </summary>
        public bool? ListStrict { get; set; }

        [JsonIgnore]
        public bool HasList => !string.IsNullOrEmpty(ListSource);

        [JsonIgnore]
        public bool IsStaticList => string.Equals(ListSource, "Static", StringComparison.OrdinalIgnoreCase);

        [JsonIgnore]
        public bool IsDistinctList => string.Equals(ListSource, "Distinct", StringComparison.OrdinalIgnoreCase);


        // ── FUTURE PROPERTIES (add as needed — ConfigResolver picks them up automatically) ──
        // public string Regex { get; set; }              // Validation pattern: "^[A-Z]{2}-\\d{3}$"
        // public bool? UniqueInTable { get; set; }       // Reject duplicate values (alternative to IS_UNIQUE column)
        // public int? RoundTo { get; set; }              // Auto-round decimals: 2 = 1234.567 → 1234.57
        // public string Aggregate { get; set; }          // Default aggregation: "SUM" / "COUNT" / "AVG" / "NONE"
        // public string ForeignKey { get; set; }         // FK reference (will be replaced by FK_REF column)
        // public string Transform { get; set; }          // Override TRANSFORM_CHAIN from SYS_DATA_MAP for this column
        //
        // NOTE: When FK_REF is added as a direct column on SchemaRuleEntity,
        //       LookupRef above should be deprecated (kept for backward compatibility)
        //       and FK_REF should be the primary FK mechanism.

        public void Merge(ColumnLogicConfig parent)
        {
            if (parent == null) return;
            if (Min == null) Min = parent.Min;
            if (Max == null) Max = parent.Max;
            if (Formula == null) Formula = parent.Formula;
            if (LookupRef == null) LookupRef = parent.LookupRef;
            if (DefaultVal == null) DefaultVal = parent.DefaultVal;

            if (ListSource == null) ListSource = parent.ListSource;
            if (ListItems == null) ListItems = parent.ListItems;
            if (ListStrict == null) ListStrict = parent.ListStrict;
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SYS_SCHEMA_RULES
 * Complete reference for every column: role, importance, allowed values, and future extensions.
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌─────────────────────────────────────────────────────────────────────────────────────────────────┐
 * │  🔴 CRITICAL  — Must be set. System breaks without it.                                          │
 * │  🟠 IMPORTANT — Strongly recommended. Wrong value causes incorrect behavior.                    │
 * │  🟡 USEFUL    — Optional but adds real value.                                                   │
 * │  🟢 OPTIONAL  — Safe to leave empty.                                                            │
 * └─────────────────────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION A — IDENTITY COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌────────────────┬──────────────────────────────────────────────────────────────────────────────┐
 * │ ENTITY_KEY     │ 🔴 CRITICAL                                                                  │
 * ├────────────────┼──────────────────────────────────────────────────────────────────────────────┤
 * │ Role           │ Links this column to its parent table in SYS_DEFINITIONS.                    │
 * │ Rules          │ Must match an existing ENTITY_KEY in SYS_DEFINITIONS exactly.                │
 * │ Example        │ "T_MATERIAL_PRICES"                                                          │
 * │ Future         │ No change planned — frozen as a FK reference.                                │
 * └────────────────┴──────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌────────────────┬──────────────────────────────────────────────────────────────────────────────┐
 * │ ATTRIBUTE_KEY  │ 🔴 CRITICAL                                                                  │
 * ├────────────────┼──────────────────────────────────────────────────────────────────────────────┤
 * │ Role           │ Unique column identifier within its table.                                    │
 * │                │ Used as the SQLite column name and the TSV header matcher.                   │
 * │ Rules          │ UPPER_SNAKE_CASE. Max 100 chars. Unique within ENTITY_KEY.                   │
 * │ Examples       │ "UNIT_PRICE" / "ITEM_CODE" / "CURRENCY" / "DATE_FROM"                       │
 * │ Future         │ No change planned — frozen as the column identity.                           │
 * └────────────────┴──────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION B — DISPLAY COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌────────────────┬──────────────────────────────────────────────────────────────────────────────┐
 * │ DISPLAY_HEADER │ 🔴 CRITICAL                                                                  │
 * ├────────────────┼──────────────────────────────────────────────────────────────────────────────┤
 * │ Role           │ The column header shown in the Excel sheet.                                   │
 * │ Rules          │ Free text, any language. Keep concise.                                        │
 * │ Examples       │ "Unit Price" / "سعر الوحدة" / "Currency" / "Date From"                      │
 * │ Future         │ DISPLAY_HEADER_AR for bilingual headers.                                     │
 * └────────────────┴──────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌─────────────┬─────────────────────────────────────────────────────────────────────────────────┐
 * │ ORDINAL_POS │ 🟠 IMPORTANT                                                                    │
 * ├─────────────┼─────────────────────────────────────────────────────────────────────────────────┤
 * │ Role        │ Column order in the Excel sheet. Lower = leftmost.                               │
 * │ Rules       │ Integer ≥ 0. Use gaps: 10, 20, 30 for easy reordering.                          │
 * │ Example     │ ITEM_CODE=10, ITEM_NAME=20, UNIT=30, UNIT_PRICE=40, CURRENCY=50                 │
 * │ Future      │ No change planned. Gap-based ordering is already future-proof.                  │
 * └─────────────┴─────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌─────────────────┬───────────────────────────────────────────────────────────────────────────┐
 * │ LICENSE_TIER    │ 🟠 IMPORTANT                                                               │
 * ├─────────────────┼───────────────────────────────────────────────────────────────────────────┤
 * │ Role            │ Hides sensitive columns from lower-tier users.                              │
 * │                 │ Example: Hide supplier margin column from Standard users.                   │
 * │ Values          │ Free | Standard | Premium | Admin                                           │
 * │ Future          │ Column-level encryption for Admin-tier columns.                             │
 * └─────────────────┴───────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION C — BEHAVIOR COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌───────────────┬─────────────────────────────────────────────────────────────────────────────┐
 * │ SEMANTIC_ROLE │ 🔴 CRITICAL for engine columns                                              │
 * ├───────────────┼─────────────────────────────────────────────────────────────────────────────┤
 * │ Role          │ Tells CostEngine, CurrencyConverter, UnitConverter what this column means.   │
 * │               │ Without SEMANTIC_ROLE, the engine cannot calculate anything automatically.   │
 * ├───────────────┼─────────────────────────────────────────────────────────────────────────────┤
 * │ NONE          │ General data. Engine ignores it in calculations.                             │
 * │ PRICE         │ Unit price. Engine reads this for cost calculation.                          │
 * │ QTY           │ Quantity. Engine multiplies PRICE × QTY.                                    │
 * │ TOTAL         │ Result of PRICE × QTY. Usually IS_DERIVED = true.                           │
 * │ UNIT          │ Unit of measure. Used in UnitConverter for conversion.                       │
 * │ NAME          │ Item name or description. Used in reports and BOQ output.                    │
 * │ CONV_SOURCE   │ Source currency/unit in a conversion table.                                  │
 * │ CONV_TARGET   │ Target currency/unit in a conversion table.                                  │
 * │ CONV_FACTOR   │ Conversion multiplier. Must be DATA_TYPE = DECIMAL.                          │
 * │ CONV_DATE_START│ Start of conversion validity. Must be DATE or DATETIME.                    │
 * │ CONV_DATE_END │ End of conversion validity. Must be DATE or DATETIME.                       │
 * ├───────────────┼─────────────────────────────────────────────────────────────────────────────┤
 * │ Future        │ WEIGHT: item weight for logistics cost calculation.                          │
 * │               │ VOLUME: item volume for shipping calculation.                                │
 * │               │ Effect: add enum value + handle in LogisticsCalculator.                     │
 * └───────────────┴─────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌───────────────┬─────────────────────────────────────────────────────────────────────────────┐
 * │ DATA_TYPE     │ 🔴 CRITICAL                                                                 │
 * ├───────────────┼─────────────────────────────────────────────────────────────────────────────┤
 * │ Role          │ Drives two critical operations:                                               │
 * │               │ 1. SqlBuilderService: determines SQLite column type in CREATE TABLE.         │
 * │               │ 2. SmartConverter: determines how raw TSV text is parsed.                   │
 * ├───────────────┼─────────────────────────────────────────────────────────────────────────────┤
 * │ TEXT          │ SQLite: TEXT. No conversion. Default.                                        │
 * │ DECIMAL       │ SQLite: REAL. SmartConverter handles "1,234.56" and "1.234,56".             │
 * │ INT           │ SQLite: INTEGER. Truncates decimal values automatically.                     │
 * │ BOOL          │ SQLite: INTEGER (0/1). Accepts: true/false/yes/no/1/0/نعم/لا               │
 * │ DATE          │ SQLite: TEXT "yyyy-MM-dd". Multiple input formats supported.                 │
 * │ DATETIME      │ SQLite: TEXT "yyyy-MM-dd HH:mm:ss".                                         │
 * │ GUID          │ SQLite: TEXT. UUID format validated automatically.                           │
 * │ JSON          │ SQLite: TEXT. Stored and retrieved as-is.                                    │
 * │ PERCENTAGE    │ SQLite: REAL. Same as DECIMAL — semantic label only.                        │
 * │ BLOB          │ SQLite: BLOB. Binary data — rarely used.                                    │
 * └───────────────┴─────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌────────┬────────────────────────────────────────────────────────────────────────────────────┐
 * │ IS_PK  │ 🟠 IMPORTANT                                                                       │
 * ├────────┼────────────────────────────────────────────────────────────────────────────────────┤
 * │ Role   │ Marks this column as the table's primary key in SQLite.                             │
 * │        │ Used by SqlBuilderService and MergeUpsert strategy.                                │
 * │ Rules  │ - Only ONE column per table should have IS_PK = true                               │
 * │        │ - Cannot be IS_VIRTUAL or IS_DERIVED                                               │
 * │ Future │ Composite PK: multiple IS_PK = true columns in the same table.                    │
 * │        │ Effect: SqlBuilderService generates compound PRIMARY KEY constraint.               │
 * └────────┴────────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION D — FLAG COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 *  Flag          Default  Role
 *  ─────────────────────────────────────────────────────────────────────────────────────────────
 *  IS_MANDATORY  false    Validation rejects null/empty values. Use for key business columns.
 *  IS_VIRTUAL    false    Column exists in entity class only. Never stored in SQLite.
 *                         Use for: computed display values, UI helpers.
 *  IS_DERIVED    false    Column is stored but never sourced from TSV.
 *                         Value is calculated from LOGIC_CONFIG.Formula at runtime.
 *                         Use for: TOTAL = PRICE × QTY × RATE
 *  IS_VISIBLE    true     Controls column visibility in Excel sheet.
 *                         false = column in DB but hidden from user.
 *                         Use for: internal IDs, sync timestamps, audit fields.
 *  ─────────────────────────────────────────────────────────────────────────────────────────────
 *
 *  Flag Conflict Rules (enforced by Validate()):
 *    IS_PK=true  + IS_VIRTUAL=true  → ERROR   (PK must be persisted)
 *    IS_PK=true  + IS_DERIVED=true  → ERROR   (PK cannot be calculated)
 *    IS_VIRTUAL  + IS_DERIVED       → WARNING (VIRTUAL takes priority)
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION E — JSON BAGS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌────────────┬──────────────────────────────────────────────────────────────────────────────────┐
 * │ UX_CONFIG  │ 🟡 USEFUL                                                                        │
 * ├────────────┼──────────────────────────────────────────────────────────────────────────────────┤
 * │ Role       │ Controls how this column looks in the Excel sheet.                                │
 * │ Input      │ Direct JSON only — {"$preset":"KEY"} was retired and is ignored                  │
 * │            │ Option 2: {"Width": 120, "Format": "#,##0.00", "Align": "Right"}                 │
 * │            │ Example: {"Width": 200}                                                          │
 * ├────────────┼──────────────────────────────────────────────────────────────────────────────────┤
 * │ Width      │ Column width in characters. Example: 10 (narrow) / 25 (wide)                    │
 * │ Format     │ Excel number/date format. "#,##0.00" / "dd/MM/yyyy" / "@" (text)                │
 * │ Align      │ "Left" | "Center" | "Right"                                                      │
 * │ HeaderColor│ Hex color for header cell background. Example: "#4472C4"                        │
 * │ WrapText   │ true | false                                                                     │
 * ├────────────┼──────────────────────────────────────────────────────────────────────────────────┤
 * │ Future     │ Locked: true/false — protect cell from editing                                   │
 * │            │ DropdownRef: "ENTITY_KEY.ATTRIBUTE_KEY" — Excel data validation dropdown        │
 * │            │ ConditionalFormat: rules for color-coding values                                 │
 * └────────────┴──────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────────┬────────────────────────────────────────────────────────────────────────────┐
 * │ LOGIC_CONFIG     │ 🟠 IMPORTANT for engine and validation                                     │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ Role             │ Controls validation rules and calculation formulas for this column.         │
 * │ Input            │ Direct JSON, same as UX_CONFIG ($preset retired)                          │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ Min / Max        │ Value range for DECIMAL and INT columns.                                   │
 * │                  │ Example: {"Min": 0, "Max": 1000000}                                        │
 * │ Formula          │ Expression for IS_DERIVED columns.                                         │
 * │                  │ Example: "UNIT_PRICE * QTY * EXCHANGE_RATE"                               │
 * │ LookupRef        │ Foreign key for dropdown validation.                                        │
 * │                  │ Example: "REF_CURRENCY_LIST.CURRENCY_CODE"                                │
 * │ DefaultVal       │ Value used when source data is null or missing.                             │
 * │                  │ Example: "0" for price columns / "USD" for currency                       │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ Future           │ Regex: validation pattern for text columns                                  │
 * │                  │ Required: overrides IS_MANDATORY at engine level                            │
 * │                  │ Transform: override TRANSFORM_CHAIN from SYS_DATA_MAP for this column      │
 * └──────────────────┴────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION F — QUICK REFERENCE TABLE
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 *  Column          Priority   Default    Allowed Values
 *  ──────────────────────────────────────────────────────────────────────────────────────────────
 *  ENTITY_KEY      🔴         (required) Must match SYS_DEFINITIONS.ENTITY_KEY
 *  ATTRIBUTE_KEY   🔴         (required) UPPER_SNAKE_CASE, unique within table, max 100 chars
 *  DISPLAY_HEADER  🔴         (required) Any text — shown as Excel column header
 *  ORDINAL_POS     🟠         0          Integer ≥ 0 — use gaps: 10, 20, 30
 *  LICENSE_TIER    🟠         Free       Free | Standard | Premium | Admin
 *  SEMANTIC_ROLE   🔴*        NONE       NONE|PRICE|QTY|TOTAL|UNIT|NAME|CONV_*
 *  DATA_TYPE       🔴         TEXT       TEXT|DECIMAL|INT|BOOL|DATE|DATETIME|GUID|JSON|PERCENTAGE|BLOB
 *  IS_PK           🟠         false      true | false — one per table only
 *  IS_MANDATORY    🟡         false      true | false
 *  IS_VIRTUAL      🟡         false      true | false — not stored in DB
 *  IS_DERIVED      🟡         false      true | false — calculated, not from TSV
 *  IS_VISIBLE      🟡         true       true | false — hidden from Excel sheet
 *  UX_CONFIG       🟡         null       JSON direct only ($preset retired)
 *  LOGIC_CONFIG    🟠         null       JSON direct only ($preset retired)
 *  ──────────────────────────────────────────────────────────────────────────────────────────────
 *  * SEMANTIC_ROLE is CRITICAL only for columns used in engine calculations.
 *    General reference columns can safely use NONE.
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */