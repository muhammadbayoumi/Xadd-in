using System;
using mbiXaddin.Core.Licensing;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Pins LicenseProfileMapper.Resolve (T4) — the client-side backstop extracted from
    /// LicenseService.MapDto. The security-critical branch is the strict-&lt; expiry override: a server
    /// that reports active/success on a lapsed subscription must be downgraded to Expired locally, so a
    /// buggy/compromised server can never grant premium/Admin access. A regression here (flipping &lt; to
    /// &gt;=/&gt;, or deleting the override) would compile and pass every other test.
    /// </summary>
    public class LicenseProfileMapperTests
    {
        private static readonly DateTime Now = new DateTime(2026, 07, 15, 12, 0, 0, DateTimeKind.Utc);

        private static LicenseStatus Resolve(string status, string plan, DateTime? expiry,
            out LicenseTier tier, out bool overrideFired)
            => LicenseProfileMapper.Resolve(status, plan, expiry, Now, out tier, out overrideFired);

        private static bool PlanUnrecognised(string plan, out LicenseTier tier)
        {
            LicenseProfileMapper.Resolve("active", plan, null, Now, out tier, out _, out bool unknown);
            return unknown;
        }

        // ── The silent demotion ──
        //
        // An unrecognised plan falls back to Free, which is the right call — a tier we cannot name must
        // not grant access. But the fallback is invisible everywhere below: the licence check SUCCEEDS,
        // the kernel is marked Verified, and a paying subscriber silently receives the Free table
        // subset, indistinguishable from a genuine Free account. These pin the one signal that can still
        // tell the difference.

        [Theory]
        [InlineData("Pro")]          // a plan name that exists on the server but not in LicenseTier
        [InlineData("Premuim")]      // a typo
        [InlineData("Gold")]
        [InlineData("Premium Plus")] // a plan renamed on the server without a matching build change
        public void AnUnrecognisedPlan_FallsBackToFree_AndIsReported(string plan)
        {
            Assert.True(PlanUnrecognised(plan, out var tier),
                $"Plan '{plan}' resolves to Free but nothing reports it, so a paid user is demoted in silence.");
            Assert.Equal(LicenseTier.Free, tier);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void AMissingPlan_IsNotReported_BecauseAbsenceOfAPlanIsFree(string plan)
        {
            // Warning on every free account would be noise, and noise is what teaches people to ignore
            // the warning that mattered.
            Assert.False(PlanUnrecognised(plan, out var tier));
            Assert.Equal(LicenseTier.Free, tier);
        }

        [Theory]
        [InlineData("Premium", LicenseTier.Premium)]
        [InlineData("premium", LicenseTier.Premium)]   // case-insensitive by design
        [InlineData("PREMIUM", LicenseTier.Premium)]
        [InlineData(" Premium ", LicenseTier.Premium)] // Enum.TryParse trims — padding is NOT a demotion
        [InlineData("Standard", LicenseTier.Standard)]
        [InlineData("Free", LicenseTier.Free)]
        [InlineData("Admin", LicenseTier.Admin)]
        public void AKnownPlan_IsNeverReported(string plan, LicenseTier expected)
        {
            Assert.False(PlanUnrecognised(plan, out var tier));
            Assert.Equal(expected, tier);
        }

        [Fact]
        public void AnUndefinedNumericPlan_IsRejected_NotSilentlyCastToTheEnum()
        {
            // Enum.TryParse accepts numeric strings and returns TRUE for values outside the enum, so
            // "7" would otherwise become an undefined LicenseTier that no comparison handles sensibly.
            Assert.True(PlanUnrecognised("7", out var tier));
            Assert.Equal(LicenseTier.Free, tier);
        }

        [Fact]
        public void TheOldOverload_StillResolvesTheSameTier()
        {
            // The 6-argument form is kept so existing call sites compile; it must not drift.
            var a = LicenseProfileMapper.Resolve("active", "Pro", null, Now, out var t1, out _);
            var b = LicenseProfileMapper.Resolve("active", "Pro", null, Now, out var t2, out _, out _);
            Assert.Equal(a, b);
            Assert.Equal(t1, t2);
        }

        [Fact]
        public void Active_WithPastExpiry_IsOverriddenToExpired()
        {
            var s = Resolve("active", "Premium", Now.AddDays(-1), out var tier, out var fired);
            Assert.Equal(LicenseStatus.Expired, s);
            Assert.True(fired);
            Assert.Equal(LicenseTier.Premium, tier);   // the tier is still resolved
        }

        [Fact]
        public void Active_ExpiringToday_StaysActive_StrictLessThanBoundary()
        {
            // Boundary: strict '<' on the DATE means "expires today" is NOT yet expired.
            var s = Resolve("active", "Premium", Now.Date, out _, out var fired);
            Assert.Equal(LicenseStatus.Active, s);
            Assert.False(fired);
        }

        [Fact]
        public void Success_WithNoExpiry_IsActive_Lifetime()
        {
            var s = Resolve("success", "Standard", null, out var tier, out var fired);
            Assert.Equal(LicenseStatus.Active, s);
            Assert.False(fired);
            Assert.Equal(LicenseTier.Standard, tier);
        }

        [Theory]
        [InlineData("expired", LicenseStatus.Expired)]
        [InlineData("suspended", LicenseStatus.Suspended)]
        [InlineData("gibberish", LicenseStatus.None)]
        public void NonActiveStatuses_MapDirectly_NoOverride(string status, LicenseStatus expected)
        {
            var s = Resolve(status, "Premium", null, out _, out var fired);
            Assert.Equal(expected, s);
            Assert.False(fired);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public void EmptyStatus_IsNone_ButTierStillParsed(string status)
        {
            var s = Resolve(status, "Premium", null, out var tier, out var fired);
            Assert.Equal(LicenseStatus.None, s);
            Assert.False(fired);
            Assert.Equal(LicenseTier.Premium, tier);
        }

        [Theory]
        [InlineData("ACTIVE")]
        [InlineData("Active")]
        [InlineData("SuCcEsS")]
        public void Status_IsCaseInsensitive(string status)
            => Assert.Equal(LicenseStatus.Active, Resolve(status, "Premium", null, out _, out _));

        [Theory]
        [InlineData("premium", LicenseTier.Premium)]
        [InlineData("ADMIN", LicenseTier.Admin)]
        [InlineData("standard", LicenseTier.Standard)]
        public void Plan_IsCaseInsensitive(string plan, LicenseTier expected)
        {
            Resolve("active", plan, null, out var tier, out _);
            Assert.Equal(expected, tier);
        }

        [Theory]
        [InlineData("Nonsense")]
        [InlineData("")]
        [InlineData(null)]
        public void UnknownOrEmptyPlan_FallsBackToFree(string plan)
        {
            Resolve("active", plan, null, out var tier, out _);
            Assert.Equal(LicenseTier.Free, tier);
        }
    }
}
