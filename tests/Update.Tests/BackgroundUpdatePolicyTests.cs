using mbiXaddin.Core.Updates;
using Xunit;

namespace Update.Tests
{
    public class BackgroundUpdatePolicyTests
    {
        private const string Version = "1.0.1.90";
        private const string Root = "https://github.com/muhammadbayoumi/mbiX-hub/releases/download/";
        private const string Url = Root + "v1.0.1.90/1.0.1.90.zip";
        private const string Hash = "0123456789abcdef0123456789ABCDEF0123456789abcdef0123456789ABCDEF";

        [Fact]
        public void Retry_or_change_in_the_displayed_package_or_requirement_needs_new_consent()
        {
            var offer = new UpdateAvailability(Version, Url, null, Hash, true);
            Assert.True(offer.MatchesInstallRequest(new UpdateAvailability(Version, Url, "new notes", Hash.ToUpperInvariant(), true)));
            Assert.False(offer.MatchesInstallRequest(null));
            Assert.False(offer.MatchesInstallRequest(new UpdateAvailability(Version, Url, null, Hash, false)));
            Assert.False(offer.MatchesInstallRequest(new UpdateAvailability(Version, Url, null, new string('a', 64), true)));
            Assert.False(offer.MatchesInstallRequest(new UpdateAvailability("1.0.1.91", Url, null, Hash, true)));
        }

        [Fact]
        public void Certificate_decision_follows_the_exact_release_even_if_the_flags_change()
        {
            var seen = new UpdateAvailability(Version, Url, null, Hash, false);
            Assert.True(seen.SamePackage(new UpdateAvailability(Version, Url, "new notes", Hash.ToUpperInvariant(), true)));
            Assert.False(seen.SamePackage(null));
            Assert.False(seen.SamePackage(new UpdateAvailability(Version, Url, null, new string('a', 64), false)));
            Assert.False(seen.SamePackage(new UpdateAvailability(Version, Url + "?other", null, Hash, false)));
            Assert.False(seen.SamePackage(new UpdateAvailability("1.0.1.91", Url, null, Hash, false)));
        }

        [Theory]
        [InlineData(null)]
        [InlineData(1)]
        [InlineData("true")]
        [InlineData("1")]
        public void Missing_or_coercible_values_never_opt_in(object flag)
            => Assert.False(BackgroundUpdatePolicy.ShouldStage(flag, false, Version, Url, Hash));

        [Theory]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public void Only_explicit_background_and_optional_releases_stage(bool background, bool required, bool expected)
        {
            Assert.Equal(expected, BackgroundUpdatePolicy.ShouldStage(background, required, Version, Url, Hash));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("1.2")]
        [InlineData("1.2.3")]
        [InlineData("1.2.3.4.5")]
        [InlineData("1.0.01.90")]
        [InlineData("1.0.1.+90")]
        [InlineData("1.0.1.90 ")]
        [InlineData("v1.0.1.90")]
        [InlineData("1.0.1.2147483648")]
        public void Noncanonical_version_is_rejected_even_when_the_url_matches(string version)
        {
            var url = $"{Root}v{version}/{version}.zip";
            Assert.False(BackgroundUpdatePolicy.ShouldStage(true, false, version, url, Hash));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("http://github.com/muhammadbayoumi/mbiX-hub/releases/download/v1.0.1.90/1.0.1.90.zip")]
        [InlineData("https://github.com/other/mbiX-hub/releases/download/v1.0.1.90/1.0.1.90.zip")]
        [InlineData(Root + "v1.0.1.89/1.0.1.90.zip")]
        [InlineData(Root + "v1.0.1.90/1.0.1.89.zip")]
        [InlineData(Url + "?redirect=1")]
        [InlineData(Url + "#fragment")]
        [InlineData(Url + " ")]
        public void Only_the_exact_hub_tag_and_package_are_accepted(string url)
        {
            Assert.False(BackgroundUpdatePolicy.ShouldStage(true, false, Version, url, Hash));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("SKIP")]
        [InlineData("NONE")]
        [InlineData(Hash + "0")]
        public void Missing_skipped_or_oversized_checksums_are_rejected(string hash)
        {
            Assert.False(BackgroundUpdatePolicy.ShouldStage(true, false, Version, Url, hash));
        }

        [Theory]
        [InlineData("")]
        [InlineData("g")]
        [InlineData(" ")]
        [InlineData("９")]
        public void Checksum_requires_all_64_ascii_hex_digits(string lastDigit)
        {
            var hash = Hash.Substring(0, 63) + lastDigit;
            Assert.False(BackgroundUpdatePolicy.ShouldStage(true, false, Version, Url, hash));
        }
    }
}
