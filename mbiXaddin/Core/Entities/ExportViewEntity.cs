/* ========================================================================================================
 * FILE: ExportViewEntity.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Represents a single record from SYS_EXPORT_VIEWS (6th system table).
 *
 * PURPOSE:
 *   Defines multiple "views" of the same entity — each showing different columns,
 *   aliases, filters, and linked entities. Enables one data table to appear as
 *   multiple menu items without duplicating definitions or data.
 *
 * EXAMPLE USE CASE:
 *   Entity T_GARB_BOQ has columns: ITEM_NAME, UNIT, RATE_2018, RATE_2019, RATE_2020, RATE_2021
 *   ExportViews:
 *     VIEW_KEY=GARB_2018  → shows ITEM_NAME, UNIT, RATE_2018 (renamed to "الفئة")
 *     VIEW_KEY=GARB_2021  → shows ITEM_NAME, UNIT, RATE_2021 (renamed to "الفئة")
 *     VIEW_KEY=GARB_ALL   → shows all columns
 *
 * COLUMNS (15):
 *   Identity   : VIEW_KEY, ENTITY_KEY
 *   Display    : LABEL, SCREEN_TIP, SUPER_TIP, ICON
 *   Columns    : COLUMNS (comma-separated), ALIASES (JSON)
 *   Data       : WHERE_FILTER, SORT_BY, EXPORT_STYLE
 *   Grouping   : GROUP_NAME, SORT_ORDER
 *   Control    : IS_ACTIVE
 *   Config     : VIEW_CONFIG (JSON bag — Header/Footer text+style + LinkedEntities; overrides entity EXPORT_CONFIG)
 *
 * RELATED:
 *   TableDefinitionEntity  → ENTITY_KEY references SYS_DEFINITIONS
 *   ExportConfig           → VIEW_CONFIG parses to this type (same bag as entity EXPORT_CONFIG, DisplayModels.cs)
 *   RibbonContentBuilder   → reads ExportViews to build sub-menus (when ExpandViews=true)
 *   ExportEngine          → reads ExportViews to filter columns, apply aliases, and open linked sheets
 * ======================================================================================================== */

