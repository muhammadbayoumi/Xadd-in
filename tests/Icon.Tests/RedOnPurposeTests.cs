using Xunit;

namespace RedOnPurpose
{
    /// <summary>Not to be merged: it shows that a failing test in part 2 turns "Test suite" red (#2851).</summary>
    public class RedOnPurposeTests
    {
        [Fact]
        public void It_fails_on_purpose() => Assert.Equal("green", "red on purpose, in part 2");
    }
}
