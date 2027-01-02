/* ========================================================================================================
 * FILE: RibbonControlEntity.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Represents a single record from SYS_RIBBON_CONTROLS (7th system table).
 * Controls what appears in ANY Ribbon control — per region, with hierarchy.
 *
 * RENAMED FROM: RibbonMenuEntity (v1) → RibbonControlEntity (v2)
 *   Reason: The entity now configures BOTH RibbonMenu AND RibbonButton controls.
 *   The old name implied menu-only, which was misleading.
 *
 * PURPOSE:
 *   Separates "what appears in the Ribbon" from "what the data is".
 *   SYS_DEFINITIONS defines entities. SYS_RIBBON_CONTROLS defines UI bindings.
 *
 *   One CONTROL_KEY (XML control name) binds to:
 *     - 1 row  → RibbonButton (single-action button)
 *     - N rows → RibbonMenu   (dropdown with multiple items)
 *
 * DUAL BEHAVIOR (NEW in v2):
 *   - CONTROL_KEY = "btnDiesel"   (1 row)  → configures single RibbonButton
 *   - CONTROL_KEY = "mnuDynamic"  (N rows) → populates RibbonMenu with items
 *   - CONTROL_KEY = "btnBitumen"  (N rows) → single RibbonButton that changes per REGION
 *
 * HIERARCHY (via PARENT_KEY — menus only):
 *   PARENT_KEY = null       → top-level item in its CONTROL_KEY
 *   PARENT_KEY = "mnu_boq"  → child inside mnu_boq
 *   Unlimited nesting: parent → child → grandchild (recursive)
 *   Empty menus (no visible children) are hidden automatically.
 *   NOTE: PARENT_KEY is meaningless for single-button controls.
 *
 * REGION FILTERING:
 *   REGION = "GLOBAL"  → visible/active in all regions
 *   REGION = "EG"      → visible/active only when user selects Egypt
 *   REGION = "EG,SA"   → visible/active in Egypt and Saudi Arabia
 *
 * BUTTON REGION BEHAVIOR (NEW in v2):
 *   For single-button controls with multiple rows (one per region):
 *     1. Service picks the row matching current region (or GLOBAL fallback)
 *     2. Applies its LABEL/ICON/ACTION to the button
 *     3. If no match → button becomes DISABLED (greyed out, still visible)
 *
 * LABEL INHERITANCE (when LABEL is null):
 *   1. If ACTION_TAG contains "|" → read from SYS_EXPORT_VIEWS.LABEL
 *   2. Else → read from SYS_DEFINITIONS.RIBBON_CONFIG.Label
 *   3. Else → read from SYS_DEFINITIONS.DISPLAY_NAME
 *   4. Last resort → use ITEM_KEY
 *   Same chain applies to SCREEN_TIP, SUPER_TIP, ICON.
 *
 * COLUMNS (12):
 *   Identity   : ITEM_KEY, CONTROL_KEY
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
 *   RibbonControlService   → reads SYS_RIBBON_CONTROLS to populate Ribbon
 *   ActionRouter           → routes ACTION_CLASS + ACTION_TAG to the correct handler
 * ======================================================================================================== */

