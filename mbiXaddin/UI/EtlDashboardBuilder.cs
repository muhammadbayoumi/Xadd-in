/* ========================================================================================================
 * FILE: EtlDashboardBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Builds the Dashboard HTML view — the default landing page of ETL Inspector.
 * Shows all entities in a grid with health summary and persistent alerts.
 *
 * SECTIONS:
 *   1. Build()           — main entry point, returns complete HTML
 *   2. Health Summary    — stat cards: total, synced, warnings, errors, new
 *   3. Entity Grid       — sortable table with status, rows, sources, issues
 *   4. Persistent Alerts — unresolved warnings/errors that survive across syncs
 *
 * DATA SOURCES:
 *   MetadataRegistry     → entity definitions, columns, sources
 *   LocalDbManager       → sync states, row counts
 *   PipelineLogger       → persistent alerts, alert counts
 *
 * DESIGN:
 *   Fluent Design CSS from EtlStyles.cs
 *   Clickable rows → trigger entity selection in parent view
 * ======================================================================================================== */

using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    /// <summary>
    /// Builds the Dashboard HTML — grid of all entities + health summary + persistent alerts.
    /// Pure function: takes data in, returns HTML string out.
    /// </summary>
    public static class EtlDashboardBuilder
    {
        // ════════════════════════════════════════════════════════════
        // SECTION 1: MAIN ENTRY POINT
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Builds the complete Dashboard HTML page.
        /// </summary>
        public static string Build(
            IMetadataRegistry registry,
            LocalDbManager db,
            PipelineLogger pipeLog)
        {
            if (registry == null || registry.Count == 0)
                return EtlStyles.WrapPage(
                    EtlStyles.Alert("info", "No Data",
                        "No entities registered. Run a sync first to populate the dashboard."));

            var sb = new StringBuilder(4096);

            // Collect data
            var entities = CollectEntityData(registry, db, pipeLog);
            var alertCounts = pipeLog?.GetAlertCountsBySeverity()
                ?? new Dictionary<string, int>();

            // ── Header ──
            sb.Append("<h1>📊 <span class='accent'>ETL Dashboard</span></h1>");
            sb.Append($"<div class='subtitle'>{entities.Count} entities registered</div>");

            // ── Health Summary ──
            sb.Append(BuildHealthSummary(entities, alertCounts));

            // ── Entity Grid ──
            sb.Append(EtlStyles.SectionTitle("📋", "Entities", entities.Count));
            sb.Append(BuildEntityGrid(entities));

            // ── Persistent Alerts ──
            var alerts = pipeLog?.GetPersistentAlerts();
            if (alerts != null && alerts.Rows.Count > 0)
            {
                sb.Append(EtlStyles.Divider());
                sb.Append(EtlStyles.SectionTitle("🔔", "Persistent Alerts", alerts.Rows.Count));
                sb.Append(BuildPersistentAlerts(alerts));
            }

            return EtlStyles.WrapPage(sb.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 2: HEALTH SUMMARY
        // ════════════════════════════════════════════════════════════

        private static string BuildHealthSummary(List<EntityRow> entities, Dictionary<string, int> alertCounts)
        {
            int total = entities.Count;
            int synced = entities.Count(e => e.Status == "SYNCED");
            int failed = entities.Count(e => e.Status == "FAILED");
            int never = entities.Count(e => e.Status == null || e.Status == "NEVER_SYNCED");
            int teaser = entities.Count(e => e.Status == "TEASER");

            int errors = 0, warnings = 0;
            alertCounts.TryGetValue(PipelineSeverity.Error, out errors);
            alertCounts.TryGetValue(PipelineSeverity.Warn, out warnings);

            return EtlStyles.StatsRow(
                EtlStyles.Stat(total.ToString(), "Total", "blue"),
                EtlStyles.Stat(synced.ToString(), "Synced", synced > 0 ? "green" : ""),
                EtlStyles.Stat(never.ToString(), "Never Synced", never > 0 ? "amber" : ""),
                EtlStyles.Stat(failed.ToString(), "Failed", failed > 0 ? "red" : ""),
                EtlStyles.Stat(teaser.ToString(), "Teaser", teaser > 0 ? "" : ""),
                EtlStyles.Stat(errors.ToString(), "Errors", errors > 0 ? "red" : ""),
                EtlStyles.Stat(warnings.ToString(), "Warnings", warnings > 0 ? "amber" : "")
            );
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: ENTITY GRID
        // ════════════════════════════════════════════════════════════

        private static string BuildEntityGrid(List<EntityRow> entities)
        {
            var headers = new[] { "", "Entity", "Type", "Tier", "Rows", "Sources", "Status", "Last Sync", "Issues" };

            var rows = entities
                .OrderBy(e => e.SortPriority)
                .ThenBy(e => e.EntityKey)
                .Select(e => new[]
                {
                    // Icon
                    EtlStyles.EntityStatusIcon(e.Status, e.IsActive),

                    // Entity name (clickable)
                    $"<strong>{EtlStyles.Esc(e.DisplayName)}</strong>" +
                    $"<div style='font-size:10px;color:#A0A0A0'>{EtlStyles.Esc(e.EntityKey)}</div>",

                    // Type badge
                    e.EntityType != null
                        ? EtlStyles.Badge("type", e.EntityType)
                        : EtlStyles.Badge("skip", "—"),

                    // License tier
                    FormatTierBadge(e.LicenseTier),

                    // Row count
                    EtlStyles.FormatNum(e.RowCount),

                    // Sources: "2/3" format
                    FormatSourceCount(e.SourcesSynced, e.SourcesTotal),

                    // Status badge
                    EtlStyles.StatusBadge(e.Status),

                    // Last sync time
                    FormatLastSync(e.LastSync),

                    // Issues count
                    FormatIssueCount(e.AlertCount)
                })
                .ToList();

            return EtlStyles.DataTable(headers, rows, clickable: true);
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 4: PERSISTENT ALERTS
        // ════════════════════════════════════════════════════════════

        private static string BuildPersistentAlerts(DataTable alerts)
        {
            var sb = new StringBuilder();

            foreach (DataRow row in alerts.Rows)
            {
                string severity = row["SEVERITY"]?.ToString() ?? "WARNING";
                string entity = row["ENTITY_KEY"]?.ToString() ?? "?";
                string message = row["MESSAGE"]?.ToString() ?? "";
                string firstSeen = row["FIRST_SEEN"]?.ToString() ?? "";
                string lastSeen = row["LAST_SEEN"]?.ToString() ?? "";
                int occurrence = row["OCCURRENCE"] != DBNull.Value
                    ? Convert.ToInt32(row["OCCURRENCE"]) : 1;

                // Format "since" as relative or date
                string since = FormatAlertDate(firstSeen);
                string cls = severity == "ERROR" ? "error" : "warning";

                string displayMsg = $"[{EtlStyles.Esc(entity)}] {EtlStyles.Esc(EtlStyles.Tr(message, 120))}";

                sb.Append(EtlStyles.PersistentAlert(cls, displayMsg, since, occurrence));
            }

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: DATA COLLECTION
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Collects all entity data needed for the dashboard grid.
        /// Performs one pass through Registry + DB to build all rows.
        /// </summary>
        private static List<EntityRow> CollectEntityData(
            IMetadataRegistry registry,
            LocalDbManager db,
            PipelineLogger pipeLog)
        {
            var alertCounts = pipeLog?.GetAlertCountsByEntity()
                ?? new Dictionary<string, int>();

            var entities = new List<EntityRow>();

            foreach (var ctx in registry.GetAll())
            {
                var row = new EntityRow
                {
                    EntityKey = ctx.EntityKey,
                    DisplayName = ctx.DisplayName ?? ctx.EntityKey,
                    EntityType = ctx.Definition?.ENTITY_TYPE?.ToString(),
                    LicenseTier = ctx.Definition?.LICENSE_TIER.ToString() ?? "Free",
                    IsActive = ctx.IsActive,
                    SourcesTotal = ctx.Sources?.Count ?? 0,
                    ColumnCount = ctx.HasColumns ? ctx.Columns.Count : 0
                };

                // Alert count
                alertCounts.TryGetValue(ctx.EntityKey, out int alerts);
                row.AlertCount = alerts;

                // Sync state from DB
                if (db != null)
                {
                    try
                    {
                        var states = db.GetEntitySyncStates(ctx.EntityKey);
                        if (states != null)
                        {
                            var synced = states
                                .Where(s => s.SourceKey != "*")
                                .ToList();

                            if (synced.Count > 0)
                            {
                                row.SourcesSynced = synced.Count(s => s.SyncStatus == "SYNCED");
                                row.RowCount = synced.Sum(s => s.RowCount);
                                row.LastSync = synced.Max(s => s.SyncedAt);

                                if (synced.All(s => s.SyncStatus == "SYNCED"))
                                    row.Status = "SYNCED";
                                else if (synced.Any(s => s.SyncStatus == "TEASER"))
                                    row.Status = "TEASER";
                                else if (synced.Any(s =>
                                    s.SyncStatus != "SYNCED" &&
                                    s.SyncStatus != "SCHEMA_REBUILT" &&
                                    s.SyncStatus != "SCHEMA_CREATED"))
                                    row.Status = "PARTIAL";
                                else
                                    row.Status = "SYNCED";
                            }
                        }
                    }
                    catch { }
                }

                // Sort priority: errors first, then warnings, then OK
                row.SortPriority = row.AlertCount > 0
                    ? (row.Status == "FAILED" ? 0 : 1)
                    : (row.Status == null ? 3 : 2);

                entities.Add(row);
            }

            return entities;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: FORMATTERS
        // ════════════════════════════════════════════════════════════

        private static string FormatTierBadge(string tier)
        {
            switch (tier?.ToUpperInvariant())
            {
                case "FREE": return EtlStyles.Badge("ok", "Free");
                case "STANDARD": return EtlStyles.Badge("info", "Standard");
                case "PREMIUM": return EtlStyles.Badge("warn", "Premium");
                case "ADMIN": return EtlStyles.Badge("pk", "Admin");
                default: return EtlStyles.Badge("skip", tier ?? "?");
            }
        }

        private static string FormatSourceCount(int synced, int total)
        {
            if (total == 0) return "<span style='color:#A0A0A0'>—</span>";

            string color;
            if (synced == total) color = "#107C10";        // all synced → green
            else if (synced == 0) color = "#D13438";       // none → red
            else color = "#C67F00";                         // partial → amber

            return $"<span style='color:{color};font-weight:600'>{synced}/{total}</span>";
        }

        private static string FormatLastSync(DateTime? lastSync)
        {
            if (!lastSync.HasValue)
                return "<span style='color:#A0A0A0'>Never</span>";

            var elapsed = DateTime.UtcNow - lastSync.Value;

            if (elapsed.TotalMinutes < 5)
                return "<span style='color:#107C10'>Just now</span>";
            if (elapsed.TotalHours < 1)
                return $"<span style='color:#107C10'>{(int)elapsed.TotalMinutes}m ago</span>";
            if (elapsed.TotalHours < 24)
                return $"{(int)elapsed.TotalHours}h ago";
            if (elapsed.TotalDays < 7)
                return $"{(int)elapsed.TotalDays}d ago";

            return lastSync.Value.ToLocalTime().ToString("dd MMM");
        }

        private static string FormatIssueCount(int count)
        {
            if (count == 0)
                return "<span style='color:#107C10'>0</span>";

            return $"<span style='color:#D13438;font-weight:700'>{count}</span>";
        }

        private static string FormatAlertDate(string isoDate)
        {
            if (string.IsNullOrEmpty(isoDate)) return "?";

            if (DateTime.TryParse(isoDate, out var dt))
            {
                var elapsed = DateTime.UtcNow - dt;

                if (elapsed.TotalHours < 1) return "< 1h ago";
                if (elapsed.TotalHours < 24) return $"{(int)elapsed.TotalHours}h ago";
                if (elapsed.TotalDays < 7) return $"{(int)elapsed.TotalDays}d ago";

                return dt.ToLocalTime().ToString("dd MMM yyyy");
            }

            return isoDate.Length > 10 ? isoDate.Substring(0, 10) : isoDate;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 7: DATA MODEL
        // ════════════════════════════════════════════════════════════

        private sealed class EntityRow
        {
            public string EntityKey;
            public string DisplayName;
            public string EntityType;
            public string LicenseTier;
            public bool IsActive;
            public string Status;
            public int RowCount;
            public int SourcesTotal;
            public int SourcesSynced;
            public int ColumnCount;
            public int AlertCount;
            public DateTime? LastSync;
            public int SortPriority;
        }
    }
}