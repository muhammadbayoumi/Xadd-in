/* ========================================================================================================
 * FILE: EtlConsoleBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * The unified Console surface (observability rebuild, grand plan — phase C). ONE tab, two modes driven by
 * the entity dropdown:
 *   • "All entities" (null key) → the FLEET overview (this piece, C1): health band, persistent alerts
 *     grouped by AlertCatalog category, entity grid, orphan tables, log-store footer.
 *   • a specific entity        → the per-entity run console (C2+; a stub for now).
 *
 * PRINCIPLES (per the approved plan):
 *   - Reads RECORDED truth only (sync state + persistent alerts + pipeline log) — NO display-time
 *     re-detection of integrity/mapping (that was the old fragmentation).
 *   - Consumes the canonical Severity scale via EtlStyles.SevCss (SeverityConvert), and the
 *     AlertCatalog category axis for grouping.
 *   - Reuses the EtlStyles component library (DRY); adds no new CSS.
 * ======================================================================================================== */

using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Core.Diagnostics;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    public static class EtlConsoleBuilder
    {
        public static string Build(
            IMetadataRegistry registry,
            LocalDbManager db,
            PipelineLogger pipeLog,
            ISecurityContext security,
            string selectedEntityKey)
        {
            if (registry == null || registry.Count == 0)
                return EtlStyles.Alert("info", "No Data",
                    "No entities registered. Run a sync first to populate the console.");

            // null/empty selection == "All entities" → fleet overview.
            return string.IsNullOrEmpty(selectedEntityKey)
                ? BuildFleet(registry, db, pipeLog)
                : BuildEntityStub(registry, selectedEntityKey);
        }

        // ════════════════════════════════════════════════════════════
        // FLEET MODE
        // ════════════════════════════════════════════════════════════

        private static string BuildFleet(IMetadataRegistry registry, LocalDbManager db, PipelineLogger pipeLog)
        {
            var entities = CollectEntities(registry, db, pipeLog);

            var sb = new StringBuilder(8192);
            sb.Append("<h1><span class='accent'>ETL Console</span></h1>");
            sb.Append($"<div class='subtitle'>{entities.Count} entities &middot; fleet overview</div>");

            sb.Append(BuildHealthBand(entities, pipeLog));
            sb.Append(BuildNeedsAttention(pipeLog));
            sb.Append(BuildEntityGrid(entities));
            sb.Append(BuildOrphans(registry, db));
            sb.Append(BuildLogStore(pipeLog));
            return sb.ToString();
        }

        private static string BuildHealthBand(List<Row> entities, PipelineLogger pipeLog)
        {
            int total = entities.Count;
            int synced = entities.Count(e => e.Status == "SYNCED");
            int failed = entities.Count(e => e.Status == "FAILED" || e.Status == "PARTIAL");
            int pending = entities.Count(e => e.Status == null || e.Status == "NEVER_SYNCED");

            var bySev = pipeLog?.GetAlertCountsBySeverity() ?? new Dictionary<string, int>();
            int errors = bySev.TryGetValue(SeverityConvert.ToText(Severity.Error), out var er) ? er : 0;
            int warns = bySev.TryGetValue(SeverityConvert.ToText(Severity.Warn), out var wr) ? wr : 0;

            return EtlStyles.StatsRow(
                EtlStyles.Stat(total.ToString(), "Entities", "blue"),
                EtlStyles.Stat(synced.ToString(), "Synced", synced > 0 ? "green" : ""),
                EtlStyles.Stat(pending.ToString(), "Pending", pending > 0 ? "amber" : ""),
                EtlStyles.Stat(failed.ToString(), "Failed", failed > 0 ? "red" : ""),
                EtlStyles.Stat(errors.ToString(), "Errors", errors > 0 ? "red" : ""),
                EtlStyles.Stat(warns.ToString(), "Warnings", warns > 0 ? "amber" : "")
            );
        }

        /// <summary>The "needs attention" panel: open persistent alerts grouped by AlertCatalog category
        /// (Data / Configuration / System) — the category axis the old display never used.</summary>
        private static string BuildNeedsAttention(PipelineLogger pipeLog)
        {
            var alerts = pipeLog?.GetPersistentAlerts();
            if (alerts == null || alerts.Rows.Count == 0)
                return EtlStyles.Card("success",
                    $"{EtlStyles.Dot("green")} <strong>No open alerts.</strong> All entities are clean.");

            var data = new List<DataRow>();
            var config = new List<DataRow>();
            var system = new List<DataRow>();
            foreach (DataRow r in alerts.Rows)
            {
                switch (AlertCatalog.GetByTypeOrUnknown(r["ALERT_TYPE"]?.ToString()).Category)
                {
                    case AlertCategory.UserData: data.Add(r); break;
                    case AlertCategory.Configuration: config.Add(r); break;
                    default: system.Add(r); break;
                }
            }

            var sb = new StringBuilder();
            sb.Append(RenderAlertGroup("att_data", "Data Issues", data));
            sb.Append(RenderAlertGroup("att_cfg", "Configuration Issues", config));
            sb.Append(RenderAlertGroup("att_sys", "System Issues", system));
            return sb.ToString();
        }

        private static string RenderAlertGroup(string id, string title, List<DataRow> rows)
        {
            if (rows == null || rows.Count == 0) return "";

            var body = new StringBuilder();
            foreach (var r in rows)
            {
                string sev = r["SEVERITY"]?.ToString();
                string entity = r["ENTITY_KEY"]?.ToString();
                string type = r["ALERT_TYPE"]?.ToString();
                string msg = r["MESSAGE"]?.ToString();
                string since = EtlStyles.RelativeDate(r["FIRST_SEEN"]?.ToString());
                int occ = r["OCCURRENCE"] != DBNull.Value ? Convert.ToInt32(r["OCCURRENCE"]) : 1;
                var d = AlertCatalog.GetByTypeOrUnknown(type);

                body.Append($"<div class='persistent-alert {EtlStyles.SevCss(sev)}'>");
                body.Append("<span class='pa-dot'></span> ");
                body.Append($"<strong>{EtlStyles.Esc(entity)}</strong> ");
                body.Append(EtlStyles.Badge(d.BadgeStyle, d.BadgeText));
                body.Append($" {EtlStyles.Esc(EtlStyles.Tr(msg, 90))}");
                if (occ > 1) body.Append($" {EtlStyles.Badge("skip", $"x{occ}")}");
                body.Append($"<span class='since'>Since {EtlStyles.Esc(since)}</span>");
                body.Append("</div>");
            }
            return EtlStyles.Section(id, title, body.ToString(), count: rows.Count);
        }

        private static string BuildEntityGrid(List<Row> entities)
        {
            var headers = new[] { "", "Entity", "Type", "Tier", "Rows", "Sources", "Status", "Last Run", "Issues" };

            var rows = entities
                .OrderBy(e => e.SortPriority).ThenBy(e => e.EntityKey)
                .Select(e => new[]
                {
                    EtlStyles.EntityStatusIcon(e.Status, e.IsActive),
                    $"<strong>{EtlStyles.Esc(e.DisplayName)}</strong>" +
                        $"<div style='font-size:10px;color:#A0A0A0'>{EtlStyles.Esc(e.EntityKey)}</div>",
                    e.EntityType != null ? EtlStyles.Badge("type", e.EntityType) : EtlStyles.Badge("skip", "--"),
                    EtlStyles.TierBadge(e.LicenseTier),
                    EtlStyles.FormatNum(e.RowCount),
                    FormatSources(e.SourcesSynced, e.SourcesTotal),
                    EtlStyles.StatusBadge(e.Status),
                    e.LastSync.HasValue
                        ? EtlStyles.RelativeDate(e.LastSync.Value.ToString("yyyy-MM-dd HH:mm:ss"))
                        : "<span style='color:#A0A0A0'>Never</span>",
                    e.AlertCount > 0
                        ? $"<span style='color:#D13438;font-weight:700'>{e.AlertCount}</span>"
                        : "<span style='color:#107C10'>0</span>"
                })
                .ToList();

            var sb = new StringBuilder();
            sb.Append("<h2 style='margin:14px 0 6px 0;font-size:13px;font-weight:600'>Entities " +
                      $"<span style='color:#707070;font-weight:400'>({entities.Count})</span></h2>");
            sb.Append(EtlStyles.DataTable(headers, rows, clickable: true));
            return sb.ToString();
        }

        private static string BuildOrphans(IMetadataRegistry registry, LocalDbManager db)
        {
            if (db == null) return "";
            try
            {
                var dbTables = db.GetTableNames()
                    .Where(t => !t.StartsWith("sqlite_") && !t.StartsWith("_SYS_"))
                    .ToList();
                if (dbTables.Count == 0) return "";

                var known = new HashSet<string>(
                    registry.GetAll().Select(c => c.EntityKey), StringComparer.OrdinalIgnoreCase);
                var orphans = dbTables.Where(t => !known.Contains(t)).OrderBy(t => t).ToList();
                if (orphans.Count == 0) return "";

                var rows = new List<string[]>();
                foreach (var t in orphans)
                {
                    long n = 0;
                    try
                    {
                        var o = db.ExecuteScalar($"SELECT COUNT(*) FROM [{t}];");
                        n = o != null ? Convert.ToInt64(o) : 0;
                    }
                    catch { /* per-table COUNT failure → show 0, non-fatal */ }

                    rows.Add(new[]
                    {
                        EtlStyles.Dot("gray"),
                        $"<strong>{EtlStyles.Esc(t)}</strong>",
                        EtlStyles.FormatNum(n),
                        EtlStyles.Badge("skip", "ORPHAN")
                    });
                }

                var body = new StringBuilder();
                body.Append(EtlStyles.DataTable(new[] { "", "Table", "Rows", "Status" }, rows));
                body.Append(EtlStyles.InfoHint(
                    "Tables in SQLite with no matching entity in the registry. They use disk but are never queried."));
                return EtlStyles.Section("orphans", "Orphan Tables", body.ToString(),
                    count: orphans.Count, collapsed: true);
            }
            catch { return ""; }
        }

        private static string BuildLogStore(PipelineLogger pipeLog)
        {
            long n = pipeLog?.GetTotalEventCount() ?? 0;
            return EtlStyles.InfoHint($"Pipeline log store: {n:N0} events recorded (30-day retention).");
        }

        // ════════════════════════════════════════════════════════════
        // ENTITY MODE (stub — fleshed out in C2+)
        // ════════════════════════════════════════════════════════════

        private static string BuildEntityStub(IMetadataRegistry registry, string entityKey)
        {
            var ctx = registry.Get(entityKey);
            var sb = new StringBuilder();
            sb.Append($"<h1><span class='accent'>{EtlStyles.Esc(entityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>Entity console &mdash; {EtlStyles.Esc(ctx?.DisplayName ?? entityKey)}</div>");
            sb.Append(EtlStyles.Alert("info", "Coming next",
                "The per-entity Console (run summary, run history, stage trace, column lineage) is being built. " +
                "Pick \"All entities\" for the fleet overview, or use the Run tab meanwhile."));
            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // DATA COLLECTION (recorded truth: sync state + alert counts)
        // ════════════════════════════════════════════════════════════

        private static List<Row> CollectEntities(IMetadataRegistry registry, LocalDbManager db, PipelineLogger pipeLog)
        {
            var alertCounts = pipeLog?.GetAlertCountsByEntity() ?? new Dictionary<string, int>();
            var list = new List<Row>();

            foreach (var ctx in registry.GetAll())
            {
                var row = new Row
                {
                    EntityKey = ctx.EntityKey,
                    DisplayName = ctx.DisplayName ?? ctx.EntityKey,
                    EntityType = ctx.Definition?.ENTITY_TYPE?.ToString(),
                    LicenseTier = ctx.Definition?.LICENSE_TIER.ToString() ?? "Free",
                    IsActive = ctx.IsActive,
                    SourcesTotal = ctx.Sources?.Count ?? 0
                };
                alertCounts.TryGetValue(ctx.EntityKey, out int ac);
                row.AlertCount = ac;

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
                                row.SourcesSynced = synced.Count(s => s.SyncStatus == "SYNCED");
                                row.RowCount = synced.Sum(s => s.RowCount);
                                var dated = synced.Where(s => s.SyncedAt.HasValue).ToList();
                                row.LastSync = dated.Count > 0 ? dated.Max(s => s.SyncedAt) : null;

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
                    catch { /* per-entity status derivation is best-effort; leaves default status */ }
                }

                // Sort: alerts first (failed before merely-flagged), then OK, then never-synced last.
                row.SortPriority = row.AlertCount > 0
                    ? (row.Status == "FAILED" ? 0 : 1)
                    : (row.Status == null ? 3 : 2);
                list.Add(row);
            }
            return list;
        }

        private static string FormatSources(int synced, int total)
        {
            if (total == 0) return "<span style='color:#A0A0A0'>--</span>";
            string color = synced == total ? "#107C10" : synced == 0 ? "#D13438" : "#C67F00";
            return $"<span style='color:{color};font-weight:600'>{synced}/{total}</span>";
        }

        private sealed class Row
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
            public int AlertCount;
            public DateTime? LastSync;
            public int SortPriority;
        }
    }
}
