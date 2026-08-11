using mbiXaddin.Infrastructure.Icon;
using Xunit;

namespace Icon.Tests
{
    /// <summary>
    /// When a bitmap already rendered to disk may be reused instead of re-rendered.
    ///
    /// <para>
    /// This is the decision that makes the render cache either a large saving or a source of wrong
    /// icons. Reuse is only ever safe when the whole icon set is provably the same set — the manifest
    /// Version is what the sync itself already treats as authoritative for exactly that question, so
    /// this borrows its answer rather than inventing a second one. Anything weaker (file dates, sizes,
    /// counts) would eventually show a user an icon that belongs to a different release.
    /// </para>
    /// </summary>
    public class RenderCachePolicyTests
    {
        [Fact]
        public void The_same_manifest_version_may_reuse_what_it_rendered()
        {
            Assert.True(RenderCachePolicy.CanReuse(cachedVersion: "7Aug2026-b", currentVersion: "7Aug2026-b"));
        }

        [Fact]
        public void A_different_version_may_not()
        {
            // The whole point. A bumped manifest can change any file, so nothing rendered under the old
            // one can be trusted — the icons the user sees would silently belong to a previous release.
            Assert.False(RenderCachePolicy.CanReuse("7Aug2026-a", "7Aug2026-b"));
            Assert.False(RenderCachePolicy.CanReuse("7Aug2026-b", "8Aug2026-a"));
        }

        [Theory]
        [InlineData(null, "v1")]
        [InlineData("v1", null)]
        [InlineData(null, null)]
        [InlineData("", "v1")]
        [InlineData("v1", "")]
        [InlineData("   ", "   ")]
        public void An_unknown_version_on_either_side_forces_a_re_render(string cached, string current)
        {
            // "I do not know" must never resolve to "reuse". A first run has no cached version, and a
            // manifest that failed to load has no current one — in both cases rendering again costs a
            // second, while reusing wrongly costs a wrong ribbon that nobody can explain.
            Assert.False(RenderCachePolicy.CanReuse(cached, current));
        }

        [Fact]
        public void Version_matching_is_exact_not_case_insensitive()
        {
            // The manifest version is an opaque token the publisher controls, not a human word. Two
            // spellings are two tokens; treating them as one is a guess about someone else's format.
            Assert.False(RenderCachePolicy.CanReuse("7Aug2026-B", "7aug2026-b"));
        }

        [Fact]
        public void The_cache_folder_is_named_for_the_version_it_holds()
        {
            // Keying the FOLDER by version is what makes invalidation a rename rather than a sweep: the
            // new version simply writes elsewhere, and the old directory is deleted whole.
            string a = RenderCachePolicy.FolderNameFor("7Aug2026-b");
            string b = RenderCachePolicy.FolderNameFor("7Aug2026-a");

            Assert.NotEqual(a, b);
            Assert.False(string.IsNullOrWhiteSpace(a));
        }

        [Theory]
        [InlineData("v1/../../etc")]
        [InlineData("v1\\..\\..\\windows")]
        [InlineData("v:1*?\"<>|")]
        public void A_hostile_version_string_cannot_escape_the_cache_directory(string version)
        {
            // The version comes from a downloaded manifest, so it is untrusted input that is about to
            // become a path segment. Anything that could traverse or break out must be neutralised.
            string folder = RenderCachePolicy.FolderNameFor(version);

            Assert.DoesNotContain("..", folder);
            Assert.DoesNotContain("/", folder);
            Assert.DoesNotContain("\\", folder);
            Assert.DoesNotContain(":", folder);
        }

        [Fact]
        public void A_version_with_no_usable_characters_still_produces_a_folder()
        {
            // Must never return null or empty — that would put rendered bitmaps in the cache ROOT and
            // make the version-scoped delete wipe the whole cache, or worse, its parent.
            Assert.False(string.IsNullOrWhiteSpace(RenderCachePolicy.FolderNameFor("///")));
        }
    }
}