using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Validation;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.Entities
{
    /// <summary>
    /// A single record from SYS_RIBBON_CONTROLS.
    /// Defines one UI binding between a Google Sheet row and a VSTO Ribbon control
    /// (either a RibbonMenu item or a RibbonButton configuration).
    /// </summary>
    public sealed class RibbonControlEntity : IValidatableEntity
    {
        // ============================================================
        // SECTION 1: IDENTITY
        // ============================================================

        /// <summary>
        /// Primary key — unique identifier for this row.
        /// Convention: "btn_" prefix for actionable items, "mnu_" prefix for menu containers.
        /// Examples: "btn_bitumen_eg", "mnu_boq", "btn_diesel", "mnu_materials"
        /// </summary>
        [ConfigKey]
        [JsonProperty("ITEM_KEY")]
        public string ITEM_KEY { get; set; } = string.Empty;

        /// <summary>
        /// **NEW in v2** — Name of the target Ribbon control (defined in Ribbon.xml / Designer).
        ///
        /// Determines WHICH VSTO control this row binds to:
        ///   - "mnuDynamic"   → populates the main dynamic menu
        ///   - "menu2"        → populates secondary menu
        ///   - "btnDiesel"    → configures a single button
        ///   - "btnBitumen"   → configures a single button (may have multiple rows per region)
        ///
        /// If null or empty, defaults to "mnuDynamic" for backward compatibility.
        ///
        /// Must match the control's Name property in the VSTO Ribbon Designer exactly
        /// (case-insensitive comparison is used).
        /// </summary>
        [JsonProperty("CONTROL_KEY")]
        public string CONTROL_KEY { get; set; } = "mnuDynamic";

        // ============================================================
        // SECTION 2: HIERARCHY (menus only — ignored for single buttons)
        // ============================================================

        /// <summary>
        /// Parent menu item key — applies only when CONTROL_KEY refers to a RibbonMenu
        /// with multiple rows. Meaningless for single-button controls.
        ///
        /// null = top-level item within its CONTROL_KEY.
        /// Set to another ITEM_KEY (same CONTROL_KEY) to nest inside a sub-menu.
        /// </summary>
        [JsonProperty("PARENT_KEY")]
        public string PARENT_KEY { get; set; }

        /// <summary>
        /// Sort order within the parent (or across siblings sharing CONTROL_KEY).
        /// Lower = appears first. Use gaps: 10, 20, 30 for easy insertion later.
        /// Default: 0
        /// </summary>
        [JsonProperty("ORDER")]
        public int ORDER { get; set; }

        // ============================================================
        // SECTION 3: REGION
        // ============================================================

        /// <summary>
        /// Region filter — controls in which region(s) this row is visible/active.
        /// "GLOBAL" = active in all regions (default).
        /// "EG"     = active only when Egypt is selected.
        /// "EG,SA"  = active in Egypt and Saudi Arabia.
        /// Comma-separated ISO 2-letter codes.
        ///
        /// For menu items: filters which items appear in the menu.
        /// For single buttons: picks which row configures the button (with GLOBAL fallback).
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
        ///   "Menu"           → container only, opens sub-menu (no action on click — menus only)
        ///   "Library"        → BROWSE action: renders ACTION_TAG's entity rows as a data-tree sub-menu
        ///                      (via LibraryMenuBuilder); a peer of Export/Download/Stream. Menus only.
        ///   "ExportEntity"   → exports entity/view to Excel sheet
        ///   "DownloadService"→ downloads a file via DownloadEngine
        ///   "OpenView"       → opens a TaskPane view
        ///
        /// Extensible: any class registered in ActionRouter works.
        /// Default: "ExportEntity"
        ///
        /// NOTE: "Menu" and "Library" are valid only when CONTROL_KEY refers to a RibbonMenu.
        /// Single-button controls cannot use ACTION_CLASS = "Menu" or "Library".
        /// </summary>
        // The default was "ExportEntity" — a spelling the ActionRouter has never accepted. A row that
        // omitted ACTION_CLASS therefore fell through to "no action configured" while the default
        // implied it would export.
        [JsonProperty("ACTION_CLASS")]
        public string ACTION_CLASS { get; set; } = "Export";

        /// <summary>
        /// How the menu this row fills is DRAWN: Nested (default) · Grouped · Tiles · Flat.
        ///
        /// A separate axis from ACTION_CLASS, which says what an item DOES. The same library may want
        /// tiles in one menu and nesting in another, and an export tree may want the same shape as a
        /// library for a completely different action — folding shape into ACTION_CLASS would multiply
        /// its values by the number of shapes, in the column that was just unified because three
        /// spellings of one action made every query over it a trap.
        ///
        /// Read from the row that SUPPLIES a menu's content: the sole top-level Library/ExportTree row
        /// for a whole menu, or an ACTION_CLASS="Menu" container row for a sub-menu. Blank means "no
        /// opinion" and renders exactly as the add-in did before this column existed.
        ///
        /// A string, not an enum property: RibbonControlService.ParseRow reads every column back from
        /// SQLite by hand, so a [JsonConverter] would be honoured on the sheet hop and silently bypassed
        /// on the one that actually feeds the ribbon. Parsed once, at the point of use, by
        /// MenuLayoutParser.
        /// </summary>
        [JsonProperty("MENU_LAYOUT")]
        public string MENU_LAYOUT { get; set; } = null;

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
        /// Button/item label text.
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

        // ── A control's own settings (#707, owner 2026-12-19: one JSON column, named CONTROL_CONFIG to be general) ──

        /// <summary>
        /// Raw JSON of the CONTROL_CONFIG cell. Read only from the row that stands for the whole menu
        /// (MenuRootTips.RootRow). Example: {"Source":"European Committee for Standardization (CEN)"}.
        /// </summary>
        [JsonProperty("CONTROL_CONFIG")]
        public string CONTROL_CONFIG_RAW { get; set; }

        /// <summary>The parsed CONTROL_CONFIG. Never null: an empty or broken cell gives an empty ControlConfig.</summary>
        [JsonIgnore]
        public ControlConfig CONTROL_CONFIG
        {
            get
            {
                if (_controlConfig == null)
                    _controlConfig = JsonSafeParser.TryParse<ControlConfig>(CONTROL_CONFIG_RAW, ITEM_KEY, "CONTROL_CONFIG");
                return _controlConfig;
            }
            set => _controlConfig = value;
        }
        private ControlConfig _controlConfig;

        /// <summary>
        /// The views this row names for its split button (#973). Null only for an empty CONTROL_CONFIG cell:
        /// every view. A filled cell no name can be read from (broken, a misspelt key) gives an empty list,
        /// so a typing slip never opens another fuel's prices.
        /// </summary>
        public IReadOnlyList<string> SplitViewNames()
            => string.IsNullOrWhiteSpace(CONTROL_CONFIG_RAW)
                ? null
                : CONTROL_CONFIG.Views ?? new List<string>();

        // ============================================================
        // SECTION 6: CONTROL
        // ============================================================

        /// <summary>
        /// Is this row active?
        /// false = ignored completely (hidden from menu, or disables button binding).
        /// Does not affect the referenced entity — only this row.
        /// Default: true
        /// </summary>
        [JsonProperty("IS_ACTIVE")]
        public bool IS_ACTIVE { get; set; } = true;

        // ============================================================
        // SECTION 7: COMPUTED PROPERTIES
        // ============================================================

        /// <summary>True if this is a menu container (not a clickable button).</summary>
        [JsonIgnore]
        public bool IsMenuContainer =>
            string.Equals(ACTION_CLASS, "Menu", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// True if this row is a document-LIBRARY action (ACTION_CLASS="Library"). A peer of the click
        /// actions (Export/Download/Stream): instead of firing once, it BROWSES its ACTION_TAG entity —
        /// the entity's rows render as a nested data-tree (via LibraryMenuBuilder), each leaf running its
        /// own per-row action. Rendered as a folder sub-menu, or flat when it is a control's sole node.
        /// </summary>
        [JsonIgnore]
        public bool IsLibraryNode =>
            string.Equals(ACTION_CLASS, "Library", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// True if this row is an EXPORT-TREE action (ACTION_CLASS="ExportTree") — the aggregate peer of
        /// <see cref="IsLibraryNode"/>. A library turns each ROW into a menu item; an export tree turns
        /// each distinct VALUE of the entity's EXPORT_GROUP columns into one, and every item exports the
        /// rows beneath it.
        /// <para>
        /// One row replaces the pair-per-value authoring it supersedes: a fourteen-category table needed
        /// fourteen SYS_EXPORT_VIEWS rows and fifteen SYS_RIBBON_CONTROLS rows, all of them derivable
        /// from the data and all of them stale the moment the source added a category.
        /// </para>
        /// </summary>
        [JsonIgnore]
        public bool IsExportTreeNode =>
            string.Equals(ACTION_CLASS, "ExportTree", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// True if this row is a VIEW-LIST action (ACTION_CLASS="ViewList") — the third menu-producing
        /// action, and the twin of <see cref="IsExportTreeNode"/> with a different source.
        ///
        /// <para>
        /// An export tree DERIVES its items from the data: one per distinct value of an EXPORT_GROUP
        /// column. A view list reads a DECISION instead — one item per SYS_EXPORT_VIEWS row of the
        /// entity, each already carrying the label, tooltips, icon and filter its author chose. The
        /// two answer different questions, which is why neither can be expressed as the other: a tree
        /// cannot know a view's chosen columns, and a view list cannot invent a category the author
        /// never wrote down.
        /// </para>
        /// <para>
        /// It replaces the same authoring the export tree replaced, one layer up. Two entities in the
        /// live sheet carry 31 views between them and cost 35 hand-written SYS_RIBBON_CONTROLS rows —
        /// a container plus one button per view, every one of them a restatement of a row that already
        /// exists, and every one of them stale the moment a view is added.
        /// </para>
        /// </summary>
        [JsonIgnore]
        public bool IsViewListNode =>
            string.Equals(ACTION_CLASS, "ViewList", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The ACTION_CLASS values that produce a MENU rather than a click. Declared beside the four
        /// predicates above because it must list exactly what they recognise, and a name that drifts out
        /// of this array is a name an author is told does not exist.
        ///
        /// <para>
        /// ActionRouter reads it for its "Unknown Action" message. That message used to list only the
        /// router's own four clickable actions, which is true but not the whole truth: an author who
        /// mistyped "ViewList" was shown a list without ViewList in it and could only conclude the
        /// feature was not real. A test pins this array against the predicates.
        /// </para>
        /// </summary>
        public static readonly string[] MenuActionClasses = { "Menu", "Library", "ExportTree", "ViewList" };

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
        /// Resolved CONTROL_KEY — falls back to "mnuDynamic" for null/empty
        /// (backward compatibility with v1 rows that had no CONTROL_KEY column).
        /// </summary>
        [JsonIgnore]
        public string EffectiveControlKey =>
            string.IsNullOrWhiteSpace(CONTROL_KEY) ? "mnuDynamic" : CONTROL_KEY.Trim();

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
        /// Checks if this row applies to the given region.
        /// "ALL" or null region = show everything.
        /// GLOBAL rows are always visible.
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
                    "ITEM_KEY is mandatory — every ribbon control row needs a unique identifier.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            if (ITEM_KEY.Length > 100)
                yield return ValidationResult.Fail(
                    nameof(ITEM_KEY),
                    $"ITEM_KEY '{ITEM_KEY}' exceeds 100 characters.",
                    SystemConstants.ErrorCodes.ValueTooLong);

            // 2. CONTROL_KEY — should not be empty (warn, not fail; defaults apply)
            if (string.IsNullOrWhiteSpace(CONTROL_KEY))
                yield return ValidationResult.Warn(
                    nameof(CONTROL_KEY),
                    $"Row '{ITEM_KEY}' has no CONTROL_KEY. Defaulting to 'mnuDynamic'. " +
                    "Set CONTROL_KEY explicitly to bind to a specific Ribbon control.",
                    SystemConstants.ErrorCodes.MissingRequired);

            if (!string.IsNullOrEmpty(CONTROL_KEY) && CONTROL_KEY.Length > 100)
                yield return ValidationResult.Fail(
                    nameof(CONTROL_KEY),
                    $"CONTROL_KEY '{CONTROL_KEY}' exceeds 100 characters.",
                    SystemConstants.ErrorCodes.ValueTooLong);

            // 3. REGION — mandatory, validate format
            if (string.IsNullOrWhiteSpace(REGION))
                yield return ValidationResult.Warn(
                    nameof(REGION),
                    $"Row '{ITEM_KEY}' has no REGION. Defaulting to GLOBAL.",
                    SystemConstants.ErrorCodes.MissingRequired);

            if (!string.IsNullOrEmpty(REGION) && !REGION.Equals("GLOBAL", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var code in REGION.Split(','))
                {
                    string trimmed = code.Trim();
                    if (trimmed.Length != 2 || !char.IsLetter(trimmed[0]) || !char.IsLetter(trimmed[1]))
                        yield return ValidationResult.Warn(
                            nameof(REGION),
                            $"Row '{ITEM_KEY}': REGION code '{trimmed}' is not a valid 2-letter ISO code.",
                            SystemConstants.ErrorCodes.InvalidFormat);
                }
            }

            // 4. ACTION_CLASS — mandatory
            if (string.IsNullOrWhiteSpace(ACTION_CLASS))
                yield return ValidationResult.Fail(
                    nameof(ACTION_CLASS),
                    $"Row '{ITEM_KEY}' has no ACTION_CLASS. " +
                    "Allowed: Menu, ExportEntity, DownloadService, OpenView.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 5. ACTION_TAG — required for non-Menu items
            if (!IsMenuContainer && string.IsNullOrWhiteSpace(ACTION_TAG))
                yield return ValidationResult.Fail(
                    nameof(ACTION_TAG),
                    $"Row '{ITEM_KEY}' has ACTION_CLASS='{ACTION_CLASS}' but no ACTION_TAG. " +
                    "Non-menu items must specify what to execute. " +
                    "Example: 'T_BITUMEN' or 'T_BITUMEN|EG'.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 6. Menu items should not have ACTION_TAG
            if (IsMenuContainer && !string.IsNullOrEmpty(ACTION_TAG))
                yield return ValidationResult.Warn(
                    nameof(ACTION_TAG),
                    $"Row '{ITEM_KEY}' has ACTION_CLASS='Menu' but also has ACTION_TAG='{ACTION_TAG}'. " +
                    "Menu containers are not clickable — ACTION_TAG will be ignored.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 7. Circular parent reference
            if (!string.IsNullOrEmpty(PARENT_KEY) &&
                string.Equals(ITEM_KEY, PARENT_KEY, StringComparison.OrdinalIgnoreCase))
                yield return ValidationResult.Critical(
                    nameof(PARENT_KEY),
                    $"Circular reference: row '{ITEM_KEY}' cannot be its own parent.",
                    SystemConstants.ErrorCodes.CircularInheritance);

            // 8. LABEL — recommended for Menu containers
            if (IsMenuContainer && string.IsNullOrWhiteSpace(LABEL))
                yield return ValidationResult.Warn(
                    nameof(LABEL),
                    $"Menu container '{ITEM_KEY}' has no LABEL. " +
                    "Unlike buttons, menus cannot inherit labels. Set LABEL explicitly.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 9. ORDER — should not be negative
            if (ORDER < 0)
                yield return ValidationResult.Warn(
                    nameof(ORDER),
                    $"Row '{ITEM_KEY}' has negative ORDER ({ORDER}). Using 0.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            // 10. ICON — format sanity (Decision 8-A). Empty = inherit (fine). Convention: a "Mso:"
            //     prefix or a bare name = Office built-in id; a name with a "." = custom file resolved
            //     via IconService. We can't detect a missing file here, but we CAN catch the format
            //     typos that silently leave a control iconless at render time.
            if (!string.IsNullOrWhiteSpace(ICON))
            {
                // 10a. Leading/trailing whitespace breaks both file lookup and Office-id matching.
                if (ICON.Trim().Length != ICON.Length)
                    yield return ValidationResult.Warn(
                        nameof(ICON),
                        $"Row '{ITEM_KEY}': ICON '{ICON}' has leading/trailing whitespace, which will " +
                        "break file and Office-image-id matching. Trim it.",
                        SystemConstants.ErrorCodes.InvalidFormat);

                string icon = ICON.Trim();

                if (icon.Length > 200)
                    yield return ValidationResult.Fail(
                        nameof(ICON),
                        $"Row '{ITEM_KEY}': ICON exceeds 200 characters.",
                        SystemConstants.ErrorCodes.ValueTooLong);

                bool isMso = icon.StartsWith("Mso:", StringComparison.OrdinalIgnoreCase);

                // 10b. A file reference (contains '.') must have a non-empty extension after the last dot.
                if (!isMso && icon.Contains(".") && icon.LastIndexOf('.') >= icon.Length - 1)
                    yield return ValidationResult.Warn(
                        nameof(ICON),
                        $"Row '{ITEM_KEY}': ICON '{ICON}' looks like a file name but has no extension " +
                        "after the final '.'. Use e.g. 'fuel.svg' or an 'Mso:' built-in id.",
                        SystemConstants.ErrorCodes.InvalidFormat);

                // 10c. Path traversal in an icon reference is never legitimate (defense in depth,
                //      mirrors the IconService download guard).
                if (icon.Contains(".."))
                    yield return ValidationResult.Warn(
                        nameof(ICON),
                        $"Row '{ITEM_KEY}': ICON '{ICON}' contains '..' (path traversal), which is not " +
                        "a valid icon reference and will be rejected.",
                        SystemConstants.ErrorCodes.InvalidFormat);
            }

            // 11. CONTROL_CONFIG — JSON syntax and unknown keys (a typo is reported, not fatal)
            foreach (var r in ConfigValidator.ValidateBag<ControlConfig>("CONTROL_CONFIG", CONTROL_CONFIG_RAW)) yield return r;
        }

        // ============================================================
        // SECTION 9: TOSTRING
        // ============================================================

        public override string ToString() =>
            $"[{ACTION_CLASS}] {ITEM_KEY} @ {EffectiveControlKey}" +
            (IsTopLevel ? " (top)" : $" → {PARENT_KEY}") +
            $" | {REGION}" +
            (!string.IsNullOrEmpty(ACTION_TAG) ? $" | {ACTION_TAG}" : "") +
            (!string.IsNullOrEmpty(LABEL) ? $" | \"{LABEL}\"" : " | (inherit)");
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SYS_RIBBON_CONTROLS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * PURPOSE:
 *   Binds rows in the Google Sheet to Ribbon controls (menus + buttons).
 *   Each row says: "For control X in the Ribbon XML, apply this config when user region = Y".
 *
 * GOOGLE SHEET LAYOUT (12 columns):
 *
 *   ITEM_KEY | CONTROL_KEY | PARENT_KEY | ORDER | REGION | ACTION_CLASS   | ACTION_TAG    | LABEL    | SCREEN_TIP | SUPER_TIP | ICON     | IS_ACTIVE
 *   ───────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
 *   mnu_mats | mnuDynamic  |            | 10    | GLOBAL | Menu           |               | Materials|            |           |          | 1
 *   btn_bit1 | mnuDynamic  | mnu_mats   | 10    | EG     | ExportEntity   | T_BITUMEN|EG  |          |            |           |          | 1
 *   btn_bit2 | mnuDynamic  | mnu_mats   | 10    | SA     | ExportEntity   | T_BITUMEN|SA  |          |            |           |          | 1
 *   btn_diesel| btnDiesel  |            | 0     | GLOBAL | ExportEntity   | T_DIESEL      | Diesel   |            |           |fuel.svg  | 1
 *   btn_bit_1| btnBitumen  |            | 0     | EG     | ExportEntity   | T_BITUMEN|EG  |بيتومين مصر|            |           |          | 1
 *   btn_bit_2| btnBitumen  |            | 0     | SA     | ExportEntity   | T_BITUMEN|SA  |بيتومين سعودي|         |           |          | 1
 *
 * THREE BINDING PATTERNS:
 *
 *   A) MENU with multiple items (CONTROL_KEY="mnuDynamic"):
 *      Multiple rows share CONTROL_KEY. Service builds a hierarchical menu.
 *
 *   B) SINGLE BUTTON with single config (CONTROL_KEY="btnDiesel"):
 *      One row. Service applies label/icon/action to the button directly.
 *
 *   C) SINGLE BUTTON with region-aware configs (CONTROL_KEY="btnBitumen"):
 *      Multiple rows per region. Service picks the matching row (or falls back
 *      to GLOBAL). If no match, the button becomes disabled.
 *
 * HOW IT WORKS AT RUNTIME:
 *
 *   1. User selects region from dropdown (e.g., "Egypt")
 *   2. Service groups rows by CONTROL_KEY
 *   3. For each CONTROL_KEY group:
 *      - If 1 row → bind button (with region check)
 *      - If multiple rows → build menu (filter by region + active)
 *   4. Labels resolve: explicit → EXPORT_VIEWS → DEFINITIONS → ITEM_KEY
 *   5. User clicks → ActionRouter.Execute(ACTION_CLASS, ACTION_TAG)
 *
 * MIGRATION FROM v1 (SYS_RIBBON_MENU):
 *   - Rename the sheet tab: SYS_RIBBON_MENU → SYS_RIBBON_CONTROLS
 *   - Add new column: CONTROL_KEY (between ITEM_KEY and PARENT_KEY recommended)
 *   - For existing rows: fill CONTROL_KEY = "mnuDynamic" (or leave blank — defaults apply)
 *   - Sync → existing menu continues to work identically
 *   - New rows with new CONTROL_KEY values bind to other controls
 *
 * COLUMN REFERENCE:
 *
 *   Column        Priority   Default        Description
 *   ──────────────────────────────────────────────────────────────────────────
 *   ITEM_KEY      🔴         (required)     Unique row ID. Convention: btn_ or mnu_ prefix
 *   CONTROL_KEY   🟡         "mnuDynamic"   Target VSTO control name from Ribbon XML
 *   REGION        🔴         "GLOBAL"       GLOBAL | EG | SA | EG,SA | ...
 *   PARENT_KEY    🟢         null           null=top-level, or ITEM_KEY of parent menu
 *   ORDER         🟡         0              Sort within parent. Gaps: 10, 20, 30
 *   ACTION_CLASS  🔴         "ExportEntity" Menu | Library | ExportEntity | DownloadService | OpenView
 *   ACTION_TAG    🟡*        null           Entity key, entity|view, or download key
 *   LABEL         🟢         (inherited)    Explicit label or null to inherit
 *   SCREEN_TIP    🟢         (inherited)    Tooltip header or null to inherit
 *   SUPER_TIP     🟢         (inherited)    Tooltip body or null to inherit
 *   ICON          🟢         (inherited)    Icon name or null to inherit
 *   IS_ACTIVE     🟢         true           false = hidden/disabled
 *   ──────────────────────────────────────────────────────────────────────────
 *   * ACTION_TAG required for non-Menu items. Ignored for Menu containers.
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */