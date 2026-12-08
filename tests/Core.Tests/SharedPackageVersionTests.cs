using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Keeps BouncyCastle at one release in the add-in and in these tests.
    ///
    /// RsaSignatureVerifier (U-2, #135) checks the licence's signature with BouncyCastle, and Core.Tests tests it
    /// against its own copy of the package. The add-in's legacy project names its release twice: in
    /// packages.config, and in the HintPath of its reference. A test run on another release than the one the
    /// add-in ships proves nothing about the shipped check.
    /// </summary>
    public class SharedPackageVersionTests
    {
        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;

            Assert.True(dir != null, "Could not locate the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        /// <summary>The one group <paramref name="pattern"/> captures in the file; fails when it matches nothing.</summary>
        private static string Captured(string pattern, params string[] path)
        {
            string text = File.ReadAllText(Path.Combine(RepoRoot(), Path.Combine(path)));
            Match match = Regex.Match(text, pattern);
            Assert.True(match.Success, Path.Combine(path) + " no longer names BouncyCastle's release as " + pattern);
            return match.Groups[1].Value;
        }

        [Fact]
        public void BouncyCastle_is_the_same_release_in_the_add_in_and_in_the_tests()
        {
            string shipped = Captured("<package id=\"BouncyCastle\\.Cryptography\" version=\"([^\"]+)\"",
                "mbiXaddin", "packages.config");
            string hinted = Captured(@"\\packages\\BouncyCastle\.Cryptography\.(\d[^\\]*)\\lib\\",
                "mbiXaddin", "mbiXaddin.csproj");
            string tested = Captured("<PackageReference Include=\"BouncyCastle\\.Cryptography\" Version=\"([^\"]+)\"",
                "tests", "Core.Tests", "Core.Tests.csproj");

            Assert.True(shipped == hinted && shipped == tested,
                "BouncyCastle.Cryptography must be one release: packages.config " + shipped + ", the add-in's HintPath "
                + hinted + ", Core.Tests " + tested + ".");
        }
    }
}
