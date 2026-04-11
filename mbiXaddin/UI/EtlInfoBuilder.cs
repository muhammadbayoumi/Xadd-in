/* ========================================================================================================
 * FILE: EtlInfoBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Builds the full Info View HTML for a single entity.
 *
 * STRUCTURE (each section = one static method, independently editable):
 *   Build()              — assembles all sections
 *   BuildHeader()        — entity name + context + health
 *   BuildDefinition()    — entity properties (Kv table)
 *   BuildConfig()        — UX/SYS/RIBBON/EXPORT configs (collapsible sub-sections)
 *     BuildConfigUx()
 *     BuildConfigSys()
 *     BuildConfigRibbon()
 *     BuildConfigExport()
 *   BuildSources()       — data sources list (collapsible per source)
 *   BuildSchema()        — column definitions (data table)
 *   BuildResolutionMap() — Left Join Schema x DataMap (data table + progress)
 *   BuildExportViews()   — export view definitions (data table)
 *
 * DESIGN RULES:
 *   - No emoji — use Dot(), InfoHint(), Badge() instead
 *   - All sections are collapsible via Section()
 *   - Key-value data uses KvBegin/Kv/KvEnd (table alignment)
 *   - List data uses DataTable()
 *   - Hints appear AFTER KvEnd (outside the table)
 *
 * NOTE: Local DB Health moved to EtlLogBuilder (Phase 6)
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Pipeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SecurityContext = mbiXaddin.Core.Security.SecurityContext;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    public static class EtlInfoBuilder
    {
        // ════════════════════════════════════════════════════════════
        // MAIN ENTRY POINT
        // ════════════════════════════════════════════════════════════

        public static string Build(
            TableMetadataContext ctx,
            LocalDbManager db,
            PipelineLogger pipeLog,
            string error = null)
        {
            if (!string.IsNullOrEmpty(error))
                return EtlStyles.Alert("error", "Error", error);

            if (ctx == null)
                return EtlStyles.Alert("warning", "No Entity",
                    "Select an entity to view its details.");

            var sb = new StringBuilder(8192);

            // Header — entity name only (context moved to Dashboard)
            sb.Append($"<h1><span class='accent'>{EtlStyles.Esc(ctx.EntityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>{EtlStyles.Esc(ctx.DisplayName ?? ctx.EntityKey)}</div>"); 
            sb.Append(BuildDefinition(ctx));
            sb.Append(BuildSources(ctx, db));
            sb.Append(BuildSchema(ctx));
            sb.Append(BuildResolutionMap(ctx));
            sb.Append(BuildExportViews(ctx));

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // A. HEADER + CONTEXT
        // ════════════════════════════════════════════════════════════

        private static string BuildHeader(TableMetadataContext ctx, LocalDbManager db)
        {
            var def = ctx.Definition;
            var sb = new StringBuilder();

            sb.Append($"<h1><span class='accent'>{EtlStyles.Esc(ctx.EntityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>{EtlStyles.Esc(ctx.DisplayName ?? ctx.EntityKey)}</div>");

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            string userTier = SecurityContext.GetCurrentTier().ToString();
            string userRegion = SecurityContext.IsUserActive
                ? SecurityContext.GetCurrentRegion() : "GLOBAL";
            body.Append(EtlStyles.Kv("User Profile",
                $"Tier: {EtlStyles.Badge("info", userTier)}  Region: {EtlStyles.Badge("type", userRegion)}"));

            bool canAccess = SecurityContext.CanOpenTable(
                def?.LICENSE_TIER ?? Core.Licensing.LicenseTier.Free, ctx.IsActive);
            body.Append(EtlStyles.Kv("Access",
                canAccess
                    ? $"{EtlStyles.Dot("green")} Full Access"
                    : $"{EtlStyles.Dot("amber")} Teaser Mode (User Tier < Entity Tier)",
                canAccess ? "ok" : "warn"));

            var syncInfo = GetEntitySyncInfo(ctx, db);
            string healthText, healthCls;
            if (!ctx.IsActive) { healthText = $"{EtlStyles.Dot("red")} INACTIVE"; healthCls = "err"; }
            else if (syncInfo.HasErrors) { healthText = $"{EtlStyles.Dot("red")} ERRORS DETECTED"; healthCls = "err"; }
            else if (syncInfo.HasWarnings) { healthText = $"{EtlStyles.Dot("amber")} WARNINGS DETECTED"; healthCls = "warn"; }
            else if (syncInfo.Status == "SYNCED") { healthText = $"{EtlStyles.Dot("green")} HEALTHY"; healthCls = "ok"; }
            else if (syncInfo.Status == "TEASER") { healthText = $"{EtlStyles.Dot("gray")} TEASER MODE"; healthCls = "muted"; }
            else { healthText = $"{EtlStyles.Dot("blue")} PENDING SYNC"; healthCls = ""; }
            body.Append(EtlStyles.Kv("Health", healthText, healthCls));

            body.Append(EtlStyles.Kv("Sync",
                syncInfo.Status != null
                    ? $"{EtlStyles.StatusBadge(syncInfo.Status)}  {EtlStyles.FormatNum(syncInfo.Rows)} rows"
                    : "Never synced",
                syncInfo.Status == null ? "muted" : ""));

            body.Append(EtlStyles.KvEnd());

            sb.Append(EtlStyles.Card("accent", body.ToString()));
            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // B. DEFINITION
        // ════════════════════════════════════════════════════════════

        private static string BuildDefinition(TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            if (def == null)
                return EtlStyles.Section("def", "Definition",
                    EtlStyles.Alert("warning", "No Definition", "Entity has no definition."));

            var pk = ctx.PrimaryKeyColumn;
            var body = new StringBuilder();
            var hints = new StringBuilder();

            // ── Core Properties ──
            body.Append(EtlStyles.KvBegin());
            body.Append(EtlStyles.Kv("Entity Key", EtlStyles.Esc(def.ENTITY_KEY)));
            body.Append(EtlStyles.Kv("Display Name", EtlStyles.Esc(def.DISPLAY_NAME ?? "—")));
            body.Append(EtlStyles.Kv("Type",
                def.ENTITY_TYPE != null
                    ? EtlStyles.Badge("type", def.ENTITY_TYPE.ToString())
                    : "Not set", def.ENTITY_TYPE == null ? "muted" : ""));
            body.Append(EtlStyles.Kv("Domain",
                def.BUSINESS_DOMAIN != null
                    ? EtlStyles.Esc(def.BUSINESS_DOMAIN.ToString())
                    : "Not set", def.BUSINESS_DOMAIN == null ? "muted" : ""));

            string strategyVal = EtlStyles.Esc(def.STORAGE_STRATEGY.ToString());
            if (def.STORAGE_STRATEGY.ToString() == "ReplaceAll")
            {
                strategyVal += " " + EtlStyles.Badge("warn", "destructive");
                hints.Append(EtlStyles.InfoHint("ReplaceAll deletes ALL rows before each sync."));
            }
            body.Append(EtlStyles.Kv("Strategy", strategyVal));
            body.Append(EtlStyles.Kv("License", FormatTier(def.LICENSE_TIER.ToString())));

            if (pk != null)
                body.Append(EtlStyles.Kv("Primary Key",
                    $"{EtlStyles.Badge("pk", "PK")} {EtlStyles.Esc(pk.ATTRIBUTE_KEY)} ({pk.DATA_TYPE})"));
            else
            {
                body.Append(EtlStyles.Kv("Primary Key", EtlStyles.Badge("err", "NONE"), "err"));
                hints.Append(EtlStyles.InfoHint("No PK defined. MergeUpsert will create duplicates on every sync."));
            }

            body.Append(EtlStyles.Kv("Active",
                def.IS_ACTIVE ? $"{EtlStyles.Dot("green")} Yes" : $"{EtlStyles.Dot("red")} No",
                def.IS_ACTIVE ? "ok" : "err"));
            body.Append(EtlStyles.Kv("Visible", def.IS_VISIBLE ? "Yes" : "Hidden",
                def.IS_VISIBLE ? "" : "warn"));

            if (!string.IsNullOrEmpty(def.PARENT_KEY))
            {
                body.Append(EtlStyles.Kv("Parent", EtlStyles.Esc(def.PARENT_KEY)));
                hints.Append(EtlStyles.InfoHint("Inherits settings from parent. Child values override."));
            }
            else
                body.Append(EtlStyles.Kv("Parent", "None (root)", "muted"));

            body.Append(EtlStyles.Kv("View Mode", def.VIEW_MODE.ToString()));
            body.Append(EtlStyles.Kv("Columns", (ctx.HasColumns ? ctx.Columns.Count : 0).ToString()));
            body.Append(EtlStyles.Kv("Sources", (ctx.Sources?.Count ?? 0).ToString()));
            if (ctx.HasExportViews)
                body.Append(EtlStyles.Kv("Export Views", $"{ctx.ExportViews.Count} view(s)", "accent"));
            body.Append(EtlStyles.KvEnd());

            if (!def.IS_ACTIVE)
                hints.Append(EtlStyles.InfoHint("Entity is INACTIVE. Hidden from UI and excluded from sync."));
            body.Append(hints);

            // ── Configuration (nested inside Definition) ──
            body.Append(BuildConfigUx(def));
            body.Append(BuildConfigSys(def));
            body.Append(BuildConfigRibbon(def));
            body.Append(BuildConfigExport(def));

            return EtlStyles.Section("def", "Definition", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // C. CONFIGURATION (4 sub-sections)
        // ════════════════════════════════════════════════════════════

        private static string BuildConfigUx(TableDefinitionEntity def)
        {
            var ux = def.IsUxResolved ? def.UX_CONFIG : null;

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("TabColor", ux?.TabColor,
                ux?.TabColor != null ? $"{EtlStyles.Swatch(ux.TabColor)} {ux.TabColor}" : null,
                "Sheet tab color (e.g. #4472C4)"));

            body.Append(ConfigRow("Direction", ux?.Direction, ux?.Direction,
                "RTL or LTR layout direction"));

            body.Append(ConfigRow("FreezePanes", ux?.FreezePanes, ux?.FreezePanes,
                "Cell address to freeze (e.g. A2)"));

            body.Append(ConfigRow("ZoomLevel",
                ux?.ZoomLevel.HasValue == true ? ux.ZoomLevel.ToString() : null,
                ux?.ZoomLevel.HasValue == true ? $"{ux.ZoomLevel}%" : null,
                "Sheet zoom level (e.g. 85)"));

            body.Append(ConfigRow("ShowGridlines",
                ux?.ShowGridlines.HasValue == true ? ux.ShowGridlines.ToString() : null,
                ux?.ShowGridlines.HasValue == true ? ux.ShowGridlines.ToString() : null,
                "Show or hide Excel gridlines"));

            body.Append(EtlStyles.KvEnd());

            if (!string.IsNullOrEmpty(def.UX_CONFIG_RAW))
                body.Append($"<div style='margin-top:4px;font-size:10px;color:#A0A0A0'>RAW: <span style='font-family:Consolas'>{EtlStyles.Esc(EtlStyles.Tr(def.UX_CONFIG_RAW, 60))}</span></div>");

            return EtlStyles.Section("cfg_ux",
                "UX_CONFIG " + EtlStyles.Badge("type", "Sheet Display"),
                body.ToString(), collapsed: true);
        }

        private static string BuildConfigSys(TableDefinitionEntity def)
        {
            var sys = def.IsSysResolved ? def.SYS_CONFIG : null;

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("AllowEdit",
                sys?.AllowEdit.HasValue == true ? sys.AllowEdit.ToString() : null,
                sys?.AllowEdit.HasValue == true ? sys.AllowEdit.ToString() : null,
                "Allow users to edit cells in exported sheet"));

            body.Append(ConfigRow("ExportMode",
                sys?.ExportMode.HasValue == true ? sys.ExportMode.ToString() : null,
                sys?.ExportMode.HasValue == true ? sys.ExportMode.ToString() : null,
                "Export style: ListObject, Compact, PrintReady"));

            body.Append(EtlStyles.KvEnd());

            if (!string.IsNullOrEmpty(def.SYS_CONFIG_RAW))
                body.Append($"<div style='margin-top:4px;font-size:10px;color:#A0A0A0'>RAW: <span style='font-family:Consolas'>{EtlStyles.Esc(EtlStyles.Tr(def.SYS_CONFIG_RAW, 60))}</span></div>");

            return EtlStyles.Section("cfg_sys",
                "SYS_CONFIG " + EtlStyles.Badge("type", "Behavior"),
                body.ToString(), collapsed: true);
        }

        private static string BuildConfigRibbon(TableDefinitionEntity def)
        {
            var rb = def.RIBBON_CONFIG;

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("Label", rb?.Label, rb?.Label,
                "Button label in Ribbon menu"));
            body.Append(ConfigRow("Group", rb?.Group, rb?.Group,
                "Menu group name for categorization"));
            body.Append(ConfigRow("Order",
                rb != null && rb.Order > 0 ? rb.Order.ToString() : null,
                rb != null && rb.Order > 0 ? rb.Order.ToString() : null,
                "Sort order within group (lower = first)"));
            body.Append(ConfigRow("Icon", rb?.Icon, rb?.Icon,
                "Icon key from icon manifest"));
            body.Append(ConfigRow("ScreenTip", rb?.ScreenTip, rb?.ScreenTip,
                "Tooltip shown on hover"));

            body.Append(EtlStyles.KvEnd());

            if (!string.IsNullOrEmpty(def.RIBBON_CONFIG_RAW))
                body.Append($"<div style='margin-top:4px;font-size:10px;color:#A0A0A0'>RAW: <span style='font-family:Consolas'>{EtlStyles.Esc(EtlStyles.Tr(def.RIBBON_CONFIG_RAW, 60))}</span></div>");

            return EtlStyles.Section("cfg_rb",
                "RIBBON_CONFIG " + EtlStyles.Badge("type", "Menu Display"),
                body.ToString(), collapsed: true);
        }

        private static string BuildConfigExport(TableDefinitionEntity def)
        {
            var ex = def.EXPORT_CONFIG;

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("FooterText", ex?.FooterText,
                ex?.FooterText != null ? EtlStyles.Tr(ex.FooterText, 50) : null,
                "Text displayed below exported table"));
            body.Append(ConfigRow("FooterStyle", ex?.FooterStyle,
                ex?.FooterStyle != null ? EtlStyles.Badge("type", ex.FooterStyle) : null,
                "Footer format: Italic, Bold, Timestamp"));

            // Linked entities
            string linkedVal = null;
            string linkedDesc = "Other entities exported together with this one";
            if (ex?.LinkedEntities != null && ex.LinkedEntities.Count > 0)
                linkedVal = string.Join(", ", ex.LinkedEntities.Select(l =>
                    EtlStyles.Badge("info", l.EntityKey) +
                    (l.HasView ? " > " + EtlStyles.Badge("type", l.ViewKey) : "")));
            body.Append(ConfigRow("LinkedEntities",
                ex?.LinkedEntities != null && ex.LinkedEntities.Count > 0 ? "set" : null,
                linkedVal, linkedDesc));

            body.Append(EtlStyles.KvEnd());

            if (!string.IsNullOrEmpty(def.EXPORT_CONFIG_RAW))
                body.Append($"<div style='margin-top:4px;font-size:10px;color:#A0A0A0'>RAW: <span style='font-family:Consolas'>{EtlStyles.Esc(EtlStyles.Tr(def.EXPORT_CONFIG_RAW, 60))}</span></div>");

            return EtlStyles.Section("cfg_ex",
                "EXPORT_CONFIG " + EtlStyles.Badge("type", "Export Settings"),
                body.ToString(), collapsed: true);
        }

        /// <summary>
        /// Renders a config property row showing active/inactive state.
        /// If rawValue is null → property is inactive (shown in gray with description).
        /// If rawValue is set → property is active (shown in green with value).
        /// </summary>
        private static string ConfigRow(string propName, string rawValue, string displayValue, string description)
        {
            if (!string.IsNullOrEmpty(rawValue))
            {
                // Active — show value
                return $"<tr><td class='k'>{EtlStyles.Dot("green")} {EtlStyles.Esc(propName)}</td>" +
                       $"<td class='v'>{displayValue ?? EtlStyles.Esc(rawValue)}</td></tr>";
            }
            else
            {
                // Inactive — show description
                return $"<tr><td class='k'>{EtlStyles.Dot("gray")} <span style='color:#A0A0A0'>{EtlStyles.Esc(propName)}</span></td>" +
                       $"<td class='v muted'>{EtlStyles.Esc(description)}</td></tr>";
            }
        }
        // ════════════════════════════════════════════════════════════
        // D. SOURCES
        // ════════════════════════════════════════════════════════════

        private static string BuildSources(TableMetadataContext ctx, LocalDbManager db)
        {
            if (ctx.Sources == null || ctx.Sources.Count == 0)
                return EtlStyles.Section("src", "Sources",
                    EtlStyles.Alert("warning", "No Sources",
                        "No active sources. Table will be empty after sync. Add a row to SYS_DATA_SOURCES."),
                    count: 0);

            var inner = new StringBuilder();

            foreach (var src in ctx.Sources)
            {
                var body = new StringBuilder();
                var hints = new StringBuilder();

                body.Append(EtlStyles.KvBegin());

                body.Append(EtlStyles.Kv("Source Key", EtlStyles.Esc(src.SOURCE_KEY)));
                body.Append(EtlStyles.Kv("Profile", EtlStyles.Esc(ResolveProfileLabel(src, ctx.EntityKey))));
                body.Append(EtlStyles.Kv("Region",
                    string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : EtlStyles.Esc(src.SOURCE_REGION)));
                body.Append(EtlStyles.Kv("Version", EtlStyles.Esc(src.VERSION_TAG ?? "—")));
                body.Append(EtlStyles.Kv("License", FormatTier(src.MIN_LICENSE_REQ.ToString())));

                var props = src.CONTEXT_PROPS;
                if (props != null)
                {
                    body.Append(EtlStyles.Kv("Source Type", EtlStyles.Esc(props.SourceType.ToString())));
                    body.Append(EtlStyles.Kv("Sync Freq", EtlStyles.Esc(props.SyncFreq.ToString())));
                    if (props.SyncFreq.ToString() != "Manual")
                        hints.Append(EtlStyles.InfoHint("SyncFreq is defined but only enforced on manual user clicks."));
                }

                // Sync state
                string statusBadge = EtlStyles.Badge("skip", "NEVER");
                string lastSync = "Never";
                int rows = 0;
                string hash = "—";

                if (db != null)
                {
                    try
                    {
                        var st = db.GetSyncState(ctx.EntityKey, src.SOURCE_KEY);
                        if (st != null)
                        {
                            statusBadge = EtlStyles.StatusBadge(st.SyncStatus);
                            rows = st.RowCount;
                            lastSync = st.SyncedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "Never";
                            hash = st.SchemaHash != null && st.SchemaHash.Length >= 8
                                ? st.SchemaHash.Substring(0, 8) : "—";
                        }
                    }
                    catch { }
                }

                body.Append(EtlStyles.Kv("Status", statusBadge));
                body.Append(EtlStyles.Kv("Last Sync", lastSync, lastSync == "Never" ? "muted" : ""));
                body.Append(EtlStyles.Kv("Rows", EtlStyles.FormatNum(rows)));
                body.Append(EtlStyles.Kv("Schema Hash", EtlStyles.Esc(hash), "code"));

                body.Append(EtlStyles.KvEnd());

                if (!src.IS_ACTIVE)
                    hints.Append(EtlStyles.InfoHint("Source is INACTIVE. SyncManager will skip it."));

                body.Append(hints);

                string srcTitle = $"{(src.IS_ACTIVE ? EtlStyles.Dot("green") : EtlStyles.Dot("gray"))} " +
                                  EtlStyles.Esc(src.DISPLAY_LABEL ?? src.SOURCE_KEY);

                inner.Append(EtlStyles.Section($"src_{src.SOURCE_KEY}", srcTitle,
                    body.ToString(), collapsed: ctx.Sources.Count > 2));
            }

            return EtlStyles.Section("src", "Sources", inner.ToString(), count: ctx.Sources.Count);
        }

        // ════════════════════════════════════════════════════════════
        // E. SCHEMA (data table)
        // ════════════════════════════════════════════════════════════

        private static string BuildSchema(TableMetadataContext ctx)
        {
            if (!ctx.HasColumns)
                return EtlStyles.Section("sch", "Schema",
                    EtlStyles.Alert("warning", "No Schema", "No columns defined in SYS_SCHEMA_RULES."),
                    count: 0);

            var headers = new[] { "#", "Column", "Type", "Flags", "Header", "Tier" };
            var rows = new List<string[]>();

            foreach (var col in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
            {
                var flagList = new List<string>();
                if (col.IS_PK) flagList.Add(EtlStyles.Badge("pk", "PK"));
                if (col.IS_MANDATORY) flagList.Add(EtlStyles.Badge("req", "REQ"));
                if (col.SEMANTIC_ROLE != SemanticRole.NONE)
                    flagList.Add(EtlStyles.Badge("engine", col.SEMANTIC_ROLE.ToString()));
                if (col.IS_VIRTUAL) flagList.Add(EtlStyles.Badge("virtual", "VIRT"));
                if (col.IS_DERIVED) flagList.Add(EtlStyles.Badge("derived", "DERIV"));
                if (!col.IS_VISIBLE) flagList.Add(EtlStyles.Badge("hidden", "HIDE"));
                string flags = string.Join("<br/>", flagList);

                var detail = new StringBuilder();
                detail.Append($"<strong>{EtlStyles.Esc(col.ATTRIBUTE_KEY)}</strong>");

                if (col.IsUxResolved)
                {
                    var ux = col.UX_CONFIG;
                    var p = new List<string>();
                    if (ux.Width.HasValue) p.Add($"W={ux.Width}");
                    if (!string.IsNullOrEmpty(ux.Format)) p.Add($"Fmt={ux.Format}");
                    if (!string.IsNullOrEmpty(ux.Align)) p.Add($"Align={ux.Align}");
                    if (ux.WrapText == true) p.Add("Wrap");
                    if (p.Count > 0)
                        detail.Append($"<div style='font-size:10px;color:#0078D4'>{string.Join(" | ", p)}</div>");
                }

                if (col.IsLogicResolved)
                {
                    var lg = col.LOGIC_CONFIG;
                    var p = new List<string>();
                    if (lg.Min.HasValue) p.Add($"Min={lg.Min}");
                    if (lg.Max.HasValue) p.Add($"Max={lg.Max}");
                    if (!string.IsNullOrEmpty(lg.Formula)) p.Add($"Fx={EtlStyles.Tr(lg.Formula, 20)}");
                    if (!string.IsNullOrEmpty(lg.LookupRef)) p.Add($"FK={lg.LookupRef}");
                    if (!string.IsNullOrEmpty(lg.DefaultVal)) p.Add($"Def={lg.DefaultVal}");
                    if (p.Count > 0)
                        detail.Append($"<div style='font-size:10px;color:#707070'>{string.Join(" | ", p)}</div>");
                }

                rows.Add(new[]
                {
                    col.ORDINAL_POS.ToString(),
                    detail.ToString(),
                    EtlStyles.Badge("type", col.DATA_TYPE.ToString()),
                    flags,
                    EtlStyles.Esc(col.DISPLAY_HEADER ?? "—"),
                    FormatTier(col.LICENSE_TIER.ToString())
                });
            }

            var warnings = new StringBuilder();
            foreach (var col in ctx.Columns)
            {
                if (col.IS_PK && !col.IS_MANDATORY)
                    warnings.Append(EtlStyles.InfoHint($"'{col.ATTRIBUTE_KEY}': PK without IS_MANDATORY. Null PKs break MergeUpsert."));
                if (col.IS_DERIVED && !col.IsLogicResolved)
                    warnings.Append(EtlStyles.InfoHint($"'{col.ATTRIBUTE_KEY}': IS_DERIVED but no Formula. Column stays empty."));
                if (col.SEMANTIC_ROLE == SemanticRole.PRICE && col.DATA_TYPE != ColumnDataType.DECIMAL)
                    warnings.Append(EtlStyles.InfoHint($"'{col.ATTRIBUTE_KEY}': PRICE column should be DECIMAL, not {col.DATA_TYPE}."));
            }

            string content = EtlStyles.DataTable(headers, rows) + warnings;
            return EtlStyles.Section("sch", "Schema", content, count: ctx.Columns.Count);
        }

        // ════════════════════════════════════════════════════════════
        // F. RESOLUTION MAP
        // ════════════════════════════════════════════════════════════

        private static string BuildResolutionMap(TableMetadataContext ctx)
        {
            if (!ctx.HasColumns) return "";

            var mapByTarget = new Dictionary<string, DataMapEntity>(StringComparer.OrdinalIgnoreCase);
            if (ctx.Maps != null)
                foreach (var kv in ctx.Maps)
                    if (kv.Value != null)
                        foreach (var map in kv.Value)
                            if (!mapByTarget.ContainsKey(map.TARGET_ATTRIBUTE_KEY))
                                mapByTarget[map.TARGET_ATTRIBUTE_KEY] = map;

            var schemaKeys = new HashSet<string>(
                ctx.Columns.Select(c => c.ATTRIBUTE_KEY), StringComparer.OrdinalIgnoreCase);
            var orphans = mapByTarget.Keys.Where(k => !schemaKeys.Contains(k)).ToList();

            int mapped = ctx.PersistedColumns.Count(c => mapByTarget.ContainsKey(c.ATTRIBUTE_KEY));
            int total = ctx.PersistedColumns.Count();

            var body = new StringBuilder();
            body.Append(EtlStyles.ProgressWithLabel(mapped, total, "columns mapped"));
            body.Append("<div style='height:8px'></div>");

            var headers = new[] { "#", "Column", "Resolution", "Source", "Transform" };
            var rows = new List<string[]>();
            int idx = 0;

            foreach (var col in ctx.PersistedColumns.OrderBy(c => c.ORDINAL_POS))
            {
                idx++;
                mapByTarget.TryGetValue(col.ATTRIBUTE_KEY, out DataMapEntity map);

                string resolution, source, transform;

                if (map != null)
                {
                    resolution = EtlStyles.Badge("ok", "MAPPED");
                    source = FormatMapSource(map);
                    transform = !string.IsNullOrEmpty(map.TRANSFORM_CHAIN)
                        ? $"<span style='font-family:Consolas;font-size:10px'>{EtlStyles.Esc(map.TRANSFORM_CHAIN)}</span>"
                        : "—";
                }
                else
                {
                    resolution = col.IS_MANDATORY
                        ? EtlStyles.Badge("err", "UNMAPPED")
                        : EtlStyles.Badge("skip", "UNMAPPED");
                    source = col.IS_MANDATORY
                        ? "<span style='color:#D13438'>Mandatory - all rows will be rejected</span>"
                        : "<span style='color:#A0A0A0'>Will be NULL</span>";
                    transform = "—";
                }

                var cb = new StringBuilder();
                if (col.IS_PK) cb.Append(EtlStyles.Badge("pk", "PK"));
                if (col.IS_MANDATORY) cb.Append(EtlStyles.Badge("req", "REQ"));

                rows.Add(new[]
                {
                    idx.ToString(),
                    $"<strong>{EtlStyles.Esc(col.ATTRIBUTE_KEY)}</strong> {cb}",
                    resolution, source, transform
                });
            }

            foreach (var key in orphans)
            {
                idx++;
                rows.Add(new[]
                {
                    "—",
                    $"<strong style='color:#D13438'>{EtlStyles.Esc(key)}</strong> {EtlStyles.Badge("err", "ORPHAN")}",
                    EtlStyles.Badge("warn", "IGNORED"),
                    "<span style='color:#A0A0A0'>Not in SYS_SCHEMA_RULES</span>",
                    "—"
                });
            }

            body.Append(EtlStyles.DataTable(headers, rows));

            return EtlStyles.Section("res", "Column Resolution Map", body.ToString(), count: mapped);
        }

        // ════════════════════════════════════════════════════════════
        // G. EXPORT VIEWS
        // ════════════════════════════════════════════════════════════

        private static string BuildExportViews(TableMetadataContext ctx)
        {
            if (!ctx.HasExportViews) return "";

            var headers = new[] { "View Key", "Label", "Columns", "Filter", "Footer", "Active" };
            var rows = new List<string[]>();

            foreach (var v in ctx.ExportViews.OrderBy(x => x.SORT_ORDER))
            {
                string cols = v.ShowAllColumns ? "All" : $"{v.ColumnList?.Count ?? 0} cols";

                string filter = v.HasFilter
                    ? $"<span style='font-family:Consolas;font-size:10px'>{EtlStyles.Esc(EtlStyles.Tr(v.WHERE_FILTER, 30))}</span>"
                    : "—";

                string footer = v.HasFooter ? EtlStyles.Esc(EtlStyles.Tr(v.FOOTER_TEXT, 30)) : "—";

                string active = v.IS_ACTIVE
                    ? $"{EtlStyles.Dot("green")} Yes"
                    : $"{EtlStyles.Dot("red")} No";

                var label = new StringBuilder(EtlStyles.Esc(v.EffectiveLabel));
                if (v.HasLinkedEntities)
                {
                    label.Append("<div style='font-size:10px;color:#707070'>Linked: ");
                    label.Append(string.Join(", ", v.LinkedViews.Select(l =>
                        EtlStyles.Badge("info", l.EntityKey))));
                    label.Append("</div>");
                }

                rows.Add(new[]
                {
                    EtlStyles.Esc(v.VIEW_KEY),
                    label.ToString(),
                    cols, filter, footer, active
                });
            }

            return EtlStyles.Section("views", "Export Views",
                EtlStyles.DataTable(headers, rows),
                count: ctx.ExportViews.Count, collapsed: true);
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static string FormatTier(string tier)
        {
            switch (tier?.ToUpperInvariant())
            {
                case "FREE": return EtlStyles.Badge("ok", "Free");
                case "STANDARD": return EtlStyles.Badge("info", "Standard");
                case "PREMIUM": return EtlStyles.Badge("warn", "Premium");
                case "ADMIN": return EtlStyles.Badge("pk", "Admin");
                default: return EtlStyles.Badge("skip", tier ?? "Free");
            }
        }

        private static string FormatMapSource(DataMapEntity map)
        {
            switch (map.SOURCE_TYPE)
            {
                case MapSourceType.Header:
                    return $"Header: \"{EtlStyles.Esc(map.SOURCE_EXPRESSION)}\" ({map.MATCH_MODE})";
                case MapSourceType.Constant:
                    return $"Static: \"{EtlStyles.Esc(map.SOURCE_EXPRESSION)}\"";
                case MapSourceType.Context:
                    return $"Context: {EtlStyles.Esc(map.SOURCE_EXPRESSION)}";
                case MapSourceType.Index:
                    return $"Index: [{EtlStyles.Esc(map.SOURCE_EXPRESSION)}]";
                default:
                    return EtlStyles.Esc(map.SOURCE_TYPE.ToString());
            }
        }

        private static string ResolveProfileLabel(DataSourceEntity src, string entityKey)
        {
            if (string.IsNullOrWhiteSpace(src.PROFILE_KEY))
                return $"{entityKey} (auto)";
            if (string.Equals(src.PROFILE_KEY, "DEFAULT", StringComparison.OrdinalIgnoreCase))
                return $"{entityKey} (default)";
            return src.PROFILE_KEY;
        }

        private static EntitySyncInfo GetEntitySyncInfo(TableMetadataContext ctx, LocalDbManager db)
        {
            var info = new EntitySyncInfo();
            if (db == null) return info;

            try
            {
                var states = db.GetEntitySyncStates(ctx.EntityKey);
                if (states == null) return info;

                var synced = states.Where(s => s.SourceKey != "*").ToList();
                if (synced.Count == 0) return info;

                info.Rows = synced.Sum(s => s.RowCount);
                info.LastSync = synced.Max(s => s.SyncedAt)?.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

                if (synced.All(s => s.SyncStatus == "SYNCED"))
                    info.Status = "SYNCED";
                else if (synced.Any(s => s.SyncStatus == "TEASER"))
                    info.Status = "TEASER";
                else
                    info.Status = "PARTIAL";

                info.HasWarnings = synced.Any(s =>
                    s.SyncStatus != "SYNCED" &&
                    s.SyncStatus != "SCHEMA_REBUILT" &&
                    s.SyncStatus != "SCHEMA_CREATED");
                info.HasErrors = synced.Any(s =>
                    s.SyncStatus == "FAILED" || s.SyncStatus == "ERROR");
            }
            catch { }

            return info;
        }

        private sealed class EntitySyncInfo
        {
            public string Status;
            public int Rows;
            public string LastSync;
            public bool HasWarnings;
            public bool HasErrors;
        }
    }
}