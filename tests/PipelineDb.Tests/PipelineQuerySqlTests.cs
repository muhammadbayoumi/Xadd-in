using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using mbiXaddin.Infrastructure.Pipeline;
using Xunit;

namespace PipelineDb.Tests
{
    /// <summary>
    /// Exercises <see cref="PipelineQuerySql"/> (observability rebuild, phase R) against a real in-memory
    /// SQLite: latest-session resolution is driven by CREATED_AT (not LOG_ID) and only by SyncStart rows,
    /// scoped by entity or source; per-session reads return exactly one session's events in insertion
    /// order; and the severity summary groups one session's rows.
    /// </summary>
    public class PipelineQuerySqlTests
    {
        // Minimal fixture matching the production _SYS_PIPELINE_LOG schema.
        private const string CreateTable = @"
CREATE TABLE [_SYS_PIPELINE_LOG] (
    LOG_ID         INTEGER PRIMARY KEY AUTOINCREMENT,
    SESSION_ID     TEXT NOT NULL,
    ENTITY_KEY     TEXT NOT NULL,
    SOURCE_KEY     TEXT,
    EVENT_TYPE     TEXT NOT NULL,
    SEVERITY       TEXT NOT NULL DEFAULT 'INFO',
    MESSAGE        TEXT NOT NULL,
    COLUMN_KEY     TEXT,
    RAW_VALUE      TEXT,
    RESOLVED_VALUE TEXT,
    DETAILS_JSON   TEXT,
    ROW_COUNT      INTEGER,
    DURATION_MS    INTEGER,
    CREATED_AT     TEXT NOT NULL DEFAULT (datetime('now'))
);";

        private static SqliteConnection NewDb()
        {
            var c = new SqliteConnection("Data Source=:memory:");
            c.Open();
            using (var cmd = c.CreateCommand()) { cmd.CommandText = CreateTable; cmd.ExecuteNonQuery(); }
            return c;
        }

        private static void Insert(SqliteConnection c, string session, string entity, string source,
            string type, string createdAt, string severity = "INFO", string message = "m",
            int? rowCount = null, int? durationMs = null)
        {
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText =
                    "INSERT INTO [_SYS_PIPELINE_LOG] " +
                    "(SESSION_ID,ENTITY_KEY,SOURCE_KEY,EVENT_TYPE,SEVERITY,MESSAGE,ROW_COUNT,DURATION_MS,CREATED_AT) " +
                    "VALUES ($s,$e,$src,$t,$sev,$m,$rc,$dur,$ca);";
                cmd.Parameters.AddWithValue("$s", session);
                cmd.Parameters.AddWithValue("$e", entity);
                cmd.Parameters.AddWithValue("$src", (object)source ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$t", type);
                cmd.Parameters.AddWithValue("$sev", severity);
                cmd.Parameters.AddWithValue("$m", message);
                cmd.Parameters.AddWithValue("$rc", (object)rowCount ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$dur", (object)durationMs ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$ca", createdAt);
                cmd.ExecuteNonQuery();
            }
        }

