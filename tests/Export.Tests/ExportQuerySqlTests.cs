using System;
using Microsoft.Data.Sqlite;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace Export.Tests
{
    /// <summary>
    /// Exercises <see cref="ExportQuerySql.BuildSelect"/> — both the produced SQL string and its real
    /// behavior against an in-memory SQLite (mirrors PipelineDb.Tests). This query was built inline in
    /// ExportEngine.LoadFromSqlite with zero coverage and a raw WHERE/ORDER concatenation surface.
    /// </summary>
    public class ExportQuerySqlTests
    {
        // ════════════════════════════════════════════════════════════
        // String shape
        // ════════════════════════════════════════════════════════════

        [Fact]
        public void BuildSelect_plain()
            => Assert.Equal("SELECT * FROM [T_SUPPLIER]", ExportQuerySql.BuildSelect("T_SUPPLIER"));

        [Fact]
        public void BuildSelect_with_where()
            => Assert.Equal("SELECT * FROM [T_X] WHERE PRICE > 0",
                            ExportQuerySql.BuildSelect("T_X", "PRICE > 0"));

        [Fact]
        public void BuildSelect_with_sort()
            => Assert.Equal("SELECT * FROM [T_X] ORDER BY NAME ASC",
                            ExportQuerySql.BuildSelect("T_X", null, "NAME ASC"));

        [Fact]
        public void BuildSelect_with_where_and_sort()
            => Assert.Equal("SELECT * FROM [T_X] WHERE PRICE > 0 ORDER BY NAME ASC",
                            ExportQuerySql.BuildSelect("T_X", "PRICE > 0", "NAME ASC"));

        [Fact]
        public void BuildSelect_with_limit()
            => Assert.Equal("SELECT * FROM [T_X] LIMIT 100",
                            ExportQuerySql.BuildSelect("T_X", null, null, 100));

        [Fact]
        public void BuildSelect_limit_comes_after_where_and_sort()
            => Assert.Equal("SELECT * FROM [T_X] WHERE PRICE > 0 ORDER BY NAME ASC LIMIT 50",
                            ExportQuerySql.BuildSelect("T_X", "PRICE > 0", "NAME ASC", 50));

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void BuildSelect_ignores_nonpositive_limit(int limit)
            => Assert.Equal("SELECT * FROM [T_X]", ExportQuerySql.BuildSelect("T_X", null, null, limit));

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void BuildSelect_ignores_blank_filter_and_sort(string blank)
            => Assert.Equal("SELECT * FROM [T_X]", ExportQuerySql.BuildSelect("T_X", blank, blank));

        [Fact]
        public void BuildSelect_trims_fragments()
            => Assert.Equal("SELECT * FROM [T_X] WHERE A=1 ORDER BY B",
                            ExportQuerySql.BuildSelect("T_X", "   A=1   ", "  B  "));

        [Fact]
        public void BuildSelect_strips_statement_terminator_from_where()
            => Assert.Equal("SELECT * FROM [T_X] WHERE A=1",
                            ExportQuerySql.BuildSelect("T_X", "A=1; DROP TABLE T_X"));

        [Fact]
        public void BuildSelect_strips_closing_bracket_from_table()
            => Assert.Equal("SELECT * FROM [T_X]", ExportQuerySql.BuildSelect("T_X]"));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void BuildSelect_throws_on_blank_table(string table)
            => Assert.Throws<ArgumentException>(() => ExportQuerySql.BuildSelect(table));

        // ════════════════════════════════════════════════════════════
        // Real execution against in-memory SQLite
        // ════════════════════════════════════════════════════════════

        private static SqliteConnection NewDb()
        {
            var c = new SqliteConnection("Data Source=:memory:");
            c.Open();
            Exec(c, "CREATE TABLE [T_X] (NAME TEXT, PRICE INTEGER);");
            Exec(c, "INSERT INTO [T_X] (NAME, PRICE) VALUES ('b', 10), ('a', 0), ('c', 30);");
            return c;
        }

        private static void Exec(SqliteConnection c, string sql)
        {
            using (var cmd = c.CreateCommand()) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
        }

        [Fact]
        public void BuildSelect_runs_plain_and_returns_all_rows()
        {
            using (var c = NewDb())
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = ExportQuerySql.BuildSelect("T_X");
                long count = 0;
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) count++;
                Assert.Equal(3, count);
            }
        }

        [Fact]
        public void BuildSelect_runs_where_and_sort_in_order()
        {
            using (var c = NewDb())
            using (var cmd = c.CreateCommand())
            {
                // PRICE > 5 → rows 'b'(10) and 'c'(30); ORDER BY NAME ASC → b, c.
                cmd.CommandText = ExportQuerySql.BuildSelect("T_X", "PRICE > 5", "NAME ASC");
                var names = new System.Collections.Generic.List<string>();
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) names.Add(r.GetString(0));

                Assert.Equal(new[] { "b", "c" }, names);
            }
        }

        [Fact]
        public void BuildSelect_limit_caps_returned_rows()
        {
            using (var c = NewDb())   // 3 rows seeded: a, b, c
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = ExportQuerySql.BuildSelect("T_X", null, "NAME ASC", 2);
                var names = new System.Collections.Generic.List<string>();
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) names.Add(r.GetString(0));

                // LIMIT 2 after ORDER BY NAME ASC → only the first two rows.
                Assert.Equal(new[] { "a", "b" }, names);
            }
        }
    }
}
