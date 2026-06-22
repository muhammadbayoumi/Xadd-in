using System;
using Microsoft.Data.Sqlite;
using mbiXaddin.Infrastructure.Pipeline;
using Xunit;

namespace PipelineDb.Tests
{
    /// <summary>
    /// Exercises <see cref="AlertSql.DedupAndIndexSql"/> (roadmap P4.2) against a real in-memory SQLite:
    /// existing duplicates collapse onto one survivor (OCCURRENCE summed, latest LAST_SEEN), distinct
    /// column/code stay separate, the partial UNIQUE index then rejects new unresolved duplicates, and
    /// resolved rows are exempt.
    /// </summary>
    public class AlertSqlTests
    {
        // Minimal fixture matching the production _SYS_PERSISTENT_ALERTS schema (incl. the P4.1 columns).
        private const string CreateTable = @"
CREATE TABLE [_SYS_PERSISTENT_ALERTS] (
    ALERT_ID    INTEGER PRIMARY KEY AUTOINCREMENT,
    ENTITY_KEY  TEXT NOT NULL,
    SOURCE_KEY  TEXT,
    SEVERITY    TEXT NOT NULL DEFAULT 'WARNING',
    ALERT_TYPE  TEXT NOT NULL,
    MESSAGE     TEXT NOT NULL,
    COLUMN_KEY  TEXT,
    CODE        TEXT,
    FIRST_SEEN  TEXT NOT NULL DEFAULT (datetime('now')),
    LAST_SEEN   TEXT NOT NULL DEFAULT (datetime('now')),
    OCCURRENCE  INTEGER NOT NULL DEFAULT 1,
    IS_RESOLVED INTEGER NOT NULL DEFAULT 0,
    RESOLVED_AT TEXT
);";

        private static SqliteConnection NewDb()
        {
            var c = new SqliteConnection("Data Source=:memory:");
            c.Open();
            Exec(c, CreateTable);
            return c;
        }

        private static void Exec(SqliteConnection c, string sql)
        {
            using (var cmd = c.CreateCommand()) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
        }

        private static void Insert(SqliteConnection c, string entity, string source, string type,
            string message, string column = null, string code = null, int occ = 1, int resolved = 0,
            string lastSeen = "2026-01-01")
        {
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText =
                    "INSERT INTO [_SYS_PERSISTENT_ALERTS] " +
                    "(ENTITY_KEY,SOURCE_KEY,ALERT_TYPE,MESSAGE,COLUMN_KEY,CODE,OCCURRENCE,IS_RESOLVED,FIRST_SEEN,LAST_SEEN) " +
                    "VALUES ($e,$s,$t,$m,$col,$code,$occ,$r,$ls,$ls);";
                cmd.Parameters.AddWithValue("$e", entity);
                cmd.Parameters.AddWithValue("$s", (object)source ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$t", type);
                cmd.Parameters.AddWithValue("$m", message);
                cmd.Parameters.AddWithValue("$col", (object)column ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$code", (object)code ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$occ", occ);
                cmd.Parameters.AddWithValue("$r", resolved);
                cmd.Parameters.AddWithValue("$ls", lastSeen);
                cmd.ExecuteNonQuery();
            }
        }

        private static long Count(SqliteConnection c, string where = "1=1") =>
            Scalar(c, $"SELECT COUNT(*) FROM [_SYS_PERSISTENT_ALERTS] WHERE {where};");

        private static long Scalar(SqliteConnection c, string sql)
        {
            using (var cmd = c.CreateCommand()) { cmd.CommandText = sql; return (long)cmd.ExecuteScalar(); }
        }

        private static string ScalarStr(SqliteConnection c, string sql)
        {
            using (var cmd = c.CreateCommand()) { cmd.CommandText = sql; return (string)cmd.ExecuteScalar(); }
        }

        [Fact]
        public void Dedup_CollapsesSameIdentity_SumsOccurrence_KeepsLatestLastSeen()
        {
            using (var c = NewDb())
            {
                // Same identity (entity+source+type; column/code null) but different MESSAGE — under the
                // old message-based dedup these were TWO rows. They must now collapse into one.
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "price bad: 5", occ: 2, lastSeen: "2026-01-01");
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "price bad: 9", occ: 3, lastSeen: "2026-02-02");
                // Different ALERT_TYPE stays separate.
                Insert(c, "T_X", "SRC", "PK_MISSING", "no pk", occ: 1);

                Exec(c, AlertSql.DedupAndIndexSql());

