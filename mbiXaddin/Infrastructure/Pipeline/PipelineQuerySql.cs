namespace mbiXaddin.Infrastructure.Pipeline
{
    /// <summary>
    /// Single source of truth for the forensic-trace READ queries over <c>_SYS_PIPELINE_LOG</c> —
    /// the read-side sibling of <see cref="AlertSql"/>. Dependency-free string builders so the exact
    /// SQL can be unit-tested against a temp SQLite (tests/PipelineDb.Tests).
    ///
    /// Observability rebuild (grand plan, phase R): these back per-session reads (events + severity
    /// summary) and the latest-session resolver, so any run — not only the latest — can be loaded by id
    /// (run selection / run-vs-run comparison). The session-boundary marker is taken from the canonical
    /// <see cref="PipelineEventType"/> taxonomy (not a duplicated literal) so the token can never drift.
    /// </summary>
    public static class PipelineQuerySql
    {
        public const string Table = "_SYS_PIPELINE_LOG";

        /// <summary>The session-boundary marker: every sync run opens with exactly one SyncStart row
        /// whose CREATED_AT orders the runs. Sourced from the canonical taxonomy (DRY, no drift).</summary>
        private static readonly string SyncStartToken =
            PipelineEventTypes.ToToken(PipelineEventType.SyncStart);

        /// <summary>The success-completion marker (a run that ended cleanly logs one SyncEnd; a crashed
        /// run logs an Error instead). Used by the history aggregate to flag completed runs.</summary>
        private static readonly string SyncEndToken =
            PipelineEventTypes.ToToken(PipelineEventType.SyncEnd);

        /// <summary>Which scope the latest-session lookup filters on. Constrained to the two legitimate
        /// scopes so the column name is never caller-controlled (no injection surface).</summary>
        public enum Scope { Entity, Source }

        private static string Col(Scope scope) => scope == Scope.Entity ? "ENTITY_KEY" : "SOURCE_KEY";

        /// <summary>Latest SESSION_ID for an entity/source: the SyncStart row with the newest CREATED_AT.
        /// Parameter: <c>@key</c>.</summary>
        public static string LatestSessionIdSql(Scope scope) =>
$@"SELECT SESSION_ID FROM [{Table}]
 WHERE {Col(scope)} = @key AND EVENT_TYPE = '{SyncStartToken}'
 ORDER BY CREATED_AT DESC LIMIT 1;";

        /// <summary>All events of one session, in insertion order. Parameter: <c>@session</c>.
        /// Includes DETAILS_JSON (row index / transform chain / error detail) for the stage-trace
        /// drill-in; existing readers access columns by name, so the extra column is harmless.</summary>
        public static string SessionEventsSql() =>
$@"SELECT EVENT_TYPE, SEVERITY, MESSAGE, COLUMN_KEY, RAW_VALUE,
        RESOLVED_VALUE, DETAILS_JSON, ROW_COUNT, DURATION_MS, CREATED_AT
   FROM [{Table}]
  WHERE SESSION_ID = @session
  ORDER BY LOG_ID;";

        /// <summary>Severity → count for one session. Parameter: <c>@session</c>.</summary>
        public static string SessionSummarySql() =>
$@"SELECT SEVERITY, COUNT(*) AS CNT FROM [{Table}]
  WHERE SESSION_ID = @session
  GROUP BY SEVERITY;";

        /// <summary>
        /// One row per run for an entity (newest first), for the run-history strip + run selection: start
        /// time, run duration, row count, severity tallies, total events, and whether it completed. The
        /// severity tokens are the stored _SYS_PIPELINE_LOG vocabulary (INFO/WARN/ERROR/CRITICAL = the
        /// PipelineSeverity constants); embedded as SQL literals to keep this builder dependency-free.
        /// Parameter: <c>@key</c> (ENTITY_KEY). <paramref name="limit"/> is an int (no injection surface).
        /// </summary>
        public static string SessionHistorySql(int limit) =>
$@"SELECT SESSION_ID,
        MIN(CREATED_AT)  AS STARTED_AT,
        MAX(DURATION_MS) AS DURATION_MS,
        MAX(ROW_COUNT)   AS ROW_COUNT,
        SUM(CASE WHEN SEVERITY = 'INFO' THEN 1 ELSE 0 END) AS INFO_CNT,
        SUM(CASE WHEN SEVERITY = 'WARN' THEN 1 ELSE 0 END) AS WARN_CNT,
        SUM(CASE WHEN SEVERITY IN ('ERROR','CRITICAL') THEN 1 ELSE 0 END) AS ERROR_CNT,
        COUNT(*) AS TOTAL_CNT,
        MAX(CASE WHEN EVENT_TYPE = '{SyncEndToken}' THEN 1 ELSE 0 END) AS ENDED
   FROM [{Table}]
  WHERE ENTITY_KEY = @key
  GROUP BY SESSION_ID
  ORDER BY STARTED_AT DESC
  LIMIT {(limit > 0 ? limit : 20)};";

        /// <summary>The full forensic column set returned by the faceted explorer query — a superset of
        /// what the old GetRecentLog returned, adding RAW/RESOLVED + DETAILS_JSON for row-detail drill-in.
        /// Kept as a named constant so the projection is a single contract.</summary>
        public const string LogColumns =
            "LOG_ID, CREATED_AT, ENTITY_KEY, SOURCE_KEY, EVENT_TYPE, SEVERITY, " +
            "COLUMN_KEY, MESSAGE, RAW_VALUE, RESOLVED_VALUE, DETAILS_JSON, ROW_COUNT, DURATION_MS";

        /// <summary>
        /// Faceted forensic query over the whole trace for the Log explorer — generalizes the old
        /// GetRecentLog / GetRecentIssues. Each facet flag adds an AND on its parameter (so the column
        /// names are never caller-controlled); only the bound values come from the user. Parameters
        /// (bound only when the matching flag is true): <c>@entity, @source, @type, @severity</c>.
        /// <paramref name="sinceDays"/> and <paramref name="limit"/> are ints (no injection surface);
        /// sinceDays &lt;= 0 means no time window. Newest first.
        /// </summary>
        public static string QueryLogSql(bool byEntity, bool bySource, bool byType, bool bySeverity,
            int sinceDays, int limit)
        {
            var where = new System.Text.StringBuilder("1=1");
            if (byEntity)   where.Append(" AND ENTITY_KEY = @entity");
            if (bySource)   where.Append(" AND SOURCE_KEY = @source");
            if (byType)     where.Append(" AND EVENT_TYPE = @type");
            if (bySeverity) where.Append(" AND SEVERITY = @severity");
            if (sinceDays > 0) where.Append($" AND CREATED_AT >= datetime('now', '-{sinceDays} days')");

            return
$@"SELECT {LogColumns}
   FROM [{Table}]
  WHERE {where}
  ORDER BY LOG_ID DESC
  LIMIT {(limit > 0 ? limit : 500)};";
        }
    }
}
