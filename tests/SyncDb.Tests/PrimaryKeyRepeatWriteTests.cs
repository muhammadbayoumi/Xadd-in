using System.Collections.Generic;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// #951: the warning says which row sync keeps when a primary key repeats. This checks that claim against
    /// the production write path under System.Data.SQLite: "OR IGNORE" keeps the first row, "OR REPLACE"
    /// (MergeUpsert) keeps the last. Data is #947's case, CodeKey EC0-GEN-2002 on sheet rows 3 and 4.
    /// </summary>
    public sealed class PrimaryKeyRepeatWriteTests
    {
        private const string Ddl =
            "CREATE TABLE [CODES] ([CodeKey] TEXT NOT NULL, [ID] INTEGER NOT NULL, PRIMARY KEY ([CodeKey]));";

        [Theory]
        [InlineData(false, 2L, "sheet row 3; sheet row 4 is not loaded")]
        [InlineData(true, 3L, "sheet row 4; sheet row 3 is overwritten")]
        public void RepeatedKey_TheRowSqliteKeepsIsTheRowTheWarningNames(bool replace, long keptId, string named)
        {
            var rows = new[]
            {
                new Dictionary<string, object> { ["CodeKey"] = "EC0-GEN-2003", ["ID"] = 1 },
                new Dictionary<string, object> { ["CodeKey"] = "EC0-GEN-2002", ["ID"] = 2 },
                new Dictionary<string, object> { ["CodeKey"] = "EC0-GEN-2002", ["ID"] = 3 },
            };
            var tracker = new PrimaryKeyRepeatTracker("CODES", new[] { "CodeKey" }, replace, tableEmptiedFirst: true);
            for (int i = 0; i < rows.Length; i++)
                tracker.Observe(rows[i], "SRC_CODES", i + 2);   // sheet rows 2, 3, 4

            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));
                WriteOutcome outcome;
                using (var s = db.Manager.BeginSourceWrite("CODES", truncateFirst: true, replaceOnConflict: replace))
                {
                    Assert.True(s.Started);
                    Assert.True(s.WriteBatch(rows));
                    outcome = s.Commit(allowEmptySnapshot: false);
                }

                Assert.True(outcome.Committed);
                Assert.Equal(2L, System.Convert.ToInt64(db.Manager.ExecuteScalar("SELECT COUNT(*) FROM [CODES];")));
                Assert.Equal(keptId, System.Convert.ToInt64(
                    db.Manager.ExecuteScalar("SELECT [ID] FROM [CODES] WHERE [CodeKey]='EC0-GEN-2002';")));
            }

            Assert.Contains("Sync keeps " + named, tracker.BuildWarnings()[0]);
            Assert.Equal(replace ? 0 : 1, tracker.RowsSkipped);
            Assert.Equal(replace ? 1 : 0, tracker.RowsReplaced);
        }

        [Fact]
        public void AppendWrite_AnEarlierSyncsRowBeatsEverySheetRow_AsTheWarningSays()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));
                using (var seed = db.Manager.BeginSourceWrite("CODES", truncateFirst: true, replaceOnConflict: false))
                {
                    Assert.True(seed.WriteBatch(new[] { new Dictionary<string, object> { ["CodeKey"] = "EC0-GEN-2002", ["ID"] = 1 } }));
                    Assert.True(seed.Commit(allowEmptySnapshot: false).Committed);
                }

                var rows = new[]
                {
                    new Dictionary<string, object> { ["CodeKey"] = "EC0-GEN-2002", ["ID"] = 2 },
                    new Dictionary<string, object> { ["CodeKey"] = "EC0-GEN-2002", ["ID"] = 3 },
                };
                PrimaryKeyRepeatTracker tracker;
                using (var s = db.Manager.BeginSourceWrite("CODES", truncateFirst: false, replaceOnConflict: false))
                {
                    Assert.True(s.Started);
                    tracker = new PrimaryKeyRepeatTracker("CODES", new[] { "CodeKey" }, s.ReplaceOnConflict, s.TruncatesFirst);
                    for (int i = 0; i < rows.Length; i++) tracker.Observe(rows[i], "SRC_CODES", i + 3);
                    Assert.True(s.WriteBatch(rows));
                    Assert.True(s.Commit(allowEmptySnapshot: false).Committed);
                }

                // The earlier sync's row (ID 1) is kept; neither sheet row is loaded.
                Assert.Equal(1L, System.Convert.ToInt64(
                    db.Manager.ExecuteScalar("SELECT [ID] FROM [CODES] WHERE [CodeKey]='EC0-GEN-2002';")));
                Assert.Contains("unless an earlier sync already loaded this key", tracker.BuildWarnings()[0]);
            }
        }
    }
}
