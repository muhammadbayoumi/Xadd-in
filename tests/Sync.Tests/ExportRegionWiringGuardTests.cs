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
            Assert.EndsWith(",AddinServices.Get<ExportRegion>(),_countries.Get", SourceTextGuard.Dense(calls[0]), StringComparison.Ordinal);
        }

        [Fact]
        public void The_ribbon_takes_the_countries_from_the_asset()
        {
            // #854: the Region list's names and keys come from the countries asset, not a database table.
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "mbiXRibbon.cs"));
            Assert.Contains(
                "_countries=newmbiXaddin.Core.Assets.CountryCatalogSource(" +
                "AddinServices.Get<mbiXaddin.Core.Assets.IAssetService>(),_logger);",
                code, StringComparison.Ordinal);
            Assert.DoesNotContain("UseRegionTable", code, StringComparison.Ordinal);
        }

        [Fact]
        public void A_finished_countries_read_refreshes_the_ribbon_and_is_detached_on_shutdown()
        {
            // The asset is read off the UI thread; without this subscription the Region list would keep
            // Global alone until the next sync. HandleRegistryRebuilt marshals to the UI thread.
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "mbiXRibbon.cs"));
            Assert.Equal(1, Count(code, "if(_countries!=null)_countries.Changed+=HandleRegistryRebuilt;"));

            // Only once the UI context is captured: before it, HandleRegistryRebuilt would refresh the ribbon
            // on the reading thread.
            string subscribe = SourceTextGuard.Body(code, "privatevoidSubscribeToStateChanges(booliconsPainted)");
            int context = subscribe.IndexOf("_uiContext=SynchronizationContext.Current;", StringComparison.Ordinal);
            int changed = subscribe.IndexOf("_countries.Changed+=HandleRegistryRebuilt;", StringComparison.Ordinal);
            Assert.True(context >= 0 && changed > context,
                "The countries asset's Changed is subscribed before the UI context is captured.");
            Assert.Equal(1, Count(SourceTextGuard.Body(code, "publicvoidShutdown()"),
                "if(_countries!=null)_countries.Changed-=HandleRegistryRebuilt;"));
            Assert.Equal(1, Count(code, "_countries.Changed-=HandleRegistryRebuilt;"));
        }

        [Fact]
        public void An_asset_download_reaches_the_countries_source()
        {
            // A download does not rebuild the registry, so without this the Region list would keep Global
            // alone after the first install's asset download until the next data sync (#854).
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "mbiXRibbon.cs"));
            Assert.Equal(1, Count(SourceTextGuard.Body(code, "privatevoidHandleStateChange(AddinSnapshotsnap)"),
                "_countries?.AssetsSynced(snap.AssetSync);"));
        }

        [Fact]
        public void The_service_is_handed_the_countries()
        {
            // Unassigned, the field gives Empty forever and the list never names a country.
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            Assert.Contains("_getCountries=getCountries;",
                SourceTextGuard.Body(code, "publicRibbonControlService(Func<LocalDbManager>getDb,"), StringComparison.Ordinal);
        }

        [Fact]
        public void The_service_builds_the_list_from_the_Regions_table_with_RegionList()
        {
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            string body = SourceTextGuard.Body(code, "privatevoidLoadRegions()");
            Assert.Contains("regions.Add(RegionList.Row(row[0],row[1],row[2]));", body, StringComparison.Ordinal);
            Assert.Contains("varcountries=_getCountries?.Invoke()??CountryCatalog.Empty;" +
                "varresult=RegionList.Build(regions,_items,sourceRegions,countries);", body, StringComparison.Ordinal);
            Assert.DoesNotContain("UseRegionTable", code, StringComparison.Ordinal);

            // The raw text, string literals included: the query reads _SYS_REGIONS whole, inactive rows too,
            // in the tab's order, and the old country table is named nowhere.
            string raw = System.IO.File.ReadAllText(System.IO.Path.Combine(
                SourceTextGuard.RepoRoot(), "mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            Assert.Contains("\"SELECT CountryKey, [ORDER], IS_ACTIVE FROM [_SYS_REGIONS] ORDER BY rowid;\"", raw, StringComparison.Ordinal);
            Assert.Contains("db.TableExists(\"_SYS_REGIONS\")", raw, StringComparison.Ordinal);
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
        public void Setting_the_region_writes_the_shared_region_with_its_key()
        {
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            Assert.Contains("_currentRegion=value??;ShareCurrentRegion();",   // "ALL" is scrubbed
                SourceTextGuard.Body(code, "publicstringCurrentRegion"), StringComparison.Ordinal);
            Assert.Equal("{varchoice=RegionChoiceFor(_currentRegion);_exportRegion?.Set(_currentRegion,choice?.Label,choice?.Key);}",
                SourceTextGuard.Body(code, "privatevoidShareCurrentRegion()"));
        }

        [Fact]
        public void A_reload_shares_the_kept_region_again_with_its_new_name()
        {
            // A region picked before the countries were read has no key; the reload names it, and the code
            // being unchanged, the setter would not write it (#854).
            string code = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));
            Assert.Contains("dropdown.SelectedItemIndex=i;ShareCurrentRegion();return;",
                SourceTextGuard.Body(code, "publicvoidPopulateRegionDropdown(RibbonDropDowndropdown,RibbonFactoryfactory)"),
                StringComparison.Ordinal);
        }
    }
}
