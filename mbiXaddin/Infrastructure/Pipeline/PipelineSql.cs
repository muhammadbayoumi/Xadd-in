// PipelineSql.cs — single source of truth for the pipeline's raw SQL, write side and read side:
//   • AlertSql          — dedup/upsert SQL for _SYS_PERSISTENT_ALERTS (pipeline-observability P4).
//   • PipelineQuerySql  — forensic-trace READ queries over _SYS_PIPELINE_LOG (rebuild phase R).
// Both are dependency-free string builders so the exact SQL is unit-tested against a temp SQLite
// (tests/PipelineDb.Tests).

namespace mbiXaddin.Infrastructure.Pipeline
{
    /// <summary>
    /// Single source of truth for the persistent-alert dedup SQL (pipeline-observability roadmap P4).
    /// Dependency-free string builders so the exact SQL can be unit-tested against a temp SQLite.
    ///
    /// The alert IDENTITY (what makes two UNRESOLVED alerts "the same logical issue") is defined ONCE
    /// in <see cref="IdentityCols"/> and reused by both the partial UNIQUE index (P4.2) and the upsert
    /// ON CONFLICT target (P4.3), so they can never drift. MESSAGE is deliberately NOT part of the
    /// identity — that was the original defect (message-variation fragmented dedup). NULL SOURCE_KEY /
    /// COLUMN_KEY / CODE are coalesced to '' for uniqueness without mutating the stored values.
    /// </summary>
    public static class AlertSql
    {
        public const string Table = "_SYS_PERSISTENT_ALERTS";

        /// <summary>The dedup-identity expression list (order matters). Shared by the unique index and
        /// the upsert conflict target.</summary>
        public const string IdentityCols =
            "ENTITY_KEY, COALESCE(SOURCE_KEY,''), ALERT_TYPE, COALESCE(COLUMN_KEY,''), COALESCE(CODE,'')";

        public const string IndexName = "UX_ALERTS_IDENTITY";

        /// <summary>
        /// One-time migration (P4.2): collapse existing UNRESOLVED duplicates onto a single survivor
        /// (the lowest ALERT_ID per identity), summing OCCURRENCE and keeping the latest LAST_SEEN,
        /// THEN create the partial UNIQUE index. Dedup MUST precede the index or its creation fails on
        /// existing duplicates. Idempotent: re-running is a no-op once deduped + indexed.
        /// </summary>
        public static string DedupAndIndexSql() =>
$@"UPDATE [{Table}]
   SET OCCURRENCE = (SELECT SUM(b.OCCURRENCE) FROM [{Table}] b
                     WHERE b.IS_RESOLVED = 0
                       AND b.ENTITY_KEY              =          [{Table}].ENTITY_KEY
                       AND COALESCE(b.SOURCE_KEY,'') = COALESCE([{Table}].SOURCE_KEY,'')
                       AND b.ALERT_TYPE              =          [{Table}].ALERT_TYPE
                       AND COALESCE(b.COLUMN_KEY,'') = COALESCE([{Table}].COLUMN_KEY,'')
                       AND COALESCE(b.CODE,'')       = COALESCE([{Table}].CODE,'')),
       LAST_SEEN  = (SELECT MAX(b.LAST_SEEN) FROM [{Table}] b
                     WHERE b.IS_RESOLVED = 0
                       AND b.ENTITY_KEY              =          [{Table}].ENTITY_KEY
                       AND COALESCE(b.SOURCE_KEY,'') = COALESCE([{Table}].SOURCE_KEY,'')
                       AND b.ALERT_TYPE              =          [{Table}].ALERT_TYPE
                       AND COALESCE(b.COLUMN_KEY,'') = COALESCE([{Table}].COLUMN_KEY,'')
                       AND COALESCE(b.CODE,'')       = COALESCE([{Table}].CODE,''))
 WHERE IS_RESOLVED = 0
   AND ALERT_ID IN (SELECT MIN(ALERT_ID) FROM [{Table}]
                    WHERE IS_RESOLVED = 0 GROUP BY {IdentityCols});

DELETE FROM [{Table}]
 WHERE IS_RESOLVED = 0
   AND ALERT_ID NOT IN (SELECT MIN(ALERT_ID) FROM [{Table}]
                        WHERE IS_RESOLVED = 0 GROUP BY {IdentityCols});

CREATE UNIQUE INDEX IF NOT EXISTS [{IndexName}]
    ON [{Table}] ({IdentityCols})
 WHERE IS_RESOLVED = 0;";

        /// <summary>
        /// Atomic record-or-bump for an unresolved alert (P4.3): one INSERT … ON CONFLICT that the DB
        /// resolves against the partial UNIQUE index — replacing the old SELECT-then-INSERT/UPDATE that
        /// needed a process-wide lock and deduped on MESSAGE. On a same-identity conflict it bumps
        /// OCCURRENCE, refreshes LAST_SEEN, and stores the LATEST message/severity. Parameters:
        /// @entity, @source, @severity, @type, @msg, @column, @code.
        /// </summary>
        public static string UpsertSql() =>
$@"INSERT INTO [{Table}]
    (ENTITY_KEY, SOURCE_KEY, SEVERITY, ALERT_TYPE, MESSAGE, COLUMN_KEY, CODE,
     FIRST_SEEN, LAST_SEEN, OCCURRENCE, IS_RESOLVED)
VALUES (@entity, @source, @severity, @type, @msg, @column, @code,
        datetime('now'), datetime('now'), 1, 0)
ON CONFLICT ({IdentityCols}) WHERE IS_RESOLVED = 0
DO UPDATE SET OCCURRENCE = OCCURRENCE + 1,
              LAST_SEEN  = datetime('now'),
              MESSAGE    = excluded.MESSAGE,
              SEVERITY   = excluded.SEVERITY;";
    }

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
