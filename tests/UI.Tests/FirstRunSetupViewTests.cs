using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Setup;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// What the "Setup" group shows, state by state (issue #30, D33/D34, the owner's rulings 1, 4B, 8A).
    ///
    /// <para>
    /// The group is the only thing on the RateX tab while setup runs, so every word here is read by
    /// someone who has never seen the add-in. The copy follows Supabase's rules at the pin the design
    /// reference uses (copywriting.mdx@86c813ec): say what went wrong, then how to fix it; be specific;
    /// no apology; a button names its outcome; sentence case; the title stays the same in every state.
    /// </para>
    /// </summary>
    public class FirstRunSetupViewTests
    {
        private static readonly RibbonButtonView CriticalUpdate =
            UpdateButtonView.From(UpdateButtonPhase.CriticalUpdate, "1.0.1.90", enabled: true);

        private static SetupGroupView View(SetupSnapshot setup, bool updateLocked = false)
            => FirstRunSetupView.From(setup, updateLocked, CriticalUpdate);

        private static SetupSnapshot Running(int percent = 40, double seconds = 2)
            => SetupSnapshot.Running(percent, TimeSpan.FromSeconds(seconds));

        private static IEnumerable<SetupSnapshot> EveryVisibleState()
        {
            yield return Running(0, 0);
            yield return Running(55, 20);
            foreach (SetupFailureCause cause in Enum.GetValues(typeof(SetupFailureCause)))
                yield return SetupSnapshot.Failed(cause, 30);
        }

        // ── When the group is on screen, and when the rest of the ribbon is ──

        [Fact]
        public void No_setup_needed_means_no_group_and_nothing_hidden()
        {
            var v = View(SetupSnapshot.NotNeeded);
            Assert.False(v.GroupVisible);
            Assert.False(v.KeepRibbonHidden);
        }

        [Fact]
        public void Success_hides_the_group_and_gives_the_ribbon_back()
        {
            var v = View(SetupSnapshot.Succeeded);
            Assert.False(v.GroupVisible);
            Assert.False(v.KeepRibbonHidden);
        }

        [Fact]
        public void While_setup_runs_only_the_group_is_on_screen()
        {
            var v = View(Running());
            Assert.True(v.GroupVisible);
            Assert.True(v.KeepRibbonHidden);
        }

        [Theory]
        [InlineData(SetupFailureCause.Offline)]
        [InlineData(SetupFailureCause.NoProgress)]
        [InlineData(SetupFailureCause.TookTooLong)]
        [InlineData(SetupFailureCause.LicenceUnverified)]
        [InlineData(SetupFailureCause.DownloadFailed)]
        public void A_failure_never_reveals_the_ribbon(SetupFailureCause cause)
        {
            // Decision 1: Retry only. The old code revealed on Error and after a fixed 30 s, so the add-in
            // looked ready while it could not work.
            var v = View(SetupSnapshot.Failed(cause, 30));
            Assert.True(v.GroupVisible);
            Assert.True(v.KeepRibbonHidden);
        }

        // ── Running ──

        [Fact]
        public void Running_reads_setting_up_on_a_button_that_cannot_be_clicked()
        {
            var v = View(Running());
            Assert.Equal(SetupCopy.Running, v.Button.Label);
            Assert.Equal("Setting up...", v.Button.Label);
            Assert.False(v.Button.Enabled);
            Assert.Equal(SetupButtonAction.None, v.Action);
        }

        [Fact]
        public void The_bar_and_its_number_are_the_status_line()
        {
            var v = View(Running(percent: 40));
            Assert.Equal(ProgressBarText.Bracketed(40), v.StatusLine);
            Assert.Contains("40%", v.StatusLine);
        }

        [Fact]
        public void The_status_line_moves_with_the_percentage()
        {
            Assert.NotEqual(View(Running(0)).StatusLine, View(Running(60)).StatusLine);
            Assert.NotEqual(View(Running(60)).StatusLine, View(Running(99)).StatusLine);
        }

        [Fact]
        public void There_is_exactly_one_bar_on_screen()
        {
            // One bar, on the status line. Not on the button, not in either tip.
            for (int percent = 0; percent <= 100; percent += 20)
            {
                var v = View(Running(percent));
                foreach (string text in new[] { v.Button.Label, v.Button.ScreenTip, v.SuperTip, v.DetailLine })
                {
                    Assert.DoesNotContain(ProgressBarText.FilledGlyph.ToString(), text);
                    Assert.DoesNotContain(ProgressBarText.EmptyGlyph.ToString(), text);
                }
            }
        }

        [Fact]
        public void The_second_line_says_what_is_happening_then_after_seven_seconds_why_it_takes_long()
        {
            // D34, after Studio's cold-load shell: the help text appears only once the wait is long enough
            // to need it, so a quick setup never alarms anyone with "a few minutes".
            Assert.Equal(TimeSpan.FromSeconds(7), FirstRunSetupView.LongWaitAfter);
            Assert.Equal(SetupCopy.DownloadingDetail, View(Running(seconds: 6.9)).DetailLine);
            Assert.Equal(SetupCopy.LongWaitDetail, View(Running(seconds: 7)).DetailLine);
            Assert.Equal("Downloading icons and data", SetupCopy.DownloadingDetail);
            Assert.Equal("This happens once. It can take a few minutes.", SetupCopy.LongWaitDetail);
        }

        // ── Setup didn't finish ──

        [Fact]
        public void A_failure_offers_retry_and_nothing_else()
        {
            var v = View(SetupSnapshot.Failed(SetupFailureCause.NoProgress, 30));
            Assert.Equal("Retry setup", v.Button.Label);
            Assert.True(v.Button.Enabled);
            Assert.Equal(SetupButtonAction.Retry, v.Action);
            Assert.Equal("Setup didn't finish", v.StatusLine);
        }

        [Fact]
        public void Every_cause_has_its_own_sentence()
        {
            var causes = Enum.GetValues(typeof(SetupFailureCause)).Cast<SetupFailureCause>()
                .Where(c => c != SetupFailureCause.None).ToList();

            var sentences = causes.Select(c => View(SetupSnapshot.Failed(c, 30)).DetailLine).ToList();

            Assert.All(sentences, s => Assert.False(string.IsNullOrWhiteSpace(s)));
            Assert.Equal(causes.Count, sentences.Distinct().Count());
        }

        [Fact]
        public void Each_sentence_says_what_went_wrong_then_how_to_fix_it()
        {
            Assert.Equal("No internet connection. Connect and retry.",
                SetupCopy.Cause(SetupFailureCause.Offline));
            Assert.Equal("No progress for 30 seconds. Check the connection.",
                SetupCopy.Cause(SetupFailureCause.NoProgress));
            Assert.Equal("Not finished after 3 minutes. Check the connection.",
                SetupCopy.Cause(SetupFailureCause.TookTooLong));
            Assert.Equal("Couldn't verify your licence. Check the connection.",
                SetupCopy.Cause(SetupFailureCause.LicenceUnverified));
            Assert.Equal("Download failed. Check the connection and retry.",
                SetupCopy.Cause(SetupFailureCause.DownloadFailed));
        }

        [Fact]
        public void The_numbers_in_the_sentences_come_from_the_watchdog_itself()
        {
            // If a throttled-network test moves a threshold, the words must move with it rather than
            // promise a number the code no longer uses.
            Assert.Contains(((int)SetupWatchdog.NoProgressLimit.TotalSeconds) + " seconds",
                SetupCopy.Cause(SetupFailureCause.NoProgress));
            Assert.Contains(((int)SetupWatchdog.Ceiling.TotalMinutes) + " minutes",
                SetupCopy.Cause(SetupFailureCause.TookTooLong));
        }

        [Fact]
        public void A_cause_never_reported_still_reads_as_a_failed_download()
            => Assert.Equal(SetupCopy.Cause(SetupFailureCause.DownloadFailed),
                View(SetupSnapshot.Failed(SetupFailureCause.None, 0)).DetailLine);

        // ── A required update outranks the setup message (4B) ──

        [Fact]
        public void A_required_update_turns_the_button_into_the_update_button()
        {
            foreach (var state in EveryVisibleState())
            {
                var v = View(state, updateLocked: true);
                Assert.Equal(CriticalUpdate.Label, v.Button.Label);
                Assert.Equal(SetupButtonAction.InstallUpdate, v.Action);
                Assert.Equal("Update required", v.StatusLine);
                Assert.Equal("Install it. Setup continues after Excel restarts.", v.DetailLine);
            }
        }

        [Fact]
        public void The_update_button_wears_the_name_the_update_pane_tells_the_user_to_click()
        {
            // The pane says "Click 'Critical Update' in the Ribbon"; with the rest of the ribbon hidden, this
            // button is the only one that can carry that name.
            var v = View(Running(), updateLocked: true);
            Assert.Contains("'" + v.Button.Label + "'", RequiredUpdateCopy.Instruction);
        }

        [Fact]
        public void A_required_update_keeps_the_rest_of_the_ribbon_hidden()
        {
            // 4B: the group carries the update button; nothing else comes back until setup finishes.
            Assert.True(View(Running(), updateLocked: true).KeepRibbonHidden);
            Assert.True(View(SetupSnapshot.Failed(SetupFailureCause.Offline, 0), updateLocked: true).KeepRibbonHidden);
        }

        [Fact]
        public void The_update_buttons_enabled_state_belongs_to_the_update_lane()
        {
            var installing = UpdateButtonView.From(UpdateButtonPhase.Installing, "1.0.1.90", enabled: false);
            var v = FirstRunSetupView.From(Running(), updateLocked: true, installing);
            Assert.False(v.Button.Enabled);
            Assert.Equal(installing.Label, v.Button.Label);
        }

        [Fact]
        public void A_required_update_after_setup_is_not_the_setup_groups_business()
        {
            Assert.False(View(SetupSnapshot.Succeeded, updateLocked: true).GroupVisible);
            Assert.False(View(SetupSnapshot.NotNeeded, updateLocked: true).GroupVisible);
        }

        // ── Words and limits ──

        [Fact]
        public void The_group_title_is_the_same_in_every_state()
            => Assert.Equal("Setup", SetupCopy.GroupLabel);

        [Fact]
        public void No_text_is_empty_and_none_exceeds_the_ribbon_limit()
        {
            foreach (var state in EveryVisibleState())
                foreach (bool locked in new[] { false, true })
                {
                    var v = View(state, locked);
                    foreach (string text in new[] { v.Button.Label, v.Button.ScreenTip, v.SuperTip, v.StatusLine, v.DetailLine, v.ImageMso })
                    {
                        Assert.False(string.IsNullOrWhiteSpace(text), $"Empty text for {state.Phase}/{state.Cause} locked={locked}.");
                        Assert.True(text.Length <= RibbonText.MaxLength);
                    }
                }
        }

        [Fact]
        public void No_apology_no_blame_no_exclamation()
        {
            foreach (var state in EveryVisibleState())
                foreach (bool locked in new[] { false, true })
                {
                    var v = View(state, locked);
                    string all = string.Join(" ", v.Button.Label, v.Button.ScreenTip, v.SuperTip, v.StatusLine, v.DetailLine);
                    foreach (string banned in new[] { "Sorry", "sorry", "Oops", "Please", "please", "!" })
                        Assert.DoesNotContain(banned, all);
                }
        }

        [Fact]
        public void The_setup_buttons_own_words_are_sentence_case()
        {
            // Only the first word is capitalised ("Retry setup", not "Retry Setup").
            foreach (string label in new[] { SetupCopy.Running, SetupCopy.RetryButton })
                Assert.Equal(label.Substring(1), label.Substring(1).ToLowerInvariant());
        }

        [Fact]
        public void The_failure_tip_repeats_the_cause_and_says_setup_also_retries_by_itself()
        {
            var v = View(SetupSnapshot.Failed(SetupFailureCause.Offline, 0));
            Assert.Contains(SetupCopy.Cause(SetupFailureCause.Offline), v.SuperTip);
            Assert.Contains("retries", v.SuperTip);
        }
    }
}
