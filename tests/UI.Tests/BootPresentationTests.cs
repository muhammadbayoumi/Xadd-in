using System;
using System.Linq;
using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// On a first run the ribbon shows one button and hides the rest, so the wait reads as intentional
    /// rather than broken — and it MUST come back, always, whatever happens next.
    ///
    /// <para>
    /// Hiding is the easy half. The half that decides whether this feature is safe to ship is the exit:
    /// a corporate network that blocks the icon repository, a 404, a proxy — any of these could
    /// otherwise leave a user with a permanently empty ribbon and no explanation, which is strictly
    /// worse than today's ugly-but-working one. So there are two independent ways out, and the tests
    /// below exist mostly to prove neither can be removed by accident.
    /// </para>
    /// </summary>
    public class BootPresentationTests
    {
        // ── Hiding at all ──

        [Fact]
        public void A_machine_that_already_has_an_icon_set_hides_nothing()
        {
            // Second run onwards. There is no wait to explain, so there is nothing to hide.
            Assert.False(BootPresentation.ShouldHideUntilReady(hasLocalIconSet: true));
        }

        [Fact]
        public void A_machine_with_no_icon_set_at_all_hides_until_one_arrives()
        {
            Assert.True(BootPresentation.ShouldHideUntilReady(hasLocalIconSet: false));
        }

        [Fact]
        public void Hiding_keys_on_HAVING_icons_not_on_having_RENDERED_them()
        {
            // The regression this feature shipped with, stated as a test. Rendering completes in the
            // background AFTER the ribbon loads — every session logs "Icons not pre-rendered yet",
            // warm or cold — so keying on readiness hid the entire ribbon on EVERY launch. The owner
            // reported it as the add-in not appearing in Excel at all, which is exactly what it looks
            // like.
            //
            // Read the parameter name: it must remain a question about POSSESSION, not readiness.
            var parameter = typeof(BootPresentation)
                .GetMethod(nameof(BootPresentation.ShouldHideUntilReady))
                .GetParameters()[0];

            Assert.Equal("hasLocalIconSet", parameter.Name);
        }

        // ── Exit 1: the lane reported a terminal outcome ──

        [Theory]
        [InlineData(IconSyncStatus.Succeeded)]
        [InlineData(IconSyncStatus.UpToDate)]
        [InlineData(IconSyncStatus.Cached)]
        [InlineData(IconSyncStatus.Error)]      // failure reveals too — this is the point
        public void Every_terminal_state_reveals_the_ribbon(IconSyncStatus state)
            => Assert.True(BootPresentation.ShouldReveal(state, TimeSpan.Zero));

        [Theory]
        [InlineData(IconSyncStatus.Idle)]
        [InlineData(IconSyncStatus.Checking)]
        [InlineData(IconSyncStatus.Syncing)]
        public void Work_still_in_flight_does_not_reveal_yet(IconSyncStatus state)
            => Assert.False(BootPresentation.ShouldReveal(state, TimeSpan.Zero));

        // ── Exit 2: the backstop, for when the lane never reports at all ──

        [Fact]
        public void The_ribbon_returns_even_if_the_lane_never_reports()
        {
            // The case that makes this safe to ship: the pipeline died, the lane threw before setting a
            // state, the machine is so slow the sync is still running minutes later. Without this the
            // add-in is bricked for that session.
            Assert.True(BootPresentation.ShouldReveal(IconSyncStatus.Idle, BootPresentation.RevealBackstop));
            Assert.True(BootPresentation.ShouldReveal(
                IconSyncStatus.Syncing, BootPresentation.RevealBackstop + TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void The_backstop_is_short_enough_to_be_a_wait_and_not_an_outage()
        {
            Assert.InRange(BootPresentation.RevealBackstop.TotalSeconds, 5, 60);
        }

        // ── Reducing to ONE control, not one group ──
        //
        // Hiding whole groups left the icon button's four room-mates on screen wearing blank
        // placeholders. These prove the second level of hiding, and — far more importantly — that it
        // cannot swallow the one control the whole feature is built around.

        private sealed class Ctl
        {
            public Ctl(string name) { Name = name; }
            public string Name { get; }
            public override string ToString() => Name;
        }

        [Fact]
        public void The_button_that_explains_the_wait_is_never_among_the_hidden()
        {
            var keep = new Ctl("btnSyncIcons");
            var group = new[] { new Ctl("btnCheckUpdates"), keep, new Ctl("btnLog") };

            Assert.DoesNotContain(keep, BootPresentation.SiblingsToHide(group, keep));
        }

        [Fact]
        public void Every_other_control_in_the_group_is_hidden()
        {
            // The five controls of group2, as the designer declares them.
            var keep = new Ctl("btnSyncIcons");
            var group = new[]
            {
                new Ctl("btnCheckUpdates"), keep, new Ctl("btnSyncAssets"),
                new Ctl("btnLog"), new Ctl("mnuNotifications")
            };

            var hidden = BootPresentation.SiblingsToHide(group, keep);

            Assert.Equal(4, hidden.Count);
            Assert.Equal(
                new[] { "btnCheckUpdates", "btnSyncAssets", "btnLog", "mnuNotifications" },
                hidden.Select(c => c.Name));
        }

        [Fact]
        public void A_group_that_does_not_contain_the_kept_control_is_left_completely_alone()
        {
            // The dangerous shape: someone nests btnSyncIcons inside a RibbonBox, so it is no longer a
            // direct item of the group. Hiding "everything except it" would then hide EVERYTHING, and the
            // reduced ribbon becomes an empty ribbon — the exact outage this feature exists to prevent.
            // Refusing to act is the only safe answer to a layout the rule does not recognise.
            var group = new[] { new Ctl("someBox"), new Ctl("btnLog") };

            Assert.Empty(BootPresentation.SiblingsToHide(group, new Ctl("btnSyncIcons")));
        }

        [Fact]
        public void A_missing_group_or_a_missing_button_hides_nothing()
        {
            Assert.Empty(BootPresentation.SiblingsToHide<Ctl>(null, new Ctl("btnSyncIcons")));
            Assert.Empty(BootPresentation.SiblingsToHide(new[] { new Ctl("btnLog") }, null));
        }

        [Fact]
        public void A_null_slot_in_the_group_is_skipped_rather_than_hidden()
        {
            // Ribbon collections are built at runtime; a null entry must not reach the COM write, where
            // it would throw and take the whole boot presentation down the catch path.
            var keep = new Ctl("btnSyncIcons");
            var hidden = BootPresentation.SiblingsToHide(new[] { null, keep, new Ctl("btnLog") }, keep);

            Assert.Equal(new[] { "btnLog" }, hidden.Select(c => c.Name));
        }

        [Fact]
        public void Identity_is_reference_equality_not_a_lookalike()
        {
            // Two distinct controls could carry the same name. Only the instance actually on the ribbon
            // may survive; a namesake must still be hidden, or two buttons stay visible.
            var keep = new Ctl("btnSyncIcons");
            var twin = new Ctl("btnSyncIcons");

            Assert.Equal(new[] { twin }, BootPresentation.SiblingsToHide(new[] { keep, twin }, keep));
        }

        // ── The label, which is the only thing on screen while hidden ──

        private static string IconLabel(ConnectivityStatus connectivity, bool firstRun = false) =>
            IconButtonView.From(
                state: IconSyncStatus.Idle,
                blocked: false,
                firstRun: firstRun,
                connectivity: connectivity,
                enabled: true,
                percent: 0,
                displayVersion: "1").Label;

        [Fact]
        public void Before_the_network_has_been_probed_the_button_does_not_claim_to_be_offline()
        {
            // The lie found while checking this feature's premise: IconButtonView tested Checking and
            // Syncing before !isOnline, and IsOnline collapses "not asked yet" into "not online". So
            // between ribbon load and the Stage 2 probe, a perfectly online machine read "Offline Icons"
            // — and under this feature that button is the ONLY thing on screen.
            Assert.NotEqual(IconLabels.Offline, IconLabel(ConnectivityStatus.Unknown));
            Assert.NotEqual(IconLabels.Offline, IconLabel(ConnectivityStatus.Checking));
        }

        [Fact]
        public void A_confirmed_offline_machine_is_still_told_so()
        {
            // The other half: the fix must not cost the honest offline message it replaces.
            Assert.Equal(IconLabels.Offline, IconLabel(ConnectivityStatus.Offline));
        }

        [Fact]
        public void The_label_is_never_empty_in_any_combination()
        {
            // It is the only thing on screen during a first run. A blank one is the failure this whole
            // feature exists to prevent, restated in a single control.
            foreach (IconSyncStatus s in Enum.GetValues(typeof(IconSyncStatus)))
                foreach (ConnectivityStatus c in Enum.GetValues(typeof(ConnectivityStatus)))
                    foreach (bool blocked in new[] { true, false })
                        foreach (bool firstRun in new[] { true, false })
                        {
                            var view = IconButtonView.From(s, blocked, firstRun, c, true, 0, "1");
                            Assert.False(string.IsNullOrWhiteSpace(view.Label),
                                $"Empty label for state={s}, connectivity={c}, blocked={blocked}, firstRun={firstRun}.");
                        }
        }

        // ── The first-run caption ──
        //
        // The button speaks for the whole add-in while it is alone on the ribbon, so it must NOT narrate
        // the icon lane. These pin that down: one caption for the entire wait, whatever the lane is doing.

        [Fact]
        public void The_first_run_caption_replaces_every_icon_lane_state()
        {
            // Idle -> Checking -> Syncing -> Succeeded all pass in the ~13 s a first run takes. Without
            // this the user watches four captions they have no context for, on the only button they can
            // see. Connectivity varied too, because "Offline Icons" is just as wrong here.
            foreach (IconSyncStatus s in Enum.GetValues(typeof(IconSyncStatus)))
                foreach (ConnectivityStatus c in Enum.GetValues(typeof(ConnectivityStatus)))
                {
                    var view = IconButtonView.From(s, blocked: false, firstRun: true,
                        connectivity: c, enabled: true, percent: 0, displayVersion: "1");

                    // StartsWith, not Equal: the caption carries the progress bar after the prefix.
                    Assert.StartsWith(IconLabels.FirstRun, view.Label);
                }
        }

        [Fact]
        public void A_required_update_still_outranks_the_first_run_caption()
        {
            // The one state that must survive: its caption is an instruction. Hidden behind the setup
            // message, a blocked user sees one button, one soothing sentence, and no way forward.
            Assert.Equal(IconLabels.Locked,
                IconButtonView.From(IconSyncStatus.Idle, blocked: true, firstRun: true,
                    connectivity: ConnectivityStatus.Online, enabled: false, percent: 0, displayVersion: "1").Label);
        }

        [Fact]
        public void The_caption_returns_to_the_real_state_the_moment_the_first_run_ends()
        {
            // The failure this guards is a caption frozen on "Setting Up mbiX..." after the ribbon came
            // back — which is what deriving the flag from "no local manifest" would have produced on a
            // failed download, since a failed download never writes a manifest.
            Assert.Equal(IconLabels.Error,
                IconButtonView.From(IconSyncStatus.Error, blocked: false, firstRun: false,
                    connectivity: ConnectivityStatus.Online, enabled: true, percent: 0, displayVersion: "1").Label);
        }

        [Fact]
        public void The_first_run_caption_is_not_one_of_the_icon_lane_captions()
        {
            // It has to read as the add-in starting, not as an icon operation. Also protects the
            // StateIcons contract: labels are keys in icons_map.json, so a duplicate would silently
            // share another state's icon.
            var laneLabels = new[]
            {
                IconLabels.Locked, IconLabels.Checking, IconLabels.Syncing, IconLabels.Offline,
                IconLabels.Cached, IconLabels.Error, IconLabels.Succeeded, IconLabels.UpToDate,
                IconLabels.Idle
            };

            Assert.DoesNotContain(IconLabels.FirstRun, laneLabels);
            Assert.DoesNotContain("Icon", IconLabels.FirstRun);
        }
    }
}
