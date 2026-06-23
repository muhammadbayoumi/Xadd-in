/* ========================================================================================================
 * FILE: EtlLogBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Builds the Log View HTML — reports, persistent alerts, timeline, coverage, and DB health.
 *
 * STRUCTURE (each section = one method, independently editable):
 *   Build()                — assembles all sections
 *   BuildStats()           — quick stats bar (info, warn, error, critical, duration, rows)
 *   BuildPersistentAlerts()— unresolved alerts that survive across syncs
 *   BuildIssues()          — current session warnings and errors
 *   BuildCoverage()        — mapped vs unmapped vs orphan columns
 *   BuildTimeline()        — chronological event timeline
 *   BuildDbHealth()        — local SQLite table status, row count, schema hash, drift
 *   BuildSourceComparison()— side-by-side source sync results (if multiple sources)
 *
 * DATA SOURCES:
 *   TableMetadataContext  — definition, columns, sources, maps
 *   LocalDbManager        — sync states, table existence, row count
 *   PipelineLogger        — session events, persistent alerts, session summary
 *
 * DESIGN RULES:
 *   - No emoji — uses Dot(), Badge(), CSS icons
 *   - All sections collapsible via Section()
 *   - Persistent Alerts always visible (not collapsed)
 *   - DB Health moved here from EtlInfoBuilder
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
    public static class EtlLogBuilder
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
                    "Select an entity to view its logs.");

            var sb = new StringBuilder(4096);

            // Header
            sb.Append($"<h1><span class='accent'>{EtlStyles.Esc(ctx.EntityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>Sync Report &mdash; {EtlStyles.Esc(ctx.DisplayName ?? ctx.EntityKey)}</div>");

            sb.Append(BuildBody(ctx, db, pipeLog, includeStats: true));

            return sb.ToString();
        }

        /// <summary>
        /// The Sync-Report content WITHOUT the page header. <paramref name="includeStats"/> lets the
        /// merged Run view (P8.2) drop the duplicate stats row (the Flow body already leads with stats).
        /// </summary>
        public static string BuildBody(
            TableMetadataContext ctx,
            LocalDbManager db,
            PipelineLogger pipeLog,
            bool includeStats = true,
            DataTable preloadedEvents = null)
        {
            var evts = LoadEvents(ctx.EntityKey, pipeLog, preloadedEvents);

            var sb = new StringBuilder(4096);

            // Stats
            if (includeStats)
            {
                var summary = pipeLog?.GetLastSessionSummary(ctx.EntityKey)
                    ?? new Dictionary<string, int>();
                sb.Append(BuildStats(evts, summary));
            }

            // Persistent Alerts (always visible — not collapsed)
            sb.Append(BuildPersistentAlerts(ctx.EntityKey, pipeLog));

            // Issues
            sb.Append(BuildIssues(evts));

            // Coverage
            sb.Append(BuildCoverage(ctx));

            // Source Comparison
            sb.Append(BuildSourceComparison(ctx, db));

            // Timeline
            sb.Append(BuildTimeline(evts));

            // DB Health
            sb.Append(BuildDbHealth(ctx, db));

            // H. Diagnostics (deep checks)
            sb.Append(BuildDiagnostics(ctx, db));

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // A. QUICK STATS
        // ════════════════════════════════════════════════════════════

        private static string BuildStats(List<Evt> evts, Dictionary<string, int> summary)
        {
            int ni = GetCount(summary, PipelineSeverity.Info);
            int nw = GetCount(summary, PipelineSeverity.Warn);
            int ne = GetCount(summary, PipelineSeverity.Error);
            int nc = GetCount(summary, PipelineSeverity.Critical);
            var end = evts.LastOrDefault(e => e.Type == PipelineEvent.SyncEnd);

            if (evts.Count == 0)
            {
                return EtlStyles.Alert("info", "No Events",
                    "No pipeline events recorded yet. Run a sync to see the report.");
            }

            return EtlStyles.StatsRow(
                EtlStyles.Stat(ni.ToString(), "Info", ni > 0 ? "green" : ""),
                EtlStyles.Stat(nw.ToString(), "Warn", nw > 0 ? "amber" : ""),
                EtlStyles.Stat(ne.ToString(), "Error", ne > 0 ? "red" : ""),
                EtlStyles.Stat(nc.ToString(), "Critical", nc > 0 ? "red" : ""),
                EtlStyles.Stat(
                    end?.DurationMs != null ? $"{end.DurationMs}ms" : "--", "Duration", ""),
                EtlStyles.Stat(
                    end?.RowCount?.ToString() ?? "--", "Rows",
                    (end?.RowCount ?? 0) > 0 ? "green" : "")
            );
        }

        // ════════════════════════════════════════════════════════════
        // B. PERSISTENT ALERTS
        // ════════════════════════════════════════════════════════════

        private static string BuildPersistentAlerts(string entityKey, PipelineLogger pipeLog)
        {
            var alerts = pipeLog?.GetPersistentAlerts(entityKey);
            if (alerts == null || alerts.Rows.Count == 0) return "";

            var body = new StringBuilder();

            int errors = 0, warnings = 0;

            foreach (DataRow row in alerts.Rows)
            {
                string severity = row["SEVERITY"]?.ToString() ?? "WARNING";
                string message = row["MESSAGE"]?.ToString() ?? "";
                string alertType = row["ALERT_TYPE"]?.ToString() ?? "";
                string firstSeen = row["FIRST_SEEN"]?.ToString() ?? "";
                int occurrence = row["OCCURRENCE"] != DBNull.Value
                    ? Convert.ToInt32(row["OCCURRENCE"]) : 1;

                // Use SeverityMapper so CRITICAL is correctly classified as
                // an error (the previous direct comparison `severity == "ERROR"`
                // mis-bucketed CRITICAL alerts as warnings).
                string cls = SeverityMapper.ToCssClass(severity);
                string since = EtlStyles.RelativeDate(firstSeen);

                // Type badge — look up the descriptor in AlertCatalog instead
                // of switching on string. Adding a new alert type now only
                // requires adding it to AlertCatalog (single source of truth);
                // this builder picks it up automatically.
                //
                // For unknown alert types (legacy rows from before AlertCatalog
                // existed, or producers that bypass the catalog), fall back to
                // a skip-styled badge displaying the raw alertType string —
                // this matches the original switch's default behavior and
                // gives developers visibility into what was logged.
                AlertDescriptor descriptor = AlertCatalog.GetByType(alertType);
                string typeBadge = descriptor != null
                    ? EtlStyles.Badge(descriptor.BadgeStyle, descriptor.BadgeText)
                    : EtlStyles.Badge("skip", alertType);

                body.Append($"<div class='persistent-alert {cls}'>");
                body.Append($"<span class='pa-dot'></span> {typeBadge} {EtlStyles.Esc(EtlStyles.Tr(message, 100))}");
                if (occurrence > 1)
                    body.Append($" {EtlStyles.Badge("skip", $"x{occurrence}")}");
                body.Append($"<span class='since'>Since {EtlStyles.Esc(since)}</span>");
                body.Append("</div>");

                if (SeverityMapper.IsErrorLevel(severity)) errors++; else warnings++;
            }

            // Summary line
            var summaryParts = new List<string>();
            if (errors > 0) summaryParts.Add($"{errors} error(s)");
            if (warnings > 0) summaryParts.Add($"{warnings} warning(s)");
            string summaryText = $"These alerts persist until the underlying issue is resolved. " +
                                 $"Currently: {string.Join(", ", summaryParts)}.";

            body.Append(EtlStyles.InfoHint(summaryText));

            // Not collapsed — always visible
            return EtlStyles.Section("pa", "Persistent Alerts",
                body.ToString(), count: alerts.Rows.Count);
        }

        // ════════════════════════════════════════════════════════════
        // C. ISSUES (current session)
        // ════════════════════════════════════════════════════════════

        private static string BuildIssues(List<Evt> evts)
        {
            var issues = evts.Where(e =>
                e.Severity == PipelineSeverity.Warn ||
                e.Severity == PipelineSeverity.Error ||
                e.Severity == PipelineSeverity.Critical).ToList();

            if (issues.Count == 0) return "";

            var body = new StringBuilder();

            foreach (var e in issues)
            {
                string cls = (e.Severity == PipelineSeverity.Error || e.Severity == PipelineSeverity.Critical)
                    ? "error" : "warning";

                var item = new StringBuilder();
                item.Append(EtlStyles.KvBegin());
                item.Append(EtlStyles.Kv("Event", EtlStyles.Badge(
                    cls == "error" ? "err" : "warn", e.Type)));

                if (!string.IsNullOrEmpty(e.ColumnKey))
                    item.Append(EtlStyles.Kv("Column", EtlStyles.Badge("type", e.ColumnKey)));

                item.Append(EtlStyles.Kv("Message", EtlStyles.Esc(EtlStyles.Tr(e.Message, 120))));

                if (!string.IsNullOrEmpty(e.RawValue))
                    item.Append(EtlStyles.Kv("Raw Value",
                        $"<span style='font-family:Consolas;font-size:10px'>\"{EtlStyles.Esc(EtlStyles.Tr(e.RawValue, 50))}\"</span>"));

                if (!string.IsNullOrEmpty(e.ResolvedValue))
                    item.Append(EtlStyles.Kv("Resolved",
                        $"<span style='font-family:Consolas;font-size:10px'>\"{EtlStyles.Esc(EtlStyles.Tr(e.ResolvedValue, 50))}\"</span>"));

                item.Append(EtlStyles.KvEnd());

                body.Append(EtlStyles.Card(cls, item.ToString()));
            }

            return EtlStyles.Section("issues", "Issues", body.ToString(),
                count: issues.Count);
        }

        // ════════════════════════════════════════════════════════════
        // D. COVERAGE MAP
        // ════════════════════════════════════════════════════════════

        private static string BuildCoverage(TableMetadataContext ctx)
        {
            if (!ctx.HasColumns) return "";

            // Collect mappings
            var mappedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ctx.Maps != null)
                foreach (var kv in ctx.Maps)
                    if (kv.Value != null)
                        foreach (var map in kv.Value)
                            mappedKeys.Add(map.TARGET_ATTRIBUTE_KEY);

            // Schema keys
            var schemaKeys = new HashSet<string>(
                ctx.Columns.Select(c => c.ATTRIBUTE_KEY), StringComparer.OrdinalIgnoreCase);

            // Orphans
            var orphans = mappedKeys.Where(k => !schemaKeys.Contains(k)).ToList();

            var allCols = ctx.PersistedColumns.ToList();
            int total = allCols.Count;
            int mapped = allCols.Count(c => mappedKeys.Contains(c.ATTRIBUTE_KEY));

            var body = new StringBuilder();

            // Progress bar
            body.Append(EtlStyles.ProgressWithLabel(mapped, total, "columns mapped"));
            body.Append("<div style='height:8px'></div>");

            // Table
            var headers = new[] { "Column", "Status", "Type", "Details" };
            var rows = new List<string[]>();

            foreach (var col in allCols.OrderBy(c => c.ORDINAL_POS))
            {
                bool isMapped = mappedKeys.Contains(col.ATTRIBUTE_KEY);
                string status, details;

                if (isMapped)
                {
                    status = EtlStyles.Badge("ok", "MAPPED");

                    // Find the mapping to show source
                    DataMapEntity map = null;
                    if (ctx.Maps != null)
                        foreach (var kv in ctx.Maps)
                            if (kv.Value != null)
                                foreach (var m in kv.Value)
                                    if (string.Equals(m.TARGET_ATTRIBUTE_KEY, col.ATTRIBUTE_KEY,
                                        StringComparison.OrdinalIgnoreCase))
                                    { map = m; break; }

                    if (map != null)
                    {
                        details = FormatMapSourceShort(map);
                        if (map.HasTransform)
                            details += $" <span style='font-family:Consolas;font-size:10px;color:#0078D4'>| {EtlStyles.Esc(EtlStyles.Tr(map.TRANSFORM_CHAIN, 20))}</span>";
                    }
                    else
                    {
                        details = "Mapped";
                    }
                }
                else
                {
                    status = col.IS_MANDATORY
                        ? EtlStyles.Badge("err", "MISSING")
                        : EtlStyles.Badge("skip", "EMPTY");
                    details = col.IS_MANDATORY
                        ? "Mandatory - rows will be rejected"
                        : "Will be NULL";
                }

                // Column name with flags
                var colName = new StringBuilder($"<strong>{EtlStyles.Esc(col.ATTRIBUTE_KEY)}</strong>");
                if (col.IS_PK) colName.Append($" {EtlStyles.Badge("pk", "PK")}");
                if (col.IS_MANDATORY) colName.Append($" {EtlStyles.Badge("req", "REQ")}");

                rows.Add(new[]
                {
                    colName.ToString(),
                    status,
                    EtlStyles.Badge("type", col.DATA_TYPE.ToString()),
                    details
                });
            }

            // Orphan mappings
            foreach (var key in orphans)
            {
                rows.Add(new[]
                {
                    $"<strong style='color:#D13438'>{EtlStyles.Esc(key)}</strong>",
                    EtlStyles.Badge("warn", "ORPHAN"),
                    "--",
                    "In DataMap but not in Schema. Ignored."
                });
            }

            body.Append(EtlStyles.DataTable(headers, rows));

            return EtlStyles.Section("cov", "Column Coverage", body.ToString(),
                count: mapped, collapsed: true);
        }

        // ════════════════════════════════════════════════════════════
        // E. SOURCE COMPARISON
        // ════════════════════════════════════════════════════════════

        private static string BuildSourceComparison(TableMetadataContext ctx, LocalDbManager db)
        {
            if (ctx.Sources == null || ctx.Sources.Count <= 1 || db == null)
                return "";

            var headers = new[] { "Source", "Status", "Rows", "Version", "Last Sync", "Duration" };
            var rows = new List<string[]>();

            // Preload states once — the loop below previously queried SQLite per source.
            Dictionary<string, SyncStateRecord> statesSnapshot = null;
            try { statesSnapshot = db.GetAllSyncStates(); }
            catch { /* leave null → fall back to per-source query inside the loop */ }

            foreach (var src in ctx.Sources)
            {
                string status = EtlStyles.Badge("skip", "NEVER");
                int rowCount = 0;
                string lastSync = "--";
                string duration = "--";

                try
                {
                    SyncStateRecord st = null;
                    if (statesSnapshot != null)
                        statesSnapshot.TryGetValue($"{ctx.EntityKey}|{src.SOURCE_KEY}", out st);
                    else
                        st = db.GetSyncState(ctx.EntityKey, src.SOURCE_KEY);

                    if (st != null)
                    {
                        status = EtlStyles.StatusBadge(st.SyncStatus);
                        rowCount = st.RowCount;
                        lastSync = st.SyncedAt?.ToLocalTime().ToString("dd MMM HH:mm") ?? "--";
                    }
                }
                catch { /* [CLEANUP] State read failure for one source should not break the comparison table — show NEVER for this row. */ }
                string dot = src.IS_ACTIVE ? EtlStyles.Dot("green") : EtlStyles.Dot("gray");
                string name = $"{dot} <strong>{EtlStyles.Esc(src.DISPLAY_LABEL ?? src.SOURCE_KEY)}</strong>";

                rows.Add(new[]
                {
                    name,
                    status,
                    EtlStyles.FormatNum(rowCount),
                    EtlStyles.Esc(src.VERSION_TAG ?? "--"),
                    lastSync,
                    duration
                });
            }

            return EtlStyles.Section("srccomp", "Source Comparison",
                EtlStyles.DataTable(headers, rows),
                count: ctx.Sources.Count, collapsed: true);
        }

        // ════════════════════════════════════════════════════════════
        // F. TIMELINE
        // ════════════════════════════════════════════════════════════

        private static string BuildTimeline(List<Evt> evts)
        {
            if (evts.Count == 0) return "";

            var body = new StringBuilder();
            body.Append("<div class='timeline'>");

            foreach (var e in evts)
            {
                string cls;
                if (e.Severity == PipelineSeverity.Error || e.Severity == PipelineSeverity.Critical)
                    cls = "error";
                else if (e.Severity == PipelineSeverity.Warn)
                    cls = "warning";
                else if (e.Type == PipelineEvent.Ingest || e.Type == PipelineEvent.PresetOk)
                    cls = "ok";
                else if (e.Type == PipelineEvent.SyncSkip)
                    cls = "skip";
                else
                    cls = "";

                // Time
                string ts = "";
                if (e.Time != null && e.Time.Length > 11)
                    ts = e.Time.Substring(11, Math.Min(8, e.Time.Length - 11));

                // Extra info
                string extra = "";
                if (e.RowCount.HasValue) extra += $" ({e.RowCount} rows)";
                if (e.DurationMs.HasValue) extra += $" [{e.DurationMs}ms]";

                body.Append(EtlStyles.TimelineItem(cls, ts, e.Type, e.Message,
                    string.IsNullOrEmpty(extra) ? null : extra,
                    e.RawValue, e.ResolvedValue));
            }

            body.Append("</div>");

            return EtlStyles.Section("tl", "Event Timeline", body.ToString(),
                count: evts.Count, collapsed: evts.Count > 20);
        }

        // ════════════════════════════════════════════════════════════
        // G. LOCAL DATABASE HEALTH
        // ════════════════════════════════════════════════════════════

        private static string BuildDbHealth(TableMetadataContext ctx, LocalDbManager db)
        {
            if (db == null) return "";

            var body = new StringBuilder();
            body.Append(EtlStyles.KvBegin());

            // Table existence
            bool exists = db.TableExists(ctx.EntityKey);
            body.Append(EtlStyles.Kv("Physical Table",
                exists
                    ? $"{EtlStyles.Dot("green")} {EtlStyles.Esc(ctx.EntityKey)}"
                    : $"{EtlStyles.Dot("red")} Does not exist",
                exists ? "ok" : "err"));

            // Row count
            if (exists)
            {
                try
                {
                    var countObj = db.ExecuteScalar($"SELECT COUNT(*) FROM [{ctx.EntityKey}];");
                    long rowCount = countObj != null ? Convert.ToInt64(countObj) : 0;
                    body.Append(EtlStyles.Kv("Row Count", EtlStyles.FormatNum(rowCount)));
                }
                catch (Exception ex)
                {
                    body.Append(EtlStyles.Kv("Row Count", $"Error: {EtlStyles.Esc(ex.Message)}", "err"));
                }
            }

            // Schema hash comparison
            var entityState = db.GetSyncState(ctx.EntityKey, "*");
            string storedHash = entityState?.SchemaHash;
            string currentHash = SqlBuilderService.BuildSchemaHash(ctx);

            string storedDisplay = storedHash != null && storedHash.Length >= 8
                ? storedHash.Substring(0, 8) : "--";
            string currentDisplay = currentHash.Length >= 8
                ? currentHash.Substring(0, 8) : currentHash;

            body.Append(EtlStyles.Kv("Stored Hash", EtlStyles.Esc(storedDisplay), "code"));
            body.Append(EtlStyles.Kv("Current Hash", EtlStyles.Esc(currentDisplay), "code"));

            bool hashMatch = string.Equals(storedHash, currentHash);
            body.Append(EtlStyles.Kv("Schema Status",
                hashMatch
                    ? $"{EtlStyles.Dot("green")} OK - no drift"
                    : $"{EtlStyles.Dot("amber")} DRIFT DETECTED",
                hashMatch ? "ok" : "warn"));

            // Sync state
            body.Append(EtlStyles.Kv("Sync Status",
                entityState != null
                    ? EtlStyles.StatusBadge(entityState.SyncStatus)
                    : "Never synced",
                entityState == null ? "muted" : ""));

            if (entityState?.SyncedAt.HasValue == true)
                body.Append(EtlStyles.Kv("Last Sync",
                    entityState.SyncedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")));

            body.Append(EtlStyles.KvEnd());

            // Hints
            if (!hashMatch)
                body.Append(EtlStyles.InfoHint("Schema has changed since last sync. Table will be rebuilt on next sync."));

            if (!exists)
                body.Append(EtlStyles.InfoHint("Table does not exist in SQLite. It will be created on next sync."));

            return EtlStyles.Section("dbh", "Local Database Health", body.ToString(),
                collapsed: exists && hashMatch);
        }


        // ════════════════════════════════════════════════════════════
        // H. DIAGNOSTICS (deep per-entity checks)
        // ════════════════════════════════════════════════════════════

        // The mandatory-value check is a full-table scan; skip it (with a note) above this row count
        // so a huge table cannot freeze the UI thread while the Diagnostics section renders.
        private const int MaxDiagnosticScanRows = 100000;

        private static string BuildDiagnostics(TableMetadataContext ctx, LocalDbManager db)
        {
            if (db == null || !db.TableExists(ctx.EntityKey)) return "";

            var body = new StringBuilder();
            int critical = 0, warnings = 0, info = 0;

            // Acquire the physical column set and the row count ONCE — Check 1 and the mandatory-null
            // check both used to PRAGMA the table separately, and the row count was a third query.
            var dbCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var pragma = db.ExecuteDataTable($"PRAGMA table_info([{ctx.EntityKey}]);");
                if (pragma != null)
                    foreach (DataRow r in pragma.Rows) dbCols.Add(r["name"].ToString());
            }
            catch { /* [CLEANUP] best-effort — the checks below degrade gracefully on an empty set. */ }

            long rowCount = -1;
            try
            {
                var countObj = db.ExecuteScalar($"SELECT COUNT(*) FROM [{ctx.EntityKey}];");
                rowCount = countObj != null ? Convert.ToInt64(countObj) : 0;
            }
            catch { /* leave -1 = unknown */ }

            // ── Check 1: Column-level schema drift ──
            if (dbCols.Count > 0 && ctx.HasColumns)
            {
                // Missing in DB (metadata has it, DB doesn't)
                var missing = ctx.PersistedColumns
                    .Where(c => !dbCols.Contains(c.ATTRIBUTE_KEY))
                    .Select(c => c.ATTRIBUTE_KEY)
                    .ToList();

                if (missing.Count > 0)
                {
                    var item = new StringBuilder();
                    item.Append($"{EtlStyles.Badge("err", $"{missing.Count} MISSING")} ");
                    item.Append("Columns defined in metadata but missing in SQLite:");
                    item.Append("<div style='margin:4px 0 4px 12px;font-size:11px'>");
                    foreach (var col in missing)
                        item.Append($"{EtlStyles.Dot("red")} {EtlStyles.Esc(col)}<br/>");
                    item.Append("</div>");
                    body.Append(EtlStyles.Card("error", item.ToString()));
                    critical++;
                }

                // Extra in DB (DB has it, metadata doesn't)
                var metaKeys = new HashSet<string>(
                    ctx.Columns.Select(c => c.ATTRIBUTE_KEY),
                    StringComparer.OrdinalIgnoreCase);

                var extra = dbCols.Where(c => !metaKeys.Contains(c)).ToList();
                if (extra.Count > 0)
                {
                    var item = new StringBuilder();
                    item.Append($"{EtlStyles.Badge("skip", $"{extra.Count} EXTRA")} ");
                    item.Append("Columns in SQLite but not in current metadata:");
                    item.Append("<div style='margin:4px 0 4px 12px;font-size:11px'>");
                    foreach (var col in extra)
                        item.Append($"{EtlStyles.Dot("gray")} {EtlStyles.Esc(col)}<br/>");
                    item.Append("</div>");
                    body.Append(EtlStyles.Card("muted", item.ToString()));
                    info++;
                }

                if (missing.Count == 0 && extra.Count == 0)
                    body.Append($"<div>{EtlStyles.Dot("green")} Column structure matches metadata perfectly.</div>");
            }

            // ── Check 2: Empty table ──
            if (rowCount == 0)
            {
                body.Append(EtlStyles.Card("warning",
                    $"{EtlStyles.Badge("warn", "EMPTY")} Table exists but contains 0 rows. " +
                    "Check source data, validation rules, and license/region filters."));
                warnings++;
            }

            // ── Check 3: NULL values in mandatory columns (full-table scan — guarded for big tables) ──
            if (ctx.HasColumns && dbCols.Count > 0 && rowCount > 0)
            {
                if (rowCount > MaxDiagnosticScanRows)
                {
                    body.Append(EtlStyles.InfoHint(
                        $"Mandatory-value scan skipped for performance ({rowCount:N0} rows > {MaxDiagnosticScanRows:N0})."));
                }
                else
                {
                    try
                    {
                        var mandatoryCols = ctx.Columns
                            .Where(c => c.IS_MANDATORY && dbCols.Contains(c.ATTRIBUTE_KEY))
                            .ToList();

                        if (mandatoryCols.Count > 0)
                        {
                            var checks = mandatoryCols.Select(c =>
                                $"SUM(CASE WHEN [{c.ATTRIBUTE_KEY}] IS NULL " +
                                $"OR CAST([{c.ATTRIBUTE_KEY}] AS TEXT) = '' THEN 1 ELSE 0 END) AS [{c.ATTRIBUTE_KEY}]");

                            string sql = $"SELECT {string.Join(", ", checks)} FROM [{ctx.EntityKey}];";
                            var result = db.ExecuteDataTable(sql);

                            if (result != null && result.Rows.Count > 0)
                            {
                                var row = result.Rows[0];
                                var violations = new List<string>();

                                foreach (var col in mandatoryCols)
                                {
                                    if (!result.Columns.Contains(col.ATTRIBUTE_KEY)) continue;
                                    var val = row[col.ATTRIBUTE_KEY];
                                    long nullCount = val == DBNull.Value ? 0 : Convert.ToInt64(val);
                                    if (nullCount > 0)
                                        violations.Add(
                                            $"<tr><td class='k'>{EtlStyles.Esc(col.ATTRIBUTE_KEY)}</td>" +
                                            $"<td class='v err'>{nullCount} empty row(s)</td></tr>");
                                }

                                if (violations.Count > 0)
                                {
                                    var item = new StringBuilder();
                                    item.Append($"{EtlStyles.Badge("err", "DATA QUALITY")} ");
                                    item.Append("Mandatory columns with empty values:");
                                    item.Append("<table class='kv-table' style='margin-top:4px'>");
                                    foreach (var v in violations) item.Append(v);
                                    item.Append("</table>");
                                    body.Append(EtlStyles.Card("error", item.ToString()));
                                    critical++;
                                }
                                else
                                {
                                    body.Append($"<div>{EtlStyles.Dot("green")} All mandatory columns have values in every row.</div>");
                                }
                            }
                        }
                    }
                    catch { /* [CLEANUP] Mandatory-null check is diagnostic — skip silently if SQL fails. */ }
                }
            }

            // ── Summary ──
            if (critical == 0 && warnings == 0 && info == 0)
            {
                body.Insert(0, $"<div style='margin-bottom:8px'>{EtlStyles.Dot("green")} " +
                    "<strong>All diagnostics passed.</strong> No issues detected.</div>");
            }
            else
            {
                var parts = new List<string>();
                if (critical > 0) parts.Add($"{critical} critical");
                if (warnings > 0) parts.Add($"{warnings} warning(s)");
                if (info > 0) parts.Add($"{info} info");
                body.Insert(0, $"<div style='margin-bottom:8px'>" +
                    $"{(critical > 0 ? EtlStyles.Dot("red") : EtlStyles.Dot("amber"))} " +
                    $"<strong>{string.Join(", ", parts)}</strong></div>");
            }

            bool hasIssues = critical > 0 || warnings > 0;
            return EtlStyles.Section("diag", "Diagnostics", body.ToString(),
                collapsed: !hasIssues);
        }
        // ════════════════════════════════════════════════════════════
        // DATA LOADING
        // ════════════════════════════════════════════════════════════

        private static List<Evt> LoadEvents(string entityKey, PipelineLogger pipeLog, DataTable preloaded = null)
        {
            var result = new List<Evt>();

            try
            {
                var dt = preloaded ?? pipeLog?.GetLastSessionEvents(entityKey);
                if (dt == null) return result;

                foreach (DataRow row in dt.Rows)
                {
                    result.Add(new Evt
                    {
                        Type = row["EVENT_TYPE"]?.ToString() ?? "",
                        Severity = row["SEVERITY"]?.ToString() ?? PipelineSeverity.Info,
                        Message = row["MESSAGE"]?.ToString() ?? "",
                        ColumnKey = row["COLUMN_KEY"] != DBNull.Value ? row["COLUMN_KEY"]?.ToString() : null,
                        RawValue = row["RAW_VALUE"] != DBNull.Value ? row["RAW_VALUE"]?.ToString() : null,
                        ResolvedValue = row["RESOLVED_VALUE"] != DBNull.Value ? row["RESOLVED_VALUE"]?.ToString() : null,
                        RowCount = row["ROW_COUNT"] != DBNull.Value ? Convert.ToInt32(row["ROW_COUNT"]) : (int?)null,
                        DurationMs = row["DURATION_MS"] != DBNull.Value ? Convert.ToInt32(row["DURATION_MS"]) : (int?)null,
                        Time = row["CREATED_AT"]?.ToString() ?? ""
                    });
                }
            }
            catch { /* [CLEANUP] Event list read failure returns whatever was accumulated — UI handles empty list gracefully. */ }
            return result;
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static int GetCount(Dictionary<string, int> summary, string key) =>
            summary != null && summary.ContainsKey(key) ? summary[key] : 0;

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
                    return $"[{EtlStyles.Esc(map.SOURCE_EXPRESSION)}]";
                default:
                    return EtlStyles.Esc(map.SOURCE_TYPE.ToString());
            }
        }

        // ════════════════════════════════════════════════════════════
        // DATA MODEL
        // ════════════════════════════════════════════════════════════

        private sealed class Evt
        {
            public string Type;
            public string Severity;
            public string Message;
            public string ColumnKey;
            public string RawValue;
            public string ResolvedValue;
            public int? RowCount;
            public int? DurationMs;
            public string Time;
        }
    }
}