using System;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Xunit;

namespace PipelineDb.Tests
{
    /// <summary>
    /// Pins the ordering contract behind the pipeline-log startup purge (assessment finding #3):
    /// PurgeOldRecords runs `DELETE FROM ... WHERE CREATED_AT &lt; datetime('now', '-N days')`, and SQLite
    /// compares the TEXT column lexically. datetime('now') is always a Gregorian string, so CREATED_AT must
    /// be written with InvariantCulture. A value formatted under a Hijri (Umm-al-Qura) calendar carries a
    /// year like 1448, which sorts before every Gregorian year and is therefore deleted on the first purge
    /// even when it is seconds old — silently wiping the whole ETL trace for ar-SA users.
    /// </summary>
    public class PipelinePurgeCultureTests
    {
        private const string CreateTable =
            "CREATE TABLE [_SYS_PIPELINE_LOG] (ID INTEGER PRIMARY KEY AUTOINCREMENT, CREATED_AT TEXT NOT NULL);";

        // The exact format PipelineLogger.EntryToRow writes into CREATED_AT.
        private const string CreatedAtFormat = "yyyy-MM-dd HH:mm:ss.fff";

        // The exact purge PipelineLogger.PurgeOldRecords runs (a 30-day retention window here).
        private const string PurgeSql =
            "DELETE FROM [_SYS_PIPELINE_LOG] WHERE CREATED_AT < datetime('now', '-30 days');";

        [Fact]
        public void Purge_KeepsInvariantFormattedRecentRow_ButDeletesHijriFormattedSameInstant()
        {
            using (var c = new SqliteConnection("Data Source=:memory:"))
            {
                c.Open();
                Exec(c, CreateTable);

                var nowUtc = DateTime.UtcNow;
                var hijri = (CultureInfo)CultureInfo.GetCultureInfo("ar-SA").Clone();
                hijri.DateTimeFormat.Calendar = new UmAlQuraCalendar();

                string invariantValue = nowUtc.ToString(CreatedAtFormat, CultureInfo.InvariantCulture);
                string hijriValue = nowUtc.ToString(CreatedAtFormat, hijri);

                // The same instant encodes to a different year under the two calendars.
                Assert.NotEqual(invariantValue, hijriValue);

                Insert(c, invariantValue);  // written the way the fixed code writes it
                Insert(c, hijriValue);      // written the way the old code wrote it under ar-SA

                Exec(c, PurgeSql);

                // Only the invariant row survives; the Hijri-year row was wrongly purged despite being seconds old.
                Assert.Equal(1L, Count(c));
                Assert.Equal(invariantValue, ScalarString(c, "SELECT CREATED_AT FROM [_SYS_PIPELINE_LOG];"));
            }
        }

        private static void Exec(SqliteConnection c, string sql)
        {
            using (var cmd = c.CreateCommand()) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
        }

        private static void Insert(SqliteConnection c, string createdAt)
        {
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = "INSERT INTO [_SYS_PIPELINE_LOG] (CREATED_AT) VALUES ($c);";
                cmd.Parameters.AddWithValue("$c", createdAt);
                cmd.ExecuteNonQuery();
            }
        }

        private static long Count(SqliteConnection c)
        {
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM [_SYS_PIPELINE_LOG];";
                return (long)cmd.ExecuteScalar();
            }
        }

        private static string ScalarString(SqliteConnection c, string sql)
        {
            using (var cmd = c.CreateCommand()) { cmd.CommandText = sql; return (string)cmd.ExecuteScalar(); }
        }
    }
}
