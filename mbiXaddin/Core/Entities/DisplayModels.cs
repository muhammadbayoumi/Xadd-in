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
 *                          Used by: ExportConfig.LinkedEntities (entity EXPORT_CONFIG + view VIEW_CONFIG)
 * ======================================================================================================== */

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;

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

    /// <summary>
    /// The CONTROL_CONFIG cell of a _SYS_RIBBON_CONTROLS row (#707): a control's own settings. The name is
    /// general on purpose (owner, #707 -7868217719); today it holds a library menu's Source. Empty on every
    /// row that needs nothing. A key not listed here is reported, not fatal.
    /// </summary>
    public sealed class ControlConfig
    {
        /// <summary>Who publishes the documents, e.g. "European Committee for Standardization (CEN)".
        /// A library menu's footer shows "Source: &lt;Source&gt;" under the count.</summary>
        [JsonProperty("Source")] public string Source { get; set; }

        /// <summary>The image on each value of an export tree (#1480), e.g. "TableExcelSpreadsheetInsert".
        /// Takes what ICON takes. Empty: the values show no image.</summary>
        [JsonProperty("ItemIcon")] public string ItemIcon { get; set; }

        /// <summary>The image on each export-tree item that exports a whole group or the whole table (#1480),
        /// e.g. "MicrosoftExcel". Takes what ICON takes. Empty: those items show no image.</summary>
        [JsonProperty("AllIcon")] public string AllIcon { get; set; }

        /// <summary>The views a split button shows (#973), by VIEW_KEY: the first is the click, the rest its
        /// menu, in this order. RibbonControlEntity.SplitViewNames says what a cell without names means.</summary>
        [JsonProperty("Views")] public List<string> Views { get; set; }

        /// <summary>The image for one export-tree item (#1480): AllIcon when the item exports a whole group or
        /// the whole table, ItemIcon when it is a value. Null when that key is empty: the item gets no image.</summary>
        public string ExportTreeImage(bool exportsAll)
        {
            string image = exportsAll ? AllIcon : ItemIcon;
            return string.IsNullOrWhiteSpace(image) ? null : image.Trim();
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
    ///   "LinkedEntities": "T_UNITS|METRIC_ONLY, T_CURRENCY_RATES",
    ///   "HeaderText": "GARB Price List — Q1 2026 Edition",
    ///   "HeaderStyle": "Marketing",
    ///   "FooterText": "Source: GARB 2024 | Valid until Dec 2026",
    ///   "FooterStyle": "Note"
    /// }
    /// (LinkedEntities also accepts the full array form:
    ///  [{"EntityKey":"T_UNITS","ViewKey":"METRIC_ONLY"},{"EntityKey":"T_CURRENCY_RATES"}])
    /// </summary>
    public sealed class ExportConfig
    {
        /// <summary>
        /// Entities to open alongside the main entity when exported; each may name a ViewKey from
        /// SYS_EXPORT_VIEWS. Accepts a compact string as well as the full array of objects, e.g.
        /// "T_UNITS|METRIC, T_RATES" (Entity|View, comma-separated; a bare Entity = full table).
        /// </summary>
        [JsonProperty("LinkedEntities")]
        [JsonConverter(typeof(LinkedEntitiesConverter))]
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
    /// Used in: ExportConfig.LinkedEntities (both the entity EXPORT_CONFIG and the view VIEW_CONFIG bag).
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

        /// <summary>
        /// Parses a single compact entry — "Entity" or "Entity|View" — into a ref (null when the entity
        /// part is blank). Whitespace around each part is trimmed.
        /// </summary>
        public static LinkedEntityRef ParseOne(string entry)
        {
            if (string.IsNullOrWhiteSpace(entry)) return null;
            var parts = entry.Split('|');
            string entity = parts[0].Trim();
            if (entity.Length == 0) return null;
            string view = parts.Length > 1 ? parts[1].Trim() : null;
            return new LinkedEntityRef { EntityKey = entity, ViewKey = string.IsNullOrEmpty(view) ? null : view };
        }

        /// <summary>
        /// Parses the compact list form "E1|V1, E2, E3|V3" (entries separated by comma / semicolon /
        /// newline) into a list of refs. Never returns null.
        /// </summary>
        public static List<LinkedEntityRef> ParseCompactList(string compact)
        {
            var list = new List<LinkedEntityRef>();
            if (string.IsNullOrWhiteSpace(compact)) return list;
            foreach (var part in compact.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var one = ParseOne(part);
                if (one != null) list.Add(one);
            }
            return list;
        }
    }

    // ════════════════════════════════════════════════════════════
    // LINKED ENTITIES CONVERTER
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Lets <see cref="ExportConfig.LinkedEntities"/> be authored either as the full array of objects
    /// (e.g. [{"EntityKey":"T_UNITS","ViewKey":"METRIC"}]) or as a compact string
    /// (e.g. "T_UNITS|METRIC, T_RATES"). Both parse to the same list; array entries may themselves be
    /// compact strings too.
    /// </summary>
    public sealed class LinkedEntitiesConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType) => objectType == typeof(List<LinkedEntityRef>);

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            switch (reader.TokenType)
            {
                case JsonToken.Null:
                    return null;

                case JsonToken.String:
                    return LinkedEntityRef.ParseCompactList((string)reader.Value);

                case JsonToken.StartArray:
                    var list = new List<LinkedEntityRef>();
                    foreach (var item in JArray.Load(reader))
                    {
                        if (item.Type == JTokenType.String)
                        {
                            var one = LinkedEntityRef.ParseOne((string)item);
                            if (one != null) list.Add(one);
                        }
                        else if (item.Type == JTokenType.Object)
                        {
                            list.Add(item.ToObject<LinkedEntityRef>());
                        }
                    }
                    return list;

                default:
                    JToken.Load(reader);   // consume and ignore anything unexpected
                    return null;
            }
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            if (value is List<LinkedEntityRef> list)
                writer.WriteValue(string.Join(", ", list.Select(l => l.ToString())));
            else
                writer.WriteNull();
        }
    }
}
