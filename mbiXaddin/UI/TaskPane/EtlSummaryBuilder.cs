/* ========================================================================================================
 * FILE: EtlSummaryBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Builds the Quick Summary HTML — shown when user clicks an entity in the Dashboard grid.
 * Provides a compact overview before diving into full Info/Flow/Log views.
 *
 * SECTIONS:
 *   1. Build()           — main entry point
 *   2. Definition        — entity type, strategy, PK, status
 *   3. Sync Status       — sources, rows, duration, last sync
 *   4. Coverage          — mapped vs unmapped columns with progress bar
 *   5. Alerts            — persistent alerts for this entity
 *   6. Config Preview    — UX/SYS/RIBBON/EXPORT config summary
 *   7. Navigation        — links to Info/Flow/Log views
 *
 * DATA SOURCES:
 *   TableMetadataContext  → definition, columns, sources, maps
 *   LocalDbManager        → sync states
 *   PipelineLogger        → alerts, last session summary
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

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    /// <summary>
    /// Builds the Quick Summary HTML for a single entity.
    /// Designed as a compact "at a glance" card before full detail views.
    /// </summary>
    public static class EtlSummaryBuilder
    {
        // ════════════════════════════════════════════════════════════
        // SECTION 1: MAIN ENTRY POINT
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Builds the Quick Summary HTML for the specified entity.
        /// </summary>
        public static string Build(
            TableMetadataContext ctx,
            LocalDbManager db,
            PipelineLogger pipeLog)
        {
            if (ctx == null)
                return EtlStyles.WrapPage(
                    EtlStyles.Alert("warning", "No Entity Selected",
                        "Select an entity from the Dashboard to see its summary."));

            var sb = new StringBuilder(2048);
            var def = ctx.Definition;

            // ── Header ──
            string statusIcon = GetOverallStatusIcon(ctx, db);
            sb.Append($"<h1>{statusIcon} <span class='accent'>{EtlStyles.Esc(ctx.DisplayName ?? ctx.EntityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>{EtlStyles.Esc(ctx.EntityKey)}</div>");

            // ── Quick Stats ──
            sb.Append(BuildQuickStats(ctx, db, pipeLog));

            // ── Definition ──
            sb.Append(BuildDefinition(ctx));

            // ── Sync Status ──
            sb.Append(BuildSyncStatus(ctx, db));

            // ── Coverage ──
            sb.Append(BuildCoverage(ctx));

            // ── Alerts ──
            sb.Append(BuildAlerts(ctx.EntityKey, pipeLog));

            // ── Config Preview ──
            sb.Append(BuildConfigPreview(ctx));

            // ── Navigation ──
            sb.Append(BuildNavigation());

            return EtlStyles.WrapPage(sb.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 2: QUICK STATS
        // ════════════════════════════════════════════════════════════

        private static string BuildQuickStats(TableMetadataContext ctx, LocalDbManager db, PipelineLogger pipeLog)
        {
            var syncInfo = GetSyncInfo(ctx, db);
            var summary = pipeLog?.GetLastSessionSummary(ctx.EntityKey)
                ?? new Dictionary<string, int>();

            int warns = 0, errors = 0;
            summary.TryGetValue(PipelineSeverity.Warn, out warns);
            summary.TryGetValue(PipelineSeverity.Error, out errors);

            return EtlStyles.StatsRow(
                EtlStyles.Stat(EtlStyles.FormatNum(syncInfo.TotalRows), "Rows", syncInfo.TotalRows > 0 ? "green" : ""),
                EtlStyles.Stat($"{syncInfo.SourcesSynced}/{ctx.Sources?.Count ?? 0}", "Sources",
                    syncInfo.SourcesSynced == (ctx.Sources?.Count ?? 0) ? "green" : "amber"),
                EtlStyles.Stat((ctx.HasColumns ? ctx.Columns.Count : 0).ToString(), "Columns", "blue"),
                EtlStyles.Stat(errors.ToString(), "Errors", errors > 0 ? "red" : ""),
                EtlStyles.Stat(warns.ToString(), "Warnings", warns > 0 ? "amber" : ""),
                EtlStyles.Stat(syncInfo.DurationText, "Duration", "")
            );
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: DEFINITION
        // ════════════════════════════════════════════════════════════

        private static string BuildDefinition(TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            var pk = ctx.PrimaryKeyColumn;

            var body = new StringBuilder();
            body.Append(EtlStyles.Row("Type",
                def?.ENTITY_TYPE != null
                    ? EtlStyles.Badge("type", def.ENTITY_TYPE.ToString())
                    : EtlStyles.Badge("skip", "Not set")));

            body.Append(EtlStyles.Row("Domain",
                def?.BUSINESS_DOMAIN?.ToString() ?? "Not set"));

            body.Append(EtlStyles.Row("Strategy",
                def?.STORAGE_STRATEGY.ToString() ?? "MergeUpsert",
                def?.STORAGE_STRATEGY.ToString() == "ReplaceAll" ? "warning" : ""));

            body.Append(EtlStyles.Row("License",
                FormatTier(def?.LICENSE_TIER.ToString())));

            body.Append(EtlStyles.Row("Primary Key",
                pk != null
                    ? $"{EtlStyles.Badge("pk", "PK")} {EtlStyles.Esc(pk.ATTRIBUTE_KEY)} ({pk.DATA_TYPE})"
                    : $"{EtlStyles.Badge("err", "NONE")} No PK defined", pk == null ? "error" : ""));

            body.Append(EtlStyles.Row("Active",
                ctx.IsActive ? "✅ Yes" : "❌ No", ctx.IsActive ? "success" : "error"));

            if (!string.IsNullOrEmpty(def?.PARENT_KEY))
                body.Append(EtlStyles.Row("Parent", EtlStyles.Esc(def.PARENT_KEY)));

            if (ctx.HasExportViews)
                body.Append(EtlStyles.Row("Export Views",
                    $"{ctx.ExportViews.Count} view(s)", "accent"));

            return EtlStyles.CardWithHeader("accent", "Definition", "", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 4: SYNC STATUS
        // ════════════════════════════════════════════════════════════

        private static string BuildSyncStatus(TableMetadataContext ctx, LocalDbManager db)
        {
            var info = GetSyncInfo(ctx, db);
            var body = new StringBuilder();

            // Overall status
            body.Append(EtlStyles.Row("Status", EtlStyles.StatusBadge(info.OverallStatus)));

            // Sources breakdown
            if (ctx.Sources != null && ctx.Sources.Count > 0)
            {
                var parts = new List<string>();
                if (info.SourcesSynced > 0)
                    parts.Add($"{info.SourcesSynced} synced");
                if (info.SourcesBlocked > 0)
                    parts.Add($"{info.SourcesBlocked} blocked");
                if (info.SourcesInactive > 0)
                    parts.Add($"{info.SourcesInactive} inactive");
                int unsynced = ctx.Sources.Count - info.SourcesSynced - info.SourcesBlocked - info.SourcesInactive;
                if (unsynced > 0)
                    parts.Add($"{unsynced} pending");

                body.Append(EtlStyles.Row("Sources",
                    parts.Count > 0 ? string.Join(", ", parts) : "No sources"));
            }

            body.Append(EtlStyles.Row("Total Rows", EtlStyles.FormatNum(info.TotalRows)));
            body.Append(EtlStyles.Row("Last Sync",
                info.LastSync.HasValue
                    ? info.LastSync.Value.ToLocalTime().ToString("dd MMM yyyy, HH:mm")
                    : "Never", info.LastSync.HasValue ? "" : "muted"));

            if (!string.IsNullOrEmpty(info.SchemaHash))
                body.Append(EtlStyles.Row("Schema Hash",
                    $"<span class='val code'>{EtlStyles.Esc(info.SchemaHash)}</span>"));

            string cls = info.OverallStatus == "SYNCED" ? "success"
                : info.OverallStatus == "FAILED" ? "error"
                : info.OverallStatus == "TEASER" ? "muted"
                : "warning";

            return EtlStyles.CardWithHeader(cls, "Sync Status", "", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: COVERAGE (mapped vs unmapped)
        // ════════════════════════════════════════════════════════════

        private static string BuildCoverage(TableMetadataContext ctx)
        {
            if (!ctx.HasColumns) return "";

            var allCols = ctx.PersistedColumns.ToList();
            int totalCols = allCols.Count;
            if (totalCols == 0) return "";

            // Count mapped columns (have at least one mapping in any profile)
            var mappedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ctx.Maps != null)
                foreach (var kv in ctx.Maps)
                    if (kv.Value != null)
                        foreach (var map in kv.Value)
                            mappedKeys.Add(map.TARGET_ATTRIBUTE_KEY);

            int mapped = allCols.Count(c => mappedKeys.Contains(c.ATTRIBUTE_KEY));

            var body = new StringBuilder();
            body.Append(EtlStyles.ProgressWithLabel(mapped, totalCols, "columns mapped"));

            // List unmapped columns
            var unmapped = allCols
                .Where(c => !mappedKeys.Contains(c.ATTRIBUTE_KEY))
                .ToList();

            if (unmapped.Count > 0 && unmapped.Count <= 10)
            {
                body.Append("<div style='margin-top:6px;font-size:11px;color:#707070'>");
                body.Append("Unmapped: ");
                body.Append(string.Join(", ", unmapped.Select(c =>
                {
                    string badge = c.IS_MANDATORY
                        ? EtlStyles.Badge("err", "REQ")
                        : EtlStyles.Badge("skip", "opt");
                    return $"{badge} {EtlStyles.Esc(c.ATTRIBUTE_KEY)}";
                })));
                body.Append("</div>");
            }
            else if (unmapped.Count > 10)
            {
                int mandatoryCount = unmapped.Count(c => c.IS_MANDATORY);
                body.Append($"<div style='margin-top:4px;font-size:11px;color:#707070'>");
                body.Append($"{unmapped.Count} unmapped columns");
                if (mandatoryCount > 0)
                    body.Append($" ({EtlStyles.Badge("err", $"{mandatoryCount} mandatory")})");
                body.Append("</div>");
            }

            return EtlStyles.CardWithHeader("", "Column Coverage", "", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: ALERTS
        // ════════════════════════════════════════════════════════════

        private static string BuildAlerts(string entityKey, PipelineLogger pipeLog)
        {
            var alerts = pipeLog?.GetPersistentAlerts(entityKey);
            if (alerts == null || alerts.Rows.Count == 0) return "";

            var body = new StringBuilder();

            foreach (DataRow row in alerts.Rows)
            {
                string severity = row["SEVERITY"]?.ToString() ?? "WARNING";
                string message = row["MESSAGE"]?.ToString() ?? "";
                string firstSeen = row["FIRST_SEEN"]?.ToString() ?? "";
                int occurrence = row["OCCURRENCE"] != DBNull.Value
                    ? Convert.ToInt32(row["OCCURRENCE"]) : 1;

                // SeverityMapper handles WARN/WARNING/CRITICAL variations
                // uniformly; the previous string compare would have mis-bucketed
                // CRITICAL alerts as warnings.
                string cls = SeverityMapper.ToCssClass(severity);
                string since = FormatRelativeDate(firstSeen);

                body.Append(EtlStyles.PersistentAlert(cls,
                    EtlStyles.Tr(message, 100), since, occurrence));
            }

            // Header severity: error if ANY row is error-level (Error or
            // Critical), else warning. SeverityMapper.IsErrorLevel handles
            // every variation uniformly.
            bool anyError = alerts.Rows.Cast<DataRow>()
                .Any(r => SeverityMapper.IsErrorLevel(r["SEVERITY"]?.ToString()));

            return EtlStyles.CardWithHeader(
                anyError ? "error" : "warning",
                $"Alerts ({alerts.Rows.Count})", "", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 7: CONFIG PREVIEW
        // ════════════════════════════════════════════════════════════

        private static string BuildConfigPreview(TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            if (def == null) return "";

            var body = new StringBuilder();

            // UX_CONFIG
            if (def.IsUxResolved)
            {
                var ux = def.UX_CONFIG;
                var parts = new List<string>();

                if (!string.IsNullOrEmpty(ux.TabColor))
                    parts.Add($"{EtlStyles.Swatch(ux.TabColor)} Tab={ux.TabColor}");
                if (!string.IsNullOrEmpty(ux.Direction))
                    parts.Add($"Dir={ux.Direction}");
                if (ux.ZoomLevel.HasValue)
                    parts.Add($"Zoom={ux.ZoomLevel}%");
                if (!string.IsNullOrEmpty(ux.FreezePanes))
                    parts.Add($"Freeze={ux.FreezePanes}");
                if (ux.ShowGridlines.HasValue)
                    parts.Add($"Grid={ux.ShowGridlines}");

                if (parts.Count > 0)
                    body.Append(EtlStyles.Row("UX", string.Join(" · ", parts)));
                else
                    body.Append(EtlStyles.Row("UX", "Default", "muted"));
            }
            else
            {
                body.Append(EtlStyles.Row("UX", "Not configured", "muted"));
            }

            // SYS_CONFIG
            if (def.IsSysResolved)
            {
                var sys = def.SYS_CONFIG;
                var parts = new List<string>();

                if (sys.AllowEdit.HasValue)
                    parts.Add($"Edit={sys.AllowEdit}");
                if (sys.ExportMode.HasValue)
                    parts.Add($"Export={sys.ExportMode}");

                body.Append(EtlStyles.Row("SYS",
                    parts.Count > 0 ? string.Join(" · ", parts) : "Default", ""));
            }

            // RIBBON_CONFIG
            if (def.RIBBON_CONFIG != null)
            {
                var rb = def.RIBBON_CONFIG;
                var parts = new List<string>();

                if (!string.IsNullOrEmpty(rb.Group)) parts.Add($"Group={rb.Group}");
                if (rb.Order > 0) parts.Add($"Order={rb.Order}");
                if (!string.IsNullOrEmpty(rb.Icon)) parts.Add($"Icon={rb.Icon}");

                if (parts.Count > 0)
                    body.Append(EtlStyles.Row("Ribbon", string.Join(" · ", parts)));
            }

            // EXPORT_CONFIG
            if (def.EXPORT_CONFIG != null)
            {
                var exp = def.EXPORT_CONFIG;
                var parts = new List<string>();

                if (exp.LinkedEntities != null && exp.LinkedEntities.Count > 0)
                    parts.Add($"{exp.LinkedEntities.Count} linked");
                if (!string.IsNullOrEmpty(exp.FooterText))
                    parts.Add($"Footer: {EtlStyles.Tr(exp.FooterText, 30)}");

                if (parts.Count > 0)
                    body.Append(EtlStyles.Row("Export", string.Join(" · ", parts)));
            }

            // Export Views
            if (ctx.HasExportViews)
            {
                body.Append(EtlStyles.Row("Views",
                    $"{ctx.ExportViews.Count} view(s): " +
                    string.Join(", ", ctx.ExportViews.Take(5).Select(v =>
                        EtlStyles.Badge("info", v.EffectiveLabel)))));
            }

            if (body.Length == 0) return "";

            return EtlStyles.CardWithHeader("", "Configuration", "", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 8: NAVIGATION
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Renders navigation buttons to switch to detail views.
        /// Uses sendPrompt() to communicate with the parent WinForms control.
        /// </summary>
        private static string BuildNavigation()
        {
            return @"
<div style='margin-top:16px;display:flex;gap:8px;'>
    <button onclick=""sendPrompt('view:info')"" 
        style='padding:6px 16px;border:1px solid #0078D4;background:#EFF6FC;color:#0078D4;
               border-radius:4px;cursor:pointer;font-size:12px;font-weight:600;'>
        📋 Full Info
    </button>
    <button onclick=""sendPrompt('view:flow')"" 
        style='padding:6px 16px;border:1px solid #E5E5E5;background:#FAFAFA;color:#424242;
               border-radius:4px;cursor:pointer;font-size:12px;'>
        ▶ Pipeline
    </button>
    <button onclick=""sendPrompt('view:log')"" 
        style='padding:6px 16px;border:1px solid #E5E5E5;background:#FAFAFA;color:#424242;
               border-radius:4px;cursor:pointer;font-size:12px;'>
        📈 Logs
    </button>
</div>";
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 9: HELPERS
        // ════════════════════════════════════════════════════════════

        private static string GetOverallStatusIcon(TableMetadataContext ctx, LocalDbManager db)
        {
            if (!ctx.IsActive) return "○";

            if (db != null)
            {
                try
                {
                    var states = db.GetEntitySyncStates(ctx.EntityKey);
                    if (states != null)
                    {
                        var synced = states.Where(s => s.SourceKey != "*").ToList();
                        if (synced.Count > 0)
                        {
                            if (synced.All(s => s.SyncStatus == "SYNCED")) return "✅";
                            if (synced.Any(s => s.SyncStatus == "TEASER")) return "🔒";
                            if (synced.Any(s => s.SyncStatus != "SYNCED")) return "🟡";
                        }
                    }
                }
                catch { /* intentional: best-effort status icon; fall through to the pending glyph */ }
            }

            return "⏳";
        }

        private static SyncInfo GetSyncInfo(TableMetadataContext ctx, LocalDbManager db)
        {
            var info = new SyncInfo();
            if (db == null) return info;

            try
            {
                var states = db.GetEntitySyncStates(ctx.EntityKey);
                if (states == null) return info;

                var synced = states.Where(s => s.SourceKey != "*").ToList();
                if (synced.Count == 0) return info;

                info.SourcesSynced = synced.Count(s => s.SyncStatus == "SYNCED");
                info.SourcesBlocked = synced.Count(s =>
                    s.SyncStatus != "SYNCED" &&
                    s.SyncStatus != "SCHEMA_REBUILT" &&
                    s.SyncStatus != "SCHEMA_CREATED" &&
                    s.SyncStatus != "TEASER");
                info.SourcesInactive = synced.Count(s => s.SyncStatus == "INACTIVE");
                info.TotalRows = synced.Sum(s => s.RowCount);
                info.LastSync = synced.Max(s => s.SyncedAt);

                // Schema hash from entity-level state
                var entityState = states.FirstOrDefault(s => s.SourceKey == "*");
                info.SchemaHash = entityState?.SchemaHash != null && entityState.SchemaHash.Length >= 8
                    ? entityState.SchemaHash.Substring(0, 8)
                    : null;

                // Overall status
                if (synced.All(s => s.SyncStatus == "SYNCED"))
                    info.OverallStatus = "SYNCED";
                else if (synced.Any(s => s.SyncStatus == "TEASER"))
                    info.OverallStatus = "TEASER";
                else if (synced.Any(s =>
                    s.SyncStatus != "SYNCED" &&
                    s.SyncStatus != "SCHEMA_REBUILT" &&
                    s.SyncStatus != "SCHEMA_CREATED"))
                    info.OverallStatus = "PARTIAL";
                else
                    info.OverallStatus = "SYNCED";

                // Duration from last SYNC_END event
                info.DurationText = "—";
            }
            catch { /* intentional: best-effort summary; return partial info */ }

            return info;
        }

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

        private static string FormatRelativeDate(string isoDate)
        {
            if (string.IsNullOrEmpty(isoDate)) return "?";
            if (!DateTime.TryParse(isoDate, out var dt)) return isoDate;

            var elapsed = DateTime.UtcNow - dt;
            if (elapsed.TotalHours < 1) return "< 1h ago";
            if (elapsed.TotalHours < 24) return $"{(int)elapsed.TotalHours}h ago";
            if (elapsed.TotalDays < 7) return $"{(int)elapsed.TotalDays}d ago";
            return dt.ToLocalTime().ToString("dd MMM");
        }

        // ── Data Models ──

        private sealed class SyncInfo
        {
            public string OverallStatus;
            public int TotalRows;
            public int SourcesSynced;
            public int SourcesBlocked;
            public int SourcesInactive;
            public DateTime? LastSync;
            public string SchemaHash;
            public string DurationText = "—";
        }
    }
}