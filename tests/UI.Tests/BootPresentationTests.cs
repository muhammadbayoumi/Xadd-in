using System;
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

        // ── The label, which is the only thing on screen while hidden ──

        private static string IconLabel(ConnectivityStatus connectivity) =>
            IconButtonView.From(
                state: IconSyncStatus.Idle,
                blocked: false,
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
                    {
                        var view = IconButtonView.From(s, blocked, c, true, 0, "1");
                        Assert.False(string.IsNullOrWhiteSpace(view.Label),
                            $"Empty label for state={s}, connectivity={c}, blocked={blocked}.");
                    }
        }
    }
}
