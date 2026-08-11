using mbiXaddin.Infrastructure.Icon;
using Xunit;

namespace Icon.Tests
{
    /// <summary>
    /// One file must have one cache key, whatever the caller spelled.
    ///
    /// <para>
    /// The live defect: the RAM cache keyed on the caller's string while path resolution keyed on the
    /// basename. <c>PreloadAssets</c> declares <c>_library/EUROCODE/symbol.png</c>; the
    /// <c>_SYS_RIBBON_CONTROLS</c> rows write <c>EUROCODE/symbol.png</c>. One file on disk, two cache
    /// entries, two renders, two permanent masters — and, worse, a prewarm that warmed a key no menu
    /// ever asked for. Those six icons therefore rasterized ON THE UI THREAD during menu construction,
    /// which is precisely the cost the prewarm exists to remove.
    /// </para>
    /// </summary>
    public class IconIdentityTests
    {
        [Fact]
        public void The_two_spellings_that_shipped_are_one_icon()
        {
            // The exact pair from production.
            Assert.Equal(
                IconIdentity.CacheKey("_library/EUROCODE/symbol.png", 16),
                IconIdentity.CacheKey("EUROCODE/symbol.png", 16));
        }

        [Theory]
        [InlineData("bell.png", "btnSubscription/bell.png")]
        [InlineData("_library/GARB/logo.png", "GARB/logo.png")]
        [InlineData(@"File\table.png", "File/table.png")]              // separator style must not matter
        [InlineData("noun-spring-coil.png", "_library/noun-spring-coil.png")]
        public void Any_two_paths_to_the_same_file_share_a_key(string a, string b)
            => Assert.Equal(IconIdentity.CacheKey(a, 32), IconIdentity.CacheKey(b, 32));

        [Fact]
        public void Case_does_not_split_an_icon_in_two()
        {
            // Windows paths are case-insensitive; a cache that disagrees is the same bug re-spelled.
            Assert.Equal(IconIdentity.CacheKey("Bell.PNG", 16), IconIdentity.CacheKey("bell.png", 16));
        }

        [Fact]
        public void Different_files_still_get_different_keys()
        {
            // The guard against over-collapsing: this must merge spellings, never distinct icons.
            Assert.NotEqual(IconIdentity.CacheKey("bell.png", 16), IconIdentity.CacheKey("shield.png", 16));
        }

        [Fact]
        public void The_two_sizes_of_one_file_stay_separate()
        {
            // 16px and 32px are different rendered masters and must not share a slot.
            Assert.NotEqual(IconIdentity.CacheKey("bell.png", 16), IconIdentity.CacheKey("bell.png", 32));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("folder/")]        // a path with no file part
        public void A_request_with_no_file_has_no_key(string fileName)
            => Assert.Null(IconIdentity.CacheKey(fileName, 16));
    }
}
