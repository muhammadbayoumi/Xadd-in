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
using mbiXaddin.Core.Logging;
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
                : BuildEntity(registry, db, pipeLog, selectedEntityKey);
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
                body.Append(RenderAlertRow(r, includeEntity: true));   // fleet → show + link the entity
            return EtlStyles.Section(id, title, body.ToString(), count: rows.Count);
        }

        /// <summary>Renders one persistent-alert row. Shared by the fleet "needs attention" groups
        /// (with a clickable entity link) and the per-entity "open alerts" section (entity implicit).</summary>
        // Internal: EtlInfoBuilder's Review Alerts section renders the SAME store with the SAME row markup.
        internal static string RenderAlertRow(DataRow r, bool includeEntity)
        {
            string sev = r["SEVERITY"]?.ToString();
            string type = r["ALERT_TYPE"]?.ToString();
            string msg = r["MESSAGE"]?.ToString();
            string since = EtlStyles.RelativeDate(r["FIRST_SEEN"]?.ToString());
            int occ = r["OCCURRENCE"] != DBNull.Value ? Convert.ToInt32(r["OCCURRENCE"]) : 1;
            var d = AlertCatalog.GetByTypeOrUnknown(type);

            var sb = new StringBuilder();
            sb.Append($"<div class='persistent-alert {EtlStyles.SevCss(sev)}'>");
            sb.Append("<span class='pa-dot'></span> ");
            if (includeEntity)
            {
                string entity = r["ENTITY_KEY"]?.ToString();
                sb.Append($"<a href='entity:{EtlStyles.Esc(entity)}' " +
                          $"style='color:inherit;text-decoration:none;font-weight:700'>{EtlStyles.Esc(entity)}</a> ");
            }
            sb.Append(EtlStyles.Badge(d.BadgeStyle, d.BadgeText));
            sb.Append($" {EtlStyles.Esc(EtlStyles.Tr(msg, includeEntity ? 90 : 110))}");
            if (occ > 1) sb.Append($" {EtlStyles.Badge("skip", $"x{occ}")}");
            sb.Append($"<span class='since'>Since {EtlStyles.Esc(since)}</span>");
            sb.Append("</div>");
            return sb.ToString();
        }

        private static string BuildEntityGrid(List<Row> entities)
        {
            var headers = new[] { "", "Entity", "Type", "Tier", "Rows", "Sources", "Status", "Last Run", "Issues" };

            var rows = entities
                .OrderBy(e => e.SortPriority).ThenBy(e => e.EntityKey)
                .Select(e => new[]
                {
                    EtlStyles.EntityStatusIcon(e.Status, e.IsActive),
                    $"<a href='entity:{EtlStyles.Esc(e.EntityKey)}' style='color:inherit;text-decoration:none'>" +
                        $"<strong>{EtlStyles.Esc(e.DisplayName)}</strong>" +
                        $"<div style='font-size:10px;color:#A0A0A0'>{EtlStyles.Esc(e.EntityKey)}</div></a>",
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
        // ENTITY MODE  (C2: run summary + run history + open alerts;
        //               C3/C4 add stage trace + column lineage)
        // ════════════════════════════════════════════════════════════

        private static string BuildEntity(IMetadataRegistry registry, LocalDbManager db,
            PipelineLogger pipeLog, string entityKey)
        {
            var ctx = registry.Get(entityKey);

            var sb = new StringBuilder(8192);
            sb.Append($"<h1><span class='accent'>{EtlStyles.Esc(entityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>Entity console &mdash; {EtlStyles.Esc(ctx?.DisplayName ?? entityKey)}</div>");

            var history = pipeLog?.GetSessionHistory(entityKey, 15) ?? new List<PipelineRunInfo>();

            if (history.Count == 0)
            {
                sb.Append(BuildPreflight(ctx));
            }
            else
            {
                // Load the selected run's events ONCE; share with the stage trace and column lineage.
                var events = LoadRunEvents(pipeLog, history[0].SessionId);
                sb.Append(BuildRunSummary(history[0]));
                sb.Append(BuildRunComparison(history));
                sb.Append(BuildStageTrace(events));
                sb.Append(BuildColumnLineage(events));
                sb.Append(BuildRunHistory(history));
            }

            sb.Append(BuildEntityAlerts(entityKey, pipeLog));
            return sb.ToString();
        }

        /// <summary>Headline card + stat row for one run, built from its <see cref="PipelineRunInfo"/>.</summary>
        private static string BuildRunSummary(PipelineRunInfo r)
        {
            string dot = r.HasErrors ? EtlStyles.Dot("red")
                       : r.WarnCount > 0 ? EtlStyles.Dot("amber") : EtlStyles.Dot("green");
            string result = r.HasErrors ? "Failed"
                          : !r.Ended ? "Incomplete"
                          : r.WarnCount > 0 ? "Completed with warnings" : "Succeeded";
            string cls = r.HasErrors ? "error" : r.WarnCount > 0 ? "warning" : "success";
            string when = r.StartedAtUtc.HasValue
                ? EtlStyles.RelativeDate(r.StartedAtUtc.Value.ToString("yyyy-MM-dd HH:mm:ss")) : "?";

            var sb = new StringBuilder();
            sb.Append(EtlStyles.Card(cls,
                $"{dot} <strong>Last run: {EtlStyles.Esc(result)}</strong> " +
                $"<span style='color:#707070'>&middot; {EtlStyles.Esc(when)}</span>"));
            sb.Append(EtlStyles.StatsRow(
                EtlStyles.Stat(r.RowCount?.ToString() ?? "--", "Rows", (r.RowCount ?? 0) > 0 ? "green" : ""),
                EtlStyles.Stat(r.DurationMs.HasValue ? $"{r.DurationMs}ms" : "--", "Duration", ""),
                EtlStyles.Stat(r.InfoCount.ToString(), "Info", ""),
                EtlStyles.Stat(r.WarnCount.ToString(), "Warn", r.WarnCount > 0 ? "amber" : ""),
                EtlStyles.Stat(r.ErrorCount.ToString(), "Error", r.ErrorCount > 0 ? "red" : "")
            ));
            return sb.ToString();
        }

        /// <summary>The run-history table (newest first) — start, duration, rows, event count, result.</summary>
        private static string BuildRunHistory(List<PipelineRunInfo> history)
        {
            var headers = new[] { "", "When", "Duration", "Rows", "Events", "Result" };
            var rows = new List<string[]>();
            foreach (var r in history)
            {
                string dot = r.HasErrors ? EtlStyles.Dot("red")
                           : r.WarnCount > 0 ? EtlStyles.Dot("amber") : EtlStyles.Dot("green");
                string when = r.StartedAtUtc.HasValue
                    ? EtlStyles.RelativeDate(r.StartedAtUtc.Value.ToString("yyyy-MM-dd HH:mm:ss")) : "?";
                string result = r.HasErrors ? EtlStyles.Badge("err", "FAIL")
                              : r.WarnCount > 0 ? EtlStyles.Badge("warn", "WARN")
                              : r.Ended ? EtlStyles.Badge("ok", "OK") : EtlStyles.Badge("skip", "INCOMPLETE");
                rows.Add(new[]
                {
                    dot,
                    EtlStyles.Esc(when),
                    r.DurationMs.HasValue ? $"{r.DurationMs}ms" : "--",
                    EtlStyles.FormatNum(r.RowCount),
                    r.TotalCount.ToString(),
                    result
                });
            }
            return EtlStyles.Section("runhist", "Run History",
                EtlStyles.DataTable(headers, rows), count: history.Count, collapsed: history.Count > 8);
        }

        /// <summary>Latest-vs-previous run delta (C5): rows, duration, errors, warnings. Errors/warnings/
        /// duration are colored (down = better, green); rows are neutral. Needs ≥ 2 runs.</summary>
        private static string BuildRunComparison(List<PipelineRunInfo> history)
        {
            if (history == null || history.Count < 2) return "";
            var cur = history[0];
            var prev = history[1];

            var headers = new[] { "Metric", "Previous", "Latest", "Change" };
            var rows = new List<string[]>
            {
                Cmp("Rows", prev.RowCount, cur.RowCount, neutral: true),
                Cmp("Duration (ms)", prev.DurationMs, cur.DurationMs, neutral: false),
                Cmp("Errors", prev.ErrorCount, cur.ErrorCount, neutral: false),
                Cmp("Warnings", prev.WarnCount, cur.WarnCount, neutral: false)
            };
            return EtlStyles.Section("runcmp", "Latest vs Previous Run",
                EtlStyles.DataTable(headers, rows), collapsed: true);
        }

        /// <summary>One comparison row. For non-neutral metrics a decrease is "better" (green) and an
        /// increase is "worse" (red); neutral metrics (rows) just show the signed delta in grey.</summary>
        private static string[] Cmp(string metric, int? prev, int? cur, bool neutral)
        {
            string p = prev?.ToString() ?? "--";
            string c = cur?.ToString() ?? "--";
            string change;

            if (!prev.HasValue || !cur.HasValue)
            {
                change = "--";
            }
            else
            {
                int d = cur.Value - prev.Value;
                if (d == 0)
                {
                    change = "<span style='color:#707070'>0</span>";
                }
                else
                {
                    string arrow = d > 0 ? "&#9650;" : "&#9660;"; // up / down triangle
                    string sign = d > 0 ? "+" : "";
                    string color = neutral ? "#707070" : (d < 0 ? "#107C10" : "#D13438");
                    change = $"<span style='color:{color};font-weight:600'>{arrow} {sign}{d}</span>";
                }
            }
            return new[] { metric, p, c, change };
        }

        /// <summary>This entity's open persistent alerts (flat — the entity is implicit).</summary>
        private static string BuildEntityAlerts(string entityKey, PipelineLogger pipeLog)
        {
            var alerts = pipeLog?.GetPersistentAlerts(entityKey);
            if (alerts == null || alerts.Rows.Count == 0) return "";

            var body = new StringBuilder();
            foreach (DataRow r in alerts.Rows)
                body.Append(RenderAlertRow(r, includeEntity: false));
            return EtlStyles.Section("entalerts", "Open Alerts", body.ToString(), count: alerts.Rows.Count);
        }

        // ════════════════════════════════════════════════════════════
        // PRE-FLIGHT (C6) — the ONLY place re-detection is allowed: when
        // an entity has NO recorded run, predict a sync from metadata,
        // clearly labelled as static (not a run).
        // ════════════════════════════════════════════════════════════

        private static string BuildPreflight(TableMetadataContext ctx)
        {
            var sb = new StringBuilder();
            sb.Append(EtlStyles.Alert("info", "Pre-flight (no run yet)",
                "This entity has not been synced, so the checks below are a STATIC read of the metadata " +
                "(not a recorded run) — they predict what a sync would do."));

            if (ctx == null) return sb.ToString();

            // Mapped target columns (from DataMap).
            var mapped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ctx.Maps != null)
                foreach (var kv in ctx.Maps)
                    if (kv.Value != null)
                        foreach (var m in kv.Value) mapped.Add(m.TARGET_ATTRIBUTE_KEY);

            var body = new StringBuilder();
            int issues = 0;

            // Primary key present + mapped.
            var pk = ctx.PrimaryKeyColumn;
            if (pk == null)
            {
                body.Append($"<div>{EtlStyles.Badge("warn", "PK")} No primary key defined.</div>");
                issues++;
            }
            else if (!mapped.Contains(pk.ATTRIBUTE_KEY))
            {
                body.Append($"<div>{EtlStyles.Badge("err", "PK")} Primary key " +
                            $"'{EtlStyles.Esc(pk.ATTRIBUTE_KEY)}' has no mapping in DataMap.</div>");
                issues++;
            }
            else
            {
                body.Append($"<div>{EtlStyles.Dot("green")} Primary key " +
                            $"'{EtlStyles.Esc(pk.ATTRIBUTE_KEY)}' is mapped.</div>");
            }

            if (ctx.HasColumns)
            {
                // Mandatory columns must be mapped.
                foreach (var col in ctx.PersistedColumns)
                    if (col.IS_MANDATORY && !mapped.Contains(col.ATTRIBUTE_KEY))
                    {
                        body.Append($"<div>{EtlStyles.Badge("err", "REQ")} Mandatory column " +
                                    $"'{EtlStyles.Esc(col.ATTRIBUTE_KEY)}' has no mapping.</div>");
                        issues++;
                    }

                // Orphan mappings: DataMap target with no schema column.
                var schema = new HashSet<string>(
                    ctx.Columns.Select(c => c.ATTRIBUTE_KEY), StringComparer.OrdinalIgnoreCase);
                foreach (var k in mapped)
                    if (!schema.Contains(k))
                    {
                        body.Append($"<div>{EtlStyles.Badge("warn", "ORPHAN")} Mapping " +
                                    $"'{EtlStyles.Esc(k)}' has no matching schema column.</div>");
                        issues++;
                    }
            }
            else
            {
                body.Append($"<div>{EtlStyles.Badge("err", "EMPTY")} No columns defined in schema.</div>");
                issues++;
            }

            if (issues == 0)
                body.Append($"<div>{EtlStyles.Dot("green")} All static checks passed. Ready to sync.</div>");

            body.Append(EtlStyles.KvBegin());
            body.Append(EtlStyles.Kv("Sources", (ctx.Sources?.Count ?? 0).ToString()));
            body.Append(EtlStyles.Kv("Columns", (ctx.HasColumns ? ctx.Columns.Count : 0).ToString()));
            body.Append(EtlStyles.Kv("Mappings", mapped.Count.ToString()));
            body.Append(EtlStyles.KvEnd());

            sb.Append(EtlStyles.Section("preflight", "Pre-flight Checks", body.ToString(), count: issues));
            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // STAGE TRACE (C3) — the selected run's recorded events, grouped
        // into logical pipeline stages, each expandable to its events.
        // Reads events ONLY (no re-detection); event type via the canonical
        // PipelineEventType taxonomy.
        // ════════════════════════════════════════════════════════════

        private sealed class Stage
        {
            public readonly string Title;
            public readonly string Id;
            public readonly PipelineEventType[] Types;
            public Stage(string title, string id, PipelineEventType[] types)
            { Title = title; Id = id; Types = types; }
        }

        // Ordered by pipeline flow. Every PipelineEventType (except Unknown) belongs to exactly one stage.
        private static readonly Stage[] Stages =
        {
            new Stage("Source & Access", "st_src", new[]
            {
                PipelineEventType.SyncStart, PipelineEventType.SyncSkip,
                PipelineEventType.AccessBlocked, PipelineEventType.AccessTeaser, PipelineEventType.RegionBlocked
            }),
            new Stage("Schema", "st_schema", new[]
            {
                PipelineEventType.SchemaDrift, PipelineEventType.SchemaCreate, PipelineEventType.SchemaDrop
            }),
            new Stage("Mapping", "st_map", new[]
            {
                PipelineEventType.MapResolve, PipelineEventType.MapFail, PipelineEventType.MapConstant,
                PipelineEventType.MapContext, PipelineEventType.MapFormula
            }),
            new Stage("Transform", "st_tx", new[]
            {
                PipelineEventType.Transform, PipelineEventType.TransformFail, PipelineEventType.TransformStep
            }),
            new Stage("Type Conversion", "st_type", new[]
            {
                PipelineEventType.TypeConvert, PipelineEventType.TypeConvertFail
            }),
            new Stage("Null Handling & Drops", "st_null", new[]
            {
                PipelineEventType.DefaultUsed, PipelineEventType.NullStored,
                PipelineEventType.RowDrop, PipelineEventType.RowSkip
            }),
            new Stage("Presets", "st_preset", new[]
            {
                PipelineEventType.PresetOk, PipelineEventType.PresetFail, PipelineEventType.PresetMissing
            }),
            new Stage("Validation", "st_valid", new[]
            {
                PipelineEventType.Validate, PipelineEventType.ValidateWarn, PipelineEventType.ValidateFail
            }),
            new Stage("Cross-reference", "st_xref", new[]
            {
                PipelineEventType.OrphanColumn, PipelineEventType.OrphanSource,
                PipelineEventType.NoMapping, PipelineEventType.DuplicateKey
            }),
            new Stage("Ingest & Finish", "st_ingest", new[]
            {
                PipelineEventType.Ingest, PipelineEventType.SyncEnd,
                PipelineEventType.Error, PipelineEventType.Warning, PipelineEventType.Info
            }),
        };

        /// <summary>Loads + parses the selected run's events once, shared by the stage trace and the
        /// column lineage (one DB round-trip).</summary>
        private static List<Evt> LoadRunEvents(PipelineLogger pipeLog, string sessionId)
        {
            var evts = new List<Evt>();
            var dt = pipeLog?.GetSessionEvents(sessionId);
            if (dt == null) return evts;
            foreach (DataRow r in dt.Rows)
                evts.Add(new Evt
                {
                    Type = PipelineEventTypes.FromToken(r["EVENT_TYPE"]?.ToString()),
                    TypeToken = r["EVENT_TYPE"]?.ToString() ?? "",
                    Severity = Col(r, "SEVERITY"),
                    Message = Col(r, "MESSAGE"),
                    ColumnKey = Col(r, "COLUMN_KEY"),
                    RawValue = Col(r, "RAW_VALUE"),
                    ResolvedValue = Col(r, "RESOLVED_VALUE"),
                    Details = Col(r, "DETAILS_JSON"),
                    RowCount = r.Table.Columns.Contains("ROW_COUNT") && r["ROW_COUNT"] != DBNull.Value
                        ? Convert.ToInt32(r["ROW_COUNT"]) : (int?)null
                });
            return evts;
        }

        private static string BuildStageTrace(List<Evt> evts)
        {
            if (evts == null || evts.Count == 0) return "";

            var sb = new StringBuilder();
            sb.Append("<h2 style='margin:14px 0 6px 0;font-size:13px;font-weight:600'>Stage Trace " +
                      $"<span style='color:#707070;font-weight:400'>({evts.Count} events)</span></h2>");

            foreach (var stage in Stages)
            {
                var stageEvts = evts.Where(e => Array.IndexOf(stage.Types, e.Type) >= 0).ToList();
                if (stageEvts.Count == 0) continue;

                bool hasErr = stageEvts.Any(e => EtlStyles.SevCss(e.Severity) == "error");
                bool hasWarn = stageEvts.Any(e => EtlStyles.SevCss(e.Severity) == "warning");
                string flag = hasErr ? " " + EtlStyles.Badge("err", "!")
                            : hasWarn ? " " + EtlStyles.Badge("warn", "!") : "";

                var body = new StringBuilder();
                foreach (var e in stageEvts) body.Append(RenderEventRow(e));

                // Collapse clean stages; expand any stage that recorded a warning/error.
                sb.Append(EtlStyles.Section(stage.Id, stage.Title + flag, body.ToString(),
                    count: stageEvts.Count, collapsed: !(hasErr || hasWarn)));
            }
            return sb.ToString();
        }

        private static string RenderEventRow(Evt e)
        {
            var sb = new StringBuilder();
            sb.Append("<div style='padding:4px 0;border-bottom:1px solid #F0F0F0'>");
            sb.Append(EtlStyles.Badge(EtlStyles.SevBadgeStyle(e.Severity), e.TypeToken));
            if (!string.IsNullOrEmpty(e.ColumnKey)) sb.Append(" " + EtlStyles.Badge("type", e.ColumnKey));
            sb.Append($" {EtlStyles.Esc(EtlStyles.Tr(e.Message, 160))}");

            if (!string.IsNullOrEmpty(e.RawValue) || !string.IsNullOrEmpty(e.ResolvedValue))
            {
                sb.Append("<div style='font-family:Consolas,monospace;font-size:10px;color:#0078D4;margin-left:4px'>");
                if (!string.IsNullOrEmpty(e.RawValue)) sb.Append($"\"{EtlStyles.Esc(EtlStyles.Tr(e.RawValue, 60))}\"");
                if (!string.IsNullOrEmpty(e.ResolvedValue)) sb.Append($" &#8594; \"{EtlStyles.Esc(EtlStyles.Tr(e.ResolvedValue, 60))}\"");
                sb.Append("</div>");
            }
            if (!string.IsNullOrEmpty(e.Details))
                sb.Append($"<div style='font-family:Consolas,monospace;font-size:10px;color:#909090;margin-left:4px'>" +
                          $"{EtlStyles.Esc(EtlStyles.Tr(e.Details, 160))}</div>");

            sb.Append("</div>");
            return sb.ToString();
        }

        private static string Col(DataRow r, string name) =>
            r.Table.Columns.Contains(name) && r[name] != DBNull.Value ? r[name].ToString() : null;

        // ════════════════════════════════════════════════════════════
        // COLUMN LINEAGE (C4) — per-column story of the selected run,
        // aggregated from the SAME events (by COLUMN_KEY). Reads events
        // only; no metadata re-derivation.
        // ════════════════════════════════════════════════════════════

        private sealed class ColLineage
        {
            public string Column;
            public bool Mapped;
            public bool MapFailed;
            public string MappedFrom;
            public bool Transformed;
            public int TransformFails;
            public int Defaults;
            public int Issues;     // warn/error events touching this column
        }

        private static string BuildColumnLineage(List<Evt> events)
        {
            var map = new Dictionary<string, ColLineage>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in events)
            {
                if (string.IsNullOrEmpty(e.ColumnKey)) continue;
                if (!map.TryGetValue(e.ColumnKey, out var c))
                {
                    c = new ColLineage { Column = e.ColumnKey };
                    map[e.ColumnKey] = c;
                }

                switch (e.Type)
                {
                    case PipelineEventType.MapResolve:
                    case PipelineEventType.MapContext:
                    case PipelineEventType.MapFormula:
                        c.Mapped = true;
                        if (c.MappedFrom == null) c.MappedFrom = e.ResolvedValue ?? e.RawValue;
                        break;
                    case PipelineEventType.MapConstant:
                        c.Mapped = true;
                        if (c.MappedFrom == null) c.MappedFrom = "=" + (e.ResolvedValue ?? "");
                        break;
                    case PipelineEventType.MapFail: c.MapFailed = true; break;
                    case PipelineEventType.Transform: c.Transformed = true; break;
                    case PipelineEventType.TransformFail: c.TransformFails++; break;
                    case PipelineEventType.DefaultUsed: c.Defaults += e.RowCount ?? 1; break;
                }

                string css = EtlStyles.SevCss(e.Severity);
                if (css == "error" || css == "warning") c.Issues++;
            }

            if (map.Count == 0) return "";

            var headers = new[] { "Column", "Source", "Transform", "Defaults", "Issues" };
            var rows = new List<string[]>();
            foreach (var c in map.Values.OrderBy(x => x.Column))
            {
                string source = c.Mapped
                    ? EtlStyles.Esc(EtlStyles.Tr(c.MappedFrom ?? "mapped", 28))
                    : c.MapFailed ? EtlStyles.Badge("warn", "UNMAPPED") : "--";

                string tx = c.Transformed
                    ? (c.TransformFails > 0 ? EtlStyles.Badge("warn", $"{c.TransformFails} fail")
                                            : EtlStyles.Badge("ok", "applied"))
                    : (c.TransformFails > 0 ? EtlStyles.Badge("warn", $"{c.TransformFails} fail") : "--");

                // c.Issues already counts every warn/error event on the column (incl. transform /
                // type-convert / map fails) — don't re-add the typed tallies or it double-counts.
                string issues = c.Issues > 0
                    ? EtlStyles.Badge("err", c.Issues.ToString())
                    : "<span style='color:#107C10'>0</span>";

                rows.Add(new[]
                {
                    $"<strong>{EtlStyles.Esc(c.Column)}</strong>",
                    source,
                    tx,
                    c.Defaults > 0 ? c.Defaults.ToString() : "--",
                    issues
                });
            }

            return EtlStyles.Section("lineage", "Column Lineage",
                EtlStyles.DataTable(headers, rows), count: map.Count, collapsed: true);
        }

        private sealed class Evt
        {
            public PipelineEventType Type;
            public string TypeToken;
            public string Severity;
            public string Message;
            public string ColumnKey;
            public string RawValue;
            public string ResolvedValue;
            public string Details;
            public int? RowCount;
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
