/* ========================================================================================================
 * FILE: DisplayModels.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Shared display and export configuration models used across multiple entities.
 *
 * CLASSES:
 *   RibbonDisplayConfig  — Controls how a button appears in the Ribbon menu.
 *                          Used by: SYS_DEFINITIONS.RIBBON_CONFIG, SYS_DATA_SOURCES.RIBBON_CONFIG
 *
 *   ExportConfig         — Controls export behavior: linked entities and footer.
 *                          Used by: SYS_DEFINITIONS.EXPORT_CONFIG
 *
 *   LinkedEntityRef      — A reference to another entity (optionally with a specific ExportView).
 *                          Used by: ExportConfig.LinkedEntities, ExportViewEntity.LINKED_VIEWS
 * ======================================================================================================== */

using Newtonsoft.Json;
using System.Collections.Generic;

namespace mbiXaddin.Core.Entities
{
    // ════════════════════════════════════════════════════════════
    // RIBBON DISPLAY CONFIG
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Controls how a button or menu item appears in the Ribbon.
    /// Parsed from RIBBON_CONFIG_RAW JSON column.
    /// Replaces: UI_GROUP, UI_ORDER, ICON_KEY physical columns.
    ///
    /// Supports inheritance: child.MergeWith(parent) fills null values from parent.
    ///
    /// Example JSON:
    /// {
    ///   "Label": "Material Prices",
    ///   "ScreenTip": "Latest pricing database",
    ///   "SuperTip": "Contains 450+ items.\nUpdated monthly.",
    ///   "Description": "Q1 2026 Edition",
    ///   "Icon": "table-prices.svg",
    ///   "Group": "Cost Data",
    ///   "Order": 10,
    ///   "IsVisible": true,
    ///   "IsEnabled": true,
    ///   "ActionClass": "ExportService"
    /// }
    /// </summary>
    public sealed class RibbonDisplayConfig
    {
        /// <summary>Button label text. Falls back to DISPLAY_NAME if null.</summary>
        [JsonProperty("Label")] public string Label { get; set; }

        /// <summary>Tooltip header (bold text on hover).</summary>
        [JsonProperty("ScreenTip")] public string ScreenTip { get; set; }

        /// <summary>Tooltip body (detailed description on hover). Supports \n for line breaks.</summary>
        [JsonProperty("SuperTip")] public string SuperTip { get; set; }

        /// <summary>Small text below the label (only visible in Large buttons).</summary>
        [JsonProperty("Description")] public string Description { get; set; }

        /// <summary>Icon filename or Office ImageId. Example: "table-prices.svg" or "TableExcel"</summary>
        [JsonProperty("Icon")] public string Icon { get; set; }

        /// <summary>Menu group name for sub-menu organization. Replaces UI_GROUP.</summary>
        [JsonProperty("Group")] public string Group { get; set; }

        /// <summary>Sort order within the group. Lower = first. Replaces UI_ORDER.</summary>
        [JsonProperty("Order")] public int Order { get; set; }

        /// <summary>Show in menu? false = hidden but still functional.</summary>
        [JsonProperty("IsVisible")] public bool IsVisible { get; set; } = true;

        /// <summary>Is the button clickable? false = grayed out.</summary>
        [JsonProperty("IsEnabled")] public bool IsEnabled { get; set; } = true;

        /// <summary>Button size on Ribbon. "Large" or "Regular". Only works for top-level buttons.</summary>
        [JsonProperty("ControlSize")] public string ControlSize { get; set; }

        /// <summary>Action class name routed by ActionRouter. Example: "ExportService", "DownloadService"</summary>
        [JsonProperty("ActionClass")] public string ActionClass { get; set; }

        /// <summary>
        /// Merges with parent config — child values take priority.
        /// Null/default child values are filled from parent.
        /// Used for: ExportView inherits from Entity's RibbonConfig.
        /// </summary>
        public RibbonDisplayConfig MergeWith(RibbonDisplayConfig parent)
        {
            if (parent == null) return this;
            return new RibbonDisplayConfig
            {
                Label = Label ?? parent.Label,
                ScreenTip = ScreenTip ?? parent.ScreenTip,
                SuperTip = SuperTip ?? parent.SuperTip,
                Description = Description ?? parent.Description,
                Icon = Icon ?? parent.Icon,
                Group = Group ?? parent.Group,
                Order = Order != 0 ? Order : parent.Order,
                IsVisible = IsVisible,
                IsEnabled = IsEnabled,
                ControlSize = ControlSize ?? parent.ControlSize,
                ActionClass = ActionClass ?? parent.ActionClass
            };
        }
    }

