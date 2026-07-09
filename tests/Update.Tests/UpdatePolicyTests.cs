using mbiXaddin.Core.Updates;
using Xunit;

namespace Update.Tests
{
    // Review decisions 2A + 6A + 10A — the pure update-decision core. These lock the version-compare
    // ladder, the required classification, and (critically) the 6A guard: a malformed server version
    // must NEVER silently report "Up to Date". (Silent-patch was removed from the system.)
    public class UpdatePolicyTests
    {
        // ── Available: a strictly newer remote version ──
        [Theory]
        [InlineData("1.0.0.45", "1.0.0.46")]
        [InlineData("1.0.0.0", "1.0.0.1")]
        [InlineData("1.2.3.4", "2.0.0.0")]
        [InlineData("1.0.0.45", "1.0.1.0")]
        public void Newer_remote_is_update_available(string local, string remote)
        {
            var d = UpdatePolicy.Decide(local, remote, isRequired: false);
            Assert.Equal(UpdateDecisionKind.UpdateAvailable, d.Kind);
        }

        // ── UpToDate: equal or older remote ──
        [Theory]
        [InlineData("1.0.0.45", "1.0.0.45")] // equal
        [InlineData("1.0.0.46", "1.0.0.45")] // remote older
        [InlineData("2.0.0.0", "1.9.9.9")]
        public void Equal_or_older_remote_is_up_to_date(string local, string remote)
        {
            var d = UpdatePolicy.Decide(local, remote, isRequired: false);
            Assert.Equal(UpdateDecisionKind.UpToDate, d.Kind);
        }

        // ── Invalid: local unresolved (the Identity.UnknownVersion sentinel or unparseable) ──
        [Theory]
        [InlineData("0.0.0.0")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("not-a-version")]
        public void Unresolved_local_is_invalid(string local)
        {
            var d = UpdatePolicy.Decide(local, "1.0.0.46", isRequired: false);
            Assert.Equal(UpdateDecisionKind.Invalid, d.Kind);
            Assert.Equal("Local version unresolved.", d.Reason);
        }

        // ── 6A: malformed remote version must be Invalid, NOT a false "Up to Date" ──
        [Theory]
        [InlineData("latest")]
        [InlineData("v1.2")]
        [InlineData("1.2.x")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("abc.def")]
        public void Malformed_remote_is_invalid_not_up_to_date(string remote)
        {
            var d = UpdatePolicy.Decide("1.0.0.45", remote, isRequired: false);
            Assert.Equal(UpdateDecisionKind.Invalid, d.Kind);
            Assert.Equal("Invalid server version.", d.Reason);
        }

        // ── The required flag flows through only on an available update ──
        [Fact]
        public void Required_flag_passes_through()
        {
            var d = UpdatePolicy.Decide("1.0.0.45", "1.0.0.46", isRequired: true);
            Assert.Equal(UpdateDecisionKind.UpdateAvailable, d.Kind);
            Assert.True(d.IsRequired);
        }

        [Fact]
        public void Normal_update_is_not_required()
        {
            var d = UpdatePolicy.Decide("1.0.0.45", "1.0.0.46", isRequired: false);
            Assert.Equal(UpdateDecisionKind.UpdateAvailable, d.Kind);
            Assert.False(d.IsRequired);
        }

        // ── The required flag never leaks onto a non-available decision ──
        [Fact]
        public void UpToDate_never_carries_required()
        {
            var d = UpdatePolicy.Decide("1.0.0.46", "1.0.0.45", isRequired: true);
            Assert.Equal(UpdateDecisionKind.UpToDate, d.Kind);
            Assert.False(d.IsRequired);
        }
    }
}
