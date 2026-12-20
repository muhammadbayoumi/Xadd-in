/* ========================================================================================================
 * FILE: TableDefinitionEntity.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Represents a single record from SYS_DEFINITIONS.
 *
 * HYBRID PATTERN for JSON Bags (UX_CONFIG / SYS_CONFIG):
 *   - RAW  string  → stored in DB, direct JSON only ($preset was retired)
 *   - Resolved class → built once by ConfigResolver, read directly with no parsing cost
 *
 * ENUMS (defined here):
 *   EntityType, BusinessDomain, UpdateStrategy, ViewMode
 *
 * COLUMNS (15 total):
 *   Mandatory  : ENTITY_KEY, DISPLAY_NAME, ENTITY_TYPE, LICENSE_TIER, IS_ACTIVE
 *   Important  : STORAGE_STRATEGY, PARENT_KEY
 *   UI         : VIEW_MODE, IS_VISIBLE
 *   JSON Bags  : UX_CONFIG, SYS_CONFIG, RIBBON_CONFIG, EXPORT_CONFIG
 *   Classify   : BUSINESS_DOMAIN
 * ======================================================================================================== */

using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Validation;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.Entities
{
    // ============================================================
    // ENUMS
    // ============================================================

    /// <summary>
    /// The kind of table (SYS_DEFINITIONS.ENTITY_TYPE). A kind exists only because the add-in treats it
    /// differently (#829). Names written before the four kinds are read through EntityTypeNames.
    /// </summary>
    public enum EntityType
    {
        /// <summary>Prices. Warns when no column has SEMANTIC_ROLE=PRICE.</summary>
        PRICE_LIST,
        /// <summary>Exchange rates or unit conversions. Fails without CONV_SOURCE, CONV_TARGET and CONV_FACTOR.</summary>
        CONVERSION,
        /// <summary>Files opened from a menu. Checks its MENU_* columns.</summary>
        DOCUMENT_LIBRARY,
        /// <summary>Every other table: lookups, directories, settings. No check of its own.</summary>
        REFERENCE
    }

    /// <summary>
    /// Reads ENTITY_TYPE names (#829). The one list of the names written before the four kinds:
    /// TsvParser (the config sheet) and EntityTypeConverter (the local cache) both read it.
    /// </summary>
    public static class EntityTypeNames
    {
        /// <summary>Each old name and the kind it is read as. CONVERSION kept its name, so it is not here.</summary>
        public static readonly IReadOnlyDictionary<string, EntityType> Legacy =
            new Dictionary<string, EntityType>(StringComparer.OrdinalIgnoreCase)
            {
                { "COST", EntityType.PRICE_LIST },
                { "COST_ENG", EntityType.PRICE_LIST },
                { "LIBRARY", EntityType.DOCUMENT_LIBRARY },
                { "REF", EntityType.REFERENCE },
                { "SYSTEM", EntityType.REFERENCE },
                { "ASSEMBLY", EntityType.REFERENCE },
                { "PERF", EntityType.REFERENCE },
                { "COMP", EntityType.REFERENCE },
                { "AUDIT", EntityType.REFERENCE }
            };

        /// <summary>
        /// Reads one name: a kind's own name or an old name, in any letter case, spaces at either end
        /// ignored. A blank, a number, a comma list or an unknown name returns false.
        /// </summary>
        public static bool TryRead(string raw, out EntityType kind)
        {
            kind = default(EntityType);
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string name = raw.Trim();
            if (name.IndexOf(',') >= 0 || char.IsDigit(name[0]) || name[0] == '-' || name[0] == '+')
                return false;
            if (Legacy.TryGetValue(name, out kind)) return true;
            return Enum.TryParse(name, true, out kind) && Enum.IsDefined(typeof(EntityType), kind);
        }
    }

    /// <summary>
    /// ENTITY_TYPE in JSON, which is how the local cache is read back. Reads a kind's name or an old
    /// name through EntityTypeNames.TryRead, so a cache written before the four kinds still loads (#829).
    /// Writes the kind's name.
    /// </summary>
    public sealed class EntityTypeConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType) =>
            (Nullable.GetUnderlyingType(objectType) ?? objectType) == typeof(EntityType);

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;
            if (reader.TokenType == JsonToken.String)
            {
                string raw = (string)reader.Value;
                if (string.IsNullOrWhiteSpace(raw)) return null;
                EntityType kind;
                if (EntityTypeNames.TryRead(raw, out kind)) return kind;
            }
            throw new JsonSerializationException(
                "ENTITY_TYPE '" + reader.Value + "' is not one of " +
                string.Join(", ", Enum.GetNames(typeof(EntityType))) + ".");
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            if (value == null) writer.WriteNull();
            else writer.WriteValue(value.ToString());
        }
    }

    /// <summary>
    /// The module a table belongs to, so each module's content can stand on its own (owner, 2026-12-17,
    /// #679). Used in: SYS_DEFINITIONS.BUSINESS_DOMAIN. Read case-insensitively, so RATEX reads as RateX.
    /// The earlier values (MATERIAL … GARB) were never set on any row and were replaced.
    /// </summary>
    public enum BusinessDomain
    {
        /// <summary>RateX: prices, BOQs, suppliers, currencies and exchange rates for pricing, tender and cost control.</summary>
        RateX,
        /// <summary>StationX's tables.</summary>
        StationX,
        /// <summary>RebarX's tables.</summary>
        RebarX,
        /// <summary>The Repository tab's libraries: codes, sheets, bulletins.</summary>
        Repository,
        /// <summary>Tables every module shares, such as units, unit conversions and the country reference.</summary>
        XTable
    }

    /// <summary>
    /// Data update strategy — how new data replaces or merges with existing data.
    /// Used in: SYS_DEFINITIONS.STORAGE_STRATEGY
    /// </summary>
    public enum UpdateStrategy
    {
        /// <summary>Delete all existing rows then insert fresh data.</summary>
        ReplaceAll,
        /// <summary>Insert new rows or update existing ones by primary key (UPSERT).</summary>
        MergeUpsert,
        /// <summary>Only insert new rows — skip duplicates silently.</summary>
        Append
    }

    /// <summary>
    /// How the table data is displayed in Excel.
    /// Used in: SYS_DEFINITIONS.VIEW_MODE
    /// </summary>
    public enum ViewMode
    {
        /// <summary>Standard grid view (default).</summary>
        Table,
        /// <summary>Card-style view for detail records.</summary>
        Card,
        /// <summary>Chart view for visual data.</summary>
        Chart
    }

    //  PkType enum REMOVED.
    // PK_TYPE was redundant — IS_PK + DATA_TYPE in SYS_SCHEMA_RULES already
    // provide all the information SqlBuilderService needs to build CREATE TABLE.
    // If auto-increment or GUID generation is needed in the future, add
    // IS_AUTO_GENERATED property to SchemaRuleEntity on the PK column itself.


    // ============================================================
    // ENTITY CLASS
    // ============================================================

    /// <summary>
    /// A single record from SYS_DEFINITIONS.
    /// Defines an entity (table) in the system: name, type, access rights, and display settings.
    /// </summary>
    public class TableDefinitionEntity : IValidatableEntity
    {
        // ============================================================
        // SECTION 1: MANDATORY COLUMNS
        // ============================================================

        /// <summary>
        /// Primary key — unique entity identifier.
        /// Example: "T_MATERIALS", "SYS_EXCHANGE_RATES"
        /// </summary>
        [ConfigKey]
        [JsonProperty("ENTITY_KEY")]
        public string ENTITY_KEY { get; set; } = string.Empty;

        /// <summary>
        /// Display name shown in the Ribbon and UI.
        /// Example: "Material Prices"
        /// </summary>
        [JsonProperty("DISPLAY_NAME")]
        public string DISPLAY_NAME { get; set; } = string.Empty;

        /// <summary>
        /// The kind of table: PRICE_LIST, CONVERSION, DOCUMENT_LIBRARY or REFERENCE (#829).
        /// Names written before the four kinds are read too (EntityTypeNames).
        /// </summary>
        [JsonProperty("ENTITY_TYPE")]
        [JsonConverter(typeof(EntityTypeConverter))]
        public EntityType? ENTITY_TYPE { get; set; }

        /// <summary>
        /// Minimum license tier required to view this entity.
        /// Allowed: Free | Standard | Premium | Admin
        /// </summary>
        [JsonProperty("LICENSE_TIER")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier LICENSE_TIER { get; set; } = LicenseTier.Free;

        /// <summary>
        /// Is this entity active?
        /// false = ignored completely by all services and UI.
        /// </summary>
        [JsonProperty("IS_ACTIVE")]
        public bool IS_ACTIVE { get; set; } = true;

        /// <summary>
        /// Controls visibility in Ribbon menus.
        /// false = hidden from menu but still syncs and works.
        /// Different from IS_ACTIVE: IS_ACTIVE=false stops everything.
        /// IS_VISIBLE=false only hides from UI.
        /// </summary>
        [JsonProperty("IS_VISIBLE")]
        public bool IS_VISIBLE { get; set; } = true;

        // ============================================================
        // SECTION 2: IMPORTANT COLUMNS
        // ============================================================

        /// <summary>
        /// Data update strategy.
        /// Allowed: ReplaceAll | MergeUpsert | Append
        /// Default: MergeUpsert
        /// </summary>
        [JsonProperty("STORAGE_STRATEGY")]
        [JsonConverter(typeof(StringEnumConverter))]
        public UpdateStrategy STORAGE_STRATEGY { get; set; } = UpdateStrategy.MergeUpsert;

        /// <summary>
        /// Parent entity key for inheritance.
        /// null = root entity.
        /// </summary>
        [JsonProperty("PARENT_KEY")]
        public string PARENT_KEY { get; set; }

        // ============================================================
        // SECTION 3: UI COLUMNS
        // ============================================================

        /// <summary>
        /// Display mode in Excel.
        /// Allowed: Table | Card | Chart
        /// </summary>
        [JsonProperty("VIEW_MODE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public ViewMode VIEW_MODE { get; set; } = ViewMode.Table;


        // ============================================================
        // SECTION 4: CLASSIFICATION COLUMNS
        // ============================================================

        /// <summary>
        /// The module the table belongs to.
        /// Allowed: RateX | StationX | RebarX | Repository | XTable
        /// </summary>
        [JsonProperty("BUSINESS_DOMAIN")]
        [JsonConverter(typeof(StringEnumConverter))]
        public BusinessDomain? BUSINESS_DOMAIN { get; set; }


        // ============================================================
        // SECTION 5: JSON BAGS — HYBRID PATTERN
        // ============================================================
        // RAW  = stored in DB, direct JSON only ($preset was retired)
        // Resolved = built ONCE by ConfigResolver — zero parse cost on every read

        // --- UX_CONFIG ---

        /// <summary>
        /// Raw JSON string stored in the database.
        /// Accepts direct JSON: {"TabColor": "#FF0000", "ZoomLevel": 90}
        /// ($preset was retired — it is ignored and raises an UNKNOWN_KEY warning.)
        /// Set by: TSV parser / DataIngestionService
        /// </summary>
        [JsonProperty("UX_CONFIG")]
        public string UX_CONFIG_RAW { get; set; }

        /// <summary>
        /// Resolved, strongly-typed UX settings.
        /// Built ONCE by ConfigResolver after download.
        /// Read directly with zero parsing cost.
        /// Never null — falls back to empty defaults.
        /// </summary>
        [JsonIgnore]
        public TableUxConfig UX_CONFIG
        {
            get => _uxConfig ?? (_uxConfig = new TableUxConfig());
            set => _uxConfig = value;
        }
        private TableUxConfig _uxConfig;

        /// <summary>True if UX_CONFIG has been resolved from RAW.</summary>
        [JsonIgnore]
        public bool IsUxResolved => _uxConfig != null;

        // --- SYS_CONFIG ---

        /// <summary>
        /// Raw JSON string stored in the database.
        /// Accepts direct JSON: {"AllowEdit": false}   ($preset retired)
        /// Set by: TSV parser / DataIngestionService
        /// </summary>
        [JsonProperty("SYS_CONFIG")]
        public string SYS_CONFIG_RAW { get; set; }

        /// <summary>
        /// Resolved, strongly-typed system settings.
        /// Built ONCE by ConfigResolver after download.
        /// Never null — falls back to empty defaults.
        /// </summary>
        [JsonIgnore]
        public TableSysConfig SYS_CONFIG
        {
            get => _sysConfig ?? (_sysConfig = new TableSysConfig());
            set => _sysConfig = value;
        }
        private TableSysConfig _sysConfig;

        /// <summary>True if SYS_CONFIG has been resolved from RAW.</summary>
        [JsonIgnore]
        public bool IsSysResolved => _sysConfig != null;


        /// <summary>
        /// Raw JSON for Ribbon button display settings.
        /// Controls: Label, ScreenTip, SuperTip, Icon, Group, Order.
        /// Replaces: UI_GROUP, UI_ORDER, ICON_KEY.
        /// </summary>
        [JsonProperty("RIBBON_CONFIG")]
        public string RIBBON_CONFIG_RAW { get; set; }

        /// <summary>
        /// Resolved Ribbon display settings.
        /// Built by ConfigResolver or parsed on first access.
        /// </summary>
        [JsonIgnore]
        public RibbonDisplayConfig RIBBON_CONFIG
        {
            get
            {
                // Use centralized JsonSafeParser so the failure-handling
                // policy (logging, preview length, fallback strategy) lives
                // in one place. Validation in MetadataOrchestrator catches
                // malformed JSON earlier and surfaces it as INVALID_JSON
                // alert in ETL Inspector — this is defense-in-depth.
                if (_ribbonConfig == null)
                {
                    _ribbonConfig = JsonSafeParser.TryParse<RibbonDisplayConfig>(
                        RIBBON_CONFIG_RAW, ENTITY_KEY, "RIBBON_CONFIG");
                }
                return _ribbonConfig;
            }
            set => _ribbonConfig = value;
        }
        private RibbonDisplayConfig _ribbonConfig;

        [JsonIgnore]
        public bool IsRibbonResolved => _ribbonConfig != null;


        /// <summary>
        /// Raw JSON for export behavior: linked entities and footer text.
        /// </summary>
        [JsonProperty("EXPORT_CONFIG")]
        public string EXPORT_CONFIG_RAW { get; set; }

        /// <summary>
        /// Resolved export configuration.
        /// </summary>
        [JsonIgnore]
        public ExportConfig EXPORT_CONFIG
        {
            get
            {
                // Use centralized JsonSafeParser. Common malformation cause:
                // user wrote an array `[...]` in the Sheet instead of an
                // object `{"LinkedEntities":[...]}`. Validation in
                // MetadataOrchestrator catches this earlier and surfaces it
                // as INVALID_JSON alert; this fallback prevents the getter
                // from ever crashing downstream code (Export, ETL builders).
                if (_exportConfig == null)
                {
                    _exportConfig = JsonSafeParser.TryParse<ExportConfig>(
                        EXPORT_CONFIG_RAW, ENTITY_KEY, "EXPORT_CONFIG");
                }
                return _exportConfig;
            }
            set => _exportConfig = value;
        }
        private ExportConfig _exportConfig;

        // ============================================================
        // SECTION 6: COMPUTED PROPERTIES (not stored in DB)
        // ============================================================

        /// <summary>Is this a root entity (no parent)?</summary>
        [JsonIgnore]
        public bool IsRoot => string.IsNullOrWhiteSpace(PARENT_KEY);

        /// <summary>Is this entity cost-related?</summary>
        [JsonIgnore]
        public bool IsCostRelated =>
            ENTITY_TYPE == EntityType.PRICE_LIST;

        /// <summary>Is this a currency or unit conversion table?</summary>
        [JsonIgnore]
        public bool IsConversionTable =>
            ENTITY_TYPE == EntityType.CONVERSION;


        /// <summary>Shortcut: effective label for display.</summary>
        [JsonIgnore]
        public string EffectiveLabel => RIBBON_CONFIG?.Label ?? DISPLAY_NAME ?? ENTITY_KEY;

        /// <summary>Shortcut: effective group for menu organization.</summary>
        [JsonIgnore]
        public string EffectiveGroup => RIBBON_CONFIG?.Group;

        /// <summary>Shortcut: effective sort order.</summary>
        [JsonIgnore]
        public int EffectiveOrder => RIBBON_CONFIG?.Order ?? 0;

        /// <summary>Shortcut: effective icon.</summary>
        [JsonIgnore]
        public string EffectiveIcon => RIBBON_CONFIG?.Icon;

        /// <summary>Is this entity visible in menus?</summary>
        [JsonIgnore]
        public bool IsVisibleInMenu => IS_ACTIVE && IS_VISIBLE && (RIBBON_CONFIG?.IsVisible ?? true);

        // ============================================================
        // SECTION 7: INHERITANCE LOGIC
        // ============================================================

        /// <summary>
        /// Merges settings from parent entity.
        /// Child values take priority — only null/default values are filled from parent.
        /// Security rule: higher license tier always wins.
        /// </summary>
        public void MergeWithParent(TableDefinitionEntity parent)
        {
            if (parent == null) return;

            if (ENTITY_TYPE == null) ENTITY_TYPE = parent.ENTITY_TYPE;
            if (BUSINESS_DOMAIN == null) BUSINESS_DOMAIN = parent.BUSINESS_DOMAIN;
            // Ribbon config inheritance
            if (parent.IsRibbonResolved && !IsRibbonResolved)
                RIBBON_CONFIG = RIBBON_CONFIG.MergeWith(parent.RIBBON_CONFIG);
            // Security escalation: higher tier always wins
            if ((int)parent.LICENSE_TIER > (int)LICENSE_TIER)
                LICENSE_TIER = parent.LICENSE_TIER;

            // Merge resolved configs (only if parent is resolved)
            if (parent.IsUxResolved) UX_CONFIG.Merge(parent.UX_CONFIG);
            if (parent.IsSysResolved) SYS_CONFIG.Merge(parent.SYS_CONFIG);
        }

        // ============================================================
        // SECTION 8: VALIDATION
        // ============================================================

        public IEnumerable<ValidationResult> Validate()
        {
            // 1. ENTITY_KEY — mandatory
            if (string.IsNullOrWhiteSpace(ENTITY_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(ENTITY_KEY),
                    "ENTITY_KEY is mandatory and cannot be empty.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            if (ENTITY_KEY.Length > 100)
                yield return ValidationResult.Fail(
                    nameof(ENTITY_KEY),
                    $"ENTITY_KEY '{ENTITY_KEY}' exceeds 100 characters.",
                    SystemConstants.ErrorCodes.ValueTooLong);

            // 2. DISPLAY_NAME — mandatory
            if (string.IsNullOrWhiteSpace(DISPLAY_NAME))
                yield return ValidationResult.Fail(
                    nameof(DISPLAY_NAME),
                    $"Entity '{ENTITY_KEY}' is missing a DISPLAY_NAME.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 3. Circular inheritance guard
            if (!string.IsNullOrWhiteSpace(PARENT_KEY) &&
                string.Equals(ENTITY_KEY, PARENT_KEY, StringComparison.OrdinalIgnoreCase))
                yield return ValidationResult.Critical(
                    nameof(PARENT_KEY),
                    $"Circular inheritance: '{ENTITY_KEY}' cannot be its own parent.",
                    SystemConstants.ErrorCodes.CircularInheritance);

            // 4. ENTITY_TYPE — recommended
            if (ENTITY_TYPE == null)
                yield return ValidationResult.Warn(
                    nameof(ENTITY_TYPE),
                    $"Entity '{ENTITY_KEY}' has no ENTITY_TYPE. The engine may not process it correctly.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 5. Config bags — JSON syntax + unknown keys (a malformed bag is dropped WHOLE at runtime;
            //    an unknown key is silently ignored by the parser, so both fail silently without this).
            foreach (var r in ConfigValidator.ValidateBag<TableUxConfig>("UX_CONFIG", UX_CONFIG_RAW)) yield return r;
            foreach (var r in ConfigValidator.ValidateBag<TableSysConfig>("SYS_CONFIG", SYS_CONFIG_RAW)) yield return r;
            foreach (var r in ConfigValidator.ValidateBag<RibbonDisplayConfig>("RIBBON_CONFIG", RIBBON_CONFIG_RAW)) yield return r;
            foreach (var r in ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", EXPORT_CONFIG_RAW)) yield return r;

            // 6. Bag values against their allowed sets. UX_CONFIG is resolver-populated, so fall back to a
            //    direct parse of the raw when validation runs before resolution (values null => checks skip).
            var ux = IsUxResolved ? UX_CONFIG : JsonSafeParser.TryParse<TableUxConfig>(UX_CONFIG_RAW, ENTITY_KEY, "UX_CONFIG");
            foreach (var r in ConfigValidator.ValidateAllowed("UX_CONFIG", "Direction", ux?.Direction, ConfigVocabulary.Directions)) yield return r;
            foreach (var r in ConfigValidator.ValidateHexColor("UX_CONFIG", "TabColor", ux?.TabColor)) yield return r;
            foreach (var r in ConfigValidator.ValidateAllowed("EXPORT_CONFIG", "HeaderStyle", EXPORT_CONFIG?.HeaderStyle, ConfigVocabulary.BannerStyles)) yield return r;
            foreach (var r in ConfigValidator.ValidateAllowed("EXPORT_CONFIG", "FooterStyle", EXPORT_CONFIG?.FooterStyle, ConfigVocabulary.BannerStyles)) yield return r;
            foreach (var r in ConfigValidator.ValidateAllowed("RIBBON_CONFIG", "ControlSize", RIBBON_CONFIG?.ControlSize, ConfigVocabulary.ControlSizes)) yield return r;
        }

        public override string ToString() =>
            $"[{ENTITY_TYPE?.ToString() ?? "?"}] {ENTITY_KEY} — {EffectiveLabel}";
    }


    // ============================================================
    // NESTED: TableUxConfig
    // ============================================================

    /// <summary>
    /// Resolved UI settings from UX_CONFIG_RAW.
    /// Built once by ConfigResolver — read with zero parse cost.
    /// </summary>
    public sealed class TableUxConfig
    {
        // ─────────────────────────────────────────────────────────────────────────────────────────
        // ADDING A NEW DISPLAY/BEHAVIOR PROPERTY — this entity file is the canonical home. ALWAYS:
        //   1. Declare the property HERE + add a line to Merge() (parent inheritance).
        //   2. Apply it in ExportEngine / WorksheetRenderer when writing to Excel
        //      (e.g. ApplyTableUxConfig / ApplyColumnFormats / ApplyAutoFit).
        //   3. Surface it in EtlInfoBuilder (BuildConfigUx / BuildColumnUx) so the ETL Inspector shows it.
        //   ConfigResolver / TsvParser / DB schema need NO change — they bind by property name.
        // ─────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Excel tab color. Example: "#4472C4"</summary>
        public string TabColor { get; set; }

        /// <summary>Sheet text direction. Allowed: "LTR" | "RTL"</summary>
        public string Direction { get; set; }

        /// <summary>Freeze panes position. Example: "B2"</summary>
        public string FreezePanes { get; set; }

        /// <summary>Sheet zoom level (10–400). Default: 100</summary>
        public int? ZoomLevel { get; set; }

        /// <summary>Show or hide gridlines. Default: true</summary>
        public bool? ShowGridlines { get; set; }

        /// <summary>Auto-fit ALL column widths to their content (overrides per-column Width). Default: false</summary>
        public bool? AutoFitColumns { get; set; }

        /// <summary>Fills null values from parent config (inheritance support).</summary>
        public void Merge(TableUxConfig parent)
        {
            if (parent == null) return;
            if (TabColor == null) TabColor = parent.TabColor;
            if (Direction == null) Direction = parent.Direction;
            if (FreezePanes == null) FreezePanes = parent.FreezePanes;
            if (ZoomLevel == null) ZoomLevel = parent.ZoomLevel;
            if (ShowGridlines == null) ShowGridlines = parent.ShowGridlines;
            if (AutoFitColumns == null) AutoFitColumns = parent.AutoFitColumns;
        }
    }

    // ============================================================
    // NESTED: TableSysConfig
    // ============================================================

    /// <summary>
    /// Resolved system settings from SYS_CONFIG_RAW.
    /// Built once by ConfigResolver — read with zero parse cost.
    /// </summary>
    public sealed class TableSysConfig
    {
        /// <summary>Allow users to edit data in Excel. Default: false</summary>
        public bool? AllowEdit { get; set; }

        // ── Teaser marketing (TASK-006) — data-driven ──
        /// <summary>Placeholder rows shown when a fully-locked (higher-tier) entity is opened. Default: 5.</summary>
        public int? TeaserRowCount { get; set; }

        /// <summary>Text rendered inside a locked (🔒) teaser cell. Default: "🔒 Upgrade".</summary>
        public string TeaserText { get; set; }

        /// <summary>Fills null values from parent config (inheritance support).</summary>
        public void Merge(TableSysConfig parent)
        {
            if (parent == null) return;
            if (AllowEdit == null) AllowEdit = parent.AllowEdit;
            if (TeaserRowCount == null) TeaserRowCount = parent.TeaserRowCount;
            if (TeaserText == null) TeaserText = parent.TeaserText;
        }
    }

}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SYS_DEFINITIONS
 * Complete reference for every column: role, importance, allowed values, and future extensions.
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌─────────────────────────────────────────────────────────────────────────────────────────────────┐
 * │ HOW TO READ THIS GUIDE                                                                          │
 * │  🔴 CRITICAL  — Must be set. System breaks without it.                                          │
 * │  🟠 IMPORTANT — Strongly recommended. Wrong value causes incorrect behavior.                    │
 * │  🟡 USEFUL    — Optional but adds real value to the UX or engine.                               │
 * │  🟢 OPTIONAL  — Nice to have. Safe to leave empty.                                              │
 * └─────────────────────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION A — MANDATORY COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ ENTITY_KEY   │ 🔴 CRITICAL                                                                    │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ The primary key and unique identity of this table in the entire system.         │
 * │              │ Every service, query, and UI element references this key.                       │
 * │ Rules        │ - UPPER_SNAKE_CASE only                                                        │
 * │              │ - No spaces, no special characters except underscore                            │
 * │              │ - Max 100 characters                                                            │
 * │              │ - Must be globally unique across ALL entities                                   │
 * │ Examples     │ T_MATERIAL_PRICES                                                               │
 * │              │ SYS_EXCHANGE_RATES                                                              │
 * │              │ REF_COUNTRY_LIST                                                                │
 * │ Future       │ No changes planned. This column is frozen by design.                            │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ DISPLAY_NAME │ 🔴 CRITICAL                                                                    │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ The human-readable name shown in the Ribbon button, sheet tab, and logs.        │
 * │ Rules        │ - Free text, any language                                                       │
 * │              │ - Keep it short: 2–4 words ideal                                                │
 * │ Examples     │ "Material Prices"  /  "أسعار المواد"  /  "Exchange Rates"                      │
 * │ Future       │ Could be extended to support multi-language via a DISPLAY_NAME_AR column.       │
 * │              │ Effect: Ribbon and sheet tabs become bilingual.                                 │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ ENTITY_TYPE  │ 🔴 CRITICAL                                                                    │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ Tells the engine HOW to process this table.                                     │
 * │              │ Controls: calculation logic, sync behavior, UI rendering.                       │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ COST         │ Contains item prices. Engine reads unit price + currency for cost calculations. │
 * │ PERF         │ Productivity rates. Engine reads output per hour/day for time estimation.       │
 * │ REF          │ Lookup data (countries, units, categories). Read-only by engine.                │
 * │ COMP         │ Aggregates the same item from multiple suppliers for price comparison.          │
 * │ CONVERSION   │ Exchange rates or unit conversions. Engine reads factor + validity dates.       │
 * │ COST_ENG     │ Direct engine input — raw calculation tables (BOQ, assembly breakdown).        │
 * │ AUDIT        │ System logs. Engine writes here, never reads.                                   │
 * │ ASSEMBLY     │ Execution methods: defines how a compound item is built from sub-items.         │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Future       │ New types can be added as enum values without breaking existing data.           │
 * │              │ Example: BUDGET (budget tracking), TENDER (bid management)                      │
 * │              │ Effect: Engine and UI automatically adapt to the new type.                      │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ LICENSE_TIER │ 🔴 CRITICAL                                                                    │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ Minimum license required to SEE and SYNC this table.                            │
 * │              │ Security escalation rule: parent tier always wins over child.                   │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Free (0)     │ Visible to all users. Use for demo or public reference data.                    │
 * │ Standard (1) │ Requires paid subscription. Most production tables.                             │
 * │ Premium (2)  │ Advanced features: international pricing, multi-currency engines.               │
 * │ Admin (99)   │ Internal system tables only. Never shown in UI.                                 │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Future       │ New tier values can be inserted between existing ones.                          │
 * │              │ Example: Enterprise (3) between Premium and Admin.                              │
 * │              │ Effect: LicenseService.CanAccess() adapts automatically.                        │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ IS_ACTIVE    │ 🔴 CRITICAL                                                                    │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ Master switch for the entity.                                                   │
 * │              │ false = completely invisible to UI, engine, and sync services.                  │
 * │ Values       │ true (default) / false                                                          │
 * │ Use cases    │ - Disable a table temporarily during data preparation                           │
 * │              │ - Hide tables under development without deleting them                           │
 * │              │ - Deactivate tables for lower license tiers                                     │
 * │ Future       │ Could be extended to IS_ACTIVE_FROM / IS_ACTIVE_TO dates                       │
 * │              │ Effect: Time-controlled activation — useful for seasonal price tables.          │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION B — IMPORTANT COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌──────────────────┬──────────────────────────────────────────────────────────────────────────┐
 * │ STORAGE_STRATEGY │ 🟠 IMPORTANT                                                             │
 * ├──────────────────┼──────────────────────────────────────────────────────────────────────────┤
 * │ Role             │ Tells DataIngestionService how to handle incoming data on every sync.     │
 * ├──────────────────┼──────────────────────────────────────────────────────────────────────────┤
 * │ ReplaceAll       │ DELETE all rows, then INSERT fresh data.                                  │
 * │                  │ Use for: reference tables, exchange rates, any full-refresh source.       │
 * │                  │ Risk: data loss if sync fails mid-way (use with caution on large tables). │
 * │ MergeUpsert      │ INSERT new rows, UPDATE existing rows matched by primary key.             │
 * │ (default)        │ Use for: price tables, vendor data, anything with incremental updates.    │
 * │                  │ Safe: existing data preserved if sync fails.                              │
 * │ Append           │ INSERT only new rows, silently skip duplicates.                           │
 * │                  │ Use for: audit logs, historical records, append-only data.                │
 * ├──────────────────┼──────────────────────────────────────────────────────────────────────────┤
 * │ Future           │ SoftDelete strategy: mark rows as deleted instead of removing them.       │
 * │                  │ Effect: historical tracking without losing old data.                      │
 * └──────────────────┴──────────────────────────────────────────────────────────────────────────┘
 *
 * ┌────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ PARENT_KEY │ 🟠 IMPORTANT                                                                   │
 * ├────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role       │ Points to a parent entity to inherit its settings.                              │
 * │            │ Inheritance covers: ENTITY_TYPE, BUSINESS_DOMAIN,                               │
 * │            │ LICENSE_TIER, UX_CONFIG, SYS_CONFIG, RIBBON_CONFIG                              │
 * │ Rules      │ - Must point to an existing ENTITY_KEY                                          │
 * │            │ - Cannot point to itself (circular inheritance blocked by Validate())           │
 * │            │ - Leave empty for root/standalone entities                                      │
 * │ Example    │ Parent: T_PRICES_BASE  (defines shared settings)                               │
 * │            │ Child:  T_PRICES_KSA   (inherits base, overrides TabColor only)                │
 * │            │ Child:  T_PRICES_UAE   (inherits base, overrides TabColor only)                │
 * │ Future     │ Multi-level inheritance (grandparent → parent → child)                         │
 * │            │ Effect: deeper reuse, less repetition in Google Sheet configuration.            │
 * └────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION C — UI COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ VIEW_MODE    │ 🟡 USEFUL                                                                      │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ Tells Excel how to render the table data.                                       │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Table        │ Standard spreadsheet grid. Best for multi-column data. (default)               │
 * │ Card         │ Single-record view. Best for detailed item inspection.                          │
 * │ Chart        │ Visual chart. Best for time-series or comparison data.                          │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Future       │ Pivot: auto-pivot table rendering.                                              │
 * │              │ TreeGrid: hierarchical data with expand/collapse.                               │
 * │              │ Effect: DataMenuBuilder reads VIEW_MODE to decide rendering method.             │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ UI_GROUP     │ 🟡 USEFUL                                                                      │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ Groups related tables under the same Ribbon section.                            │
 * │ Rules        │ - Free text. Case-insensitive matching.                                         │
 * │              │ - Tables with same UI_GROUP appear together in the Ribbon.                      │
 * │ Examples     │ "Prices"  /  "References"  /  "Projects"  /  "Finance"                         │
 * │ Future       │ Could map to BUSINESS_DOMAIN automatically if left empty.                       │
 * │              │ Effect: reduces manual configuration in Google Sheet.                           │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ UI_ORDER     │ 🟡 USEFUL                                                                      │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ Controls the position of the table's button within its UI_GROUP.               │
 * │ Rules        │ - Integer ≥ 0. Lower = appears first.                                           │
 * │              │ - Use gaps: 10, 20, 30 (leaves room to insert items later)                     │
 * │ Example      │ 10 = first button, 20 = second button, 30 = third button                       │
 * │ Future       │ No change planned. Gap-based ordering already future-proof.                     │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ ICON_KEY     │ 🟢 OPTIONAL                                                                    │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ Icon displayed on the Ribbon button for this table.                             │
 * │ Rules        │ - Must match a key registered in IconService                                    │
 * │              │ - If null: DataMenuBuilder uses a default icon                                  │
 * │ Examples     │ "TableExcel"  /  "CurrencyDollar"  /  "WrenchSettings"                         │
 * │ Future       │ Could support emoji or SVG path directly.                                       │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION D — CLASSIFICATION COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌─────────────────┬───────────────────────────────────────────────────────────────────────────┐
 * │ BUSINESS_DOMAIN │ 🟡 USEFUL                                                                  │
 * ├─────────────────┼───────────────────────────────────────────────────────────────────────────┤
 * │ Role            │ The module the table belongs to (owner, 2026-12-17, #679), so each         │
 * │                 │ module's content can stand on its own. Read case-insensitively.            │
 * ├─────────────────┼───────────────────────────────────────────────────────────────────────────┤
 * │ RateX           │ Prices, BOQs, suppliers, currencies, exchange rates.                        │
 * │ StationX        │ StationX's tables.                                                          │
 * │ RebarX          │ RebarX's tables.                                                            │
 * │ Repository      │ Libraries: codes, sheets, bulletins.                                        │
 * │ XTable          │ Shared by every module: units, unit conversions, country reference.        │
 * └─────────────────┴───────────────────────────────────────────────────────────────────────────┘
 *
 * ┌─────────┬─────────────────────────────────────────────────────────────────────────────────────┐
 * │ PK_TYPE │ ❌ REMOVED                                                                 │
 * ├─────────┼─────────────────────────────────────────────────────────────────────────────────────┤
 * │ Reason  │ Redundant — IS_PK + DATA_TYPE in SYS_SCHEMA_RULES already provide this info.       │
 * │         │ SqlBuilderService reads DATA_TYPE from the PK column directly.                     │
 * │ Future  │ If auto-increment or GUID auto-generation is needed, add IS_AUTO_GENERATED          │
 * │         │ to SchemaRuleEntity on the PK column itself — not here.                             │
 * └─────────┴─────────────────────────────────────────────────────────────────────────────────────┘
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION E — JSON BAGS  (Hybrid Pattern)
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * Both bags follow the HYBRID PATTERN:
 *   _RAW  property → stored in DB as plain JSON text
 *   Resolved class → built once by ConfigResolver, then read directly with zero parse cost
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ UX_CONFIG    │ 🟡 USEFUL                                                                      │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ Controls how the Excel sheet looks when data is displayed.                      │
 * │ Input format │ Option 1 — Direct JSON:                                                         │
 * │              │   {"TabColor": "#4472C4", "ZoomLevel": 85, "Direction": "RTL"}                  │
 * │              │ Option 2 — Preset reference:                                                    │
 * │              │   {"TabColor": "#FF0000"}                                                       │
 * │              │ Option 3 — Preset with local override:                                          │
 * │              │   {"TabColor": "#FF0000", "ZoomLevel": 90}                                      │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ TabColor     │ Excel sheet tab color. Hex format: "#RRGGBB"                                    │
 * │              │ Example: "#4472C4" (blue)  /  "#FF0000" (red)  /  "#70AD47" (green)            │
 * │ Direction    │ Sheet text direction.  Allowed: "LTR" | "RTL"                                   │
 * │ FreezePanes  │ Cell address to freeze rows/columns above and left of it.                       │
 * │              │ Example: "B2" freezes row 1 (headers) and column A (item codes)                 │
 * │ ZoomLevel    │ Sheet zoom percentage. Range: 10–400. Recommended: 80–100                       │
 * │ ShowGridlines│ Show or hide cell gridlines. true | false                                        │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Future keys  │ AutoFilter: true/false — auto-enable Excel filters on load                     │
 * │ (add to class│ HeaderColor: "#RRGGBB" — header row background color                           │
 * │  + Preset    │ PrintArea: "A1:Z100" — define print range                                      │
 * │  Sheet)      │ Effect: add the property to TableUxConfig.                                     │
 * │              │ No code change needed in ConfigResolver or DataIngestionService.               │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────┬────────────────────────────────────────────────────────────────────────────────┐
 * │ SYS_CONFIG   │ 🟢 OPTIONAL                                                                    │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Role         │ Controls system-level behavior for this table.                                  │
 * │ Input format │ Direct JSON, same as UX_CONFIG above ($preset retired)                         │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ AllowEdit    │ true = users can edit data directly in the Excel sheet.                         │
 * │              │ false = sheet is read-only (default, recommended for synced data).              │
 * ├──────────────┼────────────────────────────────────────────────────────────────────────────────┤
 * │ Future keys  │ CacheExpiry: int (minutes) — how long to keep local data before re-sync        │
 * │ (add to class│ BackupOnSync: true/false — save snapshot before overwriting                    │
 * │  + Preset    │ NotifyOnChange: true/false — alert user when remote data has changed           │
 * │  Sheet)      │ Effect: add the property to TableSysConfig.                                    │
 * │              │ Zero impact on existing tables that don't use the new key.                     │
 * └──────────────┴────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION F — QUICK REFERENCE TABLE
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
*  Column            Priority   Default        Allowed Values
 *  ────────────────────────────────────────────────────────────────────────────────────────────────
 *  ENTITY_KEY        🔴         (required)     UPPER_SNAKE_CASE text, max 100 chars, unique
 *  DISPLAY_NAME      🔴         (required)     Any text, 2–4 words recommended
 *  ENTITY_TYPE       🔴         null           COST|PERF|REF|COMP|CONVERSION|COST_ENG|AUDIT|ASSEMBLY
 *  LICENSE_TIER      🔴         Free           Free|Standard|Premium|Admin
 *  IS_ACTIVE         🔴         true           true|false
 *  IS_VISIBLE        🟡         true           true|false — hides from menu only
 *  STORAGE_STRATEGY  🟠         MergeUpsert    ReplaceAll|MergeUpsert|Append
 *  PARENT_KEY        🟠         null           Any existing ENTITY_KEY (or empty for root)
 *  VIEW_MODE         🟡         Table          Table|Card|Chart
 *  BUSINESS_DOMAIN   🟡         null           RateX|StationX|RebarX|Repository|XTable
 *  UX_CONFIG         🟡         null           JSON — TabColor, Direction, FreezePanes, ZoomLevel, ShowGridlines
 *  SYS_CONFIG        🟢         null           JSON — AllowEdit
 *  RIBBON_CONFIG     🟡         null           JSON — Label, ScreenTip, SuperTip, Icon, Group, Order...
 *  EXPORT_CONFIG     🟢         null           JSON — LinkedEntities, FooterText, FooterStyle
 *  ────────────────────────────────────────────────────────────────────────────────────────────────
 *  UI_GROUP          ❌ REMOVED → use RIBBON_CONFIG.Group
 *  UI_ORDER          ❌ REMOVED → use RIBBON_CONFIG.Order
 *  ICON_KEY          ❌ REMOVED → use RIBBON_CONFIG.Icon
 *  
 *  ────────────────────────────────────────────────────────────────────────────────────────────────
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * FUTURE ROADMAP — TableDefinitionEntity
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ── REMOVED (completed) ──────────────────────────────────────────────────────────────────────────
 *   PK_TYPE enum + property  (TASK-001)
 *     Reason: redundant — IS_PK + DATA_TYPE in SYS_SCHEMA_RULES already provide this info.
 *     If auto-increment/GUID generation needed: add IS_AUTO_GENERATED to SchemaRuleEntity.
 *
 * ── EntityType enum — future values ──────────────────────────────────────────────────────────────
 *   TENDER      — bid/tender management tables. Engine: links BOQ items to tender packages.
 *   TEMPLATE    — reusable sheet templates. Engine: copies to new worksheet on demand.
 *   DIRECTORY   — company/person directories. Engine: search + cross-reference with COST tables.
 *   MARKET      — market data (job postings, market prices, indices). Engine: time-series comparison.
 *   BUDGET      — budget tracking tables. Engine: compares actual vs planned costs.
 *   Effect: add enum value → MetadataRegistry.GetByType() returns them → Engine processes them.
 *   No migration needed — TsvParser accepts new values automatically after TASK-004 fix.
 *
 * ── BusinessDomain enum — future values ──────────────────────────────────────────────────────────
 *   One value per new module, named as the module is.
 *
 * ── UpdateStrategy enum — future values ──────────────────────────────────────────────────────────
 *   SoftDelete  — mark rows as deleted (IS_DELETED=true) instead of removing them.
 *                 Effect: historical tracking without data loss. Requires IS_DELETED column
 *                 in SYS_SCHEMA_RULES + filter in queries.
 *
 * ── TableUxConfig — future properties ────────────────────────────────────────────────────────────
 *   AutoFilter      (bool?)   — auto-enable Excel filter on headers. High priority.
 *   HeaderColor     (string)  — header row background color "#RRGGBB".
 *   HeaderFontColor (string)  — header row font color "#FFFFFF".
 *   DefaultRowHeight(int?)    — row height in points.
 *   PrintArea       (string)  — Excel print area "A1:Z100".
 *   To add: property in the class + handle it in ExportEngine.
 *   No changes needed in: ConfigResolver, TsvParser, MetadataOrchestrator, DB schema.
 *
 * ── TableSysConfig — future properties ───────────────────────────────────────────────────────────
 *   MaxRows         (int?)    — cap rows exported to Excel. Prevents Excel slowdown on large tables.
 *   AutoRefresh     (bool?)   — sync automatically when workbook opens.
 *   CreateAsTable   (bool?)   — create Excel ListObject (Table) instead of plain range.
 *   TableStyle      (string)  — Excel table style name "TableStyleMedium2".
 *   ShowRowNumbers  (bool?)   — add auto-numbered first column.
 *   CacheExpiry     (int?)    — minutes before local data is considered stale.
 *   BackupOnSync    (bool?)   — snapshot before overwrite.
 *   NotifyOnChange  (bool?)   — alert user when remote data changed.
 *   To add: same pattern as TableUxConfig — property + preset + ExportEngine handler.
 *
 * ── SYS_RELATIONS — future system table ──────────────────────────────────────────────────────────
 *   When CostEngine is built, a 6th system table SYS_RELATIONS will be needed:
 *     RELATION_KEY, PARENT_ENTITY_KEY, CHILD_ENTITY_KEY, RELATION_TYPE, JOIN_CONFIG, CALC_CONFIG
 *   This table can be added as a regular entity with LICENSE_TIER=Admin + BUSINESS_DOMAIN=XTable
 *   inside the existing 5-table system — no structural changes needed.
 *   See: SYS_RELATIONS discussion in session notes.
 *
 * ── Teaser Marketing (TASK-006) ──────────────────────────────────────────────────────────────────
 *   LICENSE_TIER infrastructure is ready on 3 levels (table/column/source).
 *   Missing: SyncManager teaser logic (partial rows) + ExportEngine locked columns ("🔒")
 *   + upgrade banner UI at bottom of sheet.
 *   Config for teaser row count and locked columns should be data-driven (not hardcoded).
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */