using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Modules;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Guards G2 and G3 (design 2.7 and 2.9): who may press a module's button. Design 2.7's table first, row for row; then
    /// every combination of the facts, so that the switch never grants and Free never locks, in any licence state.
    /// </summary>
    public class ModuleAccessPolicyTests
    {
        private static readonly ModuleSwitchState[] Switches = (ModuleSwitchState[])Enum.GetValues(typeof(ModuleSwitchState));
        private static readonly LicenseTier[] Tiers = (LicenseTier[])Enum.GetValues(typeof(LicenseTier));
        private static readonly bool[] Both = { false, true };

        private static IEnumerable<AccessFacts> EveryFacts(ModuleSwitchState switchState) =>
            from ready in Both
            from active in Both
            from tier in Tiers
            select new AccessFacts(switchState, ready, active, tier);

        [Theory]
        // Switch Off: Off, whatever the plan.
        [InlineData(ModuleSwitchState.Off, LicenseTier.Free, true, true, LicenseTier.Admin, ModuleAccess.Off, "switched-off")]
        [InlineData(ModuleSwitchState.Off, LicenseTier.Premium, true, true, LicenseTier.Admin, ModuleAccess.Off, "switched-off")]
        // Free: Enabled, whatever the licence.
        [InlineData(ModuleSwitchState.None, LicenseTier.Free, false, false, LicenseTier.Free, ModuleAccess.Enabled, null)]
        [InlineData(ModuleSwitchState.On, LicenseTier.Free, false, false, LicenseTier.Free, ModuleAccess.Enabled, null)]
        [InlineData(ModuleSwitchState.Unknown, LicenseTier.Free, false, false, LicenseTier.Free, ModuleAccess.Enabled, null)]
        // Standard: Pending until the licence lane is ready, then Locked or Enabled by the plan.
        [InlineData(ModuleSwitchState.None, LicenseTier.Standard, false, true, LicenseTier.Premium, ModuleAccess.Pending, "checking-plan")]
        [InlineData(ModuleSwitchState.None, LicenseTier.Standard, true, false, LicenseTier.Premium, ModuleAccess.Locked, "plan")]
        [InlineData(ModuleSwitchState.None, LicenseTier.Standard, true, true, LicenseTier.Free, ModuleAccess.Locked, "plan")]
        [InlineData(ModuleSwitchState.None, LicenseTier.Standard, true, true, LicenseTier.Standard, ModuleAccess.Enabled, null)]
        [InlineData(ModuleSwitchState.On, LicenseTier.Standard, true, true, LicenseTier.Premium, ModuleAccess.Enabled, null)]
        [InlineData(ModuleSwitchState.Unknown, LicenseTier.Standard, true, true, LicenseTier.Admin, ModuleAccess.Enabled, null)]
        // Premium: Standard is not enough.
        [InlineData(ModuleSwitchState.None, LicenseTier.Premium, true, true, LicenseTier.Standard, ModuleAccess.Locked, "plan")]
        [InlineData(ModuleSwitchState.None, LicenseTier.Premium, true, true, LicenseTier.Premium, ModuleAccess.Enabled, null)]
        [InlineData(ModuleSwitchState.On, LicenseTier.Premium, true, true, LicenseTier.Admin, ModuleAccess.Enabled, null)]
        public void Each_row_of_the_design_table_decides_as_written(
            ModuleSwitchState switchState, LicenseTier minTier, bool laneReady, bool active, LicenseTier tier,
            ModuleAccess access, string reason)
        {
            ModuleAccessDecision decision = ModuleAccessPolicy.Decide(minTier, new AccessFacts(switchState, laneReady, active, tier));

            Assert.Equal(access, decision.Access);
            Assert.Equal(reason, decision.Reason);
        }

        [Fact]
        public void G2_the_switch_never_grants_On_and_Unknown_decide_as_no_row_does_and_Off_is_always_Off()
        {
            foreach (LicenseTier minTier in Tiers)
            {
                foreach (AccessFacts none in EveryFacts(ModuleSwitchState.None))
                {
                    ModuleAccessDecision withoutRow = ModuleAccessPolicy.Decide(minTier, none);

                    foreach (ModuleSwitchState switchState in Switches)
                    {
                        var facts = new AccessFacts(switchState, none.LicenseLaneReady, none.IsActive, none.Tier);
                        ModuleAccessDecision decision = ModuleAccessPolicy.Decide(minTier, facts);

                        if (switchState == ModuleSwitchState.Off)
                            Assert.Equal(new ModuleAccessDecision(ModuleAccess.Off, "switched-off"), decision);
                        else
                            Assert.Equal(withoutRow, decision);
                    }
                }
            }
        }

        [Fact]
        public void G3_Free_never_locks_in_any_licence_state()
        {
            foreach (ModuleSwitchState switchState in Switches.Where(s => s != ModuleSwitchState.Off))
            {
                foreach (AccessFacts facts in EveryFacts(switchState))
                {
                    Assert.Equal(new ModuleAccessDecision(ModuleAccess.Enabled, null), ModuleAccessPolicy.Decide(LicenseTier.Free, facts));
                }
            }
        }

        [Fact]
        public void A_paid_capability_waits_while_the_licence_lane_is_not_ready_and_is_decided_by_the_plan_once_it_is()
        {
            foreach (LicenseTier minTier in Tiers.Where(t => t != LicenseTier.Free))
            {
                foreach (AccessFacts facts in EveryFacts(ModuleSwitchState.None))
                {
                    ModuleAccess access = ModuleAccessPolicy.Decide(minTier, facts).Access;

                    if (!facts.LicenseLaneReady)
                        Assert.Equal(ModuleAccess.Pending, access);
                    else if (facts.IsActive && (int)facts.Tier >= (int)minTier)
                        Assert.Equal(ModuleAccess.Enabled, access);
                    else
                        Assert.Equal(ModuleAccess.Locked, access);
                }
            }
        }

        [Fact]
        public void A_tier_meets_every_tier_at_or_below_it_and_no_other()
        {
            foreach (LicenseTier tier in Tiers)
            {
                foreach (LicenseTier required in Tiers)
                {
                    Assert.Equal((int)tier >= (int)required, TierRule.Meets(tier, required));
                }
            }

            Assert.True(TierRule.Meets(LicenseTier.Admin, LicenseTier.Premium));
            Assert.False(TierRule.Meets(LicenseTier.Free, LicenseTier.Standard));
        }

        [Fact]
        public void A_decision_no_one_made_waits_rather_than_grants()
        {
            Assert.Equal(ModuleAccess.Pending, default(ModuleAccessDecision).Access);
        }
    }
}
