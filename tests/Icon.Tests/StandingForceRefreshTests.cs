using System.Collections.Generic;
using mbiXaddin.Infrastructure.Icon;
using Xunit;

namespace Icon.Tests
{
    /// <summary>
    /// ForceRefresh is a VERB stored in a STATE file, and that is the whole problem.
    ///
    /// <para>
    /// It is written to mean "fetch this one again now". Nothing clears it. The flag ships inside the
    /// published manifest, so it re-downloads that file on every sync, for every user, forever — and set
    /// at the root it does that to all 63. Until now the only trace was a per-file Debug line reading
    /// "Reason: GlobalForce", in a build whose file sink drops everything below Error. A flag with an
    /// unbounded cost and no signal.
    /// </para>
    /// <para>
    /// The owner's decision before the first release was to keep the mechanism and end the silence, so
    /// these tests are about the WARNING, not about download behaviour — which is deliberately unchanged.
    /// </para>
    /// </summary>
    public class StandingForceRefreshTests
    {
        private static IconConfig Config(bool global, params (string control, bool forced)[] items)
        {
            var cfg = new IconConfig { Version = "v1", ForceRefresh = global, Icons = new List<IconMapItem>() };
            foreach (var (control, forced) in items)
                cfg.Icons.Add(new IconMapItem { ControlName = control, FileName = control + "/x.png", ForceRefresh = forced });
            return cfg;
        }

        [Fact]
        public void A_clean_manifest_says_nothing()
        {
            // The normal case must stay quiet, or the warning becomes noise and stops being read.
            Assert.Null(IconSyncPlanner.DescribeStandingForceRefresh(
                Config(false, ("btnSyncIcons", false), ("splitbtnData", false))));
        }

        [Fact]
        public void A_global_flag_is_reported_as_affecting_everything()
        {
            string msg = IconSyncPlanner.DescribeStandingForceRefresh(Config(true, ("btnSyncIcons", false)));

            Assert.NotNull(msg);
            Assert.Contains("WHOLE manifest", msg);

            // The message has to say it repeats. "Re-downloaded" alone reads as a one-time cost, which
            // is exactly the misreading that let this sit switched on.
            Assert.Contains("every sync", msg);
        }

        [Fact]
        public void A_single_forced_entry_is_named()
        {
            // Naming it is the difference between a warning someone can act on and one they can only
            // worry about — the manifest has 27 entries and no other way to find the flagged one.
            string msg = IconSyncPlanner.DescribeStandingForceRefresh(
                Config(false, ("btnSyncIcons", false), ("mnuBOQ", true)));

            Assert.NotNull(msg);
            Assert.Contains("mnuBOQ", msg);
            Assert.DoesNotContain("btnSyncIcons", msg);
            Assert.Contains("1 manifest entry", msg);
        }

        [Fact]
        public void The_global_flag_outranks_the_per_item_list()
        {
            // Both set: the global one already forces every file, so listing individuals underneath it
            // would describe a subset of what is happening and point at the wrong fix.
            string msg = IconSyncPlanner.DescribeStandingForceRefresh(Config(true, ("mnuBOQ", true)));

            Assert.Contains("WHOLE manifest", msg);
            Assert.DoesNotContain("mnuBOQ", msg);
        }

        [Fact]
        public void A_long_list_is_capped_so_the_line_stays_readable()
        {
            // This string reaches a log line. A manifest with everything forced would otherwise print
            // every name, and Office rejects a ribbon string past 1024 characters — the same class of
            // problem RibbonText.Clamp exists for.
            var items = new List<(string, bool)>();
            for (int i = 0; i < 30; i++) items.Add(("control" + i, true));

            string msg = IconSyncPlanner.DescribeStandingForceRefresh(Config(false, items.ToArray()));

            Assert.Contains("30 manifest entries", msg);
            Assert.Contains("+20 more", msg);
            Assert.DoesNotContain("control29", msg);
        }

        [Fact]
        public void The_message_says_what_to_do_about_it()
        {
            // A warning that names a problem without naming the fix gets read once and ignored after.
            foreach (var cfg in new[] { Config(true), Config(false, ("mnuBOQ", true)) })
            {
                string msg = IconSyncPlanner.DescribeStandingForceRefresh(cfg);
                Assert.Contains("\"ForceRefresh\": false", msg);
                Assert.Contains("icons_map.json", msg);
            }
        }

        [Fact]
        public void A_missing_manifest_is_not_a_warning()
            => Assert.Null(IconSyncPlanner.DescribeStandingForceRefresh(null));

        [Fact]
        public void An_entry_with_no_control_name_cannot_be_named_so_is_not_listed()
        {
            // Nothing actionable to print, and "ForceRefresh is ON for 1 entry ()" is worse than silence.
            var cfg = new IconConfig
            {
                Version = "v1",
                Icons = new List<IconMapItem> { new IconMapItem { FileName = "x.png", ForceRefresh = true } }
            };

            Assert.Null(IconSyncPlanner.DescribeStandingForceRefresh(cfg));
        }
    }
}