    // ════════════════════════════════════════════════════════════
    // EXPORT CONFIG
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Controls export behavior for an entity: linked entities, a header banner, and a footer.
    /// Parsed from EXPORT_CONFIG_RAW JSON column in SYS_DEFINITIONS.
    ///
    /// Example JSON:
    /// {
    ///   "LinkedEntities": [
    ///     {"EntityKey": "T_UNITS", "ViewKey": "METRIC_ONLY"},
    ///     {"EntityKey": "T_CURRENCY_RATES"}
    ///   ],
    ///   "HeaderText": "GARB Price List — Q1 2026 Edition",
    ///   "HeaderStyle": "Marketing",
    ///   "FooterText": "Source: GARB 2024 | Valid until Dec 2026",
    ///   "FooterStyle": "Note"
    /// }
    /// </summary>
    public sealed class ExportConfig
    {
        /// <summary>
        /// Entities to open alongside the main entity when exported.
        /// Each can optionally specify a ViewKey from SYS_EXPORT_VIEWS.
        /// </summary>
        [JsonProperty("LinkedEntities")]
        public List<LinkedEntityRef> LinkedEntities { get; set; }

        /// <summary>
        /// Text displayed below the data table in Excel.
        /// Use for: source attribution, validity dates, disclaimers, or marketing.
        /// </summary>
        [JsonProperty("FooterText")]
        public string FooterText { get; set; }

        /// <summary>
        /// Visual style of the footer row.
        /// Allowed: "Note" (gray italic, Consolas) | "Source" (small gray, Consolas) | "Warning" (orange) |
        /// "Marketing" (branded) | "TableHeader" (theme Accent-1 fill that tracks Page Layout > Colors,
        /// bold white text — looks like the column-header row and re-colors with the workbook theme)
        /// </summary>
        [JsonProperty("FooterStyle")]
        public string FooterStyle { get; set; }

        /// <summary>
        /// Text displayed as a banner ABOVE the data table in Excel (the table shifts down to make room).
        /// Use for: report title, edition label, source attribution, or branding.
        /// </summary>
        [JsonProperty("HeaderText")]
        public string HeaderText { get; set; }

        /// <summary>
        /// Visual style of the header banner. Same vocabulary as <see cref="FooterStyle"/>:
        /// "Note" | "Source" | "Warning" | "Marketing" | "TableHeader". "TableHeader" makes the banner
        /// look like the table's column-header row — theme Accent-1 fill (follows the workbook theme),
        /// bold white text.
        /// </summary>
        [JsonProperty("HeaderStyle")]
        public string HeaderStyle { get; set; }

        /// <summary>True if any linked entities are configured.</summary>
        [JsonIgnore]
        public bool HasLinkedEntities => LinkedEntities != null && LinkedEntities.Count > 0;

        /// <summary>True if footer text is configured.</summary>
        [JsonIgnore]
        public bool HasFooter => !string.IsNullOrEmpty(FooterText);

        /// <summary>True if header text is configured.</summary>
        [JsonIgnore]
        public bool HasHeader => !string.IsNullOrEmpty(HeaderText);
    }

    // ════════════════════════════════════════════════════════════
    // LINKED ENTITY REFERENCE
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// A reference to another entity, optionally with a specific ExportView.
    /// Used in: ExportConfig.LinkedEntities and ExportViewEntity.LINKED_VIEWS.
    ///
    /// Example JSON:
    ///   {"EntityKey": "T_UNITS", "ViewKey": "METRIC_ONLY"}
    ///   {"EntityKey": "T_CURRENCY_RATES"}   ← ViewKey=null → all columns
    /// </summary>
    public sealed class LinkedEntityRef
    {
        /// <summary>Target entity key from SYS_DEFINITIONS.</summary>
        [JsonProperty("EntityKey")] public string EntityKey { get; set; }

        /// <summary>
        /// Optional VIEW_KEY from SYS_EXPORT_VIEWS.
        /// null = export all columns of the linked entity.
        /// </summary>
        [JsonProperty("ViewKey")] public string ViewKey { get; set; }

        /// <summary>True if a specific view is requested.</summary>
        [JsonIgnore]
        public bool HasView => !string.IsNullOrEmpty(ViewKey);

        public override string ToString() =>
            HasView ? $"{EntityKey}|{ViewKey}" : EntityKey;
    }
}
