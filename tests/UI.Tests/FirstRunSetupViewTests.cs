using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Modules;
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
            Assert.Contains(SetupCopy.Duration(SetupWatchdog.NoProgressLimit),
                SetupCopy.Cause(SetupFailureCause.NoProgress));
            Assert.Contains(SetupCopy.Duration(SetupWatchdog.Ceiling),
                SetupCopy.Cause(SetupFailureCause.TookTooLong));
        }

        [Theory]
        [InlineData(30, "30 seconds")]
        [InlineData(180, "3 minutes")]
        [InlineData(150, "150 seconds")]   // a ceiling of 2.5 min: an (int) cast said "2 minutes"
        [InlineData(60, "1 minute")]
        [InlineData(1, "1 second")]
        [InlineData(2.5, "2.5 seconds")]
        public void A_threshold_reads_whole_and_in_the_right_number(double seconds, string expected)
            => Assert.Equal(expected, SetupCopy.Duration(TimeSpan.FromSeconds(seconds)));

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
                // The group must stay on screen: it carries the only button that installs the update, and
                // the rest of the ribbon - btnCheckUpdates included - is held back. A false here leaves the
                // RateX tab empty while the pane says "Click 'Critical Update' in the Ribbon".
                Assert.True(v.GroupVisible);
                Assert.True(v.KeepRibbonHidden);
                Assert.Equal(CriticalUpdate.Label, v.Button.Label);
                Assert.Equal(CriticalUpdate.ScreenTip, v.Button.ScreenTip);
                Assert.Equal(SetupCopy.UpdateSuperTip, v.SuperTip);
                Assert.Equal(SetupImages.Update, v.ImageMso);
                Assert.Equal(SetupButtonAction.InstallUpdate, v.Action);
                Assert.Equal("Install the update to continue", v.StatusLine);
                Assert.Equal("Setup continues after Excel restarts.", v.DetailLine);
            }
        }

        [Fact]
        public void A_required_update_has_one_name_on_screen()
        {
            // "Critical Update" is the state's one name: the button, the pane title and its instruction all
            // read it. The status line under the button gives an instruction instead of a second name - the
            // pairing "Update required" beside "Critical Update" is what commit 096104c removed elsewhere.
            var v = View(Running(), updateLocked: true);
            Assert.Equal(UpdateLabels.Critical, v.Button.Label);
            foreach (string line in new[] { v.StatusLine, v.DetailLine, v.SuperTip })
                Assert.DoesNotContain("required", line, StringComparison.OrdinalIgnoreCase);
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

        [Fact]
        public void The_screen_tip_names_the_product_from_its_one_source()
        {
            // Owner decision 3: the product name comes from Identity.Product. A typed copy here kept the old
            // name on the first words a new user hovers over when the product was renamed.
            Assert.Equal("Set up " + mbiXaddin.Core.Identity.Product, SetupCopy.RunningScreenTip);
            Assert.Equal(SetupCopy.RunningScreenTip, View(Running()).Button.ScreenTip);
        }

        // ── The publish filter and the view agree (LooksSameAs, SetupGroupView equality) ──

        [Fact]
        public void Two_views_are_equal_only_when_all_eight_fields_are()
        {
            var a = View(Running(40, 2));
            Assert.Equal(a, View(Running(40, 2)));
            Assert.True(a == View(Running(40, 2)));
            Assert.Equal(a.GetHashCode(), View(Running(40, 2)).GetHashCode());

            Assert.NotEqual(a, View(Running(41, 2)));                       // status line
            Assert.NotEqual(a, View(Running(40, 8)));                       // detail line
            Assert.NotEqual(a, View(Running(40, 2), updateLocked: true));   // every update field
            Assert.NotEqual(a, View(SetupSnapshot.Failed(SetupFailureCause.Offline, 40)));
            Assert.NotEqual(a, SetupGroupView.Hidden);                      // visibility
        }

        [Fact]
        public void The_publish_filter_separates_what_the_view_shows()
        {
            var w = FirstRunSetupView.LongWaitAfter;
            Assert.False(Running(40, 2).LooksSameAs(Running(41, 2), w));                 // a whole percent
            Assert.False(Running(40, 6).LooksSameAs(Running(40, 7), w));                 // the seven-second line
            Assert.False(Running(40, 2).LooksSameAs(SetupSnapshot.Failed(SetupFailureCause.Offline, 40), w));
            Assert.False(SetupSnapshot.Failed(SetupFailureCause.Offline, 40)
                .LooksSameAs(SetupSnapshot.Failed(SetupFailureCause.NoProgress, 40), w)); // the cause
            Assert.False(Running(40, 2).LooksSameAs(null, w));
            Assert.True(Running(40, 2).LooksSameAs(Running(40, 3), w));                  // same side of the line
        }

        [Fact]
        public void When_the_filter_calls_two_snapshots_the_same_the_view_is_the_same()
        {
            // The coordinator publishes only when LooksSameAs says the snapshot changed, so LooksSameAs must
            // never call two snapshots the same while the ribbon would show them differently - or a change
            // the user should see is swallowed until something unrelated re-renders the group.
            var grid = new List<SetupSnapshot>();
            foreach (int percent in new[] { 0, 1, 50, 99 })
                foreach (double seconds in new[] { 0, 6.9, 7, 30 })
                    grid.Add(Running(percent, seconds));
            foreach (SetupFailureCause cause in Enum.GetValues(typeof(SetupFailureCause)))
                foreach (int percent in new[] { 0, 50 })
                    grid.Add(SetupSnapshot.Failed(cause, percent));
            grid.Add(SetupSnapshot.Succeeded);
            grid.Add(SetupSnapshot.NotNeeded);

            foreach (bool locked in new[] { false, true })
                foreach (var a in grid)
                    foreach (var b in grid)
                        if (a.LooksSameAs(b, FirstRunSetupView.LongWaitAfter))
                            Assert.True(View(a, locked).Equals(View(b, locked)),
                                $"LooksSameAs({a}, {b}) but the views differ (locked={locked})");
        }

        // ── Which tabs the first-run setup reduces (design 2.5.5, G15) ──

        [Fact]
        public void The_setup_leaves_the_Module_tab_as_it_is()
        {
            Assert.False(FirstRunSetupView.ShouldReduceTab(ModuleCatalog.TabControl));
        }

        [Theory]
        [InlineData("tabRateX")]
        [InlineData("tabRepository")]
        [InlineData("TabModule")]
        [InlineData("tabmodule")]
        [InlineData("tabModule ")]
        [InlineData(" tabModule")]
        [InlineData("")]
        public void The_setup_reduces_every_other_tab(string tabName)
        {
            Assert.True(FirstRunSetupView.ShouldReduceTab(tabName));
        }

        [Fact]
        public void A_tab_with_no_name_is_reduced_as_before()
        {
            Assert.True(FirstRunSetupView.ShouldReduceTab(null));
        }

        [Fact]
        public void The_Module_tab_is_the_designers_tabModule()
        {
            // Typed once: the name design 2.5.1 gives the tab. The ribbon task ties it to the designer.
            Assert.Equal("tabModule", ModuleCatalog.TabControl);
        }
    }
}
