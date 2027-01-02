using System;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Modules;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The module command's two decisions (design 2.4.3 and 2.5.5; part (b4) of M1, #127). <c>ForEntry</c> turns the
    /// facts the command reads from the state into the access the entry command's capability gets, then into the
    /// view; <c>ClickActionFor</c> says what a press does in each state, because a press can race a state change.
    /// </summary>
    public class ModuleEntryViewTests
    {
        // StationX as it is once it has pages (ModuleDescriptor.HasPages); row 4a reads the catalogue's own.
        private static readonly ModuleDescriptor Dark = new ModuleDescriptor(
            "stationx", "StationX", "for bridge geometry along a road", "mbi.stationx.ui", "mbi.stationx.ui.StationXModule", new string[0], 1,
            "grpStationX", new[] { new EntryCommandDescriptor("open", "btnStationX", "stationx.core") },
            new[] { new CapabilityDescriptor("stationx.core", LicenseTier.Free) }, ModuleReleaseStage.Dark, 1);

        private static ModuleDescriptor WithTier(LicenseTier tier)
            => new ModuleDescriptor(
                "paid", "Paid", "for testing the plan gate", "mbi.paid.ui", "mbi.paid.ui.PaidModule", new string[0], 1,
                "grpPaid", new[] { new EntryCommandDescriptor("open", "btnPaid", "paid.core") },
                new[] { new CapabilityDescriptor("paid.core", tier) }, ModuleReleaseStage.Released, 1);

        private static readonly ModuleStatus NotLoaded = ModuleStatus.Initial;

        private static ModuleStatus SwitchedOff()
            => new ModuleStatus(ModuleRuntimeStatus.NotLoaded, null, false, ModuleSwitchState.Off, null);

        [Fact]
        public void StationX_is_Free_so_a_Developer_build_shows_it_ready_in_every_licence_state()
        {
            // Every StationX capability is Free until tiers are decided (design 2.7): no licence state locks it (G3).
            foreach (bool laneReady in new[] { false, true })
            foreach (bool active in new[] { false, true })
            foreach (LicenseTier tier in (LicenseTier[])Enum.GetValues(typeof(LicenseTier)))
            {
                ModuleRibbonView view = ModuleButtonView.ForEntry(Dark, NotLoaded, true, false, laneReady, active, tier);
                Assert.Equal(ModuleButtonState.Ready, view.State);
                Assert.True(view.GroupVisible);
                Assert.True(view.Button.Enabled);
            }
        }

        [Fact]
        public void A_Dark_module_outside_a_Developer_build_is_hidden()
        {
            ModuleRibbonView view = ModuleButtonView.ForEntry(Dark, NotLoaded, false, false, true, true, LicenseTier.Free);
            Assert.Equal(ModuleButtonState.Hidden, view.State);
            Assert.False(view.GroupVisible);
        }

        [Fact]
        public void The_status_switch_reaches_the_view()
        {
            ModuleRibbonView view = ModuleButtonView.ForEntry(Dark, SwitchedOff(), true, false, true, true, LicenseTier.Free);
            Assert.Equal(ModuleButtonState.SwitchedOff, view.State);
            Assert.False(view.Button.Enabled);
        }

        [Fact]
        public void The_block_reaches_the_view()
        {
            ModuleRibbonView view = ModuleButtonView.ForEntry(Dark, NotLoaded, true, true, true, true, LicenseTier.Free);
            Assert.Equal(ModuleButtonState.Blocked, view.State);
        }

        [Fact]
        public void A_paid_capability_waits_for_the_licence_lane_then_follows_the_plan()
        {
            ModuleDescriptor paid = WithTier(LicenseTier.Premium);

            Assert.Equal(ModuleButtonState.CheckingPlan,
                ModuleButtonView.ForEntry(paid, NotLoaded, false, false, false, true, LicenseTier.Premium).State);
            Assert.Equal(ModuleButtonState.Locked,
                ModuleButtonView.ForEntry(paid, NotLoaded, false, false, true, false, LicenseTier.Premium).State);
            Assert.Equal(ModuleButtonState.Locked,
                ModuleButtonView.ForEntry(paid, NotLoaded, false, false, true, true, LicenseTier.Free).State);
            Assert.Equal(ModuleButtonState.Ready,
                ModuleButtonView.ForEntry(paid, NotLoaded, false, false, true, true, LicenseTier.Premium).State);
        }

        [Fact]
        public void A_null_module_or_status_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() =>
                ModuleButtonView.ForEntry(null, NotLoaded, true, false, true, true, LicenseTier.Free));
            Assert.Throws<ArgumentNullException>(() =>
                ModuleButtonView.ForEntry(Dark, null, true, false, true, true, LicenseTier.Free));
        }

        [Theory]
        [InlineData(ModuleButtonState.Ready, ModuleClickAction.Open)]
        [InlineData(ModuleButtonState.RetryPending, ModuleClickAction.Open)]
        [InlineData(ModuleButtonState.Locked, ModuleClickAction.ShowLocked)]
        [InlineData(ModuleButtonState.Hidden, ModuleClickAction.Ignore)]
        [InlineData(ModuleButtonState.Blocked, ModuleClickAction.Ignore)]
        [InlineData(ModuleButtonState.SwitchedOff, ModuleClickAction.Ignore)]
        [InlineData(ModuleButtonState.Failed, ModuleClickAction.Ignore)]
        [InlineData(ModuleButtonState.Opening, ModuleClickAction.Ignore)]
        [InlineData(ModuleButtonState.CheckingPlan, ModuleClickAction.Ignore)]
        public void A_press_opens_only_from_Ready_or_a_pending_retry(ModuleButtonState state, ModuleClickAction expected)
        {
            Assert.Equal(expected, ModuleButtonView.ClickActionFor(state));
        }

        [Fact]
        public void Every_state_has_a_click_action()
        {
            // A state added later must be decided here too, not fall through to a default that opens.
            foreach (ModuleButtonState state in (ModuleButtonState[])Enum.GetValues(typeof(ModuleButtonState)))
            {
                ModuleClickAction action = ModuleButtonView.ClickActionFor(state);
                Assert.True(Enum.IsDefined(typeof(ModuleClickAction), action));
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => ModuleButtonView.ClickActionFor((ModuleButtonState)99));
        }

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(true, false, true)]
        [InlineData(false, true, true)]
        [InlineData(true, true, true)]
        public void A_press_is_blocked_by_the_latch_or_by_the_raw_flag(bool latchBlocked, bool updateRequired, bool expected)
        {
            // Design 2.4.3: a press can come before the latch has seen the notification, so it reads both.
            Assert.Equal(expected, ModuleButtonView.PressBlocked(latchBlocked, updateRequired));
        }
    }
}
