using System;
using Xunit;

namespace RedOnPurpose
{
    /// <summary>Not to be merged: a part that fails and is run again by itself, with the other part's results of the first attempt (#2851).</summary>
    public class RedOnPurposeTests
    {
        [Fact]
        public void It_fails_on_the_first_attempt() => Assert.NotEqual("1", Environment.GetEnvironmentVariable("GITHUB_RUN_ATTEMPT"));
    }
}
