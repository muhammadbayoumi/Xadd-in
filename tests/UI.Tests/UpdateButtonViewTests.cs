using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Regression guards for the Update button label state machine (UpdateButtonView). NotChecked
    // (Idle-online) is distinct from UpToDate and from Offline — the button never falsely claims
    // "Up to Date".
    public class UpdateButtonViewTests
    {
        [Theory]
        [InlineData(UpdateButtonPhase.Synchronizing, "Checking Updates...")]
        [InlineData(UpdateButtonPhase.Installing, "Installing Update...")]
        [InlineData(UpdateButtonPhase.RestartRequired, "Restart Excel")]
        [InlineData(UpdateButtonPhase.BackgroundReady, "Update Ready")]
        [InlineData(UpdateButtonPhase.Offline, "Updates Offline")]
        [InlineData(UpdateButtonPhase.Error, "Update Check Failed")]
        [InlineData(UpdateButtonPhase.CriticalUpdate, "Critical Update")]
        [InlineData(UpdateButtonPhase.UpdateAvailable, "Update Available")]
        [InlineData(UpdateButtonPhase.UpToDate, "Up to Date")]
        [InlineData(UpdateButtonPhase.NotChecked, "Check for Updates")]
        public void Phase_maps_to_expected_label(UpdateButtonPhase phase, string expected)
            => Assert.Equal(expected, UpdateButtonView.From(phase, "1.2.3", true).Label);

        [Fact]
        public void UpdateAvailable_screentip_includes_new_version()
            => Assert.Contains("1.2.3", UpdateButtonView.From(UpdateButtonPhase.UpdateAvailable, "1.2.3", true).ScreenTip);

        [Fact]
        public void Staged_update_is_passive_even_if_the_caller_enables_the_button()
        {
            var view = UpdateButtonView.From(UpdateButtonPhase.BackgroundReady, "", enabled: true);
            Assert.False(view.Enabled);
            Assert.Contains("next time you open Excel", view.ScreenTip);
            Assert.NotEqual(UpdateLabels.RestartExcel, view.Label);
            Assert.True(UpdateButtonView.From(UpdateButtonPhase.RestartRequired, "", enabled: true).Enabled);
        }

        [Fact]
        public void NotChecked_and_Offline_and_UpToDate_are_all_distinct()
        {
            string notChecked = UpdateButtonView.From(UpdateButtonPhase.NotChecked, "", true).Label;
            string offline = UpdateButtonView.From(UpdateButtonPhase.Offline, "", true).Label;
            string upToDate = UpdateButtonView.From(UpdateButtonPhase.UpToDate, "", true).Label;

            Assert.NotEqual(notChecked, offline);
            Assert.NotEqual(notChecked, upToDate);
            Assert.NotEqual(offline, upToDate);
        }

        [Fact]
        public void Enabled_flag_passes_through()
        {
            Assert.False(UpdateButtonView.From(UpdateButtonPhase.UpToDate, "", false).Enabled);
            Assert.True(UpdateButtonView.From(UpdateButtonPhase.UpToDate, "", true).Enabled);
        }
    }
}
