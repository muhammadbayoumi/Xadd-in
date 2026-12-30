using System.IO;
using System.Linq;
using Xunit;

namespace Sync.Tests
{
    // #3165 retires the automatic purge previously pinned here. The integration tests cover
    // the deployment itself. Guard the Windows-only entry points that net8 cannot execute.
    public class UpdatePurgeWiringGuardTests
    {
        private static string Command => SourceTextGuard.Dense(
            SourceTextGuard.ReadScrubbed("mbiXaddin", "UI", "Commands", "UpdateCommand.cs"));

        private static string Updater => SourceTextGuard.Dense(string.Join(" ",
            Directory.GetFiles(Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin", "Infrastructure", "Update"),
                "*.cs").Select(path => SourceTextGuard.Scrub(File.ReadAllText(path)))));

        [Theory]
        [InlineData("Kill(")]
        [InlineData("CloseMainWindow(")]
        [InlineData("GetProcessesByName(")]
        [InlineData("Workbooks")]
        [InlineData(".Quit(")]
        [InlineData("DeleteSubKey")]
        [InlineData("PurgeSystem(")]
        [InlineData("PruneStaleSessions(")]
        public void Updates_cannot_close_Excel_or_purge_the_installation(string forbidden)
            => Assert.DoesNotContain(forbidden, Command + Updater);

        [Fact]
        public void The_only_process_is_the_installer_and_its_result_is_observed()
        {
            string code = Updater;
            Assert.Single(code.Split("Process.Start(").Skip(1));
            Assert.Contains("process.WaitForExit();", code);
            Assert.Contains("process.ExitCode", code);
            Assert.DoesNotContain("UseShellExecute=true", code);
            Assert.DoesNotContain("SearchOption.AllDirectories).FirstOrDefault()", code);
            string service = File.ReadAllText(Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin",
                "Infrastructure", "Update", "UpdateService.cs"));
            Assert.DoesNotContain("CleanOnlineAppCache", service);
            Assert.DoesNotContain("/Uninstall", service);
        }

        [Fact]
        public void A_retry_is_a_fresh_check_and_only_the_displayed_offer_can_skip_confirmation()
        {
            Assert.Contains("varrequested=snap.UpdateState==UpdateStatus.UpdateAvailable?newUpdateAvailability(", Command);
            Assert.Contains("awaitRunCheckSequence(requested);", Command);
            Assert.Contains("if(result.Availability.MatchesInstallRequest(requested))", Command);
        }

        [Fact]
        public void Pane_always_releases_its_click_latch_and_reads_the_real_update_state()
        {
            string pane = SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "UI", "TaskPane", "Views", "UpdateRequiredView.cs"));
            Assert.Contains("finally{_installStarted=false;RefreshInstallButton(_state.Snapshot);}", pane);
            Assert.Contains("RequiredUpdateCopy.InstallButton(snapshot.UpdateState,_installStarted)", pane);
            Assert.Contains("_state.Changed+=RefreshInstallButton", pane);
            Assert.Contains("_state.Changed-=RefreshInstallButton", pane);
        }
    }
}
