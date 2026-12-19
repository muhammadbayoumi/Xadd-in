using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// ExportRegionTests proves the shared region stores a choice correctly. This proves the ribbon writes
    /// it and the services share one copy (#836, #860). AddinServices, mbiXRibbon and RibbonControlService
    /// carry VSTO and cannot be file-linked into net8, so the wiring is asserted against the source text.
    /// </summary>
    public class ExportRegionWiringGuardTests
    {
        private static string Scrubbed(params string[] parts) => SourceTextGuard.ReadScrubbed(parts);

        private static int Count(string text, string token)
        {
            int n = 0;
            for (int at = text.IndexOf(token, StringComparison.Ordinal); at >= 0;
                 at = text.IndexOf(token, at + token.Length, StringComparison.Ordinal))
                n++;
            return n;
        }

        [Fact]
        public void The_services_register_one_ExportRegion()
        {
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "Bootstrap", "AddinServices.cs"));
            Assert.Equal(1, Count(code, "services.AddSingleton<ExportRegion>();"));
        }

        [Fact]
        public void The_ribbon_hands_the_shared_region_to_its_control_service()
        {
            var calls = SourceTextGuard.CallArguments(Scrubbed("mbiXaddin", "mbiXRibbon.cs"), "new RibbonControlService(");
            Assert.Single(calls);
            Assert.EndsWith(",AddinServices.Get<ExportRegion>(),countries.Get", SourceTextGuard.Dense(calls[0]), StringComparison.Ordinal);
        }

        [Fact]
        public void The_ribbon_takes_the_countries_from_the_asset()
        {
            // #854: the Region list's names and keys come from the countries asset, not a database table.
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "mbiXRibbon.cs"));
            Assert.Contains(
                "varcountries=newmbiXaddin.Core.Assets.CountryCatalogSource(" +
                "AddinServices.Get<mbiXaddin.Core.Assets.IAssetService>(),_logger);",
                code, StringComparison.Ordinal);
            Assert.DoesNotContain("UseRegionTable", code, StringComparison.Ordinal);
        }

        [Fact]
        public void The_service_builds_the_list_with_RegionList_and_reads_no_region_table()
        {
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            Assert.Contains("RegionList.Build(_items,sourceRegions,_getCountries?.Invoke())",
                SourceTextGuard.Body(code, "privatevoidLoadRegions()"), StringComparison.Ordinal);
            Assert.DoesNotContain("UseRegionTable", code, StringComparison.Ordinal);
            // The raw text, string literals included: the old table was named in one.
            string raw = System.IO.File.ReadAllText(System.IO.Path.Combine(
                SourceTextGuard.RepoRoot(), "mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            Assert.DoesNotContain("Country_Reference", raw, StringComparison.Ordinal);
        }

        [Fact]
        public void The_dropdown_shows_the_name_and_the_Arabic_tip()
        {
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            string body = SourceTextGuard.Body(code,
                "publicvoidPopulateRegionDropdown(RibbonDropDowndropdown,RibbonFactoryfactory)");
            Assert.Contains("item.Label=region.Label;", body, StringComparison.Ordinal);
            Assert.Contains("if(!string.IsNullOrEmpty(region.ArabicName))item.ScreenTip=region.ArabicName;",
                body, StringComparison.Ordinal);
        }

        [Fact]
        public void Setting_the_region_writes_the_shared_region()
        {
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            Assert.Contains("varchoice=RegionChoiceFor(_currentRegion);_exportRegion?.Set(_currentRegion,choice?.Label,choice?.Key);",
                SourceTextGuard.Body(code, "publicstringCurrentRegion"), StringComparison.Ordinal);
        }
    }
}
