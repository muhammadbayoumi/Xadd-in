using System;
using mbiXaddin.Core.Modules;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Guard G1a's pure half (design 2.4.1, 2.4.2 and 2.9): the start-up audit names every <c>mbi.</c> assembly loaded although no
    /// press asked for it, and ignores the assemblies of the modules activated this session. The add-in calls it at the
    /// end of FinalizeStartup (part (b) of M1, the bridge).
    /// </summary>
    public class StartupAuditTests
    {
        private static readonly string[] NoActivation = new string[0];

        // #2674: a release holds the web window too, so this holds in every build.
        [Fact]
        public void Only_a_RebarX_press_can_load_the_web_window_and_file_reader()
        {
            string[] loaded = { "mbi.window.web", "mbi.window.webview", "mbi.project.file" };

            Assert.Equal(loaded, StartupAudit.Unexpected(loaded, NoActivation));
            Assert.Equal(loaded, StartupAudit.Unexpected(loaded, NoActivation, platformForDialogs: true));
            Assert.Equal(loaded, StartupAudit.Unexpected(loaded, new[] { "stationx" }));
            Assert.Empty(StartupAudit.Unexpected(loaded, new[] { "rebarx" }));
        }

        [Fact]
        public void A_start_that_loaded_no_mbi_assembly_has_nothing_unexpected()
        {
            string[] loaded = { "mscorlib", "System.Core", "mbiXaddin", "Microsoft.Office.Tools.Excel" };

            Assert.Empty(StartupAudit.Unexpected(loaded, NoActivation));
        }

        [Fact]
        public void Every_mbi_assembly_loaded_before_any_press_is_named_in_load_order()
        {
            string[] loaded = { "mbiXaddin", "mbi.platform", "System", "mbi.stationx.ui", "mbi.stationx.core", "mbi.window.core" };

            Assert.Equal(
                new[] { "mbi.platform", "mbi.stationx.ui", "mbi.stationx.core", "mbi.window.core" },
                StartupAudit.Unexpected(loaded, NoActivation));
        }

        [Fact]
        public void An_activated_module_s_own_assemblies_and_the_platform_are_expected()
        {
            string[] loaded = { "mbi.platform", "mbi.stationx.ui", "mbi.stationx.core", "mbi.window.core", "mbi.project.core", "mbi.drawing.core", "mbi.window.pages" };

            Assert.Empty(StartupAudit.Unexpected(loaded, new[] { "stationx" }));
        }

        [Fact]
        public void An_activation_allows_its_own_module_s_assemblies_and_no_others()
        {
            string[] loaded = { "mbi.platform", "mbi.stationx.ui", "mbi.rebarx.core", "mbi.window.core" };

            Assert.Equal(new[] { "mbi.rebarx.core" }, StartupAudit.Unexpected(loaded, new[] { "stationx" }));
        }

        [Fact]
        public void A_dialog_on_the_card_makes_the_platform_expected_and_no_module()
        {
            string[] loaded = { "mbiXaddin", "mbi.platform", "mbi.window.core", "mbi.project.core", "mbi.drawing.core", "mbi.window.pages", "mbi.rebarx.core" };

            // #995 part 2a: a message before any press loads the platform for the card.
            Assert.Equal(new[] { "mbi.rebarx.core" }, StartupAudit.Unexpected(loaded, NoActivation, platformForDialogs: true));
            // With no dialog on the card, the platform is still reported.
            Assert.Equal(new[] { "mbi.platform", "mbi.window.core", "mbi.project.core", "mbi.drawing.core", "mbi.window.pages", "mbi.rebarx.core" },
                StartupAudit.Unexpected(loaded, NoActivation));
        }

        [Fact]
        public void Assembly_names_compare_without_regard_to_case_as_the_runtime_binds_them()
        {
            string[] loaded = { "MBI.Platform", "Mbi.StationX.UI" };

            Assert.Equal(loaded, StartupAudit.Unexpected(loaded, NoActivation));
            Assert.Empty(StartupAudit.Unexpected(loaded, new[] { "stationx" }));
        }

        [Fact]
        public void Each_unexpected_assembly_is_named_once()
        {
            string[] loaded = { "mbi.platform", "mbi.stationx.ui", "MBI.PLATFORM", "mbi.stationx.ui" };

            Assert.Equal(new[] { "mbi.platform", "mbi.stationx.ui" }, StartupAudit.Unexpected(loaded, NoActivation));
        }

        [Fact]
        public void An_activation_the_catalogue_does_not_know_allows_the_platform_only()
        {
            string[] loaded = { "mbi.platform", "mbi.stationx.ui", "mbi.window.core" };

            Assert.Equal(new[] { "mbi.stationx.ui" }, StartupAudit.Unexpected(loaded, new[] { "unknown" }));
        }

        [Fact]
        public void Missing_names_are_skipped_and_missing_lists_are_refused()
        {
            Assert.Equal(new[] { "mbi.platform" }, StartupAudit.Unexpected(new[] { null, "", "mbi.platform" }, new string[] { null }));
            Assert.Throws<ArgumentNullException>(() => StartupAudit.Unexpected(null, NoActivation));
            Assert.Throws<ArgumentNullException>(() => StartupAudit.Unexpected(new[] { "mbi.platform" }, null));
        }
    }
}
