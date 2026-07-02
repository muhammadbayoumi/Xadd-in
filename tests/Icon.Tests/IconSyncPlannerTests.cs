using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Infrastructure.Icon;
using Xunit;

namespace Icon.Tests
{
    // Decision 10-A — pure download-set planner. Verifies dedup, StateIcons expansion, PreloadAssets,
    // ordering, and null-safety (a set of failure/edge modes for decision 12-A).
    public class IconSyncPlannerTests
    {
        private static IconMapItem Icon(string file, string control = null, bool force = false,
            Dictionary<string, string> states = null)
            => new IconMapItem { FileName = file, ControlName = control, ForceRefresh = force, StateIcons = states };

        [Fact]
        public void Null_config_yields_empty_plan()
        {
            var plan = IconSyncPlanner.BuildDownloadPlan(null);

            Assert.Empty(plan.Items);
            Assert.Equal(0, plan.DistinctManifestFiles);
            Assert.Equal(0, plan.DuplicatesRemoved);
            Assert.Empty(plan.PreloadQueuedFiles);
        }

        [Fact]
        public void Config_with_null_icons_list_yields_empty_plan()
        {
            var plan = IconSyncPlanner.BuildDownloadPlan(new IconConfig { Icons = null });
            Assert.Empty(plan.Items);
        }

        [Fact]
        public void Distinct_filenames_all_queued_in_order()
        {
            var cfg = new IconConfig { Icons = new List<IconMapItem> { Icon("a.svg"), Icon("b.png"), Icon("c.ico") } };

            var plan = IconSyncPlanner.BuildDownloadPlan(cfg);

            Assert.Equal(new[] { "a.svg", "b.png", "c.ico" }, plan.Items.Select(i => i.FileName));
            Assert.Equal(3, plan.DistinctManifestFiles);
            Assert.Equal(0, plan.DuplicatesRemoved);
        }

        [Fact]
        public void Duplicate_filenames_are_deduped_first_wins_and_counted()
        {
            var cfg = new IconConfig
            {
                Icons = new List<IconMapItem> { Icon("a.svg"), Icon("a.svg"), Icon("b.png") }
            };

            var plan = IconSyncPlanner.BuildDownloadPlan(cfg);

            Assert.Equal(new[] { "a.svg", "b.png" }, plan.Items.Select(i => i.FileName));
            Assert.Equal(2, plan.DistinctManifestFiles);
            Assert.Equal(1, plan.DuplicatesRemoved);
        }

        [Fact]
        public void Dedup_is_case_insensitive()
        {
            var cfg = new IconConfig { Icons = new List<IconMapItem> { Icon("Save.PNG"), Icon("save.png") } };

            var plan = IconSyncPlanner.BuildDownloadPlan(cfg);

            Assert.Single(plan.Items);
            Assert.Equal(1, plan.DuplicatesRemoved);
        }

        [Fact]
        public void StateIcons_variants_are_expanded_after_their_default()
        {
            var cfg = new IconConfig
            {
                Icons = new List<IconMapItem>
                {
                    Icon("net.svg", states: new Dictionary<string, string>
                    {
                        ["Online"] = "net_on.svg",
                        ["Offline"] = "net_off.svg",
                    }),
                }
            };

            var plan = IconSyncPlanner.BuildDownloadPlan(cfg);

            Assert.Equal("net.svg", plan.Items[0].FileName);
            Assert.Contains(plan.Items, i => i.FileName == "net_on.svg");
            Assert.Contains(plan.Items, i => i.FileName == "net_off.svg");
            Assert.Equal(1, plan.DistinctManifestFiles);          // only "net.svg" is a manifest FileName
            Assert.Equal(2, plan.ExpandedBeyondManifest);         // two state variants added
        }

        [Fact]
        public void State_variant_duplicating_a_default_is_not_added_twice()
        {
            var cfg = new IconConfig
            {
                Icons = new List<IconMapItem>
                {
                    Icon("shared.svg"),
                    Icon("x.svg", states: new Dictionary<string, string> { ["S"] = "shared.svg" }),
                }
            };

            var plan = IconSyncPlanner.BuildDownloadPlan(cfg);

            Assert.Equal(new[] { "shared.svg", "x.svg" }, plan.Items.Select(i => i.FileName));
        }

        [Fact]
        public void PreloadAssets_are_queued_and_reported()
        {
            var cfg = new IconConfig
            {
                Icons = new List<IconMapItem> { Icon("a.svg") },
                PreloadAssets = new List<string> { "splash.png", "a.svg" } // "a.svg" already queued → skipped
            };

            var plan = IconSyncPlanner.BuildDownloadPlan(cfg);

            Assert.Equal(new[] { "a.svg", "splash.png" }, plan.Items.Select(i => i.FileName));
            Assert.Equal(new[] { "splash.png" }, plan.PreloadQueuedFiles);
        }

        [Fact]
        public void Preload_forcerefresh_inherits_from_config()
        {
            var cfg = new IconConfig
            {
                ForceRefresh = true,
                Icons = new List<IconMapItem>(),
                PreloadAssets = new List<string> { "p.png" }
            };

            var plan = IconSyncPlanner.BuildDownloadPlan(cfg);

            Assert.True(plan.Items.Single().ForceRefresh);
        }

        [Fact]
        public void State_variant_inherits_parent_forcerefresh()
        {
            var cfg = new IconConfig
            {
                Icons = new List<IconMapItem>
                {
                    Icon("d.svg", force: true, states: new Dictionary<string, string> { ["S"] = "d_s.svg" }),
                }
            };

            var plan = IconSyncPlanner.BuildDownloadPlan(cfg);

            Assert.All(plan.Items, i => Assert.True(i.ForceRefresh));
        }

        [Fact]
        public void Null_and_empty_filenames_are_skipped()
        {
            var cfg = new IconConfig
            {
                Icons = new List<IconMapItem> { Icon(null), Icon(""), Icon("real.svg"), null }
            };

            var plan = IconSyncPlanner.BuildDownloadPlan(cfg);

            Assert.Equal(new[] { "real.svg" }, plan.Items.Select(i => i.FileName));
            Assert.Equal(1, plan.DistinctManifestFiles);
        }
    }
}
