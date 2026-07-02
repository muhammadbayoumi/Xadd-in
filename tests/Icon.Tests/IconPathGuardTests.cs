using System.IO;
using mbiXaddin.Infrastructure.Icon;
using Xunit;

namespace Icon.Tests
{
    // Decision 1-A — path-traversal defense. Confirms manifest-supplied file names can never resolve
    // outside the icons directory, while legitimate subfolder names still work.
    public class IconPathGuardTests
    {
        // A realistic absolute base dir (does not need to exist on disk — GetFullPath is lexical).
        private static readonly string Base =
            Path.Combine(Path.GetTempPath(), "mbiXaddin_icons_test");

        [Fact]
        public void Plain_filename_resolves_inside_base()
        {
            bool ok = IconPathGuard.TryResolveWithin(Base, "fuel.svg", out string full);

            Assert.True(ok);
            Assert.Equal(Path.Combine(Base, "fuel.svg"), full);
        }

        [Fact]
        public void Subfolder_filename_resolves_inside_base()
        {
            bool ok = IconPathGuard.TryResolveWithin(Base, "toolbar/save.png", out string full);

            Assert.True(ok);
            Assert.StartsWith(Base, full);
        }

        [Fact]
        public void Normalizing_traversal_that_stays_inside_is_allowed()
        {
            // "sub/../fuel.svg" normalizes back to base\fuel.svg — still inside, so allowed.
            bool ok = IconPathGuard.TryResolveWithin(Base, "sub/../fuel.svg", out string full);

            Assert.True(ok);
            Assert.Equal(Path.Combine(Base, "fuel.svg"), full);
        }

        [Theory]
        [InlineData("../evil.png")]
        [InlineData("..\\..\\..\\evil.xll")]
        [InlineData("..\\..\\AppData\\Roaming\\Microsoft\\Excel\\XLSTART\\evil.xll")]
        public void Escaping_traversal_is_rejected(string fileName)
        {
            bool ok = IconPathGuard.TryResolveWithin(Base, fileName, out string full);

            Assert.False(ok);
            Assert.Null(full);
        }

        [Fact]
        public void Sibling_directory_prefix_attack_is_rejected()
        {
            // "..\mbiXaddin_icons_test_evil\x" shares the base's prefix but is a DIFFERENT dir.
            string sibling = ".." + Path.DirectorySeparatorChar +
                             Path.GetFileName(Base) + "_evil" + Path.DirectorySeparatorChar + "x.png";

            bool ok = IconPathGuard.TryResolveWithin(Base, sibling, out _);

            Assert.False(ok);
        }

        [Theory]
        [InlineData(@"C:\Windows\System32\evil.dll")]
        [InlineData(@"\\server\share\evil.dll")]
        public void Rooted_or_unc_paths_are_rejected(string fileName)
        {
            bool ok = IconPathGuard.TryResolveWithin(Base, fileName, out string full);

            Assert.False(ok);
            Assert.Null(full);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Null_or_blank_filename_is_rejected(string fileName)
        {
            Assert.False(IconPathGuard.TryResolveWithin(Base, fileName, out _));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Null_or_blank_base_is_rejected(string baseDir)
        {
            Assert.False(IconPathGuard.TryResolveWithin(baseDir, "fuel.svg", out _));
        }

        [Fact]
        public void Embedded_null_char_is_rejected_not_thrown()
        {
            // Invalid path chars must be swallowed as "unsafe", never thrown into the download loop.
            bool ok = IconPathGuard.TryResolveWithin(Base, "fu\0el.svg", out _);
            Assert.False(ok);
        }
    }
}
