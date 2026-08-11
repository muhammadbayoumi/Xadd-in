using System.Linq;
using mbiXaddin.Infrastructure.Icon;
using Xunit;

namespace Icon.Tests
{
    /// <summary>
    /// Icon identity has to satisfy two demands that pull in opposite directions, and the system has now
    /// failed each of them once.
    ///
    /// <para>
    /// ONE FILE, ONE KEY. <c>PreloadAssets</c> declares <c>_library/EUROCODE/symbol.png</c> while the
    /// <c>_SYS_RIBBON_CONTROLS</c> rows declare <c>EUROCODE/symbol.png</c>: one file, two authors, two
    /// spellings. Keyed by the raw spelling that was two cache entries, two renders, two permanent
    /// masters — and a prewarm warming a key no menu ever asked for, so six icons rasterized ON THE UI
    /// THREAD when a menu opened, which is the exact cost the prewarm exists to remove.
    /// </para>
    /// <para>
    /// TWO FILES, TWO KEYS. The fix for that was to collapse every path to its basename, which bought
    /// the first property by giving up the second: <c>_library/GARB/plan.png</c> and
    /// <c>_library/EUROCODE/plan.png</c> became ONE icon, sharing a RAM slot and a single file in the
    /// on-disk render cache. The library is organised in exactly those per-topic folders, so this was a
    /// trap armed and waiting for the next icon the owner adds.
    /// </para>
    /// <para>
    /// The split: <see cref="IconIdentity.CacheKey"/> is strict — it is the canonical path, and different
    /// paths are different icons. <see cref="IconIdentity.Spellings"/> is what lets the INDEX accept the
    /// second spelling, and IconService canonicalises through that index before it asks for a key. These
    /// tests pin down both halves, because either one alone reproduces a shipped defect.
    /// </para>
    /// </summary>
    public class IconIdentityTests
    {
        // ── CacheKey: strict ──

        [Fact]
        public void Two_files_that_share_a_basename_are_two_icons()
        {
            // THE TRAP. Under the basename identity these were one key and one render-cache file, so
            // whichever warmed second silently served the other's picture — and the disk cache carried
            // the mistake into every later session.
            Assert.NotEqual(
                IconIdentity.CacheKey("_library/GARB/plan.png", 32),
                IconIdentity.CacheKey("_library/EUROCODE/plan.png", 32));
        }

        [Fact]
        public void Sanitising_a_path_into_a_file_name_does_not_re_collide_it()
        {
            // The key doubles as the render cache's FILE name, so the separator has to become something
            // legal. Replace '/' with '_' naively and "a/b.png" and "a_b.png" are the same file again —
            // the original bug wearing a disguise. The hash in the key is what forbids it.
            Assert.NotEqual(IconIdentity.CacheKey("a/b.png", 16), IconIdentity.CacheKey("a_b.png", 16));
        }

        [Fact]
        public void A_key_is_usable_as_a_windows_file_name()
        {
            string key = IconIdentity.CacheKey("_library/EUROCODE/symbol.png", 32);

            Assert.DoesNotContain('/', key);
            Assert.DoesNotContain('\\', key);
            Assert.All(System.IO.Path.GetInvalidFileNameChars(), c => Assert.DoesNotContain(c, key));
        }

        [Fact]
        public void A_key_is_stable_across_processes()
        {
            // The on-disk render cache is looked up by this key across SESSIONS. string.GetHashCode is
            // randomised per process on .NET Core, so a key built on it would miss every time — turning
            // every start cold and leaving last session's files behind forever.
            //
            // A GOLDEN VALUE, taken from the implementation rather than derived independently — it
            // cannot prove the algorithm is right, only that it never silently changes. That is exactly
            // the failure worth catching: swapping the hash would disable the disk cache with no error,
            // no warning, and no symptom beyond a start that got slower again.
            Assert.Equal("UI_Icon__library_eurocode_symbol.png_331db56e_32",
                IconIdentity.CacheKey("_library/EUROCODE/symbol.png", 32));
        }

        [Theory]
        [InlineData(@"File\table.png", "File/table.png")]        // separator style
        [InlineData("Bell.PNG", "bell.png")]                     // case — Windows paths are insensitive
        [InlineData("a//b.png", "a/b.png")]                      // a doubled separator
        [InlineData("./a/b.png", "a/b.png")]                     // a leading current-directory segment
        [InlineData(" a / b.png ", "a/b.png")]                   // stray whitespace around segments
        public void One_file_spelled_two_ways_is_one_key(string a, string b)
            => Assert.Equal(IconIdentity.CacheKey(a, 32), IconIdentity.CacheKey(b, 32));

        [Fact]
        public void The_two_sizes_of_one_file_stay_separate()
            => Assert.NotEqual(IconIdentity.CacheKey("bell.png", 16), IconIdentity.CacheKey("bell.png", 32));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("folder/")]        // a path with no file part
        [InlineData("./")]             // nothing but a current-directory segment
        public void A_request_with_no_file_has_no_key(string fileName)
            => Assert.Null(IconIdentity.CacheKey(fileName, 16));

        [Fact]
        public void Traversal_is_not_quietly_folded_away()
        {
            // IconPathGuard rejects "..", so no such file can exist. Collapsing it here would invent a
            // path nobody asked for AND let a legal request share a cache slot with a rejected one.
            Assert.NotEqual(
                IconIdentity.CacheKey("a/b.png", 16),
                IconIdentity.CacheKey("a/x/../b.png", 16));
        }

        // ── Spellings: what lets the index accept the second author's wording ──

        [Fact]
        public void The_two_spellings_that_shipped_both_resolve()
        {
            // The production pair. The index registers every suffix, so the _SYS_RIBBON_CONTROLS wording
            // finds the file PreloadAssets downloaded.
            var spellings = IconIdentity.Spellings("_library/eurocode/symbol.png").ToList();

            Assert.Contains("_library/eurocode/symbol.png", spellings);
            Assert.Contains("eurocode/symbol.png", spellings);
            Assert.Contains("symbol.png", spellings);
        }

        [Fact]
        public void Spellings_are_longest_first_and_start_with_the_path_itself()
        {
            // Order is the tie-break rule at the index: the most specific wording is registered first
            // and a shorter one may only fill a slot nothing more specific claimed.
            var spellings = IconIdentity.Spellings("a/b/c.png").ToList();

            Assert.Equal(new[] { "a/b/c.png", "b/c.png", "c.png" }, spellings);
        }

        [Fact]
        public void A_root_level_file_has_exactly_one_spelling()
            => Assert.Equal(new[] { "icons.png" }, IconIdentity.Spellings("icons.png").ToList());

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Nothing_has_no_spellings(string relative)
            => Assert.Empty(IconIdentity.Spellings(relative));
    }
}
