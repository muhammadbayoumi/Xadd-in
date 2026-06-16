/* ========================================================================================================
 * FILE: EtlDashboardBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Builds the Dashboard HTML — the default landing page of ETL Inspector.
 * Shows all entities in a grid with health summary, persistent alerts, and orphan tables.
 *
 * STRUCTURE (each section = one method):
 *   Build()                — assembles all sections
 *   BuildHealthSummary()   — stat cards: total, synced, warnings, errors
 *   BuildEntityGrid()      — data table with status, rows, sources, issues
 *   BuildPersistentAlerts() — unresolved warnings/errors across syncs
 *   BuildOrphanTables()    — tables in DB but not in registry
 *
 * DATA SOURCES:
 *   MetadataRegistry     → entity definitions, columns, sources
 *   LocalDbManager       → sync states, row counts, table list
 *   PipelineLogger       → persistent alerts, alert counts
 *
 * DESIGN RULES:
 *   - No emoji — uses Dot(), Badge(), CSS icons
 *   - Collapsible sections via Section()
 *   - Clickable grid rows (future: navigate to entity)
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
    public static class EtlDashboardBuilder
    {
        // ════════════════════════════════════════════════════════════
        // MAIN ENTRY POINT
        // ════════════════════════════════════════════════════════════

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

            // Header
            sb.Append("<h1><span class='accent'>ETL Dashboard</span></h1>");
            sb.Append($"<div class='subtitle'>{entities.Count} entities registered</div>");

            // Health Summary (always visible — not in a section)
            sb.Append(BuildHealthSummary(entities, alertCounts));

            // Entity Grid
            sb.Append(BuildEntityGrid(entities));

            // Persistent Alerts
            sb.Append(BuildPersistentAlerts(pipeLog));

            // Orphan Tables
            sb.Append(BuildOrphanTables(registry, db));

            return EtlStyles.WrapPage(sb.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // A. HEALTH SUMMARY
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
                EtlStyles.Stat(never.ToString(), "Pending", never > 0 ? "amber" : ""),
                EtlStyles.Stat(failed.ToString(), "Failed", failed > 0 ? "red" : ""),
                EtlStyles.Stat(teaser.ToString(), "Teaser", ""),
                EtlStyles.Stat(errors.ToString(), "Errors", errors > 0 ? "red" : ""),
                EtlStyles.Stat(warnings.ToString(), "Warnings", warnings > 0 ? "amber" : "")
            );
        }

        // ════════════════════════════════════════════════════════════
        // B. ENTITY GRID
        // ════════════════════════════════════════════════════════════

        private static string BuildEntityGrid(List<EntityRow> entities)
        {
            var headers = new[] { "", "Entity", "Type", "Tier", "Rows", "Sources", "Status", "Last Sync", "Issues" };

            var rows = entities
                .OrderBy(e => e.SortPriority)
                .ThenBy(e => e.EntityKey)
                .Select(e => new[]
                {
                    // Status dot
                    EtlStyles.EntityStatusIcon(e.Status, e.IsActive),

                    // Entity name + key
                    $"<strong>{EtlStyles.Esc(e.DisplayName)}</strong>" +
                    $"<div style='font-size:10px;color:#A0A0A0'>{EtlStyles.Esc(e.EntityKey)}</div>",

                    // Type
                    e.EntityType != null
                        ? EtlStyles.Badge("type", e.EntityType)
                        : EtlStyles.Badge("skip", "--"),

                    // Tier
                    FormatTierBadge(e.LicenseTier),

                    // Rows
                    EtlStyles.FormatNum(e.RowCount),

                    // Sources
                    FormatSourceCount(e.SourcesSynced, e.SourcesTotal),

                    // Status
                    EtlStyles.StatusBadge(e.Status),

                    // Last sync
                    FormatLastSync(e.LastSync),

                    // Issues
                    FormatIssueCount(e.AlertCount)
                })
                .ToList();

            var result = new StringBuilder();
            result.Append($"<h2 style='margin:14px 0 6px 0;font-size:13px;font-weight:600'>Entities <span style='color:#707070;font-weight:400'>({entities.Count})</span></h2>");
            result.Append(EtlStyles.DataTable(headers, rows, clickable: true));
            return result.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // C. PERSISTENT ALERTS
        // ════════════════════════════════════════════════════════════

        private static string BuildPersistentAlerts(PipelineLogger pipeLog)
        {
            var alerts = pipeLog?.GetPersistentAlerts();
            if (alerts == null || alerts.Rows.Count == 0) return "";

            var body = new StringBuilder();

            foreach (DataRow row in alerts.Rows)
            {
                string severity = row["SEVERITY"]?.ToString() ?? "WARNING";
                string entity = row["ENTITY_KEY"]?.ToString() ?? "?";
                string message = row["MESSAGE"]?.ToString() ?? "";
                string alertType = row["ALERT_TYPE"] != DBNull.Value ? row["ALERT_TYPE"]?.ToString() : "";
                string firstSeen = row["FIRST_SEEN"]?.ToString() ?? "";
                int occurrence = row["OCCURRENCE"] != DBNull.Value
                    ? Convert.ToInt32(row["OCCURRENCE"]) : 1;

                string cls = SeverityMapper.ToCssClass(severity);
                string since = FormatAlertDate(firstSeen);

                // Type badge
                string typeBadge = FormatAlertTypeBadge(alertType);

                string displayMsg = $"[{EtlStyles.Esc(entity)}] {typeBadge} {EtlStyles.Esc(EtlStyles.Tr(message, 100))}";

                body.Append(EtlStyles.PersistentAlert(cls, displayMsg, since, occurrence));
            }

            body.Append(EtlStyles.InfoHint(
                "Persistent alerts remain visible until the underlying issue is resolved. " +
                "They are not cleared by skipped syncs."));

            return EtlStyles.Section("pa", "Persistent Alerts",
                body.ToString(), count: alerts.Rows.Count);
        }

        // ════════════════════════════════════════════════════════════
        // D. ORPHAN TABLES
        // ════════════════════════════════════════════════════════════

        private static string BuildOrphanTables(IMetadataRegistry registry, LocalDbManager db)
        {
            if (db == null) return "";

            try
            {
                var dbTables = db.GetTableNames()
                    .Where(t => !t.StartsWith("sqlite_") && !t.StartsWith("_SYS_"))
                    .ToList();

                if (dbTables.Count == 0) return "";

                var registeredKeys = new HashSet<string>(
                    registry.GetAll().Select(c => c.EntityKey),
                    StringComparer.OrdinalIgnoreCase);

                var orphans = dbTables
                    .Where(t => !registeredKeys.Contains(t))
                    .OrderBy(t => t)
                    .ToList();

                if (orphans.Count == 0) return "";

                var body = new StringBuilder();

                var headers = new[] { "", "Table", "Rows", "Status" };
                var rows = new List<string[]>();

                foreach (var t in orphans)
                {
                    long rowCount = 0;
                    try
                    {
                        var obj = db.ExecuteScalar($"SELECT COUNT(*) FROM [{t}];");
                        rowCount = obj != null ? Convert.ToInt64(obj) : 0;
                    }
                    catch { /* intentional: a per-table COUNT failure leaves rowCount=0 — non-fatal for the dashboard */ }

                    rows.Add(new[]
                    {
                        EtlStyles.Dot("gray"),
                        $"<strong>{EtlStyles.Esc(t)}</strong>",
                        EtlStyles.FormatNum(rowCount),
                        EtlStyles.Badge("skip", "ORPHAN")
                    });
                }

                body.Append(EtlStyles.DataTable(headers, rows));

                body.Append(EtlStyles.InfoHint(
                    "These tables exist in SQLite but have no matching entity in the registry. " +
                    "They may be from a previous version or manually created. " +
                    "They use disk space but are never queried."));

                return EtlStyles.Section("orphans", "Orphan Tables",
                    body.ToString(), count: orphans.Count, collapsed: true);
            }
            catch { return ""; }
        }

        // ════════════════════════════════════════════════════════════
        // E. DATA COLLECTION
        // ════════════════════════════════════════════════════════════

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

                // Sync state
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
                                // SyncedAt may be null on some records — filter first
                                var withDates = synced.Where(s => s.SyncedAt.HasValue).ToList();
                                row.LastSync = withDates.Count > 0
                                    ? withDates.Max(s => s.SyncedAt)
                                    : null;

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
                    catch { /* intentional: per-row status derivation is best-effort; leaves the default status */ }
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
        // F. FORMATTERS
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
            if (total == 0) return "<span style='color:#A0A0A0'>--</span>";

            string color;
            if (synced == total) color = "#107C10";
            else if (synced == 0) color = "#D13438";
            else color = "#C67F00";

            return $"<span style='color:{color};font-weight:600'>{synced}/{total}</span>";
        }

        private static string FormatLastSync(DateTime? lastSync)
        {
            if (!lastSync.HasValue)
                return "<span style='color:#A0A0A0'>Never</span>";

            var elapsed = DateTime.UtcNow - lastSync.Value;

            if (elapsed.TotalMinutes < 5)
                return $"<span style='color:#107C10'>Just now</span>";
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
            if (!DateTime.TryParse(isoDate, out var dt))
                return isoDate.Length > 10 ? isoDate.Substring(0, 10) : isoDate;

            var elapsed = DateTime.UtcNow - dt;
            if (elapsed.TotalHours < 1) return "< 1h ago";
            if (elapsed.TotalHours < 24) return $"{(int)elapsed.TotalHours}h ago";
            if (elapsed.TotalDays < 7) return $"{(int)elapsed.TotalDays}d ago";
            return dt.ToLocalTime().ToString("dd MMM yyyy");
        }

        /// <summary>
        /// Looks up the visual badge for an alert type. Replaces the previous
        /// switch statement — adding a new alert type to AlertCatalog now
        /// flows through here automatically without any code change.
        /// </summary>
        /// <remarks>
        /// Returns empty string for null/blank alertType (legacy rows).
        /// Unknown alert types fall back to a skip-styled badge displaying the
        /// raw alertType string — preserves the original switch default which
        /// showed the producer-supplied string verbatim. Visually obvious so
        /// developers notice producers that bypass the catalog.
        /// </remarks>
        private static string FormatAlertTypeBadge(string alertType)
        {
            if (string.IsNullOrEmpty(alertType)) return "";

            AlertDescriptor descriptor = AlertCatalog.GetByType(alertType);
            return descriptor != null
                ? EtlStyles.Badge(descriptor.BadgeStyle, descriptor.BadgeText)
                : EtlStyles.Badge("skip", alertType);
        }

        // ════════════════════════════════════════════════════════════
        // G. DATA MODEL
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