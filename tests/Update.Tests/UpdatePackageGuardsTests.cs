using System.IO;
using mbiXaddin.Core.Updates;
using Xunit;

namespace Update.Tests
{
    // Review decision 12A — the security-critical package guards that previously had no tests.
    public class SafeZipPathTests
    {
        // A deep target dir so that "../.." entries clearly escape it.
        private static readonly string Target = Path.Combine(Path.GetTempPath(), "mbiX", "update_target");

        [Theory]
        [InlineData("file.dll")]
        [InlineData("sub/file.dll")]
        [InlineData("a/b/c/d.txt")]
        [InlineData("nested\\deep\\thing.vsto")]
        public void Entries_inside_the_target_are_allowed(string entry)
        {
            Assert.True(SafeZipPath.IsWithinTarget(Target, entry, out string full));
            Assert.StartsWith(Path.GetFullPath(Target), full);
        }

        [Theory]
        [InlineData("../evil.dll")]
        [InlineData("../../evil.dll")]
        [InlineData("../../../../../../evil.dll")]
        [InlineData("..\\..\\..\\Windows\\System32\\evil.dll")]
        [InlineData("sub/../../evil.dll")]
        public void Path_traversal_entries_are_rejected(string entry)
        {
            Assert.False(SafeZipPath.IsWithinTarget(Target, entry, out _));
        }

        [Fact]
        public void A_sibling_dir_sharing_the_target_prefix_is_rejected()
        {
            // "..\update_target_evil\x" must NOT be treated as inside "..\update_target\"
            // (the trailing separator on the safe root prevents the prefix from matching).
            Assert.False(SafeZipPath.IsWithinTarget(Target, "../update_target_evil/x.dll", out _));
        }

        [Fact]
        public void A_rooted_entry_escaping_the_target_is_rejected()
        {
            Assert.False(SafeZipPath.IsWithinTarget(Target, @"C:\Windows\System32\evil.dll", out _));
        }
    }

    public class HashVerificationTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("SKIP")]
        [InlineData("skip")]
        [InlineData("NONE")]
        [InlineData("none")]
        public void Verification_is_skipped_for_absent_or_sentinel_values(string expected)
        {
            Assert.True(HashVerification.IsSkipped(expected));
        }

        [Fact]
        public void A_real_hash_is_not_skipped()
        {
            Assert.False(HashVerification.IsSkipped("9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08"));
        }

        [Theory]
        [InlineData("ABC123", "abc123")]              // case-insensitive
        [InlineData("  abc123  ", "abc123")]          // trimmed
        [InlineData("abc123", "abc123")]              // identical
        public void Matching_digests_are_accepted(string expected, string actual)
        {
            Assert.True(HashVerification.Matches(expected, actual));
        }

        [Theory]
        [InlineData("abc123", "def456")]              // different
        [InlineData(null, "abc123")]                  // missing expected
        [InlineData("abc123", null)]                  // missing actual
        [InlineData("", "abc123")]                    // empty expected
        public void Mismatched_or_missing_digests_are_rejected(string expected, string actual)
        {
            Assert.False(HashVerification.Matches(expected, actual));
        }
    }
}
