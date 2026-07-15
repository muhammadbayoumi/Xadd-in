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
