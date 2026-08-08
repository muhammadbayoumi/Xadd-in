using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The user-action origin used to be one flag: set on BeginUserAction, cleared on dispose. Services
    /// read it before showing a dialog, which asked "is SOMEONE doing SOMETHING?" — and that is the
    /// wrong question twice over. These tests are the two failures, written as what actually happened.
    /// </summary>
    public class UserActionTrackerTests
    {
        [Fact]
        public void Nothing_in_flight_by_default()
        {
            var t = new UserActionTracker();
            Assert.False(t.IsActive);
            Assert.Equal(0, t.LaneMask);
        }

        // ── Failure 1: not counted ──

        [Fact]
        public void A_nested_scope_closing_does_not_end_the_outer_one()
        {
            // UpdateCommand opens a scope for the check and a second, nested one for the install.
            // Un-counted, closing the inner scope flipped the origin back to Background while the outer
            // was still open — so every status-bar line written afterwards was silently discarded and
            // nothing on screen showed that it had been.
            var t = new UserActionTracker();
            t.Enter(BootLane.Update);
            t.Enter(BootLane.Update);

            t.Exit(BootLane.Update);

            Assert.True(t.IsActive);
            Assert.True(t.IsActiveFor(BootLane.Update));

            t.Exit(BootLane.Update);
            Assert.False(t.IsActive);
            Assert.False(t.IsActiveFor(BootLane.Update));
        }

        [Fact]
        public void An_unbalanced_exit_cannot_drive_the_count_negative()
        {
            // A stray dispose must not leave the tracker owing a scope, or the NEXT real user action
            // would be reported as background.
            var t = new UserActionTracker();
            t.Exit();
            t.Exit(BootLane.Data);

            t.Enter(BootLane.Data);
            Assert.True(t.IsActive);
            Assert.True(t.IsActiveFor(BootLane.Data));
        }

        // ── Failure 2: not attributed ──

        [Fact]
        public void One_lanes_action_does_not_speak_for_another()
        {
            // THE defect. Boot and reconnect run four services at once. With one global flag, a click on
            // any button answered "yes" for all of them, so a background icon-sync or licence failure
            // popped a modal about a lane the user had never touched.
            var t = new UserActionTracker();
            t.Enter(BootLane.Data);

            Assert.True(t.IsActiveFor(BootLane.Data));
            Assert.False(t.IsActiveFor(BootLane.Icon));
            Assert.False(t.IsActiveFor(BootLane.License));
            Assert.False(t.IsActiveFor(BootLane.Update));
            Assert.False(t.IsActiveFor(BootLane.Asset));
        }

        [Fact]
        public void A_data_click_does_not_authorise_a_licence_dialog()
        {
            // The concrete case: DataCommand re-verifies the licence inside its own scope, so a licence
            // failure during a DATA click raised a red "License Security" box on the Data button.
            var t = new UserActionTracker();
            t.Enter(BootLane.Data);

            Assert.False(
                t.IsActiveFor(BootLane.License),
                "A Data click must not let the licence service interrupt with its own dialog.");
        }

        [Fact]
        public void Two_lanes_can_be_live_at_once_and_end_independently()
        {
            var t = new UserActionTracker();
            t.Enter(BootLane.Data);
            t.Enter(BootLane.Icon);

            t.Exit(BootLane.Data);

            Assert.False(t.IsActiveFor(BootLane.Data));
            Assert.True(t.IsActiveFor(BootLane.Icon));
            Assert.True(t.IsActive);
        }

        // ── The lane-less scopes (export, download) ──

        [Fact]
        public void A_laneless_action_is_active_but_claims_no_lane()
        {
            // ActionRouter's export and download are user actions — the status bar must show — but they
            // belong to none of the five lanes and must not authorise any lane's dialog.
            var t = new UserActionTracker();
            t.Enter();

            Assert.True(t.IsActive);
            Assert.Equal(0, t.LaneMask);
            foreach (BootLane lane in System.Enum.GetValues(typeof(BootLane)))
                Assert.False(t.IsActiveFor(lane));
        }

        // ── The mask that travels on the snapshot ──

        [Fact]
        public void The_mask_round_trips_every_lane()
        {
            // The snapshot carries an int, not the tracker. If the mask and the reader ever disagree,
            // every dialog gate silently inverts.
            foreach (BootLane lane in System.Enum.GetValues(typeof(BootLane)))
            {
                var t = new UserActionTracker();
                t.Enter(lane);

                Assert.True(UserActionTracker.MaskHas(t.LaneMask, lane));

                foreach (BootLane other in System.Enum.GetValues(typeof(BootLane)))
                    if (other != lane)
                        Assert.False(UserActionTracker.MaskHas(t.LaneMask, other));
            }
        }

        [Fact]
        public void Every_lane_gets_its_own_bit()
        {
            // Guards the day a lane is inserted in the MIDDLE of the enum: two lanes sharing a bit would
            // make one lane's click authorise the other's dialog, silently.
            var t = new UserActionTracker();
            foreach (BootLane lane in System.Enum.GetValues(typeof(BootLane)))
                t.Enter(lane);

            int expected = 0;
            foreach (BootLane lane in System.Enum.GetValues(typeof(BootLane)))
                expected |= 1 << (int)lane;

            Assert.Equal(expected, t.LaneMask);
            Assert.Equal(System.Enum.GetValues(typeof(BootLane)).Length, System.Convert.ToString(t.LaneMask, 2).Replace("0", "").Length);
        }

        [Fact]
        public void An_empty_mask_authorises_nothing()
        {
            foreach (BootLane lane in System.Enum.GetValues(typeof(BootLane)))
                Assert.False(UserActionTracker.MaskHas(0, lane));
        }
    }
}
