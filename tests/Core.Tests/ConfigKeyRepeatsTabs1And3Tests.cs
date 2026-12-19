using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using Xunit;
using mbiXaddin.Core.Entities;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// #967: config tabs 1 (SYS_DEFINITIONS, ENTITY_KEY) and 3 (SYS_DATA_SOURCES, SOURCE_KEY) keep the first row
    /// of a repeated key, as tabs 2, 4, 5 and 6 do (#702), and name it in the one CFG_DUPLICATE_KEY line form
    /// (the owner, 2026-12-19, #967). Tab 3's left-out source is not fetched: only Valid reaches the registry, and
    /// the sync fetches the registry's sources. Online and offline then hold the same row: the rows kept are the
    /// rows saved, and SQLite reads them back.
    /// </summary>
    public class ConfigKeyRepeatsTabs1And3Tests
    {
        private static FetchResult<TableDefinitionEntity> Defs(params string[] rows) =>
            TsvParser.Parse<TableDefinitionEntity>("ENTITY_KEY\tDISPLAY_NAME\n" + string.Join("\n", rows));

        private static FetchResult<DataSourceEntity> Sources(params string[] rows) =>
            TsvParser.Parse<DataSourceEntity>(
                "SOURCE_KEY\tTARGET_ENTITY_KEY\tPROFILE_KEY\tDISPLAY_LABEL\n" + string.Join("\n", rows));

        // ── Tab 1: SYS_DEFINITIONS ──────────────────────────────────────────────────────────────────────

        [Fact]
        public void Definitions_NoRepeat_KeepsEveryRow_AndSaysNothing()
        {
            var tab = Defs("T_A\tA", "T_B\tB", "T_C\tC");

            Assert.Empty(ConfigKeyRepeats.KeepFirst(tab));
            Assert.Equal(3, tab.Valid.Count);
        }

        [Fact]
        public void Definitions_OneRepeat_KeepsTheFirstRow_InTheLogGuidesForm()
        {
            // Sheet rows: header 1, then 2, 3, 4. Rows 2 and 4 repeat T_DIESEL.
            var tab = Defs("T_DIESEL\tFirst", "T_B\tB", "T_DIESEL\tSecond");

            var line = Assert.Single(ConfigKeyRepeats.KeepFirst(tab));

            Assert.Equal(
                "SYS_DEFINITIONS: 'T_DIESEL' ENTITY_KEY → the key is on 2 rows: sheet rows 2, 4. " +
                "Row 2 is kept; row 4 is left out (not saved, not registered). " +
                "Fix: give each row its own ENTITY_KEY in the sheet (CFG_DUPLICATE_KEY)", line);
            Assert.Equal(new[] { "First", "B" }, tab.Valid.Select(d => d.DISPLAY_NAME).ToArray());
        }

        [Fact]
        public void Definitions_SeveralRepeats_OneLineEach_FirstRowsKept()
        {
            // T_A on rows 2, 4, 6 (one casing differs); T_B on rows 3 and 5.
            var tab = Defs("T_A\tA1", "T_B\tB1", "t_a\tA2", "T_B\tB2", "T_A\tA3");

            var lines = ConfigKeyRepeats.KeepFirst(tab);

            Assert.Equal(2, lines.Count);
            Assert.StartsWith("SYS_DEFINITIONS: 'T_A' ENTITY_KEY → the key is on 3 rows: sheet rows 2, 4, 6. " +
                              "Row 2 is kept; rows 4, 6 are left out", lines[0]);
            Assert.StartsWith("SYS_DEFINITIONS: 'T_B' ENTITY_KEY → the key is on 2 rows: sheet rows 3, 5. " +
                              "Row 3 is kept; row 5 is left out", lines[1]);
            Assert.All(lines, l => Assert.EndsWith(" (CFG_DUPLICATE_KEY)", l));
            Assert.Equal(new[] { "A1", "B1" }, tab.Valid.Select(d => d.DISPLAY_NAME).ToArray());
        }

        [Fact]
        public void Definitions_AnInactiveFirstRow_GivesWayToTheFirstActiveRow()
        {
            // The registry has always registered the first ACTIVE row (no change in behaviour, the owner, #967).
            // Before, SQLite kept row 2, so a cache boot registered nothing and a fresh sync's orphan cleanup could
            // drop the table. Now memory and SQLite both keep row 3.
            var tab = TsvParser.Parse<TableDefinitionEntity>(
                "ENTITY_KEY\tDISPLAY_NAME\tIS_ACTIVE\nT_A\tOff\tFALSE\nT_A\tOn\tTRUE\nT_A\tOn2\tTRUE");

            var line = Assert.Single(ConfigKeyRepeats.KeepFirst(tab));

            Assert.StartsWith("SYS_DEFINITIONS: 'T_A' ENTITY_KEY → the key is on 3 rows: sheet rows 2, 3, 4. " +
                              "Row 3 is kept; rows 2, 4 are left out", line);
            var kept = Assert.Single(tab.Valid);
            Assert.Equal("On", kept.DISPLAY_NAME);
            Assert.True(kept.IS_ACTIVE);
        }

        [Fact]
        public void Lines_NameKeysInTheOrderEachFirstRepeats()
        {
            // Rows A, B, B, A: B repeats first (row 4), so its line comes first, as #951's tracker orders them.
            var tab = Defs("A\t1", "B\t2", "B\t3", "A\t4");

            var lines = ConfigKeyRepeats.KeepFirst(tab);

            Assert.Equal(2, lines.Count);
            Assert.StartsWith("SYS_DEFINITIONS: 'B' ENTITY_KEY", lines[0]);
            Assert.StartsWith("SYS_DEFINITIONS: 'A' ENTITY_KEY", lines[1]);
        }

        [Fact]
        public void Definitions_NoActiveRow_KeepsTheFirstRow()
        {
            var tab = TsvParser.Parse<TableDefinitionEntity>(
                "ENTITY_KEY\tDISPLAY_NAME\tIS_ACTIVE\nT_A\tOff1\tFALSE\nT_A\tOff2\tFALSE");

            Assert.Contains("Row 2 is kept; row 3 is left out", Assert.Single(ConfigKeyRepeats.KeepFirst(tab)));
            Assert.Equal("Off1", Assert.Single(tab.Valid).DISPLAY_NAME);
        }

        // ── Tab 3: SYS_DATA_SOURCES ─────────────────────────────────────────────────────────────────────

        [Fact]
        public void Sources_NoRepeat_KeepsEverySource_AndSaysNothing()
        {
            var tab = Sources("SRC_A\tT_A\tP\tA", "SRC_B\tT_A\tP\tB", "SRC_C\tT_B\tP\tC");

            Assert.Empty(ConfigKeyRepeats.KeepFirst(tab));
            Assert.Equal(3, tab.Valid.Count);
        }

        [Fact]
        public void Sources_OneRepeat_KeepsTheFirst_SoTheSecondIsNotFetched()
        {
            // The second SRC_A targets another table: before #967 both reached the registry and both were fetched.
            var tab = Sources("SRC_A\tT_A\tP\tFirst", "SRC_B\tT_A\tP\tB", "SRC_A\tT_OTHER\tP\tSecond");

            var line = Assert.Single(ConfigKeyRepeats.KeepFirst(tab));

            Assert.Equal(
                "SYS_DATA_SOURCES: 'SRC_A' SOURCE_KEY → the key is on 2 rows: sheet rows 2, 4. " +
                "Row 2 is kept; row 4 is left out (not saved, not fetched; rows it downloaded before are kept). " +
                "Fix: give each row its own SOURCE_KEY in the sheet (CFG_DUPLICATE_KEY)", line);
            Assert.Equal(new[] { "First", "B" }, tab.Valid.Select(s => s.DISPLAY_LABEL).ToArray());
            Assert.DoesNotContain(tab.Valid, s => s.TARGET_ENTITY_KEY == "T_OTHER");
        }

        [Fact]
        public void Sources_LeftOut_KeepTheRowsTheyDownloaded()
        {
            // The repeat of SRC_A targets T_OTHER, and is T_OTHER's only source. Left out of the registry, its sync
            // state and rows would be orphans to a fresh sync's cleanup. Handed to LeftOutConfigKeys, they are kept
            // as #729 keeps a Critical row's («left out is not removed»).
            var tab = Sources("SRC_A\tT_A\tP\tFirst", "SRC_A\tT_OTHER\tP\tSecond", "SRC_B\tT_B\tP\tB");
            var leftOut = new List<DataSourceEntity>();

            ConfigKeyRepeats.KeepFirst(tab, leftOut);

            Assert.Equal("Second", Assert.Single(leftOut).DISPLAY_LABEL);
            var keys = new LeftOutConfigKeys(null, leftOut.Select(s => (s.TARGET_ENTITY_KEY, s.SOURCE_KEY)));
            Assert.True(keys.KeepsState("T_OTHER", "SRC_A"));
            Assert.True(keys.HasSourcesLeftOutFor("T_OTHER"));
            Assert.False(keys.KeepsState("T_B", "SRC_B"));
        }

        [Fact]
        public void Sources_NoRepeat_LeavesNothingOut()
        {
            var tab = Sources("SRC_A\tT_A\tP\tA", "SRC_B\tT_B\tP\tB");
            var leftOut = new List<DataSourceEntity>();

            ConfigKeyRepeats.KeepFirst(tab, leftOut);

            Assert.Empty(leftOut);
        }

        [Fact]
        public void Sources_SeveralRepeats_OneLineEach_FirstSourcesKept()
        {
            var tab = Sources("SRC_A\tT_A\tP\tA1", "SRC_B\tT_B\tP\tB1", " src_a \tT_X\tP\tA2",
                              "SRC_B\tT_Y\tP\tB2", "SRC_A\tT_Z\tP\tA3");

            var lines = ConfigKeyRepeats.KeepFirst(tab);

            Assert.Equal(2, lines.Count);
            Assert.StartsWith("SYS_DATA_SOURCES: 'SRC_A' SOURCE_KEY → the key is on 3 rows: sheet rows 2, 4, 6. " +
                              "Row 2 is kept; rows 4, 6 are left out (not saved, not fetched; rows it downloaded before are kept)", lines[0]);
            Assert.StartsWith("SYS_DATA_SOURCES: 'SRC_B' SOURCE_KEY → the key is on 2 rows: sheet rows 3, 5.", lines[1]);
            Assert.Equal(new[] { "A1", "B1" }, tab.Valid.Select(s => s.DISPLAY_LABEL).ToArray());
            Assert.Equal(new[] { "T_A", "T_B" }, tab.Valid.Select(s => s.TARGET_ENTITY_KEY).ToArray());
        }

        [Fact]
        public void Sources_OnlineAndOffline_HoldTheSameRow()
        {
            // "SRC_A" and "src_a" are one key to the registry, but two to SQLite's case-sensitive primary key:
            // unfiltered, SQLite kept both while the registry looked up one. Filtered, the saved rows are the
            // rows in memory, so a cache boot registers what the online load did.
            var tab = Sources("SRC_A\tT_A\tP\tFirst", "src_a\tT_B\tP\tCase", "SRC_A\tT_C\tP\tExact");
            ConfigKeyRepeats.KeepFirst(tab);
            var online = tab.Valid.Select(s => (s.SOURCE_KEY, s.TARGET_ENTITY_KEY, s.DISPLAY_LABEL)).ToList();

            var offline = SaveAndReadBack(tab.Valid);

            Assert.Equal(new[] { ("SRC_A", "T_A", "First") }, online);
            Assert.Equal(online, offline);
        }

        // The save writes "INSERT OR IGNORE" into the real Tier-1 table (LocalDbManager.BulkInsert); the cache
        // boot reads the table back. Columns are the ones this test sets.
        private static List<(string, string, string)> SaveAndReadBack(IEnumerable<DataSourceEntity> rows)
        {
            using (var conn = new SqliteConnection("Data Source=:memory:"))
            {
                conn.Open();
                using (var ddl = conn.CreateCommand())
                {
                    ddl.CommandText = SqlBuilderService.BuildTier1Setup();
                    ddl.ExecuteNonQuery();
                }

                foreach (var s in rows)
                    using (var ins = conn.CreateCommand())
                    {
                        ins.CommandText =
                            "INSERT OR IGNORE INTO [_SYS_DATA_SOURCES] (SOURCE_KEY, TARGET_ENTITY_KEY, PROFILE_KEY, DISPLAY_LABEL) " +
                            "VALUES ($k, $t, $p, $l);";
                        ins.Parameters.AddWithValue("$k", s.SOURCE_KEY);
                        ins.Parameters.AddWithValue("$t", s.TARGET_ENTITY_KEY);
                        ins.Parameters.AddWithValue("$p", s.PROFILE_KEY);
                        ins.Parameters.AddWithValue("$l", s.DISPLAY_LABEL);
                        ins.ExecuteNonQuery();
                    }

                var back = new List<(string, string, string)>();
                using (var sel = conn.CreateCommand())
                {
                    sel.CommandText = "SELECT SOURCE_KEY, TARGET_ENTITY_KEY, DISPLAY_LABEL FROM [_SYS_DATA_SOURCES] ORDER BY rowid;";
                    using (var r = sel.ExecuteReader())
                        while (r.Read())
                            back.Add((r.GetString(0), r.GetString(1), r.GetString(2)));
                }
                return back;
            }
        }
    }
}
