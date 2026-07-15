using System;
using mbiXaddin.Core;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Characterizes PiiScrubber (assessment finding #22): runs on every persisted log line and every
    /// telemetry payload, stripping the Windows user-profile path (which embeds the account name). A
    /// regression silently transmits/persists the account name with no functional symptom, so nothing
    /// else would catch it. Inputs are built from the real profile path at runtime, so the test is
    /// machine-independent.
    /// </summary>
    public class PiiScrubberTests
    {
        private static readonly string Profile =
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Scrub_NullOrEmpty_ReturnedAsIs(string text)
            => Assert.Equal(text, PiiScrubber.Scrub(text));

        [Fact]
        public void Scrub_TextWithoutProfilePath_ReturnsSameReference()
        {
            const string clean = "nothing sensitive here";
            Assert.Same(clean, PiiScrubber.Scrub(clean));   // pins the IndexOf fast path
        }

        [Fact]
        public void Scrub_ProfilePath_ReplacedWithToken()
        {
            string scrubbed = PiiScrubber.Scrub($"opening {Profile}\\Cache\\ingest.tmp failed");
            Assert.DoesNotContain(Profile, scrubbed);
            Assert.Contains("%USERPROFILE%", scrubbed);
        }

        [Fact]
        public void Scrub_IsCaseInsensitive()
        {
            string scrubbed = PiiScrubber.Scrub($"path {Profile.ToUpperInvariant()}\\log.txt");
            Assert.Contains("%USERPROFILE%", scrubbed);
        }

        [Fact]
        public void Scrub_MultipleOccurrences_AllReplaced()
        {
            string scrubbed = PiiScrubber.Scrub($"{Profile}\\a and {Profile}\\b");
            Assert.DoesNotContain(Profile, scrubbed);
            Assert.Equal("%USERPROFILE%\\a and %USERPROFILE%\\b", scrubbed);
        }
    }
}