        private static List<Dictionary<string, object>> RunHistory(SqliteConnection c, string entity, int limit)
        {
            var rows = new List<Dictionary<string, object>>();
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = PipelineQuerySql.SessionHistorySql(limit);
                cmd.Parameters.AddWithValue("@key", entity);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < r.FieldCount; i++)
                            d[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
                        rows.Add(d);
                    }
            }
            return rows;
        }

        private static long L(object o) => Convert.ToInt64(o);

        private static string LatestSessionId(SqliteConnection c, PipelineQuerySql.Scope scope, string key)
        {
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = PipelineQuerySql.LatestSessionIdSql(scope);
                cmd.Parameters.AddWithValue("@key", key);
                return cmd.ExecuteScalar() as string;
            }
        }

        private static List<string> SessionEventTypes(SqliteConnection c, string session)
        {
            var list = new List<string>();
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = PipelineQuerySql.SessionEventsSql();
                cmd.Parameters.AddWithValue("@session", session);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) list.Add(r.GetString(0)); // EVENT_TYPE is the first selected column
            }
            return list;
        }

        private static Dictionary<string, long> SessionSummary(SqliteConnection c, string session)
        {
            var d = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = PipelineQuerySql.SessionSummarySql();
                cmd.Parameters.AddWithValue("@session", session);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) d[r.GetString(0)] = r.GetInt64(1);
            }
            return d;
        }

        [Fact]
        public void LatestSessionId_Entity_PicksNewestByCreatedAt_NotByLogId()
        {
            using (var c = NewDb())
            {
                // Insert the NEWER run FIRST (lower LOG_ID) and the OLDER run SECOND (higher LOG_ID),
                // to prove CREATED_AT — not insertion order / LOG_ID — drives "latest".
                Insert(c, "S_NEW", "T_X", "SRC", "SYNC_START", createdAt: "2026-02-02 10:00:00");
                Insert(c, "S_OLD", "T_X", "SRC", "SYNC_START", createdAt: "2026-01-01 10:00:00");
                Insert(c, "S_OTHER", "T_Y", "SRC", "SYNC_START", createdAt: "2026-03-03 10:00:00");

                Assert.Equal("S_NEW", LatestSessionId(c, PipelineQuerySql.Scope.Entity, "T_X"));
            }
        }

        [Fact]
        public void LatestSessionId_Source_FiltersBySource()
        {
            using (var c = NewDb())
            {
                Insert(c, "S_A", "T_X", "SRC_A", "SYNC_START", createdAt: "2026-01-01 10:00:00");
                Insert(c, "S_B", "T_X", "SRC_B", "SYNC_START", createdAt: "2026-02-02 10:00:00");

                Assert.Equal("S_A", LatestSessionId(c, PipelineQuerySql.Scope.Source, "SRC_A"));
                Assert.Equal("S_B", LatestSessionId(c, PipelineQuerySql.Scope.Source, "SRC_B"));
            }
        }

        [Fact]
        public void LatestSessionId_UnknownKey_ReturnsNull()
        {
            using (var c = NewDb())
            {
                Insert(c, "S_A", "T_X", "SRC", "SYNC_START", createdAt: "2026-01-01 10:00:00");
                Assert.Null(LatestSessionId(c, PipelineQuerySql.Scope.Entity, "T_MISSING"));
            }
        }

        [Fact]
        public void LatestSessionId_OnlyConsidersSyncStartRows()
        {
            using (var c = NewDb())
            {
                // A later non-SyncStart event must not be mistaken for a run boundary.
                Insert(c, "S_A", "T_X", "SRC", "SYNC_START", createdAt: "2026-01-01 10:00:00");
                Insert(c, "S_B", "T_X", "SRC", "INGEST", createdAt: "2026-09-09 10:00:00");

                Assert.Equal("S_A", LatestSessionId(c, PipelineQuerySql.Scope.Entity, "T_X"));
            }
        }

        [Fact]
        public void SessionEvents_ReturnsOnlyThatSession_OrderedByLogId()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC", "SYNC_START", createdAt: "2026-01-01 10:00:00");
                Insert(c, "S1", "T_X", "SRC", "MAP_RESOLVE", createdAt: "2026-01-01 10:00:01");
                Insert(c, "S1", "T_X", "SRC", "SYNC_END", createdAt: "2026-01-01 10:00:02");
                Insert(c, "S2", "T_X", "SRC", "SYNC_START", createdAt: "2026-02-02 10:00:00");

                var types = SessionEventTypes(c, "S1");
                Assert.Equal(new[] { "SYNC_START", "MAP_RESOLVE", "SYNC_END" }, types);
            }
        }

        [Fact]
        public void SessionSummary_GroupsBySeverity_ForThatSessionOnly()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC", "SYNC_START", createdAt: "t", severity: "INFO");
                Insert(c, "S1", "T_X", "SRC", "MAP_RESOLVE", createdAt: "t", severity: "INFO");
                Insert(c, "S1", "T_X", "SRC", "MAP_FAIL", createdAt: "t", severity: "WARN");
                Insert(c, "S1", "T_X", "SRC", "ERROR", createdAt: "t", severity: "ERROR");
                Insert(c, "S2", "T_X", "SRC", "SYNC_START", createdAt: "t", severity: "INFO"); // other session

                var sum = SessionSummary(c, "S1");
                Assert.Equal(2, sum["INFO"]);
                Assert.Equal(1, sum["WARN"]);
                Assert.Equal(1, sum["ERROR"]);
                Assert.False(sum.ContainsKey("CRITICAL"));
            }
        }

        [Fact]
        public void SessionHistory_AggregatesPerSession_NewestFirst_ExcludesOtherEntities()
        {
            using (var c = NewDb())
            {
                // S1: a clean completed run (started 10:00).
                Insert(c, "S1", "T_X", "SRC", "SYNC_START", "2026-01-01 10:00:00", "INFO");
                Insert(c, "S1", "T_X", "SRC", "MAP_FAIL", "2026-01-01 10:00:01", "WARN");
                Insert(c, "S1", "T_X", "SRC", "INGEST", "2026-01-01 10:00:02", "INFO", rowCount: 7, durationMs: 100);
                Insert(c, "S1", "T_X", "SRC", "SYNC_END", "2026-01-01 10:00:03", "INFO", rowCount: 7, durationMs: 1500);
                // S2: a later, failed run (no SYNC_END; an ERROR carries the duration).
                Insert(c, "S2", "T_X", "SRC", "SYNC_START", "2026-01-01 11:00:00", "INFO");
                Insert(c, "S2", "T_X", "SRC", "ERROR", "2026-01-01 11:00:01", "ERROR", durationMs: 400);
                // Another entity must be excluded.
                Insert(c, "SY", "T_Y", "SRC", "SYNC_START", "2026-01-01 09:00:00", "INFO");

                var h = RunHistory(c, "T_X", 20);

                Assert.Equal(2, h.Count);
                Assert.Equal("S2", h[0]["SESSION_ID"]); // newest first
                Assert.Equal("S1", h[1]["SESSION_ID"]);

                // S2 — failed run
                Assert.Equal(1, L(h[0]["ERROR_CNT"]));
                Assert.Equal(0, L(h[0]["ENDED"]));
                Assert.Equal(400, L(h[0]["DURATION_MS"]));
                Assert.Equal(2, L(h[0]["TOTAL_CNT"]));

                // S1 — completed run, run-total duration + rows from the largest values
                Assert.Equal(0, L(h[1]["ERROR_CNT"]));
                Assert.Equal(1, L(h[1]["WARN_CNT"]));
                Assert.Equal(3, L(h[1]["INFO_CNT"]));
                Assert.Equal(1, L(h[1]["ENDED"]));
                Assert.Equal(7, L(h[1]["ROW_COUNT"]));
                Assert.Equal(1500, L(h[1]["DURATION_MS"]));
                Assert.Equal(4, L(h[1]["TOTAL_CNT"]));
            }
        }

        [Fact]
        public void SessionHistory_RespectsLimit()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC", "SYNC_START", "2026-01-01 10:00:00", "INFO");
                Insert(c, "S2", "T_X", "SRC", "SYNC_START", "2026-01-01 11:00:00", "INFO");
                Insert(c, "S3", "T_X", "SRC", "SYNC_START", "2026-01-01 12:00:00", "INFO");

                var h = RunHistory(c, "T_X", 1);

                Assert.Single(h);
                Assert.Equal("S3", h[0]["SESSION_ID"]); // newest kept under the limit
            }
        }

        // ── R3: faceted explorer query ──

        private static List<Dictionary<string, object>> QueryLog(SqliteConnection c,
            string entity = null, string source = null, string type = null, string severity = null,
            int sinceDays = 0, int limit = 500)
        {
            bool be = entity != null, bs = source != null, bt = type != null, bsev = severity != null;
            var rows = new List<Dictionary<string, object>>();
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = PipelineQuerySql.QueryLogSql(be, bs, bt, bsev, sinceDays, limit);
                if (be) cmd.Parameters.AddWithValue("@entity", entity);
                if (bs) cmd.Parameters.AddWithValue("@source", source);
                if (bt) cmd.Parameters.AddWithValue("@type", type);
                if (bsev) cmd.Parameters.AddWithValue("@severity", severity);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < r.FieldCount; i++)
                            d[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
                        rows.Add(d);
                    }
            }
            return rows;
        }

        [Fact]
        public void QueryLog_NoFilters_NewestFirst_RespectsLimit()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC", "E1", "2026-01-01 10:00:00");
                Insert(c, "S1", "T_X", "SRC", "E2", "2026-01-01 10:00:01");
                Insert(c, "S1", "T_X", "SRC", "E3", "2026-01-01 10:00:02");

                var rows = QueryLog(c, limit: 2);

                Assert.Equal(2, rows.Count);
                Assert.Equal("E3", rows[0]["EVENT_TYPE"]); // LOG_ID DESC → last inserted first
                Assert.Equal("E2", rows[1]["EVENT_TYPE"]);
            }
        }

        [Fact]
        public void QueryLog_FiltersByEntity()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC", "E1", "t");
                Insert(c, "S1", "T_X", "SRC", "E2", "t");
                Insert(c, "S2", "T_Y", "SRC", "E3", "t");

                var rows = QueryLog(c, entity: "T_X");
                Assert.Equal(2, rows.Count);
                Assert.All(rows, r => Assert.Equal("T_X", r["ENTITY_KEY"]));
            }
        }

        [Fact]
        public void QueryLog_FiltersBySource()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC_A", "E1", "t");
                Insert(c, "S1", "T_X", "SRC_B", "E2", "t");

                var rows = QueryLog(c, source: "SRC_B");
                Assert.Single(rows);
                Assert.Equal("E2", rows[0]["EVENT_TYPE"]);
            }
        }

        [Fact]
        public void QueryLog_FiltersByEventType()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC", "MAP_FAIL", "t");
                Insert(c, "S1", "T_X", "SRC", "INGEST", "t");

                var rows = QueryLog(c, type: "MAP_FAIL");
                Assert.Single(rows);
            }
        }

        [Fact]
        public void QueryLog_FiltersBySeverity()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC", "E1", "t", severity: "INFO");
                Insert(c, "S1", "T_X", "SRC", "E2", "t", severity: "WARN");
                Insert(c, "S1", "T_X", "SRC", "E3", "t", severity: "ERROR");

                var rows = QueryLog(c, severity: "WARN");
                Assert.Single(rows);
                Assert.Equal("E2", rows[0]["EVENT_TYPE"]);
            }
        }

        [Fact]
        public void QueryLog_CombinesFacets_EntityAndSeverity()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC", "E1", "t", severity: "WARN");
                Insert(c, "S1", "T_X", "SRC", "E2", "t", severity: "INFO");
                Insert(c, "S2", "T_Y", "SRC", "E3", "t", severity: "WARN");

                var rows = QueryLog(c, entity: "T_X", severity: "WARN");
                Assert.Single(rows);
                Assert.Equal("E1", rows[0]["EVENT_TYPE"]);
            }
        }

        [Fact]
        public void QueryLog_SinceDays_ExcludesOldRows()
        {
            using (var c = NewDb())
            {
                Insert(c, "S1", "T_X", "SRC", "OLD", "2000-01-01 00:00:00");
                Insert(c, "S1", "T_X", "SRC", "NEW", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));

                var rows = QueryLog(c, sinceDays: 7);
                Assert.Single(rows);
                Assert.Equal("NEW", rows[0]["EVENT_TYPE"]);
            }
        }
    }
}
