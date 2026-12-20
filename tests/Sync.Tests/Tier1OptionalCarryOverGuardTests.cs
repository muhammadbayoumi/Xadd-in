using System;
using System.IO;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guards the wiring of the TIER-1 carry-over (#1100, the bug in #1085). MetadataOrchestrator carries
    /// DB and Office dependencies and is not file-linked into net8, so the wiring is asserted on its source
    /// text; the row logic itself is Tier1RowCarryOver, which SyncDb.Tests runs on the real provider.
    ///
    /// The defect being pinned: the schema rebuild drops every guarded table and recreates it empty, and
    /// only the persist refills them. An optional sheet whose fetch failed passes NULL, so its table was
    /// left empty and committed that way — on the first start after an update, with no export menus until
    /// the next successful download. On every other run a failed fetch keeps the last good rows.
    /// </summary>
    public class Tier1OptionalCarryOverGuardTests
    {
        // Read unscrubbed: the table names are string literals, which ReadScrubbed blanks.
        private static string Dense() => SourceTextGuard.Dense(File.ReadAllText(Path.Combine(SourceTextGuard.RepoRoot(),
            "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.Tier1Schema.cs")));

        [Theory]
        [InlineData("views", "cachedViews", "_SYS_EXPORT_VIEWS")]
        [InlineData("ribbonControls", "cachedRibbon", "_SYS_RIBBON_CONTROLS")]
        [InlineData("regions", "cachedRegions", "_SYS_REGIONS")]
        public void Each_optional_table_is_captured_before_the_rebuild_and_restored_after_it(
            string argument, string cached, string table)
        {
            string persist = SourceTextGuard.Body(Dense(), "privateboolPersistTier1ToSqlite(");

            int rebuild = persist.IndexOf("EnsureTier1Tables(", StringComparison.Ordinal);
            Assert.True(rebuild >= 0, "PersistTier1ToSqlite no longer asks for the TIER-1 tables.");

            // Taken while the table still holds its rows: only a failed fetch passes NULL.
            int captured = persist.IndexOf(
                $"var{cached}={argument}==null?Tier1RowCarryOver.Capture(_db,\"{table}\"):null;",
                StringComparison.Ordinal);
            Assert.True(captured >= 0,
                $"{table} is no longer captured when its fetch failed — a rebuild would commit it empty (#1085).");
            Assert.True(captured < rebuild,
                $"{table} must be captured BEFORE the rebuild: the rebuild drops the table and its rows with it.");

            // Put back before anything is persisted, and in the same transaction as the rebuild.
            int restored = persist.IndexOf($"RestoreCarriedRows(\"{table}\",{cached});", StringComparison.Ordinal);
            Assert.True(restored >= 0,
                $"{table}'s cached rows are no longer put back after a rebuild (#1085).");
            Assert.True(restored > rebuild,
                $"{table}'s cached rows must be put back AFTER the rebuild, into the recreated table.");

            int firstPersist = persist.IndexOf("PersistTable(\"_SYS_DEFINITIONS\"", StringComparison.Ordinal);
            Assert.True(firstPersist >= 0, "The TIER-1 persist no longer starts with _SYS_DEFINITIONS.");
            Assert.True(restored < firstPersist,
                $"{table}'s cached rows must be put back before the first table is persisted.");
        }

        [Fact]
        public void RestoreCarriedRows_lets_a_failure_out()
        {
            string body = SourceTextGuard.Body(Dense(), "privatevoidRestoreCarriedRows(");

            Assert.Contains("Tier1RowCarryOver.Restore(_db,tableName,rows)", body);

            // BulkInsert swallows its own failure, so Restore is the one that turns it into a throw. A
            // try/catch here would swallow that too, and the persist would commit the empty table.
            Assert.DoesNotContain("try", body);
            Assert.DoesNotContain("catch", body);
        }

        [Fact]
        public void The_rollback_resets_the_schema_check()
        {
            string persist = SourceTextGuard.Body(Dense(), "privateboolPersistTier1ToSqlite(");

            int caught = persist.IndexOf("catch(Exceptionex)", StringComparison.Ordinal);
            int rolledBack = persist.IndexOf("_db.Rollback();", StringComparison.Ordinal);
            int reset = persist.IndexOf("_tier1TablesReady=false;", StringComparison.Ordinal);

            Assert.True(caught >= 0, "PersistTier1ToSqlite has no catch any more — re-anchor this guard.");
            Assert.True(rolledBack > caught, "PersistTier1ToSqlite no longer rolls its transaction back.");
            Assert.True(reset > rolledBack,
                "A rolled-back rebuild leaves the process believing the new schema is in place: "
                + "_tier1TablesReady must be reset after the rollback, or the next persist writes into the old tables (#1085).");
        }
    }
}
