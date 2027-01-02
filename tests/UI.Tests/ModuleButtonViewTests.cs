using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Modules;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Guard G14 (design 2.5.5 and 2.9): what a module's group and button show, first match wins, with row 5 as the
    /// owner's answer on #274 amends it ("runtime Failed and no retry pending") and row 8a for the retry it keeps. Each
    /// row's test makes its condition hold, every row above it fail, and every row below it hold too where it can, so a
    /// view that checks a lower row first gives the lower row's answer. The tip's title is the button's label and its
    /// body the state's sentence, in the words the Module tab study approved (#180, 2026-12-13). Then the view's half of
    /// guard G2: the switch never grants.
    /// </summary>
    public class ModuleButtonViewTests
    {
        // StationX as it is once it has pages (ModuleDescriptor.HasPages); row 4a reads the catalogue's own.
        private static readonly ModuleDescriptor Dark = new ModuleDescriptor(
            "stationx", "StationX", "for bridge geometry along a road", "mbi.stationx.ui", "mbi.stationx.ui.StationXModule", new string[0], 1,
            "grpStationX", new[] { new EntryCommandDescriptor("open", "btnStationX", "stationx.core") },
            new[] { new CapabilityDescriptor("stationx.core", LicenseTier.Free) }, ModuleReleaseStage.Dark, 1);

        private static readonly ModuleDescriptor Released = new ModuleDescriptor(
            "released", "Released", "for testing the view", "mbi.released.ui", "mbi.released.ui.ReleasedModule", new string[0], 1, "grpReleased",
            new[] { new EntryCommandDescriptor("open", "btnReleased", "released.core") },
            new[] { new CapabilityDescriptor("released.core", LicenseTier.Free) },
            ModuleReleaseStage.Released, 1);

        private static readonly ModuleRuntimeStatus[] Runtimes = (ModuleRuntimeStatus[])Enum.GetValues(typeof(ModuleRuntimeStatus));
        private static readonly ModuleSwitchState[] Switches = (ModuleSwitchState[])Enum.GetValues(typeof(ModuleSwitchState));
        private static readonly ModuleAccess[] Accesses = (ModuleAccess[])Enum.GetValues(typeof(ModuleAccess));
        private static readonly bool[] Both = { false, true };

        /// <summary>The access values rows 7, 8 and 9 read, one row each: every value but Off, which is row 4's.</summary>
        private static readonly ModuleAccess[] LowerRowAccesses = { ModuleAccess.Pending, ModuleAccess.Locked, ModuleAccess.Enabled };

        private static ModuleStatus Status(ModuleRuntimeStatus runtime, bool retryPending = false,
                                           ModuleSwitchState switchState = ModuleSwitchState.Unknown, string switchReason = null)
            => new ModuleStatus(runtime, runtime == ModuleRuntimeStatus.Failed ? "initialize-failed" : null, retryPending,
                                switchState, switchReason);

        private static ModuleAccessDecision Access(ModuleAccess access) => new ModuleAccessDecision(access, null);

        private static void AssertView(ModuleRibbonView view, ModuleButtonState state, bool groupVisible, bool enabled)
        {
            Assert.Equal(state, view.State);
            Assert.Equal(groupVisible, view.GroupVisible);
            Assert.Equal(enabled, view.Button.Enabled);
        }

        [Fact]
        public void Row_1_a_Dark_module_outside_a_Developer_build_is_hidden_whatever_else_holds()
        {
            // Every lower row holds for some input here. No switch row releases a Dark module (D-M3, answer A), so On
            // shows nothing either.
            foreach (bool blocked in Both)
            foreach (ModuleRuntimeStatus runtime in Runtimes)
            foreach (bool retryPending in Both)
            foreach (ModuleSwitchState switchState in Switches)
            foreach (ModuleAccess access in Accesses)
            {
                AssertView(
                    ModuleButtonView.From(Dark, false, blocked, Status(runtime, retryPending, switchState, "Paused"), Access(access)),
                    ModuleButtonState.Hidden, false, false);
            }
        }

        [Fact]
        public void Row_2_no_row_hides_a_switched_off_module_s_group_by_D_M4_answer_A()
        {
            AssertView(
                ModuleButtonView.From(Released, false, false, Status(ModuleRuntimeStatus.NotLoaded, false, ModuleSwitchState.Off), Access(ModuleAccess.Off)),
                ModuleButtonState.SwitchedOff, true, false);
        }

        [Fact]
        public void Row_3_a_required_update_disables_the_button_with_the_words_the_License_Data_and_Icons_buttons_use()
        {
            ModuleRibbonView view = ModuleButtonView.From(
                Dark, true, true, Status(ModuleRuntimeStatus.Failed, false, ModuleSwitchState.Off, "Paused"), Access(ModuleAccess.Pending));

            AssertView(view, ModuleButtonState.Blocked, true, false);
            Assert.Equal(Dark.DisplayName, view.Button.ScreenTip);
            Assert.Equal(RequiredUpdateCopy.ButtonTip, view.SuperTip);

            AssertView(
                ModuleButtonView.From(Released, false, true, Status(ModuleRuntimeStatus.Loading), Access(ModuleAccess.Locked)),
                ModuleButtonState.Blocked, true, false);
        }

        [Fact]
        public void Row_4_a_switched_off_module_is_disabled_and_its_tip_gives_the_row_s_reason()
        {
            ModuleRibbonView view = ModuleButtonView.From(
                Dark, true, false, Status(ModuleRuntimeStatus.Failed, false, ModuleSwitchState.Off, "Paused for maintenance"), Access(ModuleAccess.Pending));

            AssertView(view, ModuleButtonState.SwitchedOff, true, false);
            Assert.Equal(Dark.DisplayName, view.Button.ScreenTip);
            Assert.Equal("Paused for maintenance", view.SuperTip);
        }

        [Fact]
        public void Row_4_a_switch_Off_from_the_access_decision_alone_disables_the_button_too()
        {
            AssertView(
                ModuleButtonView.From(Dark, true, false, Status(ModuleRuntimeStatus.Ready), Access(ModuleAccess.Off)),
                ModuleButtonState.SwitchedOff, true, false);
        }

        [Fact]
        public void Row_4_comes_before_every_lower_row_whatever_the_runtime_and_the_access()
        {
            foreach (ModuleRuntimeStatus runtime in Runtimes)
            foreach (bool retryPending in Both)
            {
                foreach (ModuleAccess access in Accesses)
                {
                    AssertView(
                        ModuleButtonView.From(Dark, true, false, Status(runtime, retryPending, ModuleSwitchState.Off), Access(access)),
                        ModuleButtonState.SwitchedOff, true, false);
                }

                foreach (ModuleSwitchState switchState in Switches)
                {
                    AssertView(
                        ModuleButtonView.From(Dark, true, false, Status(runtime, retryPending, switchState), Access(ModuleAccess.Off)),
                        ModuleButtonState.SwitchedOff, true, false);
                }
            }
        }

        [Fact]
        public void Row_4a_StationX_has_no_page_yet_so_its_button_is_off_and_says_when_it_opens()
        {
            foreach (ModuleRuntimeStatus runtime in Runtimes)
            foreach (bool retryPending in Both)
            foreach (ModuleAccess access in LowerRowAccesses)
            {
                ModuleRibbonView view = ModuleButtonView.From(ModuleCatalog.StationX, true, false, Status(runtime, retryPending), Access(access));

                AssertView(view, ModuleButtonState.NoPages, true, false);
                Assert.Equal(("StationX", "StationX"), (view.Button.Label, view.Button.ScreenTip));
                Assert.Equal("Opens StationX when its first pages are ready.", view.SuperTip);
                Assert.Equal(ModuleClickAction.Ignore, ModuleButtonView.ClickActionFor(view.State));
            }

            AssertView(ModuleButtonView.From(ModuleCatalog.StationX, true, true, Status(ModuleRuntimeStatus.NotLoaded), Access(ModuleAccess.Enabled)),
                       ModuleButtonState.Blocked, true, false);
            AssertView(ModuleButtonView.From(ModuleCatalog.StationX, true, false, Status(ModuleRuntimeStatus.NotLoaded, false, ModuleSwitchState.Off), Access(ModuleAccess.Off)),
                       ModuleButtonState.SwitchedOff, true, false);
            AssertView(ModuleButtonView.From(ModuleCatalog.RebarX, true, false, Status(ModuleRuntimeStatus.NotLoaded), Access(ModuleAccess.Enabled)),
                       ModuleButtonState.Ready, true, true);
        }

        [Fact]
        public void Row_4_a_switched_off_module_with_no_reason_has_a_default_tip_and_a_long_reason_is_clamped()
        {
            ModuleRibbonView noReason = ModuleButtonView.From(
                Dark, true, false, Status(ModuleRuntimeStatus.NotLoaded, false, ModuleSwitchState.Off), Access(ModuleAccess.Off));
            ModuleRibbonView blankReason = ModuleButtonView.From(
                Dark, true, false, Status(ModuleRuntimeStatus.NotLoaded, false, ModuleSwitchState.Off, "   "), Access(ModuleAccess.Off));
            ModuleRibbonView longReason = ModuleButtonView.From(
                Dark, true, false, Status(ModuleRuntimeStatus.NotLoaded, false, ModuleSwitchState.Off, new string('x', 2000)), Access(ModuleAccess.Off));

            Assert.Equal(Dark.DisplayName, noReason.Button.ScreenTip);
            Assert.Equal("Opens StationX when it's switched back on.", noReason.SuperTip);
            Assert.Equal(Dark.DisplayName, blankReason.Button.ScreenTip);
            Assert.Equal("Opens StationX when it's switched back on.", blankReason.SuperTip);
            Assert.Equal(Dark.DisplayName, longReason.Button.ScreenTip);
            Assert.Equal(RibbonText.MaxLength, longReason.SuperTip.Length);
        }

        [Fact]
        public void Row_5_a_module_Failed_with_no_retry_pending_is_disabled_and_its_tip_says_to_restart_Excel()
        {
            foreach (ModuleAccess access in LowerRowAccesses)
            {
                ModuleRibbonView view = ModuleButtonView.From(
                    Dark, true, false, Status(ModuleRuntimeStatus.Failed, false, ModuleSwitchState.On), Access(access));

                AssertView(view, ModuleButtonState.Failed, true, false);
                Assert.Equal(Dark.DisplayName, view.Button.ScreenTip);
                // The product's name comes from Identity.Product, as it does in the sentence under test: a typed copy here
                // would pass a view that still said the old name after a rename.
                Assert.Equal(
                    "Opens StationX after you restart Excel; if it still fails, reinstall " + mbiXaddin.Core.Identity.Product + ".",
                    view.SuperTip);
            }
        }

        [Fact]
        public void Row_5_as_amended_a_module_Failed_with_its_retry_pending_stays_enabled_for_the_press_that_retries()
        {
            ModuleStatus retrying = Status(ModuleRuntimeStatus.Failed, true, ModuleSwitchState.None);

            AssertView(ModuleButtonView.From(Dark, true, false, retrying, Access(ModuleAccess.Enabled)), ModuleButtonState.RetryPending, true, true);
            AssertView(ModuleButtonView.From(Dark, true, false, retrying, Access(ModuleAccess.Locked)), ModuleButtonState.Locked, true, true);
            AssertView(ModuleButtonView.From(Dark, true, false, retrying, Access(ModuleAccess.Pending)), ModuleButtonState.CheckingPlan, true, false);
        }

        [Fact]
        public void Row_6_a_loading_module_is_disabled_and_busy()
        {
            foreach (ModuleAccess access in LowerRowAccesses)
            {
                ModuleRibbonView view = ModuleButtonView.From(
                    Dark, true, false, Status(ModuleRuntimeStatus.Loading, false, ModuleSwitchState.On), Access(access));

                AssertView(view, ModuleButtonState.Opening, true, false);
                Assert.Equal(Dark.DisplayName, view.Button.ScreenTip);
                Assert.Equal("Opening StationX...", view.SuperTip);
                Assert.Equal((char)0x2E, view.SuperTip[view.SuperTip.Length - 3]);
                Assert.Equal((char)0x2E, view.SuperTip[view.SuperTip.Length - 2]);
                Assert.Equal((char)0x2E, view.SuperTip[view.SuperTip.Length - 1]);
            }
        }

        [Fact]
        public void Row_7_a_paid_capability_waiting_for_the_licence_lane_is_disabled()
        {
            ModuleRibbonView view = ModuleButtonView.From(
                Dark, true, false, Status(ModuleRuntimeStatus.Ready), Access(ModuleAccess.Pending));

            AssertView(view, ModuleButtonState.CheckingPlan, true, false);
            Assert.Equal(Dark.DisplayName, view.Button.ScreenTip);
            // CheckingPlan's sentence is still a draft, so the body is read from the copy and not typed here.
            Assert.Equal(ModuleButtonCopy.CheckingPlan, view.SuperTip);
        }

        [Fact]
        public void Row_8_a_locked_capability_keeps_the_button_enabled()
        {
            ModuleRibbonView view = ModuleButtonView.From(
                Dark, true, false, Status(ModuleRuntimeStatus.Ready), Access(ModuleAccess.Locked));

            AssertView(view, ModuleButtonState.Locked, true, true);
            Assert.Equal(Dark.DisplayName, view.Button.ScreenTip);
            // Locked's sentence is still a draft, so the body is read from the copy and not typed here.
            Assert.Equal(ModuleButtonCopy.Locked(Dark.DisplayName), view.SuperTip);
        }

        [Fact]
        public void Row_8a_a_module_Failed_with_its_retry_pending_reads_as_RetryPending_and_still_yields_to_the_rows_above()
        {
            ModuleStatus retrying = Status(ModuleRuntimeStatus.Failed, true, ModuleSwitchState.On);

            ModuleRibbonView retryView = ModuleButtonView.From(Dark, true, false, retrying, Access(ModuleAccess.Enabled));
            AssertView(retryView, ModuleButtonState.RetryPending, true, true);
            Assert.Equal(Dark.DisplayName, retryView.Button.ScreenTip);
            Assert.Equal("Tries once more to start StationX, which didn't start last time.", retryView.SuperTip);

            AssertView(ModuleButtonView.From(Dark, true, false, retrying, Access(ModuleAccess.Locked)), ModuleButtonState.Locked, true, true);
            AssertView(ModuleButtonView.From(Dark, true, false, retrying, Access(ModuleAccess.Pending)), ModuleButtonState.CheckingPlan, true, false);
            AssertView(ModuleButtonView.From(Dark, true, false, retrying, Access(ModuleAccess.Off)), ModuleButtonState.SwitchedOff, true, false);

            ModuleStatus retryingOff = Status(ModuleRuntimeStatus.Failed, true, ModuleSwitchState.Off);
            AssertView(ModuleButtonView.From(Dark, true, false, retryingOff, Access(ModuleAccess.Enabled)), ModuleButtonState.SwitchedOff, true, false);

            AssertView(ModuleButtonView.From(Dark, true, true, retrying, Access(ModuleAccess.Enabled)), ModuleButtonState.Blocked, true, false);
        }

        [Fact]
        public void Row_9_otherwise_the_button_is_enabled()
        {
            AssertView(ModuleButtonView.From(Dark, true, false, Status(ModuleRuntimeStatus.NotLoaded), Access(ModuleAccess.Enabled)), ModuleButtonState.Ready, true, true);
            AssertView(ModuleButtonView.From(Dark, true, false, Status(ModuleRuntimeStatus.Ready), Access(ModuleAccess.Enabled)), ModuleButtonState.Ready, true, true);
            AssertView(ModuleButtonView.From(Released, false, false, Status(ModuleRuntimeStatus.NotLoaded), Access(ModuleAccess.Enabled)), ModuleButtonState.Ready, true, true);
        }

        [Fact]
        public void Retry_pending_on_a_Ready_module_is_dropped_by_the_status_so_the_button_reads_as_Ready()
        {
            ModuleRibbonView view = ModuleButtonView.From(
                Dark, true, false, Status(ModuleRuntimeStatus.Ready, true, ModuleSwitchState.On), Access(ModuleAccess.Enabled));

            AssertView(view, ModuleButtonState.Ready, true, true);
            Assert.Equal(Dark.DisplayName, view.Button.ScreenTip);
            Assert.Equal(ModuleButtonCopy.Open(Dark.DisplayName, Dark.PurposePhrase), view.SuperTip);
        }

        [Fact]
        public void Ready_StationX_SaysWhatItIsFor()
        {
            ModuleRibbonView view = ModuleButtonView.From(
                Dark, true, false, Status(ModuleRuntimeStatus.Ready), Access(ModuleAccess.Enabled));

            AssertView(view, ModuleButtonState.Ready, true, true);
            // Typed, as the other approved rows are: its words are approved, and it names no product.
            Assert.Equal("Opens StationX, for bridge geometry along a road.", view.SuperTip);
        }

        [Fact]
        public void Ready_Released_SaysWhatItIsFor()
        {
            ModuleRibbonView view = ModuleButtonView.From(
                Released, true, false, Status(ModuleRuntimeStatus.Ready), Access(ModuleAccess.Enabled));

            AssertView(view, ModuleButtonState.Ready, true, true);
            Assert.Equal("Opens Released, for testing the view.", view.SuperTip);
        }

        [Fact]
        public void G2_the_switch_never_grants_On_and_Unknown_show_what_no_row_shows_and_Off_never_enables()
        {
            foreach (ModuleDescriptor module in new[] { Dark, Released })
            foreach (bool developerBuild in Both)
            foreach (bool blocked in Both)
            foreach (ModuleRuntimeStatus runtime in Runtimes)
            foreach (bool retryPending in Both)
            foreach (ModuleAccess access in Accesses)
            {
                ModuleRibbonView withoutRow = ModuleButtonView.From(
                    module, developerBuild, blocked, Status(runtime, retryPending, ModuleSwitchState.None), Access(access));

                Assert.Equal(withoutRow, ModuleButtonView.From(
                    module, developerBuild, blocked, Status(runtime, retryPending, ModuleSwitchState.On), Access(access)));
                Assert.Equal(withoutRow, ModuleButtonView.From(
                    module, developerBuild, blocked, Status(runtime, retryPending, ModuleSwitchState.Unknown), Access(access)));
                Assert.False(ModuleButtonView.From(
                    module, developerBuild, blocked, Status(runtime, retryPending, ModuleSwitchState.Off), Access(access)).Button.Enabled);
            }
        }

        [Fact]
        public void The_label_is_the_module_s_name_in_every_state_and_every_shown_tip_fits_the_ribbon()
        {
            foreach (ModuleDescriptor module in new[] { Dark, Released })
            foreach (bool developerBuild in Both)
            foreach (bool blocked in Both)
            foreach (ModuleRuntimeStatus runtime in Runtimes)
            foreach (bool retryPending in Both)
            foreach (ModuleSwitchState switchState in Switches)
            foreach (ModuleAccess access in Accesses)
            {
                ModuleRibbonView view = ModuleButtonView.From(
                    module, developerBuild, blocked, Status(runtime, retryPending, switchState), Access(access));

                Assert.Equal(module.DisplayName, view.Button.Label);
                Assert.Equal(view.State != ModuleButtonState.Hidden, view.GroupVisible);
                if (view.GroupVisible)
                {
                    Assert.Equal(module.DisplayName, view.Button.ScreenTip);
                    Assert.False(string.IsNullOrEmpty(view.SuperTip));
                    Assert.True(view.SuperTip.Length <= RibbonText.MaxLength);
                }
                else
                {
                    Assert.Null(view.Button.ScreenTip);
                    Assert.Null(view.SuperTip);
                }
            }
        }

        [Fact]
        public void Views_that_differ_only_in_SuperTip_are_not_equal()
        {
            RibbonButtonView button = new RibbonButtonView("StationX", "StationX", true);
            ModuleRibbonView first = new ModuleRibbonView(true, ModuleButtonState.Ready, button, "First tip.");
            ModuleRibbonView second = new ModuleRibbonView(true, ModuleButtonState.Ready, button, "Second tip.");
            ModuleRibbonView sameAsFirst = new ModuleRibbonView(true, ModuleButtonState.Ready, button, "First tip.");
            ModuleRibbonView withNullTip = new ModuleRibbonView(true, ModuleButtonState.Ready, button, null);

            Assert.NotEqual(first, second);
            Assert.False(first.Equals(second));
            Assert.False(first.Equals((object)second));
            Assert.NotEqual(first, withNullTip);
            Assert.Equal(first, sameAsFirst);
            Assert.Equal(first.GetHashCode(), sameAsFirst.GetHashCode());
            Assert.Equal(withNullTip.GetHashCode(), new ModuleRibbonView(true, ModuleButtonState.Ready, button, null).GetHashCode());
            Assert.EndsWith(", \"First tip.\"", first.ToString(), StringComparison.Ordinal);
            Assert.EndsWith(", \"\"", withNullTip.ToString(), StringComparison.Ordinal);
        }

        [Fact]
        public void A_missing_module_or_status_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => ModuleButtonView.From(null, true, false, ModuleStatus.Initial, Access(ModuleAccess.Enabled)));
            Assert.Throws<ArgumentNullException>(() => ModuleButtonView.From(Dark, true, false, null, Access(ModuleAccess.Enabled)));
        }
    }
}
