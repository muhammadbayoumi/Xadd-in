using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace Export.Tests
{
    /// <summary>
    /// Exercises <see cref="ExportQuerySql.WithRegion"/>: the clause that keeps only the chosen region's rows
    /// (#836, #859). String shape first, then a real in-memory SQLite.
    /// </summary>
    public class ExportQueryRegionTests
    {
        private const string C =
            "[CountryKey] IN (SELECT [CountryKey] FROM [mbiXaddin_Country_Reference] " +
            "WHERE [CountryCode] = @region AND [IsActive] = 1)";

        private static string Region(string filter, string countryColumn = "CountryKey")
            => ExportQuerySql.WithRegion(filter, countryColumn, "mbiXaddin_Country_Reference",
                "CountryCode", "CountryKey", "IsActive");

        // ════════════════════════════════════════════════════════════
        // String shape
        // ════════════════════════════════════════════════════════════

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Clause_alone_when_there_is_no_filter(string filter)
            => Assert.Equal(C, Region(filter));

        [Fact]
        public void Filter_is_wrapped_and_joined_with_AND()
            => Assert.Equal("(IsActive = 1) AND " + C, Region("IsActive = 1"));

        [Theory]
        [InlineData("IsActive = 1; DROP TABLE T")]
        [InlineData("  IsActive = 1  ")]
        public void Filter_is_cleaned_before_it_is_wrapped(string filter)
            => Assert.Equal("(IsActive = 1) AND " + C, Region(filter));

        [Fact]
        public void Filter_that_is_only_a_terminator_gives_the_clause_alone()
            => Assert.Equal(C, Region("; DROP TABLE T"));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void No_country_column_returns_the_cleaned_filter(string countryColumn)
        {
            Assert.Equal("IsActive = 1", Region("IsActive = 1; x", countryColumn));
            Assert.Equal("", Region(null, countryColumn));
        }

        [Fact]
        public void Names_are_bracket_quoted()
            => Assert.StartsWith("[Country] IN (", Region(null, "Coun]try"), StringComparison.Ordinal);

        [Theory]
        [InlineData("regionTable", null)]
        [InlineData("regionTable", "")]
        [InlineData("codeColumn", null)]
        [InlineData("codeColumn", "")]
        [InlineData("keyColumn", null)]
        [InlineData("keyColumn", "")]
        [InlineData("activeColumn", null)]
        [InlineData("activeColumn", "")]
        public void A_blank_region_list_name_is_refused(string parameter, string value)
        {
            string table = parameter == "regionTable" ? value : "R";
            string code = parameter == "codeColumn" ? value : "CountryCode";
            string key = parameter == "keyColumn" ? value : "CountryKey";
            string active = parameter == "activeColumn" ? value : "IsActive";

            var ex = Assert.Throws<ArgumentException>(
                () => ExportQuerySql.WithRegion(null, "CountryKey", table, code, key, active));
            Assert.Equal(parameter, ex.ParamName);
        }

        [Fact]
        public void The_region_parameter_is_at_region()
            => Assert.Equal("@region", ExportQuerySql.RegionParameter);

        // ════════════════════════════════════════════════════════════
        // Real SQLite
        // ════════════════════════════════════════════════════════════

        private static SqliteConnection NewDb()
        {
            var c = new SqliteConnection("Data Source=:memory:");
            c.Open();
            Exec(c, "CREATE TABLE T (CountryKey TEXT, IsActive INTEGER, Price REAL)");
            Exec(c, "INSERT INTO T VALUES ('SAU',1,1.79),('SAU',0,1.50),('UAE',1,2.90),('ARE',1,9.99),('KWT',0,0.115)");
            Exec(c, "CREATE TABLE R (CountryKey TEXT, CountryCode TEXT, IsActive INTEGER)");
            Exec(c, "INSERT INTO R VALUES ('SAU','SA',1),('UAE','AE',1),('ARE','AE',0),('KWT','KW',0)");
            return c;
        }

        private static void Exec(SqliteConnection c, string sql)
        {
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.ExecuteNonQuery();
            }
        }

        private static List<(string Key, double Price)> Read(
            SqliteConnection c, string filter, string region, params (string Name, object Value)[] extra)
        {
            var rows = new List<(string, double)>();
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = ExportQuerySql.BuildSelect("T",
                    ExportQuerySql.WithRegion(filter, "CountryKey", "R", "CountryCode", "CountryKey", "IsActive"));
                cmd.Parameters.AddWithValue(ExportQuerySql.RegionParameter, region);
                foreach (var p in extra) cmd.Parameters.AddWithValue(p.Name, p.Value);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) rows.Add((r.GetString(0), r.GetDouble(2)));
            }
            return rows;
        }

        [Fact]
        public void Saudi_Arabia_keeps_its_own_rows()
        {
            using (var c = NewDb())
            {
                var rows = Read(c, null, "SA");
                Assert.Equal(2, rows.Count);
                Assert.All(rows, r => Assert.Equal("SAU", r.Key));
            }
        }

        [Fact]
        public void The_active_region_row_wins_over_its_inactive_twin()
        {
            using (var c = NewDb())
            {
                var rows = Read(c, null, "AE");
                Assert.Single(rows);
                Assert.Equal("UAE", rows[0].Key);
            }
        }

        [Fact]
        public void A_code_with_only_an_inactive_key_keeps_nothing()
        {
            using (var c = NewDb()) Assert.Empty(Read(c, null, "KW"));
        }

        [Fact]
        public void An_unknown_code_keeps_nothing()
        {
            using (var c = NewDb()) Assert.Empty(Read(c, null, "XX"));
        }

        [Fact]
        public void The_view_filter_and_the_region_both_apply()
        {
            using (var c = NewDb())
            {
                var rows = Read(c, "IsActive = 1", "SA");
                Assert.Single(rows);
                Assert.Equal(1.79, rows[0].Price, 3);
            }
        }

        [Fact]
        public void A_cleaned_filter_runs_and_drops_nothing()
        {
            using (var c = NewDb())
            {
                Assert.Single(Read(c, "IsActive = 1; DROP TABLE T", "SA"));
                using (var cmd = c.CreateCommand())
                {
                    cmd.CommandText = "SELECT COUNT(*) FROM T";
                    Assert.Equal(5L, (long)cmd.ExecuteScalar());
                }
            }
        }

        [Fact]
        public void Generated_filter_parameters_bind_beside_the_region()
        {
            using (var c = NewDb())
            {
                var rows = Read(c, "[IsActive] = @g0_0", "AE", ("@g0_0", 1));
                Assert.Single(rows);
                Assert.Equal("UAE", rows[0].Key);
            }
        }
    }
}
