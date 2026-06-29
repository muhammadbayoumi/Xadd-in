using mbiXaddin.Core.Utils;
using Xunit;

namespace Export.Tests
{
    /// <summary>
    /// Exercises <see cref="BoolDisplay.Normalize"/> — the canonical BOOL export display. A BOOL is
    /// strictly TRUE/FALSE (1/0/true/false recognized, case-insensitive); everything else — including
    /// yes/no in any language — is flagged unrecognized so the export can warn about bad data.
    /// </summary>
    public class BoolDisplayTests
    {
        [Theory]
        [InlineData("1", "TRUE")]
        [InlineData("true", "TRUE")]
        [InlineData("TRUE", "TRUE")]
        [InlineData("True", "TRUE")]
        [InlineData("  true  ", "TRUE")]   // trimmed
        [InlineData("0", "FALSE")]
        [InlineData("false", "FALSE")]
        [InlineData("FALSE", "FALSE")]
        public void Normalize_recognizes_booleans(string raw, string expected)
        {
            string result = BoolDisplay.Normalize(raw, out bool recognized);
            Assert.True(recognized);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("yes")]
        [InlineData("no")]
        [InlineData("Yes")]
        [InlineData("Y")]
        [InlineData("نعم")]
        [InlineData("لا")]
        [InlineData("2")]
        [InlineData("-1")]
        [InlineData("maybe")]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void Normalize_flags_everything_else_as_unrecognized(string raw)
        {
            BoolDisplay.Normalize(raw, out bool recognized);
            Assert.False(recognized);
        }

        [Fact]
        public void Normalize_unrecognized_returns_trimmed_raw_unchanged()
        {
            string result = BoolDisplay.Normalize("  maybe  ", out bool recognized);
            Assert.False(recognized);
            Assert.Equal("maybe", result);
        }
    }
}
