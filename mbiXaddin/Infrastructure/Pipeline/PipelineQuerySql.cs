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
        /// Column list matches what the display readers consume (kept stable as a contract).</summary>
        public static string SessionEventsSql() =>
$@"SELECT EVENT_TYPE, SEVERITY, MESSAGE, COLUMN_KEY, RAW_VALUE,
        RESOLVED_VALUE, ROW_COUNT, DURATION_MS, CREATED_AT
   FROM [{Table}]
  WHERE SESSION_ID = @session
  ORDER BY LOG_ID;";

        /// <summary>Severity → count for one session. Parameter: <c>@session</c>.</summary>
        public static string SessionSummarySql() =>
$@"SELECT SEVERITY, COUNT(*) AS CNT FROM [{Table}]
  WHERE SESSION_ID = @session
  GROUP BY SEVERITY;";
    }
}