using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Validation;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.Entities
{
    /// <summary>
    /// A single record from SYS_EXPORT_VIEWS.
    /// Defines one "view" of an entity — a specific subset of columns with optional aliases,
    /// filters, sorting, footer text, and linked entities.
    /// </summary>
    public sealed class ExportViewEntity : IValidatableEntity
    {
        // ============================================================
        // SECTION 1: IDENTITY
        // ============================================================

        /// <summary>
        /// Primary key — unique view identifier.
        /// Example: "GARB_2021", "MATERIALS_KSA", "RATES_COMPARE"
        /// </summary>
        [JsonProperty("VIEW_KEY")]
        public string VIEW_KEY { get; set; }

        /// <summary>
        /// Parent entity key — references SYS_DEFINITIONS.ENTITY_KEY.
        /// Determines which table's data this view displays.
        /// </summary>
        [JsonProperty("ENTITY_KEY")]
        public string ENTITY_KEY { get; set; }

        // ============================================================
        // SECTION 2: DISPLAY
        // ============================================================

        /// <summary>
        /// Button label in the Ribbon sub-menu.
        /// Falls back to VIEW_KEY if null.
        /// Example: "أسعار 2021"
        /// </summary>
        [JsonProperty("LABEL")]
        public string LABEL { get; set; }

        /// <summary>
        /// Tooltip header (bold text on hover).
        /// Example: "فئات الهيئة لعام 2021"
        /// </summary>
        [JsonProperty("SCREEN_TIP")]
        public string SCREEN_TIP { get; set; }

        /// <summary>
        /// Tooltip body (detailed description). Supports \n for line breaks.
        /// Example: "بناءً على القائمة الموحدة للهيئة العامة للطرق والكباري"
        /// </summary>
        [JsonProperty("SUPER_TIP")]
        public string SUPER_TIP { get; set; }

        /// <summary>
        /// Icon filename or Office ImageId for the menu button.
        /// Example: "calendar.svg" or "TableExcel"
        /// </summary>
        [JsonProperty("ICON")]
        public string ICON { get; set; }

        // ============================================================
        // SECTION 3: COLUMN CONTROL
        // ============================================================

        /// <summary>
        /// Comma-separated list of ATTRIBUTE_KEYs to display.
        /// null or empty = show ALL columns (default behavior).
        /// Example: "ITEM_NAME,UNIT,RATE_2021"
        /// </summary>
        [JsonProperty("COLUMNS")]
        public string COLUMNS { get; set; }

        /// <summary>
        /// JSON string mapping ATTRIBUTE_KEY → display alias.
        /// Used to rename column headers in Excel for this view.
        /// Example: {"RATE_2021": "الفئة", "ITEM_NAME": "البند"}
        /// </summary>
        [JsonProperty("ALIASES")]
        public string ALIASES_RAW { get; set; }

        // ============================================================
        // SECTION 4: DATA CONTROL
        // ============================================================

        /// <summary>
        /// SQL WHERE clause to filter rows for this view.
        /// Applied when loading data from SQLite.
        /// Example: "RATE_2021 > 0" or "REGION = 'EG'"
        /// </summary>
        [JsonProperty("WHERE_FILTER")]
        public string WHERE_FILTER { get; set; }

        /// <summary>
        /// SQL ORDER BY clause for row sorting.
        /// Example: "ITEM_NAME ASC" or "RATE_2021 DESC"
        /// </summary>
        [JsonProperty("SORT_BY")]
        public string SORT_BY { get; set; }

        /// <summary>
        /// Override the entity's default export style for this view.
        /// Allowed: "Range" | "ListObject" | "Compact" | "PrintReady" | "Dashboard"
        /// null = use entity's UX_CONFIG.ExportStyle or default "Range".
        /// </summary>
        [JsonProperty("EXPORT_STYLE")]
        public string EXPORT_STYLE { get; set; }

        // ============================================================
        // SECTION 6: GROUPING & ORDERING
        // ============================================================

        /// <summary>
        /// Group name for organizing views into sub-menus.
        /// Views with the same GROUP_NAME appear together.
        /// Example: "فئات سنوية" or "تحليلات"
        /// </summary>
        [JsonProperty("GROUP_NAME")]
        public string GROUP_NAME { get; set; }

        /// <summary>
        /// Sort order within the group. Lower = appears first.
        /// Use gaps: 10, 20, 30 for easy insertion later.
        /// </summary>
        [JsonProperty("SORT_ORDER")]
        public int SORT_ORDER { get; set; }

        // ============================================================
        // SECTION 7: CONTROL
        // ============================================================

        /// <summary>
        /// Is this view active? false = hidden from menus.
        /// Does not affect the parent entity — only this view.
        /// </summary>
        [JsonProperty("IS_ACTIVE")]
        public bool IS_ACTIVE { get; set; } = true;

        // ============================================================
        // SECTION 8: VIEW CONFIG (JSON bag — presentation + links)
        // ============================================================

        /// <summary>
        /// Per-view export config bag — SAME shape as the entity-level EXPORT_CONFIG: HeaderText,
        /// HeaderStyle, FooterText, FooterStyle and LinkedEntities. Each value OVERRIDES the entity's
        /// EXPORT_CONFIG for this view (these settings are not inherited automatically). Consolidates the
        /// former FOOTER_TEXT column and the LINKED_VIEWS column into one JSON cell.
        /// Example: {"HeaderText":"Q1 2026","FooterStyle":"Note","LinkedEntities":"T_UNITS|METRIC, T_RATES"}
        /// </summary>
        [JsonProperty("VIEW_CONFIG")]
        public string VIEW_CONFIG_RAW { get; set; }

        // ============================================================
        // SECTION 9: PARSED PROPERTIES (cached — zero re-parse cost)
        // ============================================================

        /// <summary>
        /// Parsed list of column ATTRIBUTE_KEYs from COLUMNS string.
        /// null = show all columns.
        /// Cached after first access.
        /// </summary>
        [JsonIgnore]
        public List<string> ColumnList
        {
            get
            {
                if (_columnList == null && !string.IsNullOrEmpty(COLUMNS))
                    _columnList = COLUMNS.Split(',').Select(c => c.Trim())
                        .Where(c => !string.IsNullOrEmpty(c)).ToList();
                return _columnList;
            }
        }
        private List<string> _columnList;

        /// <summary>
        /// Parsed alias dictionary from ALIASES_RAW JSON.
        /// Key: ATTRIBUTE_KEY, Value: display name.
        /// null = no aliases (use original DISPLAY_HEADER).
        /// <summary>
        /// Parsed dictionary of column aliases from ALIASES_RAW JSON.
        /// null = no aliases.
        /// Cached after first access.
        /// </summary>
        [JsonIgnore]
        public Dictionary<string, string> Aliases
        {
            get
            {
                // Use centralized JsonSafeParser. Failures get logged once
                // (deduplicated via the entity-validation phase, which raises
                // an INVALID_JSON persistent alert for the user).
                if (_aliases == null)
                {
                    _aliases = JsonSafeParser.TryParse<Dictionary<string, string>>(
                        ALIASES_RAW, VIEW_KEY, "ALIASES_RAW");
                }
                return _aliases;
            }
        }
        private Dictionary<string, string> _aliases;

        /// <summary>
        /// Parsed per-view config bag from VIEW_CONFIG_RAW (same type as the entity's EXPORT_CONFIG).
        /// Never null (empty bag when unset). Cached after first access.
        /// </summary>
        [JsonIgnore]
        public ExportConfig VIEW_CONFIG
        {
            get
            {
                if (_viewConfig == null)
                    _viewConfig = JsonSafeParser.TryParse<ExportConfig>(VIEW_CONFIG_RAW, VIEW_KEY, "VIEW_CONFIG");
                return _viewConfig;
            }
        }
        private ExportConfig _viewConfig;

        /// <summary>
        /// Linked entities/views to open alongside this view — from VIEW_CONFIG.LinkedEntities.
        /// null when none. Accepts the compact "T_X|V_Y, T_Z" string via the shared converter.
        /// </summary>
        [JsonIgnore]
        public List<LinkedEntityRef> LinkedViews => VIEW_CONFIG.LinkedEntities;

        // ============================================================
        // SECTION 10: COMPUTED PROPERTIES
        // ============================================================

        /// <summary>True if COLUMNS is null/empty — all columns will be shown.</summary>
        [JsonIgnore]
        public bool ShowAllColumns => string.IsNullOrEmpty(COLUMNS);

        /// <summary>True if any linked entities are configured.</summary>
        [JsonIgnore]
        public bool HasLinkedEntities => LinkedViews != null && LinkedViews.Count > 0;

        /// <summary>True if aliases are configured.</summary>
        [JsonIgnore]
        public bool HasAliases => Aliases != null && Aliases.Count > 0;

        /// <summary>True if a WHERE filter is configured.</summary>
        [JsonIgnore]
        public bool HasFilter => !string.IsNullOrEmpty(WHERE_FILTER);

        /// <summary>True if custom sorting is configured.</summary>
        [JsonIgnore]
        public bool HasSortBy => !string.IsNullOrEmpty(SORT_BY);

        /// <summary>Effective label for display — falls back to VIEW_KEY.</summary>
        [JsonIgnore]
        public string EffectiveLabel => LABEL ?? VIEW_KEY;

        /// <summary>
        /// Returns the configured display alias for a column, or NULL when this view defines no alias for
        /// it (the caller then falls back to the column's DISPLAY_HEADER). Empty alias values are treated
        /// as "no alias". NOTE: must return null (not the key) so the header fallback chain works —
        /// echoing the key here previously suppressed DISPLAY_HEADER on view exports.
        /// </summary>
        public string GetColumnAlias(string attributeKey)
        {
            if (!string.IsNullOrEmpty(attributeKey) && Aliases != null
                && Aliases.TryGetValue(attributeKey, out string alias) && !string.IsNullOrEmpty(alias))
                return alias;
            return null;
        }

        // ============================================================
        // SECTION 11: VALIDATION
        // ============================================================

        public IEnumerable<ValidationResult> Validate()
        {
            // 1. VIEW_KEY — mandatory
            if (string.IsNullOrWhiteSpace(VIEW_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(VIEW_KEY),
                    "VIEW_KEY is mandatory and cannot be empty.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            // 2. ENTITY_KEY — mandatory
            if (string.IsNullOrWhiteSpace(ENTITY_KEY))
                yield return ValidationResult.Critical(
                    nameof(ENTITY_KEY),
                    $"ExportView '{VIEW_KEY}' has no ENTITY_KEY. Cannot determine parent entity.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 3. LABEL — recommended
            if (string.IsNullOrWhiteSpace(LABEL))
                yield return ValidationResult.Warn(
                    nameof(LABEL),
                    $"ExportView '{VIEW_KEY}' has no LABEL. VIEW_KEY will be used as button text.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 4. COLUMNS — validate format if present
            if (!string.IsNullOrEmpty(COLUMNS) && ColumnList != null && ColumnList.Count == 0)
                yield return ValidationResult.Warn(
                    nameof(COLUMNS),
                    $"ExportView '{VIEW_KEY}' has COLUMNS defined but parsed to zero entries. Check format (comma-separated).",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 5. ALIASES_RAW — validate JSON if present
            if (!string.IsNullOrEmpty(ALIASES_RAW))
            {
                if (!JsonSafeParser.IsValidJson<Dictionary<string, string>>(
                        ALIASES_RAW, out string aliasesError))
                    yield return ValidationResult.Warn(
                        nameof(ALIASES_RAW),
                        $"ExportView '{VIEW_KEY}' has invalid ALIASES JSON ({aliasesError}). Aliases will be ignored.",
                        SystemConstants.ErrorCodes.InvalidFormat);
            }

            // 6. VIEW_CONFIG_RAW — validate JSON if present
            if (!string.IsNullOrEmpty(VIEW_CONFIG_RAW))
            {
                if (!JsonSafeParser.IsValidJson<ExportConfig>(
                        VIEW_CONFIG_RAW, out string viewConfigError))
                    yield return ValidationResult.Warn(
                        nameof(VIEW_CONFIG_RAW),
                        $"ExportView '{VIEW_KEY}' has invalid VIEW_CONFIG JSON ({viewConfigError}). View overrides will be ignored.",
                        SystemConstants.ErrorCodes.InvalidFormat);
            }
        }

        // ============================================================
        // SECTION 12: TOSTRING
        // ============================================================

        public override string ToString() =>
            $"[View] {VIEW_KEY} → {ENTITY_KEY} " +
            $"({EffectiveLabel}" +
            $"{(ShowAllColumns ? ", all cols" : $", {ColumnList?.Count ?? 0} cols")}" +
            $"{(HasFilter ? ", filtered" : "")}" +
            $"{(HasLinkedEntities ? $", +{LinkedViews.Count} linked" : "")})";
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SYS_EXPORT_VIEWS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * PURPOSE:
 *   Enables one entity (table) to appear as MULTIPLE menu items in the Ribbon,
 *   each showing a different subset of columns with custom names.
 *   All views share the same underlying data — no duplication.
 *
 * GOOGLE SHEET LAYOUT:
 *   Easy to enter — mostly plain text columns, only ALIASES and VIEW_CONFIG use JSON.
 *
 *   VIEW_KEY | ENTITY_KEY   | LABEL        | COLUMNS                    | ALIASES
 *   GARB_18  | T_GARB_BOQ   | أسعار 2018   | ITEM_NAME,UNIT,RATE_2018   | {"RATE_2018":"الفئة"}
 *   GARB_21  | T_GARB_BOQ   | أسعار 2021   | ITEM_NAME,UNIT,RATE_2021   | {"RATE_2021":"الفئة"}
 *   GARB_ALL | T_GARB_BOQ   | كل الفئات    |                            |
 *   GARB_EXP | T_GARB_BOQ   | بنود غالية   | ITEM_NAME,UNIT,RATE_2021   | {"RATE_2021":"الفئة"}
 *
 *   (continued)
 *   WHERE_FILTER    | SORT_BY        | GROUP_NAME   | SORT_ORDER | VIEW_CONFIG (JSON bag)
 *                   | ITEM_NAME ASC  | فئات سنوية   | 1          |
 *   RATE_2021 > 0   | RATE_2021 DESC | فئات سنوية   | 4          | {"FooterText":"المصدر: GARB 2021"}
 *                   |                |              | 99         |
 *   RATE_2021 > 5000| RATE_2021 DESC | تحليلات       | 1          | {"FooterText":"بنود > 5000","FooterStyle":"Warning"}
 *
 * MENU RESULT (when ExpandViews=true):
 *   📁 بنود الهيئة ▼
 *   ├── 📁 فئات سنوية
 *   │   ├── أسعار 2018
 *   │   └── أسعار 2021
 *   ├── 📁 تحليلات
 *   │   └── بنود غالية
 *   ├── ─────────────
 *   └── كل الفئات
 *
 * WHEN ExpandViews=false:
 *   ✅ بنود الهيئة      ← single button, shows all columns
 *
 * LINKED ENTITIES EXAMPLE (inside VIEW_CONFIG):
 *   VIEW_CONFIG = {"LinkedEntities":"T_UNITS|METRIC_ONLY, T_RATES"}
 *   → When user clicks this view, ExportEngine opens 3 sheets:
 *     [Main View] + [Units (metric only)] + [Rates (all columns)]
 *
 * COLUMN REFERENCE:
 *   Column         Priority   Default    Description
 *   ──────────────────────────────────────────────────────────────────────
 *   VIEW_KEY       🔴         (required) Unique identifier for this view
 *   ENTITY_KEY     🔴         (required) Parent entity from SYS_DEFINITIONS
 *   LABEL          🟡         VIEW_KEY   Button text in menu
 *   SCREEN_TIP     🟢         null       Tooltip header
 *   SUPER_TIP      🟢         null       Tooltip body
 *   ICON           🟢         null       Icon filename or OfficeImageId
 *   COLUMNS        🟡         null       Comma-separated ATTRIBUTE_KEYs (null=all)
 *   ALIASES        🟢         null       JSON: {"COL_KEY":"Display Name"}
 *   WHERE_FILTER   🟢         null       SQL WHERE clause for row filtering
 *   SORT_BY        🟢         null       SQL ORDER BY clause
 *   EXPORT_STYLE   🟢         null       Range|ListObject|Compact|PrintReady|Dashboard
 *   GROUP_NAME     🟢         null       Sub-menu grouping
 *   SORT_ORDER     🟢         0          Order within group
 *   IS_ACTIVE      🟢         true       Show/hide this view
 *   VIEW_CONFIG    🟢         null       JSON bag: HeaderText/HeaderStyle/FooterText/FooterStyle/LinkedEntities
 *   ──────────────────────────────────────────────────────────────────────
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */