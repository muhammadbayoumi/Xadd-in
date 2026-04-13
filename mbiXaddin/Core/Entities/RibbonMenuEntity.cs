/* ========================================================================================================
 * FILE: RibbonMenuEntity.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Represents a single record from SYS_RIBBON_MENU (7th system table).
 * Controls what appears in the Ribbon's dynamic menu — per region, with hierarchy.
 *
 * PURPOSE:
 *   Separates "what appears in the Ribbon" from "what the data is".
 *   SYS_DEFINITIONS defines entities. SYS_RIBBON_MENU defines buttons.
 *   One entity can have multiple buttons (one per region/view).
 *   One button can point to an entity, a view, a download, or any action.
 *
 * HIERARCHY (via PARENT_KEY):
 *   PARENT_KEY = null       → top-level menu item
 *   PARENT_KEY = "mnu_boq"  → child inside mnu_boq
 *   Unlimited nesting: parent → child → grandchild (recursive)
 *   Empty menus (no visible children) are hidden automatically.
 *
 * REGION FILTERING:
 *   REGION = "GLOBAL"  → visible in all regions
 *   REGION = "EG"      → visible only when user selects Egypt
 *   REGION = "EG,SA"   → visible in Egypt and Saudi Arabia
 *
 * LABEL INHERITANCE (when LABEL is null):
 *   1. If ACTION_TAG contains "|" → read from SYS_EXPORT_VIEWS.LABEL
 *   2. Else → read from SYS_DEFINITIONS.RIBBON_CONFIG.Label
 *   3. Else → read from SYS_DEFINITIONS.DISPLAY_NAME
 *   4. Last resort → use ITEM_KEY
 *   Same chain applies to SCREEN_TIP, SUPER_TIP, ICON.
 *
 * COLUMNS (11):
 *   Identity   : ITEM_KEY
 *   Hierarchy  : PARENT_KEY, ORDER
 *   Region     : REGION
 *   Action     : ACTION_CLASS, ACTION_TAG
 *   Display    : LABEL, SCREEN_TIP, SUPER_TIP, ICON
 *   Control    : IS_ACTIVE
 *
 * RELATED:
 *   TableDefinitionEntity  → ACTION_TAG references ENTITY_KEY (label fallback)
 *   ExportViewEntity       → ACTION_TAG "entity|view" references VIEW_KEY (label fallback)
 *   RibbonDisplayConfig    → SYS_DEFINITIONS.RIBBON_CONFIG (display fallback)
 *   RibbonMenuBuilder      → reads SYS_RIBBON_MENU to build dynamic menus
 *   ActionRouter            → routes ACTION_CLASS + ACTION_TAG to the correct handler
 * ======================================================================================================== */

using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Validation;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.Entities
{
    /// <summary>
    /// A single record from SYS_RIBBON_MENU.
    /// Defines one button or menu container in the Ribbon's dynamic region-aware menu.
    /// </summary>
    public sealed class RibbonMenuEntity : IValidatableEntity
    {
        // ============================================================
        // SECTION 1: IDENTITY
        // ============================================================

        /// <summary>
        /// Primary key — unique identifier for this menu item.
        /// Convention: "btn_" prefix for buttons, "mnu_" prefix for menu containers.
        /// Examples: "btn_bitumen_eg", "mnu_boq", "btn_diesel", "mnu_materials"
        /// </summary>
        [JsonProperty("ITEM_KEY")]
        public string ITEM_KEY { get; set; } = string.Empty;

        // ============================================================
        // SECTION 2: HIERARCHY
        // ============================================================

        /// <summary>
        /// Parent menu item key.
        /// null = top-level item (appears directly in the dynamic menu).
        /// Set to another ITEM_KEY to nest inside that menu.
        /// Example: "mnu_boq" → this item appears inside the BOQ sub-menu.
        /// </summary>
        [JsonProperty("PARENT_KEY")]
        public string PARENT_KEY { get; set; }

        /// <summary>
        /// Sort order within the parent. Lower = appears first.
        /// Use gaps: 10, 20, 30 for easy insertion later.
        /// Default: 0
        /// </summary>
        [JsonProperty("ORDER")]
        public int ORDER { get; set; }

        // ============================================================
        // SECTION 3: REGION
        // ============================================================

        /// <summary>
        /// Region filter — controls in which region(s) this item is visible.
        /// "GLOBAL" = visible in all regions (default).
        /// "EG"     = visible only when Egypt is selected.
        /// "EG,SA"  = visible in Egypt and Saudi Arabia.
        /// Comma-separated ISO 2-letter codes.
        /// </summary>
        [JsonProperty("REGION")]
        public string REGION { get; set; } = "GLOBAL";

        // ============================================================
        // SECTION 4: ACTION
        // ============================================================

        /// <summary>
        /// What happens when this item is clicked.
        /// Routed by ActionRouter.Execute(ACTION_CLASS, ACTION_TAG).
        ///
        /// Built-in values:
        ///   "Menu"           → container only, opens sub-menu (no action on click)
        ///   "ExportEntity"   → exports entity/view to Excel sheet
        ///   "DownloadService"→ downloads a file via DownloadEngine
        ///   "OpenView"       → opens a TaskPane view
        ///
        /// Extensible: any class registered in ActionRouter works.
        /// Default: "ExportEntity"
        /// </summary>
        [JsonProperty("ACTION_CLASS")]
        public string ACTION_CLASS { get; set; } = "ExportEntity";

        /// <summary>
        /// Parameter passed to the action handler.
        /// Format depends on ACTION_CLASS:
        ///
        ///   ExportEntity:
        ///     "T_BITUMEN"      → export full table (all rows, all columns)
        ///     "T_BITUMEN|EG"   → export with ExportView filter (VIEW_KEY=EG)
        ///
        ///   DownloadService:
        ///     "MBI_Sheet_Library" → download key for DownloadEngine
        ///
        ///   Menu:
        ///     null or empty (container has no action)
        ///
        /// null for Menu items.
        /// </summary>
        [JsonProperty("ACTION_TAG")]
        public string ACTION_TAG { get; set; }

        // ============================================================
        // SECTION 5: DISPLAY (all nullable — inherit when null)
        // ============================================================

        /// <summary>
        /// Button label text.
        /// null = inherit from ExportView.LABEL or DEFINITIONS.RIBBON_CONFIG.Label
        /// Set explicitly to override inheritance.
        /// Example: "🔥 عرض خاص" or "بيتومين مصر"
        /// </summary>
        [JsonProperty("LABEL")]
        public string LABEL { get; set; }

        /// <summary>
        /// Tooltip header (bold text on hover).
        /// null = inherit from ExportView.SCREEN_TIP or DEFINITIONS.RIBBON_CONFIG.ScreenTip
        /// </summary>
        [JsonProperty("SCREEN_TIP")]
        public string SCREEN_TIP { get; set; }

        /// <summary>
        /// Tooltip body (detailed description). Supports \n for line breaks.
        /// null = inherit from ExportView.SUPER_TIP or DEFINITIONS.RIBBON_CONFIG.SuperTip
        /// </summary>
        [JsonProperty("SUPER_TIP")]
        public string SUPER_TIP { get; set; }

        /// <summary>
        /// Icon filename or Office ImageId.
        /// null = inherit from ExportView.ICON or DEFINITIONS.RIBBON_CONFIG.Icon
        /// Prefix "Mso:" for built-in Office icons: "Mso:TableInsert"
        /// Plain name for custom icons from IconService: "fuel.svg"
        /// </summary>
        [JsonProperty("ICON")]
        public string ICON { get; set; }

        // ============================================================
        // SECTION 6: CONTROL
        // ============================================================

        /// <summary>
        /// Is this menu item active?
        /// false = hidden from menu completely.
        /// Does not affect the referenced entity — only this menu item.
        /// Default: true
        /// </summary>
        [JsonProperty("IS_ACTIVE")]
        public bool IS_ACTIVE { get; set; } = true;

        // ============================================================
        // SECTION 7: COMPUTED PROPERTIES
        // ============================================================

        /// <summary>True if this is a menu container (not a clickable button).</summary>
        [JsonIgnore]
        public bool IsMenu =>
            string.Equals(ACTION_CLASS, "Menu", StringComparison.OrdinalIgnoreCase);

        /// <summary>True if this is a top-level item (no parent).</summary>
        [JsonIgnore]
        public bool IsTopLevel => string.IsNullOrEmpty(PARENT_KEY);

        /// <summary>True if REGION is GLOBAL or empty (visible everywhere).</summary>
        [JsonIgnore]
        public bool IsGlobal =>
            string.IsNullOrEmpty(REGION) ||
            REGION.Equals("GLOBAL", StringComparison.OrdinalIgnoreCase);

        /// <summary>True if ACTION_TAG references an ExportView (contains "|").</summary>
        [JsonIgnore]
        public bool HasViewReference =>
            !string.IsNullOrEmpty(ACTION_TAG) && ACTION_TAG.Contains("|");

        /// <summary>
        /// Extracts the ENTITY_KEY from ACTION_TAG.
        /// "T_BITUMEN|EG" → "T_BITUMEN"
        /// "T_DIESEL"     → "T_DIESEL"
        /// null           → null
        /// </summary>
        [JsonIgnore]
        public string EntityKeyFromTag
        {
            get
            {
                if (string.IsNullOrEmpty(ACTION_TAG)) return null;
                int sep = ACTION_TAG.IndexOf('|');
                return sep > 0 ? ACTION_TAG.Substring(0, sep) : ACTION_TAG;
            }
        }

        /// <summary>
        /// Extracts the VIEW_KEY from ACTION_TAG (if present).
        /// "T_BITUMEN|EG" → "EG"
        /// "T_DIESEL"     → null
        /// </summary>
        [JsonIgnore]
        public string ViewKeyFromTag
        {
            get
            {
                if (string.IsNullOrEmpty(ACTION_TAG)) return null;
                int sep = ACTION_TAG.IndexOf('|');
                return sep > 0 && sep < ACTION_TAG.Length - 1
                    ? ACTION_TAG.Substring(sep + 1) : null;
            }
        }

        /// <summary>
        /// Checks if this item is visible in the given region.
        /// "ALL" or null region = show everything.
        /// GLOBAL items are always visible.
        /// Comma-separated REGION values: "EG,SA" matches both "EG" and "SA".
        /// </summary>
        public bool IsVisibleInRegion(string currentRegion)
        {
            if (string.IsNullOrEmpty(currentRegion) ||
                currentRegion.Equals("ALL", StringComparison.OrdinalIgnoreCase))
                return true;

            if (IsGlobal) return true;

            return REGION.Split(',').Any(r =>
                r.Trim().Equals(currentRegion, StringComparison.OrdinalIgnoreCase));
        }

        // ============================================================
        // SECTION 8: VALIDATION
        // ============================================================

        public IEnumerable<ValidationResult> Validate()
        {
            // 1. ITEM_KEY — mandatory
            if (string.IsNullOrWhiteSpace(ITEM_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(ITEM_KEY),
                    "ITEM_KEY is mandatory — every menu item needs a unique identifier.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            if (ITEM_KEY.Length > 100)
                yield return ValidationResult.Fail(
                    nameof(ITEM_KEY),
                    $"ITEM_KEY '{ITEM_KEY}' exceeds 100 characters.",
                    SystemConstants.ErrorCodes.ValueTooLong);

            // 2. REGION — mandatory, validate format
            if (string.IsNullOrWhiteSpace(REGION))
                yield return ValidationResult.Warn(
                    nameof(REGION),
                    $"Menu item '{ITEM_KEY}' has no REGION. Defaulting to GLOBAL.",
                    SystemConstants.ErrorCodes.MissingRequired);

            if (!string.IsNullOrEmpty(REGION) && !REGION.Equals("GLOBAL", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var code in REGION.Split(','))
                {
                    string trimmed = code.Trim();
                    if (trimmed.Length != 2 || !char.IsLetter(trimmed[0]) || !char.IsLetter(trimmed[1]))
                        yield return ValidationResult.Warn(
                            nameof(REGION),
                            $"Menu item '{ITEM_KEY}': REGION code '{trimmed}' is not a valid 2-letter ISO code.",
                            SystemConstants.ErrorCodes.InvalidFormat);
                }
            }

            // 3. ACTION_CLASS — mandatory
            if (string.IsNullOrWhiteSpace(ACTION_CLASS))
                yield return ValidationResult.Fail(
                    nameof(ACTION_CLASS),
                    $"Menu item '{ITEM_KEY}' has no ACTION_CLASS. " +
                    "Allowed: Menu, ExportEntity, DownloadService, OpenView.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 4. ACTION_TAG — required for non-Menu items
            if (!IsMenu && string.IsNullOrWhiteSpace(ACTION_TAG))
                yield return ValidationResult.Fail(
                    nameof(ACTION_TAG),
                    $"Menu item '{ITEM_KEY}' has ACTION_CLASS='{ACTION_CLASS}' but no ACTION_TAG. " +
                    "Non-menu items must specify what to execute. " +
                    "Example: 'T_BITUMEN' or 'T_BITUMEN|EG'.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 5. Menu items should not have ACTION_TAG
            if (IsMenu && !string.IsNullOrEmpty(ACTION_TAG))
                yield return ValidationResult.Warn(
                    nameof(ACTION_TAG),
                    $"Menu item '{ITEM_KEY}' has ACTION_CLASS='Menu' but also has ACTION_TAG='{ACTION_TAG}'. " +
                    "Menu containers are not clickable — ACTION_TAG will be ignored.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 6. Circular parent reference
            if (!string.IsNullOrEmpty(PARENT_KEY) &&
                string.Equals(ITEM_KEY, PARENT_KEY, StringComparison.OrdinalIgnoreCase))
                yield return ValidationResult.Critical(
                    nameof(PARENT_KEY),
                    $"Circular reference: menu item '{ITEM_KEY}' cannot be its own parent.",
                    SystemConstants.ErrorCodes.CircularInheritance);

            // 7. LABEL — recommended for Menu containers
            if (IsMenu && string.IsNullOrWhiteSpace(LABEL))
                yield return ValidationResult.Warn(
                    nameof(LABEL),
                    $"Menu container '{ITEM_KEY}' has no LABEL. " +
                    "Unlike buttons, menus cannot inherit labels. Set LABEL explicitly.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 8. ORDER — should not be negative
            if (ORDER < 0)
                yield return ValidationResult.Warn(
                    nameof(ORDER),
                    $"Menu item '{ITEM_KEY}' has negative ORDER ({ORDER}). Using 0.",
                    SystemConstants.ErrorCodes.InvalidFormat);
        }

        // ============================================================
        // SECTION 9: TOSTRING
        // ============================================================

        public override string ToString() =>
            $"[{ACTION_CLASS}] {ITEM_KEY}" +
            (IsTopLevel ? " (top)" : $" → {PARENT_KEY}") +
            $" | {REGION}" +
            (!string.IsNullOrEmpty(ACTION_TAG) ? $" | {ACTION_TAG}" : "") +
            (!string.IsNullOrEmpty(LABEL) ? $" | \"{LABEL}\"" : " | (inherit)");
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SYS_RIBBON_MENU
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * PURPOSE:
 *   Controls what buttons and menus appear in the Ribbon's dynamic section.
 *   Buttons change based on the selected region (country).
 *   Everything is managed from the Google Sheet — no code changes needed.
 *
 * GOOGLE SHEET LAYOUT:
 *
 *   ITEM_KEY     | REGION | PARENT_KEY | ORDER | ACTION_CLASS  | ACTION_TAG    | LABEL    | SCREEN_TIP | SUPER_TIP | ICON     | IS_ACTIVE
 *   mnu_mats     | GLOBAL |            | 10    | Menu          |               | Materials|            |           |          | 1
 *   btn_bit_eg   | EG     | mnu_mats   | 10    | ExportEntity  | T_BITUMEN|EG  |          |            |           |          | 1
 *   btn_bit_sa   | SA     | mnu_mats   | 10    | ExportEntity  | T_BITUMEN|SA  |          |            |           |          | 1
 *   btn_diesel   | GLOBAL | mnu_mats   | 20    | ExportEntity  | T_DIESEL      |          |            |           |          | 1
 *   mnu_boq      | GLOBAL |            | 20    | Menu          |               | BOQ      |            |           |          | 1
 *   btn_garb     | EG     | mnu_boq    | 10    | ExportEntity  | T_GARB_BOQ    |          |            |           |          | 1
 *   btn_sboq     | SA     | mnu_boq    | 10    | ExportEntity  | T_SAUDI_BOQ   |          |            |           |          | 1
 *   btn_sheet    | GLOBAL |            | 30    | DownloadService| MBI_Sheet_Lib |Sheet Lib |            |           |          | 1
 *
 * HOW IT WORKS:
 *
 *   1. User selects "Egypt" from Region dropdown
 *   2. System filters: REGION = "EG" or "GLOBAL"
 *   3. System builds menu tree using PARENT_KEY
 *   4. Empty menus (no visible children) are hidden
 *   5. Labels are resolved: RIBBON_MENU → EXPORT_VIEWS → DEFINITIONS → ITEM_KEY
 *   6. User clicks a button → ActionRouter.Execute(ACTION_CLASS, ACTION_TAG)
 *
 * COMMON TASKS:
 *
 *   Add a new button:
 *     → Add row in Google Sheet with ITEM_KEY, REGION, ACTION_CLASS, ACTION_TAG
 *     → Sync → button appears automatically
 *
 *   Add a new sub-menu:
 *     → Add row with ACTION_CLASS="Menu" and a LABEL
 *     → Add child rows with PARENT_KEY pointing to it
 *     → Sync → sub-menu appears with children
 *
 *   Hide a button:
 *     → Set IS_ACTIVE = false (or 0)
 *     → Sync → button disappears
 *
 *   Move button to different menu:
 *     → Change PARENT_KEY
 *     → Sync → button moves
 *
 *   Button for specific country only:
 *     → Set REGION = "EG" (or "SA", "AE", etc.)
 *     → Button only visible when that country is selected
 *
 *   Button for multiple countries:
 *     → Set REGION = "EG,SA" (comma-separated)
 *
 *   Custom label for one region:
 *     → Set LABEL explicitly
 *     → Overrides inheritance from EXPORT_VIEWS and DEFINITIONS
 *
 * COLUMN REFERENCE:
 *
 *   Column        Priority   Default        Description
 *   ──────────────────────────────────────────────────────────────────────────
 *   ITEM_KEY      🔴         (required)     Unique ID. Convention: btn_ or mnu_ prefix
 *   REGION        🔴         "GLOBAL"       GLOBAL | EG | SA | EG,SA | ...
 *   PARENT_KEY    🟢         null           null=top-level, or ITEM_KEY of parent menu
 *   ORDER         🟡         0              Sort within parent. Gaps: 10, 20, 30
 *   ACTION_CLASS  🔴         "ExportEntity" Menu | ExportEntity | DownloadService | OpenView
 *   ACTION_TAG    🟡*        null           Entity key, entity|view, or download key
 *   LABEL         🟢         (inherited)    Explicit label or null to inherit
 *   SCREEN_TIP    🟢         (inherited)    Tooltip header or null to inherit
 *   SUPER_TIP     🟢         (inherited)    Tooltip body or null to inherit
 *   ICON          🟢         (inherited)    Icon name or null to inherit
 *   IS_ACTIVE     🟢         true           false = hidden from menu
 *   ──────────────────────────────────────────────────────────────────────────
 *   * ACTION_TAG required for non-Menu items. Ignored for Menu containers.
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */