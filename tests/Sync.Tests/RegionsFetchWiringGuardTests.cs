using System;
using System.IO;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guards the Regions tab's path from the published sheet to _SYS_REGIONS (#854, T3b). MetadataOrchestrator
    /// carries DB and Office dependencies and is not linked into the net8 tests, so the wiring is asserted on
    /// its source text. What each test pins is a step a later edit could drop without any other test noticing:
    /// the fetch, the row check, keeping the cache when the fetch fails, and the save.
    /// </summary>
    public class RegionsFetchWiringGuardTests
    {
        private static string Orchestrator() => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(
            "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.cs"));

        private static string Tier1Schema() => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(
            "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.Tier1Schema.cs"));

        [Fact]
        public void The_Regions_tab_is_fetched_with_the_other_tabs()
        {
            string dense = Orchestrator();

            Assert.True(dense.IndexOf("vartRegions=FetchTsvAsync<RegionEntity>(Endpoints.SysRegionsUri.AbsoluteUri);",
                    StringComparison.Ordinal) >= 0,
                "MetadataOrchestrator no longer fetches the Regions tab as RegionEntity rows from Endpoints.SysRegionsUri.");

            // Awaited together with the other tabs, so the fetch adds no wait of its own to a sync.
            Assert.True(dense.IndexOf("tRibbonControls,tRegions).ConfigureAwait(false);", StringComparison.Ordinal) >= 0,
                "The Regions fetch is not awaited in the same Task.WhenAll as the other tabs.");
        }

        [Fact]
        public void A_Regions_row_with_a_critical_finding_is_left_out_before_it_is_saved()
        {
            Assert.True(Orchestrator().IndexOf("KeepRowsWithoutCriticalFindings(rawRegions.Valid,", StringComparison.Ordinal) >= 0,
                "Regions rows are saved without their Validate() check: a row with no CountryKey would reach _SYS_REGIONS.");
        }

        [Fact]
        public void A_failed_Regions_fetch_keeps_the_cached_rows()
        {
            string dense = Orchestrator();

            Assert.True(dense.IndexOf("boolregionsFresh=!rawRegions.FetchFailed;", StringComparison.Ordinal) >= 0,
                "The Regions tab's freshness is no longer read from its own fetch.");

            // NULL tells PersistTier1ToSqlite to leave the table untouched; an empty list would wipe it.
            var calls = SourceTextGuard.CallArguments(SourceTextGuard.ReadScrubbed(
                "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.cs"),
                "PersistTier1ToSqlite(");
            Assert.Single(calls);
            Assert.EndsWith(",regionsFresh?rawRegions.Valid:null", SourceTextGuard.Dense(calls[0]));
        }

        [Fact]
        public void The_Regions_rows_are_saved_to_SYS_REGIONS_only_when_given()
        {
            Assert.True(Tier1Schema().IndexOf("if(regions!=null)PersistTable(", StringComparison.Ordinal) >= 0,
                "PersistTier1ToSqlite no longer saves the Regions rows only when the fetch gave them.");

            // The table's name is a string literal, so it is read from the unscrubbed text.
            string raw = SourceTextGuard.Dense(File.ReadAllText(Path.Combine(SourceTextGuard.RepoRoot(),
                "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.Tier1Schema.cs")));
            Assert.True(raw.IndexOf("PersistTable(\"_SYS_REGIONS\",regions.Select(e=>EntityToRow(e)).ToList());",
                    StringComparison.Ordinal) >= 0,
                "The Regions rows are not saved to _SYS_REGIONS, the table SchemaGuardMap and the DDL name.");
        }
    }
}