                Assert.Equal(1, Count(c, "ALERT_TYPE='VALIDATION_FAIL'"));
                Assert.Equal(5, Scalar(c, "SELECT OCCURRENCE FROM [_SYS_PERSISTENT_ALERTS] WHERE ALERT_TYPE='VALIDATION_FAIL';"));
                Assert.Equal("2026-02-02", ScalarStr(c, "SELECT LAST_SEEN FROM [_SYS_PERSISTENT_ALERTS] WHERE ALERT_TYPE='VALIDATION_FAIL';"));
                Assert.Equal(2, Count(c)); // VALIDATION_FAIL + PK_MISSING
            }
        }

        [Fact]
        public void Dedup_DistinctColumnOrCode_StaySeparate()
        {
            using (var c = NewDb())
            {
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "m1", column: "PRICE", code: "ERR_FORMAT");
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "m2", column: "QTY", code: "ERR_FORMAT");
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "m3", column: "PRICE", code: "ERR_NULL");

                Exec(c, AlertSql.DedupAndIndexSql());

                Assert.Equal(3, Count(c)); // all three identities are distinct
            }
        }

        [Fact]
        public void UniqueIndex_RejectsDuplicateUnresolvedIdentity()
        {
            using (var c = NewDb())
            {
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "m1");
                Exec(c, AlertSql.DedupAndIndexSql());

                var ex = Assert.Throws<SqliteException>(() =>
                    Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "a different message"));
                Assert.Contains("UNIQUE", ex.Message, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void Dedup_And_Index_IgnoreResolvedRows()
        {
            using (var c = NewDb())
            {
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "m1", resolved: 0);
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "m2", resolved: 1); // resolved → not merged

                Exec(c, AlertSql.DedupAndIndexSql());
                Assert.Equal(2, Count(c));

                // The partial index only constrains unresolved rows, so a resolved duplicate is allowed.
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "m3", resolved: 1);
                Assert.Equal(3, Count(c));
            }
        }

        [Fact]
        public void DedupAndIndexSql_IsIdempotent()
        {
            using (var c = NewDb())
            {
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "m1", occ: 2);
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "m2", occ: 1);

                Exec(c, AlertSql.DedupAndIndexSql());
                Exec(c, AlertSql.DedupAndIndexSql()); // second run must be a no-op

                Assert.Equal(1, Count(c));
                Assert.Equal(3, Scalar(c, "SELECT OCCURRENCE FROM [_SYS_PERSISTENT_ALERTS];"));
            }
        }

        // ── P4.3: atomic upsert (INSERT … ON CONFLICT) ──

        private static void Upsert(SqliteConnection c, string entity, string source, string type,
            string message, string column = null, string code = null, string severity = "WARN")
        {
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = AlertSql.UpsertSql();
                cmd.Parameters.AddWithValue("@entity", entity);
                cmd.Parameters.AddWithValue("@source", (object)source ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@severity", severity);
                cmd.Parameters.AddWithValue("@type", type);
                cmd.Parameters.AddWithValue("@msg", message);
                cmd.Parameters.AddWithValue("@column", (object)column ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@code", (object)code ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        [Fact]
        public void Upsert_SameIdentity_BumpsOccurrence_KeepsLatestMessage()
        {
            using (var c = NewDb())
            {
                Exec(c, AlertSql.DedupAndIndexSql()); // create the partial index on the empty table
                Upsert(c, "T_X", "SRC", "VALIDATION_FAIL", "first");
                Upsert(c, "T_X", "SRC", "VALIDATION_FAIL", "second"); // same identity, different message

                Assert.Equal(1, Count(c));
                Assert.Equal(2, Scalar(c, "SELECT OCCURRENCE FROM [_SYS_PERSISTENT_ALERTS];"));
                Assert.Equal("second", ScalarStr(c, "SELECT MESSAGE FROM [_SYS_PERSISTENT_ALERTS];"));
            }
        }

        [Fact]
        public void Upsert_DistinctColumnOrCode_InsertsSeparateRows()
        {
            using (var c = NewDb())
            {
                Exec(c, AlertSql.DedupAndIndexSql());
                Upsert(c, "T_X", "SRC", "VALIDATION_FAIL", "m", column: "PRICE", code: "ERR_FORMAT");
                Upsert(c, "T_X", "SRC", "VALIDATION_FAIL", "m", column: "QTY", code: "ERR_FORMAT");
                Upsert(c, "T_X", "SRC", "VALIDATION_FAIL", "m", column: "PRICE", code: "ERR_NULL");
                Upsert(c, "T_X", "SRC", "VALIDATION_FAIL", "m", column: "PRICE", code: "ERR_FORMAT"); // dup of #1

                Assert.Equal(3, Count(c));
                Assert.Equal(2, Scalar(c,
                    "SELECT OCCURRENCE FROM [_SYS_PERSISTENT_ALERTS] WHERE COLUMN_KEY='PRICE' AND CODE='ERR_FORMAT';"));
            }
        }

        [Fact]
        public void Upsert_NullSourceCoalesced_DedupsTogether()
        {
            using (var c = NewDb())
            {
                Exec(c, AlertSql.DedupAndIndexSql());
                Upsert(c, "T_X", null, "PK_MISSING", "no pk a");
                Upsert(c, "T_X", null, "PK_MISSING", "no pk b"); // same identity (null source coalesced to '')

                Assert.Equal(1, Count(c));
                Assert.Equal(2, Scalar(c, "SELECT OCCURRENCE FROM [_SYS_PERSISTENT_ALERTS];"));
            }
        }

        [Fact]
        public void Upsert_ResolvedRow_DoesNotBlockNewUnresolved()
        {
            using (var c = NewDb())
            {
                Exec(c, AlertSql.DedupAndIndexSql());
                Insert(c, "T_X", "SRC", "VALIDATION_FAIL", "old, resolved", resolved: 1);
                Upsert(c, "T_X", "SRC", "VALIDATION_FAIL", "new, unresolved"); // partial index → no conflict

                Assert.Equal(2, Count(c));
                Assert.Equal(1, Count(c, "IS_RESOLVED=0"));
            }
        }
    }
}
