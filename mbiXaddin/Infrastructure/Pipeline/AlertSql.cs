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
}
