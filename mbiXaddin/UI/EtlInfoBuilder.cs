/* ========================================================================================================
 * FILE: EtlInfoBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Builds the full Info View HTML — the most detailed view in ETL Inspector.
 * Covers everything the old "Forensic Report" had, plus new features.
 *
 * SECTIONS:
 *   A. Entity Header + Context   — name, user tier, access decision, health
 *   B. Definition Card           — type, domain, strategy, license, PK, view mode
 *   C. Config Cards              — UX_CONFIG, SYS_CONFIG, RIBBON_CONFIG, EXPORT_CONFIG
 *   D. Sources List              — each source with full sync info
 *   E. Schema Table              — all 15+ column properties with badges
 *   F. Resolution Map            — Left Join: Schema × DataMap (MAPPED / UNMAPPED / ORPHAN)
 *   G. Export Views              — views, aliases, filters, linked entities
 *   H. Local DB Health           — table exists, row count, schema hash, version
 *
 * DESIGN:
 *   Fluent Design CSS from EtlStyles.cs
 *   Covers all content from the old Forensic Report + surpasses it
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Pipeline;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using SecurityContext = mbiXaddin.Core.Security.SecurityContext;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    /// <summary>
    /// Builds the full Info View HTML for a single entity.
    /// The most comprehensive view — shows every piece of metadata.
    /// </summary>
    public static class EtlInfoBuilder
    {
        // ════════════════════════════════════════════════════════════
        // SECTION 1: MAIN ENTRY POINT
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Builds the complete Info View HTML.
        /// </summary>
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
            var def = ctx.Definition;

            // ── A. Header + Context ──
            sb.Append(BuildHeader(ctx, db));

            // ── B. Definition ──
            sb.Append(EtlStyles.SectionTitle("📑", "Definition"));
            sb.Append(BuildDefinition(ctx));

            // ── C. Configuration ──
            sb.Append(EtlStyles.SectionTitle("⚙", "Configuration"));
            sb.Append(BuildConfig(ctx));

            // ── D. Sources ──
            sb.Append(EtlStyles.SectionTitle("☁", "Sources", ctx.Sources?.Count ?? 0));
            sb.Append(BuildSources(ctx, db));

            // ── E. Schema ──
            sb.Append(EtlStyles.SectionTitle("📋", "Schema", ctx.HasColumns ? ctx.Columns.Count : 0));
            sb.Append(BuildSchema(ctx));

            // ── F. Resolution Map ──
            sb.Append(EtlStyles.SectionTitle("🔗", "Column Resolution Map"));
            sb.Append(BuildResolutionMap(ctx));

            // ── G. Export Views ──
            if (ctx.HasExportViews)
            {
                sb.Append(EtlStyles.SectionTitle("📤", "Export Views", ctx.ExportViews.Count));
                sb.Append(BuildExportViews(ctx));
            }

            // ── H. Local DB Health ──
            sb.Append(EtlStyles.SectionTitle("💾", "Local Database Health"));
            sb.Append(BuildDbHealth(ctx, db));

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // A. HEADER + CONTEXT
        // ════════════════════════════════════════════════════════════

        private static string BuildHeader(TableMetadataContext ctx, LocalDbManager db)
        {
            var def = ctx.Definition;
            var sb = new StringBuilder();

            sb.Append($"<h1>📋 <span class='accent'>{EtlStyles.Esc(ctx.EntityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>{EtlStyles.Esc(ctx.DisplayName ?? ctx.EntityKey)}</div>");

            // Context card — user profile + access decision
            var contextBody = new StringBuilder();

            string userTier = SecurityContext.GetCurrentTier().ToString();
            string userRegion = SecurityContext.IsUserActive
                ? SecurityContext.GetCurrentRegion() : "GLOBAL";

            contextBody.Append(EtlStyles.Row("User Profile",
                $"Tier: {EtlStyles.Badge("info", userTier)} · Region: {EtlStyles.Badge("type", userRegion)}"));

            // Access decision
            string entityTier = def?.LICENSE_TIER.ToString() ?? "Free";
            bool canAccess = SecurityContext.CanOpenTable(def?.LICENSE_TIER ?? Core.Licensing.LicenseTier.Free, ctx.IsActive);
            string accessText = canAccess
                ? "✅ Full Access"
                : "🔒 Teaser Mode (User Tier < Entity Tier)";
            contextBody.Append(EtlStyles.Row("Access Decision", accessText,
                canAccess ? "success" : "warning"));

            // Overall health
            var syncInfo = GetEntitySyncInfo(ctx, db);
            string healthText;
            string healthCls;
            if (!ctx.IsActive) { healthText = "❌ INACTIVE"; healthCls = "error"; }
            else if (syncInfo.HasErrors) { healthText = "🔴 ERRORS DETECTED"; healthCls = "error"; }
            else if (syncInfo.HasWarnings) { healthText = "🟡 WARNINGS DETECTED"; healthCls = "warning"; }
            else if (syncInfo.Status == "SYNCED") { healthText = "✅ HEALTHY"; healthCls = "success"; }
            else if (syncInfo.Status == "TEASER") { healthText = "🔒 TEASER MODE"; healthCls = "muted"; }
            else { healthText = "⏳ PENDING SYNC"; healthCls = ""; }

            contextBody.Append(EtlStyles.Row("Overall Health", healthText, healthCls));

            // Sync status
            string syncStatusText = syncInfo.Status != null
                ? $"{EtlStyles.StatusBadge(syncInfo.Status)} · {EtlStyles.FormatNum(syncInfo.Rows)} rows"
                : "Never synced";
            contextBody.Append(EtlStyles.Row("Sync Status", syncStatusText));

            sb.Append(EtlStyles.Card("accent", contextBody.ToString()));
            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // B. DEFINITION
        // ════════════════════════════════════════════════════════════

        private static string BuildDefinition(TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            if (def == null) return EtlStyles.Alert("warning", "No Definition", "Entity has no definition.");

            var pk = ctx.PrimaryKeyColumn;

            var body = new StringBuilder();
            body.Append(EtlStyles.Row("Entity Key", EtlStyles.Esc(def.ENTITY_KEY)));
            body.Append(EtlStyles.Row("Display Name", EtlStyles.Esc(def.DISPLAY_NAME ?? "—")));
            body.Append(EtlStyles.Row("Entity Type",
                def.ENTITY_TYPE != null ? EtlStyles.Badge("type", def.ENTITY_TYPE.ToString()) : "—"));
            body.Append(EtlStyles.Row("Domain",
                def.BUSINESS_DOMAIN != null ? EtlStyles.Esc(def.BUSINESS_DOMAIN.ToString()) : "—"));
            body.Append(EtlStyles.Row("Strategy",
                EtlStyles.Esc(def.STORAGE_STRATEGY.ToString()),
                def.STORAGE_STRATEGY.ToString() == "ReplaceAll" ? "warning" : ""));

            if (def.STORAGE_STRATEGY.ToString() == "ReplaceAll")
                body.Append(EtlStyles.Hint("ReplaceAll deletes ALL rows before each sync."));

            body.Append(EtlStyles.Row("License Tier", FormatTier(def.LICENSE_TIER.ToString())));
            body.Append(EtlStyles.Row("Active",
                def.IS_ACTIVE ? "✅ Yes" : "❌ No", def.IS_ACTIVE ? "success" : "error"));
            body.Append(EtlStyles.Row("Visible",
                def.IS_VISIBLE ? "Yes" : "Hidden", def.IS_VISIBLE ? "" : "warning"));
            body.Append(EtlStyles.Row("Parent Key",
                !string.IsNullOrEmpty(def.PARENT_KEY) ? EtlStyles.Esc(def.PARENT_KEY) : "None (root)"));

            if (!string.IsNullOrEmpty(def.PARENT_KEY))
                body.Append(EtlStyles.Hint("Inherits settings from parent. Child values override."));

            body.Append(EtlStyles.Row("View Mode", def.VIEW_MODE?.ToString() ?? "Table"));

            body.Append(EtlStyles.Row("Primary Key",
                pk != null
                    ? $"{EtlStyles.Badge("pk", "PK")} {EtlStyles.Esc(pk.ATTRIBUTE_KEY)} ({pk.DATA_TYPE})"
                    : EtlStyles.Badge("err", "NONE")));

            if (pk == null)
                body.Append(EtlStyles.Hint("NO PK! MergeUpsert will create duplicates on every sync."));

            body.Append(EtlStyles.Row("Columns", (ctx.HasColumns ? ctx.Columns.Count : 0).ToString()));
            body.Append(EtlStyles.Row("Sources", (ctx.Sources?.Count ?? 0).ToString()));

            return EtlStyles.Card("accent", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // C. CONFIGURATION
        // ════════════════════════════════════════════════════════════

        private static string BuildConfig(TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            if (def == null) return "";

            var sb = new StringBuilder();

            // ── UX_CONFIG ──
            var uxBody = new StringBuilder();
            if (def.IsUxResolved)
            {
                var ux = def.UX_CONFIG;
                if (!string.IsNullOrEmpty(ux.TabColor))
                    uxBody.Append(EtlStyles.Row("TabColor", $"{EtlStyles.Swatch(ux.TabColor)} {EtlStyles.Esc(ux.TabColor)}"));
                if (!string.IsNullOrEmpty(ux.Direction))
                    uxBody.Append(EtlStyles.Row("Direction", EtlStyles.Esc(ux.Direction)));
                if (!string.IsNullOrEmpty(ux.FreezePanes))
                    uxBody.Append(EtlStyles.Row("FreezePanes", EtlStyles.Esc(ux.FreezePanes)));
                if (ux.ZoomLevel.HasValue)
                    uxBody.Append(EtlStyles.Row("ZoomLevel", $"{ux.ZoomLevel}%"));
                if (ux.ShowGridlines.HasValue)
                    uxBody.Append(EtlStyles.Row("ShowGridlines", ux.ShowGridlines.ToString()));

                if (uxBody.Length == 0)
                    uxBody.Append(EtlStyles.Hint("UX_CONFIG is set but all properties are default."));
            }
            else
            {
                uxBody.Append(EtlStyles.Hint("Not configured — Excel defaults will be used."));
            }

            if (!string.IsNullOrEmpty(def.UX_CONFIG_RAW))
                uxBody.Append(EtlStyles.Row("RAW JSON",
                    $"<span class='val code'>{EtlStyles.Esc(EtlStyles.Tr(def.UX_CONFIG_RAW, 80))}</span>"));

            sb.Append(EtlStyles.CardWithHeader("", "UX_CONFIG", EtlStyles.Badge("type", "Sheet Display"), uxBody.ToString()));

            // ── SYS_CONFIG ──
            var sysBody = new StringBuilder();
            if (def.IsSysResolved)
            {
                var sys = def.SYS_CONFIG;
                if (sys.AllowEdit.HasValue)
                    sysBody.Append(EtlStyles.Row("AllowEdit", sys.AllowEdit.ToString()));
                if (sys.ExportMode.HasValue)
                    sysBody.Append(EtlStyles.Row("ExportMode", sys.ExportMode.ToString()));

                if (sysBody.Length == 0)
                    sysBody.Append(EtlStyles.Hint("SYS_CONFIG is set but all properties are default."));
            }
            else
            {
                sysBody.Append(EtlStyles.Hint("Not configured — read-only, no export."));
            }

            if (!string.IsNullOrEmpty(def.SYS_CONFIG_RAW))
                sysBody.Append(EtlStyles.Row("RAW JSON",
                    $"<span class='val code'>{EtlStyles.Esc(EtlStyles.Tr(def.SYS_CONFIG_RAW, 80))}</span>"));

            sb.Append(EtlStyles.CardWithHeader("", "SYS_CONFIG", EtlStyles.Badge("type", "Behavior"), sysBody.ToString()));

            // ── RIBBON_CONFIG ──
            if (def.RIBBON_CONFIG != null || !string.IsNullOrEmpty(def.RIBBON_CONFIG_RAW))
            {
                var rbBody = new StringBuilder();
                var rb = def.RIBBON_CONFIG;
                if (rb != null)
                {
                    if (!string.IsNullOrEmpty(rb.Label)) rbBody.Append(EtlStyles.Row("Label", EtlStyles.Esc(rb.Label)));
                    if (!string.IsNullOrEmpty(rb.Group)) rbBody.Append(EtlStyles.Row("Group", EtlStyles.Esc(rb.Group)));
                    if (rb.Order > 0) rbBody.Append(EtlStyles.Row("Order", rb.Order.ToString()));
                    if (!string.IsNullOrEmpty(rb.Icon)) rbBody.Append(EtlStyles.Row("Icon", EtlStyles.Esc(rb.Icon)));
                    if (!string.IsNullOrEmpty(rb.ScreenTip)) rbBody.Append(EtlStyles.Row("ScreenTip", EtlStyles.Esc(rb.ScreenTip)));
                }

                if (!string.IsNullOrEmpty(def.RIBBON_CONFIG_RAW))
                    rbBody.Append(EtlStyles.Row("RAW JSON",
                        $"<span class='val code'>{EtlStyles.Esc(EtlStyles.Tr(def.RIBBON_CONFIG_RAW, 80))}</span>"));

                sb.Append(EtlStyles.CardWithHeader("", "RIBBON_CONFIG", EtlStyles.Badge("type", "Menu Display"), rbBody.ToString()));
            }

            // ── EXPORT_CONFIG ──
            if (def.EXPORT_CONFIG != null || !string.IsNullOrEmpty(def.EXPORT_CONFIG_RAW))
            {
                var exBody = new StringBuilder();
                var ex = def.EXPORT_CONFIG;
                if (ex != null)
                {
                    if (!string.IsNullOrEmpty(ex.FooterText))
                        exBody.Append(EtlStyles.Row("FooterText", EtlStyles.Esc(EtlStyles.Tr(ex.FooterText, 60))));
                    if (!string.IsNullOrEmpty(ex.FooterStyle))
                        exBody.Append(EtlStyles.Row("FooterStyle", EtlStyles.Badge("type", ex.FooterStyle)));
                    if (ex.LinkedEntities != null && ex.LinkedEntities.Count > 0)
                    {
                        exBody.Append(EtlStyles.Row("Linked Entities",
                            string.Join(", ", ex.LinkedEntities.Select(l =>
                                $"{EtlStyles.Badge("info", l.EntityKey)}" +
                                (l.HasView ? $" → {EtlStyles.Badge("type", l.ViewKey)}" : "")))));
                    }
                }

                if (!string.IsNullOrEmpty(def.EXPORT_CONFIG_RAW))
                    exBody.Append(EtlStyles.Row("RAW JSON",
                        $"<span class='val code'>{EtlStyles.Esc(EtlStyles.Tr(def.EXPORT_CONFIG_RAW, 80))}</span>"));

                sb.Append(EtlStyles.CardWithHeader("", "EXPORT_CONFIG", EtlStyles.Badge("type", "Export Settings"), exBody.ToString()));
            }

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // D. SOURCES
        // ════════════════════════════════════════════════════════════

        private static string BuildSources(TableMetadataContext ctx, LocalDbManager db)
        {
            if (ctx.Sources == null || ctx.Sources.Count == 0)
                return EtlStyles.Alert("warning", "No Sources",
                    "This entity has no active sources. It will appear empty after sync. " +
                    "Add a row to SYS_DATA_SOURCES.");

            var sb = new StringBuilder();

            foreach (var src in ctx.Sources)
            {
                var body = new StringBuilder();

                // Profile resolution display
                string profLabel = ResolveProfileLabel(src, ctx.EntityKey);

                // Sync state from DB
                string statusBadge = EtlStyles.Badge("skip", "UNKNOWN");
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
                        else
                        {
                            statusBadge = EtlStyles.Badge("skip", "NEVER");
                        }
                    }
                    catch { }
                }

                body.Append($"<div class='card-header'><span class='card-title'>" +
                    $"{(src.IS_ACTIVE ? "●" : "○")} {EtlStyles.Esc(src.DISPLAY_LABEL ?? src.SOURCE_KEY)}</span>" +
                    $"{statusBadge}</div>");

                body.Append(EtlStyles.Row("Source Key", EtlStyles.Esc(src.SOURCE_KEY)));
                body.Append(EtlStyles.Row("Profile", EtlStyles.Esc(profLabel)));
                body.Append(EtlStyles.Row("Region",
                    string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : EtlStyles.Esc(src.SOURCE_REGION)));
                body.Append(EtlStyles.Row("Version", EtlStyles.Esc(src.VERSION_TAG ?? "—")));
                body.Append(EtlStyles.Row("License", FormatTier(src.MIN_LICENSE_REQ.ToString())));

                // Context props
                var props = src.CONTEXT_PROPS;
                if (props != null)
                {
                    body.Append(EtlStyles.Row("Source Type", EtlStyles.Esc(props.SourceType.ToString())));
                    body.Append(EtlStyles.Row("Sync Freq", EtlStyles.Esc(props.SyncFreq.ToString())));

                    if (props.SyncFreq.ToString() != "Manual")
                        body.Append(EtlStyles.Hint("SyncFreq is defined but only enforced on manual user clicks."));
                }

                body.Append(EtlStyles.Divider());
                body.Append(EtlStyles.Row("Last Sync", lastSync, lastSync == "Never" ? "muted" : ""));
                body.Append(EtlStyles.Row("Rows", EtlStyles.FormatNum(rows)));
                body.Append(EtlStyles.Row("Schema Hash", $"<span class='val code'>{EtlStyles.Esc(hash)}</span>"));

                if (!src.IS_ACTIVE)
                    body.Append(EtlStyles.Hint("Source is INACTIVE. SyncManager will skip it."));

                string cls = src.IS_ACTIVE ? "success" : "muted";
                sb.Append(EtlStyles.Card(cls, body.ToString()));
            }

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // E. SCHEMA
        // ════════════════════════════════════════════════════════════

        private static string BuildSchema(TableMetadataContext ctx)
        {
            if (!ctx.HasColumns)
                return EtlStyles.Alert("warning", "No Schema", "No columns defined in SYS_SCHEMA_RULES.");

            var sb = new StringBuilder();

            foreach (var col in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
            {
                var body = new StringBuilder();

                // Badges line
                var badges = new StringBuilder();
                if (col.IS_PK) badges.Append(EtlStyles.Badge("pk", "PK"));
                if (col.IS_MANDATORY) badges.Append(EtlStyles.Badge("req", "REQ"));
                if (col.SEMANTIC_ROLE != SemanticRole.NONE)
                    badges.Append(EtlStyles.Badge("engine", col.SEMANTIC_ROLE.ToString()));
                if (col.IS_VIRTUAL) badges.Append(EtlStyles.Badge("virtual", "VIRTUAL"));
                if (col.IS_DERIVED) badges.Append(EtlStyles.Badge("derived", "DERIVED"));
                if (!col.IS_VISIBLE) badges.Append(EtlStyles.Badge("hidden", "HIDDEN"));
                badges.Append(EtlStyles.Badge("type", col.DATA_TYPE.ToString()));

                body.Append($"<div class='card-header'><span class='card-title'>#{col.ORDINAL_POS} {EtlStyles.Esc(col.ATTRIBUTE_KEY)}</span>{badges}</div>");

                body.Append(EtlStyles.Row("Header", $"\"{EtlStyles.Esc(col.DISPLAY_HEADER ?? "—")}\""));
                body.Append(EtlStyles.Row("Tier", FormatTier(col.LICENSE_TIER.ToString())));

                // UX_CONFIG
                if (col.IsUxResolved)
                {
                    var ux = col.UX_CONFIG;
                    var uxParts = new List<string>();
                    if (ux.Width.HasValue) uxParts.Add($"W={ux.Width}");
                    if (!string.IsNullOrEmpty(ux.Format)) uxParts.Add($"Fmt={ux.Format}");
                    if (!string.IsNullOrEmpty(ux.Align)) uxParts.Add($"Align={ux.Align}");
                    if (ux.WrapText == true) uxParts.Add("Wrap");
                    if (!string.IsNullOrEmpty(ux.HeaderColor))
                        uxParts.Add($"{EtlStyles.Swatch(ux.HeaderColor)}Hdr={ux.HeaderColor}");

                    if (uxParts.Count > 0)
                        body.Append(EtlStyles.Row("UX", $"<span class='val accent'>{string.Join(" · ", uxParts)}</span>"));
                }

                // LOGIC_CONFIG
                if (col.IsLogicResolved)
                {
                    var lg = col.LOGIC_CONFIG;
                    var lgParts = new List<string>();
                    if (lg.Min.HasValue) lgParts.Add($"Min={lg.Min}");
                    if (lg.Max.HasValue) lgParts.Add($"Max={lg.Max}");
                    if (!string.IsNullOrEmpty(lg.Formula)) lgParts.Add($"Formula={EtlStyles.Tr(lg.Formula, 30)}");
                    if (!string.IsNullOrEmpty(lg.LookupRef)) lgParts.Add($"FK={lg.LookupRef}");
                    if (!string.IsNullOrEmpty(lg.DefaultVal)) lgParts.Add($"Default={lg.DefaultVal}");

                    if (lgParts.Count > 0)
                        body.Append(EtlStyles.Row("Logic", $"<span class='val accent'>{string.Join(" · ", lgParts)}</span>"));
                }

                // Warnings
                if (col.IS_PK && !col.IS_MANDATORY)
                    body.Append(EtlStyles.Hint("PK without IS_MANDATORY. Null PKs break MergeUpsert."));
                if (col.IS_DERIVED && !col.IsLogicResolved)
                    body.Append(EtlStyles.Hint("IS_DERIVED but no Formula. Column stays empty."));
                if (col.SEMANTIC_ROLE == SemanticRole.PRICE && col.DATA_TYPE != ColumnDataType.DECIMAL)
                    body.Append(EtlStyles.Hint("PRICE column should be DECIMAL, not " + col.DATA_TYPE + "."));

                string cardCls = col.IS_PK ? "accent" : "";
                sb.Append(EtlStyles.Card(cardCls, body.ToString()));
            }

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // F. RESOLUTION MAP (Left Join: Schema × DataMap)
        // ════════════════════════════════════════════════════════════

        private static string BuildResolutionMap(TableMetadataContext ctx)
        {
            if (!ctx.HasColumns) return "";

            // Collect all mappings across all profiles
            var mappingsByTarget = new Dictionary<string, DataMapEntity>(StringComparer.OrdinalIgnoreCase);
            if (ctx.Maps != null)
                foreach (var kv in ctx.Maps)
                    if (kv.Value != null)
                        foreach (var map in kv.Value)
                            if (!mappingsByTarget.ContainsKey(map.TARGET_ATTRIBUTE_KEY))
                                mappingsByTarget[map.TARGET_ATTRIBUTE_KEY] = map;

            // Also track orphan mappings (in DataMap but not in Schema)
            var schemaKeys = new HashSet<string>(
                ctx.Columns.Select(c => c.ATTRIBUTE_KEY), StringComparer.OrdinalIgnoreCase);

            var orphanMappings = mappingsByTarget.Keys
                .Where(k => !schemaKeys.Contains(k))
                .ToList();

            var sb = new StringBuilder();

            // Stats
            int mapped = ctx.PersistedColumns.Count(c => mappingsByTarget.ContainsKey(c.ATTRIBUTE_KEY));
            int total = ctx.PersistedColumns.Count();
            sb.Append(EtlStyles.ProgressWithLabel(mapped, total, "columns mapped"));
            sb.Append("<div style='height:8px'></div>");

            // Resolution table
            var headers = new[] { "#", "Column", "Resolution", "Source", "Transform" };
            var rows = new List<string[]>();

            int idx = 0;
            foreach (var col in ctx.PersistedColumns.OrderBy(c => c.ORDINAL_POS))
            {
                idx++;
                DataMapEntity map;
                mappingsByTarget.TryGetValue(col.ATTRIBUTE_KEY, out map);

                string resolution, source, transform;

                if (map != null)
                {
                    resolution = EtlStyles.Badge("ok", "MAPPED");

                    switch (map.SOURCE_TYPE)
                    {
                        case MapSourceType.Header:
                            source = $"Header: \"{EtlStyles.Esc(map.SOURCE_EXPRESSION)}\" ({map.MATCH_MODE})";
                            break;
                        case MapSourceType.Constant:
                            source = $"Static: \"{EtlStyles.Esc(map.SOURCE_EXPRESSION)}\"";
                            break;
                        case MapSourceType.Context:
                            source = $"Context: {EtlStyles.Esc(map.SOURCE_EXPRESSION)}";
                            break;
                        case MapSourceType.Index:
                            source = $"Index: [{EtlStyles.Esc(map.SOURCE_EXPRESSION)}]";
                            break;
                        default:
                            source = EtlStyles.Esc(map.SOURCE_TYPE.ToString());
                            break;
                    }

                    transform = !string.IsNullOrEmpty(map.TRANSFORM_CHAIN)
                        ? $"<span class='val code'>{EtlStyles.Esc(map.TRANSFORM_CHAIN)}</span>"
                        : "—";
                }
                else
                {
                    resolution = col.IS_MANDATORY
                        ? EtlStyles.Badge("err", "UNMAPPED")
                        : EtlStyles.Badge("skip", "UNMAPPED");
                    source = "—";
                    transform = "—";

                    if (col.IS_MANDATORY)
                        source = $"<span style='color:#D13438'>⚠ Mandatory — all rows will be rejected</span>";
                    else
                        source = "<span style='color:#A0A0A0'>Will be NULL</span>";
                }

                // Column name with badges
                var colBadges = new StringBuilder();
                if (col.IS_PK) colBadges.Append(EtlStyles.Badge("pk", "PK"));
                if (col.IS_MANDATORY) colBadges.Append(EtlStyles.Badge("req", "REQ"));
                string colDisplay = $"<strong>{EtlStyles.Esc(col.ATTRIBUTE_KEY)}</strong> {colBadges}";

                rows.Add(new[] { idx.ToString(), colDisplay, resolution, source, transform });
            }

            // Orphan mappings (in DataMap but not in Schema)
            foreach (var orphanKey in orphanMappings)
            {
                idx++;
                var map = mappingsByTarget[orphanKey];
                rows.Add(new[]
                {
                    "—",
                    $"<strong style='color:#D13438'>{EtlStyles.Esc(orphanKey)}</strong> {EtlStyles.Badge("err", "ORPHAN")}",
                    EtlStyles.Badge("warn", "IGNORED"),
                    $"<span style='color:#A0A0A0'>Not in SYS_SCHEMA_RULES — mapping skipped</span>",
                    "—"
                });
            }

            sb.Append(EtlStyles.DataTable(headers, rows));
            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // G. EXPORT VIEWS
        // ════════════════════════════════════════════════════════════

        private static string BuildExportViews(TableMetadataContext ctx)
        {
            if (!ctx.HasExportViews) return "";

            var sb = new StringBuilder();

            foreach (var view in ctx.ExportViews.OrderBy(v => v.SORT_ORDER))
            {
                var body = new StringBuilder();

                body.Append(EtlStyles.Row("View Key", EtlStyles.Esc(view.VIEW_KEY)));
                body.Append(EtlStyles.Row("Label", EtlStyles.Esc(view.EffectiveLabel)));

                if (!string.IsNullOrEmpty(view.GROUP_NAME))
                    body.Append(EtlStyles.Row("Group", EtlStyles.Esc(view.GROUP_NAME)));

                body.Append(EtlStyles.Row("Columns",
                    view.ShowAllColumns
                        ? "All columns"
                        : $"{view.ColumnList?.Count ?? 0} columns: {EtlStyles.Esc(EtlStyles.Tr(view.COLUMNS, 60))}"));

                if (view.HasAliases)
                    body.Append(EtlStyles.Row("Aliases",
                        $"<span class='val code'>{EtlStyles.Esc(EtlStyles.Tr(view.ALIASES_RAW, 60))}</span>"));

                if (view.HasFilter)
                    body.Append(EtlStyles.Row("Filter",
                        $"<span class='val code'>{EtlStyles.Esc(view.WHERE_FILTER)}</span>"));

                if (view.HasSortBy)
                    body.Append(EtlStyles.Row("Sort By",
                        $"<span class='val code'>{EtlStyles.Esc(view.SORT_BY)}</span>"));

                if (view.HasFooter)
                    body.Append(EtlStyles.Row("Footer", EtlStyles.Esc(EtlStyles.Tr(view.FOOTER_TEXT, 50))));

                if (view.HasLinkedEntities)
                    body.Append(EtlStyles.Row("Linked",
                        string.Join(", ", view.LinkedViews.Select(l =>
                            $"{EtlStyles.Badge("info", l.EntityKey)}" +
                            (l.HasView ? $"→{EtlStyles.Badge("type", l.ViewKey)}" : "")))));

                body.Append(EtlStyles.Row("Active",
                    view.IS_ACTIVE ? "✅" : "❌", view.IS_ACTIVE ? "" : "error"));

                sb.Append(EtlStyles.Card(view.IS_ACTIVE ? "" : "muted", body.ToString()));
            }

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // H. LOCAL DB HEALTH
        // ════════════════════════════════════════════════════════════

        private static string BuildDbHealth(TableMetadataContext ctx, LocalDbManager db)
        {
            if (db == null)
                return EtlStyles.Alert("warning", "No Database", "LocalDbManager not available.");

            var body = new StringBuilder();

            bool exists = db.TableExists(ctx.EntityKey);
            body.Append(EtlStyles.Row("Physical Table",
                exists ? $"✅ {EtlStyles.Esc(ctx.EntityKey)}" : "❌ Does not exist",
                exists ? "success" : "error"));

            if (exists)
            {
                try
                {
                    var countObj = db.ExecuteScalar($"SELECT COUNT(*) FROM [{ctx.EntityKey}];");
                    long rowCount = countObj != null ? Convert.ToInt64(countObj) : 0;
                    body.Append(EtlStyles.Row("Row Count", EtlStyles.FormatNum(rowCount)));
                }
                catch (Exception ex)
                {
                    body.Append(EtlStyles.Row("Row Count", $"Error: {EtlStyles.Esc(ex.Message)}", "error"));
                }
            }

            // Schema hash comparison
            var entityState = db.GetSyncState(ctx.EntityKey, "*");
            string storedHash = entityState?.SchemaHash;
            string currentHash = SqlBuilderService.BuildSchemaHash(ctx);

            body.Append(EtlStyles.Row("Stored Hash",
                $"<span class='val code'>{EtlStyles.Esc(storedHash != null ? storedHash.Substring(0, Math.Min(8, storedHash.Length)) : "—")}</span>"));
            body.Append(EtlStyles.Row("Current Hash",
                $"<span class='val code'>{EtlStyles.Esc(currentHash.Substring(0, Math.Min(8, currentHash.Length)))}</span>"));

            bool hashMatch = string.Equals(storedHash, currentHash);
            body.Append(EtlStyles.Row("Schema Status",
                hashMatch ? "✅ OK — no drift" : "⚠ DRIFT DETECTED",
                hashMatch ? "success" : "warning"));

            if (!hashMatch)
                body.Append(EtlStyles.Hint("Schema has changed since last sync. Table will be rebuilt on next sync."));

            // Sync state status
            body.Append(EtlStyles.Row("Sync Status",
                entityState != null ? EtlStyles.StatusBadge(entityState.SyncStatus) : "Never synced"));

            if (entityState?.SyncedAt.HasValue == true)
                body.Append(EtlStyles.Row("Last Sync",
                    entityState.SyncedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")));

            string cls = exists && hashMatch ? "success" : exists ? "warning" : "error";
            return EtlStyles.Card(cls, body.ToString());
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
                if (synced.Count > 0)
                {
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