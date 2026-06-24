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
            string type, string createdAt, string severity = "INFO", string message = "m")
        {
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText =
                    "INSERT INTO [_SYS_PIPELINE_LOG] " +
                    "(SESSION_ID,ENTITY_KEY,SOURCE_KEY,EVENT_TYPE,SEVERITY,MESSAGE,CREATED_AT) " +
                    "VALUES ($s,$e,$src,$t,$sev,$m,$ca);";
                cmd.Parameters.AddWithValue("$s", session);
                cmd.Parameters.AddWithValue("$e", entity);
                cmd.Parameters.AddWithValue("$src", (object)source ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$t", type);
                cmd.Parameters.AddWithValue("$sev", severity);
                cmd.Parameters.AddWithValue("$m", message);
                cmd.Parameters.AddWithValue("$ca", createdAt);
                cmd.ExecuteNonQuery();
            }
        }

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
    }
}
