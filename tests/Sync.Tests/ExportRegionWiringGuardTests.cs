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
            Assert.EndsWith(",AddinServices.Get<ExportRegion>()", SourceTextGuard.Dense(calls[0]), StringComparison.Ordinal);
        }

        [Fact]
        public void The_ribbon_names_the_region_list_from_ExportRegion()
        {
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "mbiXRibbon.cs"));
            Assert.Contains(
                "_ribbon.UseRegionTable(ExportRegion.ListTable,ExportRegion.CodeColumn,ExportRegion.NameColumn);",
                code, StringComparison.Ordinal);
        }

        [Fact]
        public void Setting_the_region_writes_the_shared_region()
        {
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            Assert.Contains("_exportRegion?.Set(_currentRegion,RegionLabel(_currentRegion));",
                SourceTextGuard.Body(code, "publicstringCurrentRegion"), StringComparison.Ordinal);
        }
    }
}
