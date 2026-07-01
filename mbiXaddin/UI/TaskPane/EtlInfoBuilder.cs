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

using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using mbiXaddin.Core.Security;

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
            ISecurityContext security,
            IMetadataRegistry registry = null,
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
            sb.Append(BuildReviewAlerts(ctx, registry));
            sb.Append(BuildQuickBar(ctx, db));
            sb.Append(BuildDefinition(ctx));
            sb.Append(BuildSources(ctx, db));
            sb.Append(BuildSchema(ctx));
            sb.Append(BuildResolutionMap(ctx));
            sb.Append(BuildExportViews(ctx));

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // REVIEW ALERTS — surface config problems while reviewing
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Runs the full config review (ConfigValidator L1–L4) over every JSON bag on the entity —
        /// definition, columns, sources and export views — and renders the findings grouped by severity.
        /// L1 = JSON syntax (a broken bag is dropped WHOLE at runtime), L2 = unknown keys (silent typos),
        /// L3 = out-of-range values (styles/direction/colors), L4 = linked entity/view references.
        /// Renders nothing when everything is valid. <paramref name="registry"/> (optional) enables L4.
        /// </summary>
        private static string BuildReviewAlerts(TableMetadataContext ctx, IMetadataRegistry registry)
        {
            var issues = new List<ConfigIssue>();

            // Known entity keys for the L4 cross-reference check (null when no registry — L4 is skipped).
            // A link's ViewKey is checked against THAT linked entity's own active views (see LinkedEntityViews),
            // so the review predicts exactly what the export will resolve at runtime.
            ISet<string> entityKeys = registry != null ? new HashSet<string>(registry.GetAllKeys()) : null;

            var def = ctx.Definition;
            if (def != null)
            {
                // L1 + L2 — syntax and unknown keys, each bag validated against its real shape.
                ConfigValidator.ValidateBag<TableUxConfig>("UX_CONFIG", def.UX_CONFIG_RAW, issues);
                ConfigValidator.ValidateBag<TableSysConfig>("SYS_CONFIG", def.SYS_CONFIG_RAW, issues);
                ConfigValidator.ValidateBag<RibbonDisplayConfig>("RIBBON_CONFIG", def.RIBBON_CONFIG_RAW, issues);
                ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", def.EXPORT_CONFIG_RAW, issues);

                // L3 — value ranges, read from the parsed bags (empty when the raw was invalid, so no double-report).
                var ux = def.UX_CONFIG;
                ConfigValidator.ValidateAllowed("UX_CONFIG", "Direction", ux?.Direction, ConfigVocabulary.Directions, issues);
                ConfigValidator.ValidateHexColor("UX_CONFIG", "TabColor", ux?.TabColor, issues);

                var ex = def.EXPORT_CONFIG;
                ConfigValidator.ValidateAllowed("EXPORT_CONFIG", "HeaderStyle", ex?.HeaderStyle, ConfigVocabulary.BannerStyles, issues);
                ConfigValidator.ValidateAllowed("EXPORT_CONFIG", "FooterStyle", ex?.FooterStyle, ConfigVocabulary.BannerStyles, issues);

                ConfigValidator.ValidateAllowed("RIBBON_CONFIG", "ControlSize", def.RIBBON_CONFIG?.ControlSize, ConfigVocabulary.ControlSizes, issues);

                // L4 — linked entity/view references exist.
                if (ex?.LinkedEntities != null)
                    foreach (var link in ex.LinkedEntities)
                        ConfigValidator.ValidateLink("EXPORT_CONFIG.LinkedEntities", link, entityKeys, LinkedEntityViews(registry, link.EntityKey), issues);
            }

            if (ctx.Columns != null)
                foreach (var col in ctx.Columns)
                {
                    string s = $"col {col.ATTRIBUTE_KEY}";
                    ConfigValidator.ValidateBag<ColumnUxConfig>($"{s} · UX_CONFIG", col.UX_CONFIG_RAW, issues);
                    ConfigValidator.ValidateBag<ColumnLogicConfig>($"{s} · LOGIC_CONFIG", col.LOGIC_CONFIG_RAW, issues);
                    ConfigValidator.ValidateHexColor($"{s} · UX_CONFIG", "HeaderColor", col.UX_CONFIG?.HeaderColor, issues);
                }

            if (ctx.Sources != null)
                foreach (var src in ctx.Sources)
                {
                    string s = $"src {src.SOURCE_KEY}";
                    ConfigValidator.ValidateBag<RibbonDisplayConfig>($"{s} · RIBBON_CONFIG", src.RIBBON_CONFIG_RAW, issues);
                    ConfigValidator.ValidateBag<SourceContextProps>($"{s} · CONTEXT_PROPS", src.CONTEXT_PROPS_RAW, issues);
                }

            if (ctx.ExportViews != null)
                foreach (var v in ctx.ExportViews)
                {
                    string s = $"view {v.VIEW_KEY}";
                    // VIEW_CONFIG bag = same shape as EXPORT_CONFIG (L1 syntax + L2 unknown keys).
                    ConfigValidator.ValidateBag<ExportConfig>($"{s} · VIEW_CONFIG", v.VIEW_CONFIG_RAW, issues);
                    ConfigValidator.ValidateAllowed(s, "EXPORT_STYLE", v.EXPORT_STYLE, ConfigVocabulary.ExportStyles, issues);

                    var vc = v.VIEW_CONFIG;
                    ConfigValidator.ValidateAllowed($"{s} · VIEW_CONFIG", "HeaderStyle", vc?.HeaderStyle, ConfigVocabulary.BannerStyles, issues);
                    ConfigValidator.ValidateAllowed($"{s} · VIEW_CONFIG", "FooterStyle", vc?.FooterStyle, ConfigVocabulary.BannerStyles, issues);

                    if (v.LinkedViews != null)
                        foreach (var link in v.LinkedViews)
                            ConfigValidator.ValidateLink($"{s} · VIEW_CONFIG", link, entityKeys, LinkedEntityViews(registry, link.EntityKey), issues);
                }

            return issues.Count == 0 ? "" : RenderReviewAlerts(issues);
        }

        /// <summary>
        /// The linked entity's OWN active export-view keys (case-insensitive, matching GetExportView), so an
        /// L4 ViewKey check predicts exactly what the export resolves. null when there is no registry or the
        /// linked entity is not registered (then the ViewKey check is skipped and only EntityKey is checked).
        /// </summary>
        private static ISet<string> LinkedEntityViews(IMetadataRegistry registry, string entityKey)
        {
            var linkedCtx = registry?.Get(entityKey);
            return linkedCtx != null
                ? new HashSet<string>(linkedCtx.ExportViews.Select(v => v.VIEW_KEY), StringComparer.OrdinalIgnoreCase)
                : null;
        }

        /// <summary>Renders config-review findings as a section, errors first, each with scope · field · message · hint.</summary>
        private static string RenderReviewAlerts(List<ConfigIssue> issues)
        {
            int errors = issues.Count(i => i.Severity == ConfigSeverity.Error);
            int warnings = issues.Count - errors;

            var body = new StringBuilder();
            body.Append(EtlStyles.Alert(errors > 0 ? "error" : "warning", "Config review",
                $"{errors} error(s), {warnings} warning(s). An error means the bag is dropped whole at runtime; " +
                "a warning parses but likely does not do what you intended."));

            body.Append("<table class='kv-table'>");
            foreach (var issue in issues.OrderBy(i => i.Severity))   // Error (0) before Warning (1)
            {
                string dot = issue.Severity == ConfigSeverity.Error ? EtlStyles.Dot("red") : EtlStyles.Dot("amber");
                string field = string.IsNullOrEmpty(issue.Field) ? "" : $" · <b>{EtlStyles.Esc(issue.Field)}</b>";
                string hint = string.IsNullOrEmpty(issue.Hint)
                    ? ""
                    : $"<div style='color:#808080;font-size:10px'>{EtlStyles.Esc(issue.Hint)}</div>";
                body.Append(
                    $"<tr><td class='k'>{dot} {EtlStyles.Esc(issue.Scope)}{field}</td>" +
                    $"<td class='v'>{EtlStyles.Esc(issue.Message)}{hint}</td></tr>");
            }
            body.Append("</table>");

            return EtlStyles.Section("review", "Review Alerts", body.ToString(), count: issues.Count, collapsed: false);
        }

        // ════════════════════════════════════════════════════════════
        // A. HEADER + CONTEXT
        // ════════════════════════════════════════════════════════════

        private static string BuildHeader(TableMetadataContext ctx, LocalDbManager db, ISecurityContext security)
        {
            var def = ctx.Definition;
            var sb = new StringBuilder();

            sb.Append($"<h1><span class='accent'>{EtlStyles.Esc(ctx.EntityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>{EtlStyles.Esc(ctx.DisplayName ?? ctx.EntityKey)}</div>");

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            string userTier = security.GetCurrentTier().ToString();
            string userRegion = security.IsUserActive
                ? security.GetCurrentRegion() : "GLOBAL";
            body.Append(EtlStyles.Kv("User Profile",
                $"Tier: {EtlStyles.Badge("info", userTier)}  Region: {EtlStyles.Badge("type", userRegion)}"));

            bool canAccess = security.CanOpenTable(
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
            body.Append(EtlStyles.Kv("License", EtlStyles.TierBadge(def.LICENSE_TIER.ToString())));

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

            body.Append(ConfigRow("AutoFitColumns",
                ux?.AutoFitColumns.HasValue == true ? ux.AutoFitColumns.ToString() : null,
                ux?.AutoFitColumns.HasValue == true ? ux.AutoFitColumns.ToString() : null,
                "Auto-fit ALL column widths to content (overrides per-column Width)"));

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

            // Header banner (ABOVE the table) — symmetric to the footer.
            body.Append(ConfigRow("HeaderText", ex?.HeaderText,
                ex?.HeaderText != null ? EtlStyles.Tr(ex.HeaderText, 50) : null,
                "Banner text displayed ABOVE the exported table"));
            body.Append(ConfigRow("HeaderStyle", ex?.HeaderStyle,
                ex?.HeaderStyle != null ? StyleSwatch(ex.HeaderStyle) : null,
                "Banner style: Note | Source | Warning | Marketing | TableHeader"));

            // Footer (BELOW the table).
            body.Append(ConfigRow("FooterText", ex?.FooterText,
                ex?.FooterText != null ? EtlStyles.Tr(ex.FooterText, 50) : null,
                "Text displayed BELOW the exported table"));
            body.Append(ConfigRow("FooterStyle", ex?.FooterStyle,
                ex?.FooterStyle != null ? StyleSwatch(ex.FooterStyle) : null,
                "Footer style: Note | Source | Warning | Marketing | TableHeader"));

            // Linked entities (open table-with-table or table-with-view).
            string linkedVal = null;
            string linkedDesc = "Other entities/views exported together with this one";
            if (ex?.LinkedEntities != null && ex.LinkedEntities.Count > 0)
                linkedVal = string.Join(", ", ex.LinkedEntities.Select(l =>
                    EtlStyles.Badge("info", l.EntityKey) +
                    (l.HasView ? " > " + EtlStyles.Badge("type", l.ViewKey) : "")));
            body.Append(ConfigRow("LinkedEntities",
                ex?.LinkedEntities != null && ex.LinkedEntities.Count > 0 ? "set" : null,
                linkedVal, linkedDesc));

            body.Append(EtlStyles.KvEnd());

            // How-to: adding a header/footer and linking an entity/view.
            body.Append(ExportConfigHowTo());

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

        /// <summary>
        /// Maps a header/footer style name to its swatch color — kept in sync with
        /// ExportEngine.ApplyBannerStyle. Returns null for unknown/blank styles.
        /// </summary>
        private static string StyleColor(string style)
        {
            switch ((style ?? "").Trim().ToUpperInvariant())
            {
                case "NOTE": return "#808080";
                case "SOURCE": return "#646464";
                case "WARNING": return "#C86400";
                case "MARKETING": return "#006699";
                case "TABLEHEADER": return "#4472C4";
                default: return null;
            }
        }

        /// <summary>A style value rendered as its lit color swatch followed by the style name.</summary>
        private static string StyleSwatch(string style)
        {
            string color = StyleColor(style);
            return color != null
                ? EtlStyles.Swatch(color) + " " + EtlStyles.Esc(style)
                : EtlStyles.Esc(string.IsNullOrEmpty(style) ? "—" : style);
        }

        /// <summary>
        /// How-to guidance shown under EXPORT_CONFIG: an example JSON plus the steps to add a
        /// header/footer and to link another entity (table) or a specific view.
        /// </summary>
        private static string ExportConfigHowTo()
        {
            string legend = string.Join("  ", ConfigVocabulary.BannerStyles.Select(StyleSwatch));

            string json =
                "{\n" +
                "  \"HeaderText\": \"Price List — Q1 2026\",\n" +
                "  \"HeaderStyle\": \"Marketing\",\n" +
                "  \"FooterText\": \"Source: GARB 2024\\nValid until Dec 2026\",\n" +
                "  \"FooterStyle\": \"Note\",\n" +
                "  \"LinkedEntities\": \"T_UNITS, T_RATES|METRIC\"\n" +
                "}";

            var sb = new StringBuilder();
            sb.Append("<div class='info-hint' style='margin-top:6px'>");
            sb.Append("<b>How to edit EXPORT_CONFIG</b> (JSON on SYS_DEFINITIONS.EXPORT_CONFIG):");
            sb.Append($"<div style='font-family:Consolas;font-size:10px;white-space:pre;margin:4px 0;color:#C8C8C8'>{EtlStyles.Esc(json)}</div>");
            sb.Append("<div>• <b>Add header / footer</b>: set HeaderText / FooterText (+ optional HeaderStyle / FooterStyle).</div>");
            sb.Append("<div>• <b>Multi-line</b>: put \\n between lines (like writing code), e.g. \"Line 1\\nLine 2\" — each line becomes its own row above/below the table.</div>");
            sb.Append("<div>• <b>Link a table</b>: put its key in LinkedEntities, e.g. \"T_X\" (exports the full table).</div>");
            sb.Append("<div>• <b>Link a view</b>: use \"T_X|V_KEY\" (Entity|View). Add more with commas: \"T_A, T_B|V_KEY\". (The array form still works.)</div>");
            sb.Append($"<div style='margin-top:4px'>Styles: {legend}</div>");
            sb.Append("</div>");
            return sb.ToString();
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

            // Preload all sync states once — the loop below previously hit SQLite
            // per source (N queries for N sources per entity).
            Dictionary<string, SyncStateRecord> statesSnapshot = null;
            if (db != null)
            {
                try { statesSnapshot = db.GetAllSyncStates(); }
                catch { /* leave null → inner loop falls back to per-source query */ }
            }

            foreach (var src in ctx.Sources)
            {
                var body = new StringBuilder();
                var hints = new StringBuilder();

                body.Append(EtlStyles.KvBegin());

                // ── Identity ──
                body.Append(KvGroupHeader("Identity"));
                body.Append(EtlStyles.Kv("Source Key", EtlStyles.Esc(src.SOURCE_KEY)));
                body.Append(EtlStyles.Kv("Target Entity", EtlStyles.Esc(src.TARGET_ENTITY_KEY)));
                body.Append(EtlStyles.Kv("Profile", EtlStyles.Esc(ResolveProfileLabel(src, ctx.EntityKey))));
                body.Append(EtlStyles.Kv("Region",
                    string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : EtlStyles.Esc(src.SOURCE_REGION)));
                body.Append(EtlStyles.Kv("Display Label",
                    !string.IsNullOrEmpty(src.DISPLAY_LABEL) ? EtlStyles.Esc(src.DISPLAY_LABEL) : "Not set",
                    string.IsNullOrEmpty(src.DISPLAY_LABEL) ? "muted" : ""));

                // ── Versioning & Access ──
                body.Append(KvGroupHeader("Versioning & Access"));
                body.Append(EtlStyles.Kv("Version", EtlStyles.Esc(src.VERSION_TAG ?? "Not set"),
                    string.IsNullOrEmpty(src.VERSION_TAG) ? "muted" : ""));
                body.Append(EtlStyles.Kv("License", EtlStyles.TierBadge(src.MIN_LICENSE_REQ.ToString())));
                body.Append(EtlStyles.Kv("Active",
                    src.IS_ACTIVE
                        ? $"{EtlStyles.Dot("green")} Yes"
                        : $"{EtlStyles.Dot("red")} No",
                    src.IS_ACTIVE ? "ok" : "err"));

                // ── Sync State ──
                body.Append(KvGroupHeader("Sync State"));

                string statusBadge = EtlStyles.Badge("skip", "NEVER");
                string lastSync = "Never";
                int rows = 0;
                string hash = "--";

                if (db != null)
                {
                    try
                    {
                        SyncStateRecord st = null;
                        if (statesSnapshot != null)
                            statesSnapshot.TryGetValue($"{ctx.EntityKey}|{src.SOURCE_KEY}", out st);
                        else
                            st = db.GetSyncState(ctx.EntityKey, src.SOURCE_KEY);

                        if (st != null)
                        {
                            statusBadge = EtlStyles.StatusBadge(st.SyncStatus);
                            rows = st.RowCount;
                            lastSync = st.SyncedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "Never";
                            hash = st.SchemaHash != null && st.SchemaHash.Length >= 8
                                ? st.SchemaHash.Substring(0, 8) : "--";
                        }
                    }
                    catch { /* intentional: per-source state read is best-effort; row keeps its placeholder values */ }
                }

                body.Append(EtlStyles.Kv("Status", statusBadge));
                body.Append(EtlStyles.Kv("Last Sync", lastSync, lastSync == "Never" ? "muted" : ""));
                body.Append(EtlStyles.Kv("Rows", EtlStyles.FormatNum(rows)));
                body.Append(EtlStyles.Kv("Schema Hash", EtlStyles.Esc(hash), "code"));

                body.Append(EtlStyles.KvEnd());

                // ── Hints ──
                if (!src.IS_ACTIVE)
                    hints.Append(EtlStyles.InfoHint("Source is INACTIVE. SyncManager will skip it."));
                if (string.IsNullOrEmpty(src.DISPLAY_LABEL))
                    hints.Append(EtlStyles.InfoHint("No DISPLAY_LABEL. Sync logs will show raw SOURCE_KEY."));

                body.Append(hints);

                // ── CONTEXT_PROPS Config (nested — shows all properties) ──
                body.Append(BuildSourceContextConfig(src));

                // ── RIBBON_CONFIG (nested) ──
                body.Append(BuildSourceRibbonConfig(src));

                // Source section title
                string srcTitle = $"{(src.IS_ACTIVE ? EtlStyles.Dot("green") : EtlStyles.Dot("gray"))} " +
                                  EtlStyles.Esc(src.DISPLAY_LABEL ?? src.SOURCE_KEY);

                inner.Append(EtlStyles.Section($"src_{src.SOURCE_KEY}", srcTitle,
                    body.ToString(), collapsed: ctx.Sources.Count > 2));
            }

            return EtlStyles.Section("src", "Sources", inner.ToString(), count: ctx.Sources.Count);
        }

        // ── Source CONTEXT_PROPS config (all available properties) ──

        private static string BuildSourceContextConfig(DataSourceEntity src)
        {
            var props = src.IsContextResolved ? src.CONTEXT_PROPS : null;

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("SourceType",
                props?.SourceType.ToString(),
                props?.SourceType != SourceType.GoogleSheetTsv ? props?.SourceType.ToString() : null,
                "GoogleSheetTsv | LocalCsv | RestApi | LocalSqlite"));

            body.Append(ConfigRow("SyncFreq",
                props?.SyncFreq.ToString(),
                props?.SyncFreq != SyncFrequency.Manual ? props?.SyncFreq.ToString() : null,
                "Manual | Hourly | Daily | Weekly | Monthly"));

            body.Append(ConfigRow("SkipRows",
                props != null && props.SkipRows > 0 ? props.SkipRows.ToString() : null,
                props != null && props.SkipRows > 0 ? props.SkipRows.ToString() : null,
                "Rows to skip at top of source file (default: 0)"));

            body.Append(ConfigRow("Encoding",
                props?.Encoding,
                props?.Encoding != "UTF-8" ? props?.Encoding : null,
                "UTF-8 | windows-1256 | ISO-8859-1"));

            body.Append(ConfigRow("Delimiter",
                props?.Delimiter,
                props?.Delimiter != "," ? props?.Delimiter : null,
                "Column separator for CSV: , | ; | \\t"));

            body.Append(ConfigRow("TimeoutSeconds",
                props != null && props.TimeoutSeconds != 30 ? props.TimeoutSeconds.ToString() : null,
                props != null && props.TimeoutSeconds != 30 ? $"{props.TimeoutSeconds}s" : null,
                "HTTP request timeout (default: 30)"));

            body.Append(ConfigRow("ActionUrl",
                props?.ActionUrl,
                props?.ActionUrl != null ? EtlStyles.Tr(props.ActionUrl, 40) : null,
                "Download URL for DownloadEngine (separate from sync URI)"));

            body.Append(EtlStyles.KvEnd());

            if (!string.IsNullOrEmpty(src.CONTEXT_PROPS_RAW))
                body.Append($"<div style='margin-top:4px;font-size:10px;color:#A0A0A0'>RAW: <span style='font-family:Consolas'>{EtlStyles.Esc(EtlStyles.Tr(src.CONTEXT_PROPS_RAW, 60))}</span></div>");

            return EtlStyles.Section($"src_ctx_{src.SOURCE_KEY}",
                "CONTEXT_PROPS " + EtlStyles.Badge("type", "Source Config"),
                body.ToString(), collapsed: true);
        }

        // ── Source RIBBON_CONFIG ──

        private static string BuildSourceRibbonConfig(DataSourceEntity src)
        {
            var rb = src.RIBBON_CONFIG;
            bool hasRaw = !string.IsNullOrEmpty(src.RIBBON_CONFIG_RAW);

            // Skip entirely if nothing configured
            if (rb == null && !hasRaw) return "";

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("Label", rb?.Label, rb?.Label,
                "Button label in source menu"));
            body.Append(ConfigRow("Group", rb?.Group, rb?.Group,
                "Menu group for categorization"));
            body.Append(ConfigRow("Order",
                rb != null && rb.Order > 0 ? rb.Order.ToString() : null,
                rb != null && rb.Order > 0 ? rb.Order.ToString() : null,
                "Sort order within group"));
            body.Append(ConfigRow("Icon", rb?.Icon, rb?.Icon,
                "Icon key from manifest"));
            body.Append(ConfigRow("ScreenTip", rb?.ScreenTip, rb?.ScreenTip,
                "Tooltip on hover"));
            body.Append(ConfigRow("SuperTip", rb?.SuperTip, rb?.SuperTip,
                "Extended tooltip text"));

            body.Append(EtlStyles.KvEnd());

            if (hasRaw)
                body.Append($"<div style='margin-top:4px;font-size:10px;color:#A0A0A0'>RAW: <span style='font-family:Consolas'>{EtlStyles.Esc(EtlStyles.Tr(src.RIBBON_CONFIG_RAW, 60))}</span></div>");

            return EtlStyles.Section($"src_rb_{src.SOURCE_KEY}",
                "RIBBON_CONFIG " + EtlStyles.Badge("type", "Menu Display"),
                body.ToString(), collapsed: true);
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

            var content = new StringBuilder();

            // ── Main Table (clean — no flags) ──
            var headers = new[] { "#", "Column", "Type", "Header", "Tier" };
            var rows = new List<string[]>();

            foreach (var col in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
            {
                rows.Add(new[]
                {
                    col.ORDINAL_POS.ToString(),
                    $"<strong>{EtlStyles.Esc(col.ATTRIBUTE_KEY)}</strong>",
                    EtlStyles.Badge("type", col.DATA_TYPE.ToString()),
                    EtlStyles.Esc(col.DISPLAY_HEADER ?? "--"),
                    EtlStyles.TierBadge(col.LICENSE_TIER.ToString())
                });
            }

            content.Append(EtlStyles.DataTable(headers, rows));

            // ── Per-Column Detail (collapsible for each column) ──
            foreach (var col in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
            {
                var colBody = new StringBuilder();

                // Flags section
                colBody.Append(BuildColumnFlags(col));

                // UX_CONFIG section
                colBody.Append(BuildColumnUx(col));

                // LOGIC_CONFIG section
                colBody.Append(BuildColumnLogic(col));

                // Only show section if there's something interesting
                string colTitle = $"#{col.ORDINAL_POS} {EtlStyles.Esc(col.ATTRIBUTE_KEY)} " +
                                  EtlStyles.Badge("type", col.DATA_TYPE.ToString());

                // Add ALL active flag badges to title
                if (col.IS_PK) colTitle += " " + EtlStyles.Badge("pk", "PK");
                if (col.IS_MANDATORY) colTitle += " " + EtlStyles.Badge("req", "REQ");
                if (col.SEMANTIC_ROLE != SemanticRole.NONE)
                    colTitle += " " + EtlStyles.Badge("engine", col.SEMANTIC_ROLE.ToString());
                if (!col.IS_VISIBLE) colTitle += " " + EtlStyles.Badge("hidden", "HIDE");
                if (col.IS_VIRTUAL) colTitle += " " + EtlStyles.Badge("virtual", "VIRT");
                if (col.IS_DERIVED) colTitle += " " + EtlStyles.Badge("derived", "DERIV");


                content.Append(EtlStyles.Section($"col_{col.ATTRIBUTE_KEY}", colTitle,
                    colBody.ToString(), collapsed: true));
            }

            // ── Warnings ──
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
            content.Append(warnings);

            return EtlStyles.Section("sch", "Schema", content.ToString(), count: ctx.Columns.Count);
        }

        // ── Column Flags ──

        private static string BuildColumnFlags(SchemaRuleEntity col)
        {
            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("IS_PK",
                col.IS_PK ? "true" : null,
                col.IS_PK ? "Yes" : null,
                "Primary key column for MergeUpsert"));

            body.Append(ConfigRow("IS_MANDATORY",
                col.IS_MANDATORY ? "true" : null,
                col.IS_MANDATORY ? "Yes" : null,
                "Required field — NULL values rejected"));

            body.Append(ConfigRow("IS_VISIBLE",
                col.IS_VISIBLE ? null : "false",  // only highlight when hidden
                col.IS_VISIBLE ? null : "Hidden",
                col.IS_VISIBLE ? "Column shown in Excel export" : "Column hidden from Excel export"));

            body.Append(ConfigRow("IS_VIRTUAL",
                col.IS_VIRTUAL ? "true" : null,
                col.IS_VIRTUAL ? "Yes" : null,
                "Not stored in SQLite — computed at export time"));

            body.Append(ConfigRow("IS_DERIVED",
                col.IS_DERIVED ? "true" : null,
                col.IS_DERIVED ? "Yes" : null,
                "Value calculated from Formula in LOGIC_CONFIG"));

            body.Append(ConfigRow("SEMANTIC_ROLE",
                col.SEMANTIC_ROLE != SemanticRole.NONE ? col.SEMANTIC_ROLE.ToString() : null,
                col.SEMANTIC_ROLE != SemanticRole.NONE ? EtlStyles.Badge("engine", col.SEMANTIC_ROLE.ToString()) : null,
                "NONE | PRICE | QTY | CONV_FACTOR | CONV_SOURCE | CONV_TARGET"));

            body.Append(EtlStyles.KvEnd());

            return EtlStyles.Section($"flags_{col.ATTRIBUTE_KEY}",
                "Flags", body.ToString(), collapsed: true);
        }

        // ── Column UX_CONFIG ──

        private static string BuildColumnUx(SchemaRuleEntity col)
        {
            var ux = col.IsUxResolved ? col.UX_CONFIG : null;

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("Width",
                ux?.Width.HasValue == true ? ux.Width.ToString() : null,
                ux?.Width.HasValue == true ? $"{ux.Width}px" : null,
                "Column width in Excel (pixels)"));

            body.Append(ConfigRow("Format",
                ux?.Format,
                ux?.Format,
                "Number/date format (e.g. #,##0.00 or dd/MM/yyyy)"));

            body.Append(ConfigRow("Align",
                ux?.Align,
                ux?.Align,
                "Cell alignment: Left | Center | Right"));

            body.Append(ConfigRow("WrapText",
                ux?.WrapText.HasValue == true ? ux.WrapText.ToString() : null,
                ux?.WrapText.HasValue == true ? ux.WrapText.ToString() : null,
                "Wrap long text in cell"));

            body.Append(ConfigRow("AutoFit",
                ux?.AutoFit.HasValue == true ? ux.AutoFit.ToString() : null,
                ux?.AutoFit.HasValue == true ? ux.AutoFit.ToString() : null,
                "Auto-fit this column's width to content (overrides Width)"));

            body.Append(ConfigRow("HeaderColor",
                ux?.HeaderColor,
                ux?.HeaderColor != null ? $"{EtlStyles.Swatch(ux.HeaderColor)} {ux.HeaderColor}" : null,
                "Header cell background color (hex)"));


            body.Append(EtlStyles.KvEnd());

            if (!string.IsNullOrEmpty(col.UX_CONFIG_RAW))
                body.Append($"<div style='margin-top:4px;font-size:10px;color:#A0A0A0'>RAW: <span style='font-family:Consolas'>{EtlStyles.Esc(EtlStyles.Tr(col.UX_CONFIG_RAW, 60))}</span></div>");

            return EtlStyles.Section($"col_ux_{col.ATTRIBUTE_KEY}",
                "UX_CONFIG " + EtlStyles.Badge("type", "Display"),
                body.ToString(), collapsed: true);
        }

        // ── Column LOGIC_CONFIG ──

        private static string BuildColumnLogic(SchemaRuleEntity col)
        {
            var lg = col.IsLogicResolved ? col.LOGIC_CONFIG : null;

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("Min",
                lg?.Min.HasValue == true ? lg.Min.ToString() : null,
                lg?.Min.HasValue == true ? lg.Min.ToString() : null,
                "Minimum allowed value"));

            body.Append(ConfigRow("Max",
                lg?.Max.HasValue == true ? lg.Max.ToString() : null,
                lg?.Max.HasValue == true ? lg.Max.ToString() : null,
                "Maximum allowed value"));

            body.Append(ConfigRow("Formula",
                lg?.Formula,
                lg?.Formula != null ? $"<span style='font-family:Consolas;font-size:10px'>{EtlStyles.Esc(lg.Formula)}</span>" : null,
                "Calculation formula (e.g. [RATE]*[QUANTITY])"));

            body.Append(ConfigRow("LookupRef",
                lg?.LookupRef,
                lg?.LookupRef,
                "Foreign key reference to another entity"));

            body.Append(ConfigRow("DefaultVal",
                lg?.DefaultVal,
                lg?.DefaultVal,
                "Default value when source is NULL"));

            body.Append(ConfigRow("ListSource",
                lg?.ListSource,
                lg?.ListSource,
                "Dropdown source: Static | Distinct"));

            body.Append(ConfigRow("ListItems",
                lg?.ListItems,
                lg?.ListItems != null ? EtlStyles.Esc(EtlStyles.Tr(lg.ListItems, 40)) : null,
                "Comma-separated values for Static lists"));

            body.Append(ConfigRow("ListStrict",
                lg?.ListStrict.HasValue == true ? lg.ListStrict.ToString() : null,
                lg?.ListStrict.HasValue == true ? lg.ListStrict.ToString() : null,
                "Reject invalid values (true) or warn only (false)"));

            body.Append(EtlStyles.KvEnd());

            if (!string.IsNullOrEmpty(col.LOGIC_CONFIG_RAW))
                body.Append($"<div style='margin-top:4px;font-size:10px;color:#A0A0A0'>RAW: <span style='font-family:Consolas'>{EtlStyles.Esc(EtlStyles.Tr(col.LOGIC_CONFIG_RAW, 60))}</span></div>");

            return EtlStyles.Section($"col_lg_{col.ATTRIBUTE_KEY}",
                "LOGIC_CONFIG " + EtlStyles.Badge("type", "Validation"),
                body.ToString(), collapsed: true);
        }
        // ════════════════════════════════════════════════════════════
        // F. RESOLUTION MAP
        // ════════════════════════════════════════════════════════════

        private static string BuildResolutionMap(TableMetadataContext ctx)
        {
            if (!ctx.HasColumns) return "";

            // Collect mappings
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

            var content = new StringBuilder();

            // Progress bar
            content.Append(EtlStyles.ProgressWithLabel(mapped, total, "columns mapped"));
            content.Append("<div style='height:8px'></div>");

            // ── Summary Table (clean) ──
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
                    source = FormatMapSourceShort(map);
                    transform = !string.IsNullOrEmpty(map.TRANSFORM_CHAIN)
                        ? $"<span style='font-family:Consolas;font-size:10px'>{EtlStyles.Esc(map.TRANSFORM_CHAIN)}</span>"
                        : "--";
                }
                else
                {
                    resolution = col.IS_MANDATORY
                        ? EtlStyles.Badge("err", "UNMAPPED")
                        : EtlStyles.Badge("skip", "UNMAPPED");
                    source = col.IS_MANDATORY
                        ? "<span style='color:#D13438'>Mandatory</span>"
                        : "<span style='color:#A0A0A0'>NULL</span>";
                    transform = "--";
                }

                rows.Add(new[]
                {
                    idx.ToString(),
                    $"<strong>{EtlStyles.Esc(col.ATTRIBUTE_KEY)}</strong>",
                    resolution, source, transform
                });
            }

            // Orphans in table
            foreach (var key in orphans)
            {
                idx++;
                rows.Add(new[]
                {
                    "--",
                    $"<strong style='color:#D13438'>{EtlStyles.Esc(key)}</strong>",
                    EtlStyles.Badge("warn", "ORPHAN"),
                    "<span style='color:#A0A0A0'>Not in Schema</span>",
                    "--"
                });
            }

            content.Append(EtlStyles.DataTable(headers, rows));

            // ── Per-Column Detail (collapsible) ──
            foreach (var col in ctx.PersistedColumns.OrderBy(c => c.ORDINAL_POS))
            {
                mapByTarget.TryGetValue(col.ATTRIBUTE_KEY, out DataMapEntity map);
                if (map == null) continue; // only show detail for mapped columns

                var colBody = new StringBuilder();

                // Mapping detail
                colBody.Append(BuildMappingDetail(map));

                // Process Config
                colBody.Append(BuildMappingProcessConfig(map));

                string badge = EtlStyles.Badge("ok", "MAPPED");
                string title = $"{EtlStyles.Esc(col.ATTRIBUTE_KEY)} {badge}";

                content.Append(EtlStyles.Section($"map_{col.ATTRIBUTE_KEY}", title,
                    colBody.ToString(), collapsed: true));
            }

            // Orphan details
            foreach (var key in orphans)
            {
                mapByTarget.TryGetValue(key, out DataMapEntity map);
                if (map == null) continue;

                var orphanBody = new StringBuilder();
                orphanBody.Append(BuildMappingDetail(map));

                string title = $"{EtlStyles.Esc(key)} {EtlStyles.Badge("warn", "ORPHAN")}";
                content.Append(EtlStyles.Section($"map_{key}", title,
                    orphanBody.ToString(), collapsed: true));
            }

            return EtlStyles.Section("res", "Column Resolution Map", content.ToString(), count: mapped);
        }

        // ── Mapping Detail (per column) ──

        private static string BuildMappingDetail(DataMapEntity map)
        {
            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(KvGroupHeader("Mapping"));

            body.Append(EtlStyles.Kv("Profile", EtlStyles.Esc(map.PROFILE_KEY)));
            body.Append(EtlStyles.Kv("Target", EtlStyles.Esc(map.TARGET_ATTRIBUTE_KEY)));

            body.Append(EtlStyles.Kv("Source Type",
                EtlStyles.Badge("type", map.SOURCE_TYPE.ToString())));

            body.Append(EtlStyles.Kv("Match Mode",
                map.SOURCE_TYPE == MapSourceType.Header
                    ? EtlStyles.Badge("info", map.MATCH_MODE.ToString())
                    : "<span style='color:#A0A0A0'>N/A (not Header type)</span>",
                map.SOURCE_TYPE != MapSourceType.Header ? "muted" : ""));

            body.Append(EtlStyles.Kv("Expression",
                $"<span style='font-family:Consolas;font-size:11px'>{EtlStyles.Esc(map.SOURCE_EXPRESSION ?? "--")}</span>"));

            body.Append(KvGroupHeader("Transform"));

            if (!string.IsNullOrEmpty(map.TRANSFORM_CHAIN))
            {
                body.Append(EtlStyles.Kv("Chain",
                    $"<span style='font-family:Consolas;font-size:11px;color:#0078D4'>{EtlStyles.Esc(map.TRANSFORM_CHAIN)}</span>"));

                // Show each step
                var steps = map.TRANSFORM_CHAIN.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < steps.Length; i++)
                {
                    body.Append(EtlStyles.Kv($"  Step {i + 1}",
                        EtlStyles.Badge("type", steps[i].Trim())));
                }
            }
            else
            {
                body.Append(EtlStyles.Kv("Chain", "None (raw value passed through)", "muted"));
            }

            body.Append(EtlStyles.KvEnd());
            return body.ToString();
        }

        // ── Mapping PROCESS_CONFIG ──

        private static string BuildMappingProcessConfig(DataMapEntity map)
        {
            var cfg = map.IsProcessResolved ? map.PROCESS_CONFIG : null;

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            body.Append(ConfigRow("NullStrategy",
                cfg?.NullStrategy,
                cfg?.NullStrategy != "Skip" ? cfg?.NullStrategy : null,
                "Skip | UseDefault | Fail (default: Skip)"));

            body.Append(ConfigRow("DefaultValue",
                cfg?.DefaultValue,
                cfg?.DefaultValue,
                "Value used when NullStrategy = UseDefault"));

            body.Append(ConfigRow("ErrorStrategy",
                cfg?.ErrorStrategy,
                cfg?.ErrorStrategy != "Skip" ? cfg?.ErrorStrategy : null,
                "Skip | UseDefault | Fail (default: Skip)"));

            body.Append(ConfigRow("AutoTrim",
                cfg != null && !cfg.AutoTrim ? "false" : null,
                cfg != null && !cfg.AutoTrim ? "Disabled" : null,
                "Trim whitespace before transform (default: true)"));

            body.Append(ConfigRow("RowFilter",
                cfg?.RowFilter,
                cfg?.RowFilter != null
                    ? $"<span style='font-family:Consolas;font-size:10px'>{EtlStyles.Esc(cfg.RowFilter)}</span>"
                    : null,
                "EQ:val | NEQ:val | GT:n | NOT_EMPTY | CONTAINS:text"));

            body.Append(EtlStyles.KvEnd());

            if (!string.IsNullOrEmpty(map.PROCESS_CONFIG_RAW))
                body.Append($"<div style='margin-top:4px;font-size:10px;color:#A0A0A0'>RAW: <span style='font-family:Consolas'>{EtlStyles.Esc(EtlStyles.Tr(map.PROCESS_CONFIG_RAW, 60))}</span></div>");

            return EtlStyles.Section($"map_cfg_{map.TARGET_ATTRIBUTE_KEY}",
                "PROCESS_CONFIG " + EtlStyles.Badge("type", "Null & Error Handling"),
                body.ToString(), collapsed: true);
        }
        // ════════════════════════════════════════════════════════════
        // G. EXPORT VIEWS
        // ════════════════════════════════════════════════════════════

        private static string BuildExportViews(TableMetadataContext ctx)
        {
            if (!ctx.HasExportViews) return "";

            var headers = new[] { "View Key", "Label", "Columns", "Filter", "Header", "Footer", "Active" };
            var rows = new List<string[]>();

            foreach (var v in ctx.ExportViews.OrderBy(x => x.SORT_ORDER))
            {
                string cols = v.ShowAllColumns ? "All" : $"{v.ColumnList?.Count ?? 0} cols";

                string filter = v.HasFilter
                    ? $"<span style='font-family:Consolas;font-size:10px'>{EtlStyles.Esc(EtlStyles.Tr(v.WHERE_FILTER, 30))}</span>"
                    : "—";

                // Per-view header/footer overrides (from the VIEW_CONFIG bag): lit style swatch + text.
                var vc = v.VIEW_CONFIG;
                string header = vc.HasHeader
                    ? EtlStyles.Swatch(StyleColor(vc.HeaderStyle)) + " " + EtlStyles.Esc(EtlStyles.Tr(vc.HeaderText, 24))
                    : "—";

                string footer = vc.HasFooter
                    ? EtlStyles.Swatch(StyleColor(vc.FooterStyle)) + " " + EtlStyles.Esc(EtlStyles.Tr(vc.FooterText, 24))
                    : "—";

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
                    cols, filter, header, footer, active
                });
            }

            return EtlStyles.Section("views", "Export Views",
                EtlStyles.DataTable(headers, rows),
                count: ctx.ExportViews.Count, collapsed: true);
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static string BuildQuickBar(TableMetadataContext ctx, LocalDbManager db)
        {
            var parts = new List<string>();

            // Display name
            parts.Add(EtlStyles.Esc(ctx.DisplayName ?? ctx.EntityKey));

            // Type
            if (ctx.Definition?.ENTITY_TYPE != null)
                parts.Add(EtlStyles.Badge("type", ctx.Definition.ENTITY_TYPE.ToString()));

            // Strategy
            parts.Add(EtlStyles.Badge(
                ctx.Definition?.STORAGE_STRATEGY.ToString() == "ReplaceAll" ? "warn" : "skip",
                ctx.Definition?.STORAGE_STRATEGY.ToString() ?? "?"));

            // License
            parts.Add(EtlStyles.TierBadge(ctx.Definition?.LICENSE_TIER.ToString() ?? "Free"));

            // Columns + Sources count
            int cols = ctx.HasColumns ? ctx.Columns.Count : 0;
            int srcs = ctx.Sources?.Count ?? 0;
            parts.Add($"{cols} cols");
            parts.Add($"{srcs} src");

            // Last sync
            if (db != null)
            {
                try
                {
                    var states = db.GetEntitySyncStates(ctx.EntityKey);
                    if (states != null)
                    {
                        var withDates = states
                            .Where(s => s.SourceKey != "*" && s.SyncedAt.HasValue)
                            .ToList();

                        if (withDates.Count > 0)
                        {
                            var last = withDates.Max(s => s.SyncedAt.Value);
                            var elapsed = DateTime.UtcNow - last;

                            string syncText;
                            if (elapsed.TotalMinutes < 5) syncText = "Just now";
                            else if (elapsed.TotalHours < 1) syncText = $"{(int)elapsed.TotalMinutes}m ago";
                            else if (elapsed.TotalHours < 24) syncText = $"{(int)elapsed.TotalHours}h ago";
                            else syncText = last.ToLocalTime().ToString("dd MMM");

                            int totalRows = withDates.Sum(s => s.RowCount);
                            parts.Add($"{EtlStyles.FormatNum(totalRows)} rows");
                            parts.Add(syncText);
                        }
                        else
                        {
                            parts.Add("Never synced");
                        }
                    }
                }
                catch { /* intentional: best-effort header summary; skip on malformed state */ }
            }

            return $"<div style='font-size:11px;color:#707070;margin-bottom:12px;display:flex;flex-wrap:wrap;gap:6px;align-items:center'>" +
                   string.Join(" <span style='color:#D1D1D1'>|</span> ", parts) +
                   "</div>";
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
            catch { /* intentional: best-effort status aggregation; return partial info */ }

            return info;
        }

        private static string FormatMapSourceShort(DataMapEntity map)
        {
            switch (map.SOURCE_TYPE)
            {
                case MapSourceType.Header:
                    return $"\"{EtlStyles.Esc(EtlStyles.Tr(map.SOURCE_EXPRESSION, 25))}\"";
                case MapSourceType.Constant:
                    return $"=\"{EtlStyles.Esc(EtlStyles.Tr(map.SOURCE_EXPRESSION, 20))}\"";
                case MapSourceType.Context:
                    return $"ctx:{EtlStyles.Esc(map.SOURCE_EXPRESSION)}";
                case MapSourceType.Index:
                    return $"Index: [{EtlStyles.Esc(map.SOURCE_EXPRESSION)}]";
                default:
                    return EtlStyles.Esc(map.SOURCE_TYPE.ToString());
            }
        }

        private sealed class EntitySyncInfo
        {
            public string Status;
            public int Rows;
            public string LastSync;
            public bool HasWarnings;
            public bool HasErrors;
        }

        /// <summary>
        /// Renders a group header row inside a KV table.
        /// Used to visually separate groups of related properties.
        /// </summary>
        private static string KvGroupHeader(string title) =>
            $"<tr><td colspan='2' style='padding:8px 0 3px 0;font-weight:600;font-size:11px;color:#0078D4;border-bottom:1px solid #E5E5E5'>{EtlStyles.Esc(title)}</td></tr>";
    }
}