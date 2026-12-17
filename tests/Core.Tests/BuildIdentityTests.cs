using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using mbiXaddin.Core;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The startup line that names the build Excel actually loaded (#57). The commit is stamped into the
    /// assembly at build time (mbiXaddin.csproj, target StampBuildCommit), never read from git at run time;
    /// a build without git says "unknown" and still succeeds.
    /// </summary>
    public class BuildIdentityTests
    {
        private const string Full = "8c5a3f3e0b1d2c4f5a6b7c8d9e0f1a2b3c4d5e6f";

        [Fact]
        public void FormatLine_NamesShortAndFullCommit_VersionAndConfiguration()
        {
            string line = BuildIdentity.FormatLine(Full, "1.0.1.86", "Debug");

            Assert.Equal(
                "Build: commit 8c5a3f3 (" + Full + ") | version 1.0.1.86 | configuration Debug",
                line);
        }

        [Fact]
        public void FormatLine_WithoutACommit_SaysUnknownForBoth()
        {
            string line = BuildIdentity.FormatLine(null, "1.0.1.86", "Release");

            Assert.Equal("Build: commit unknown (unknown) | version 1.0.1.86 | configuration Release", line);
        }

        [Fact]
        public void FormatLine_WithoutVersionOrConfiguration_SaysUnknown()
        {
            string line = BuildIdentity.FormatLine(Full, null, " ");

            Assert.Equal("Build: commit 8c5a3f3 (" + Full + ") | version unknown | configuration unknown", line);
        }

        [Theory]
        [InlineData(Full, Full)]
        [InlineData("  " + Full + "\r\n", Full)]                       // git's trailing newline
        [InlineData("8C5A3F3E0B1D2C4F5A6B7C8D9E0F1A2B3C4D5E6F", Full)] // upper case folds to git's lower case
        public void NormalizeCommit_KeepsAFullSha(string raw, string expected)
        {
            Assert.Equal(expected, BuildIdentity.NormalizeCommit(raw));
        }

        [Fact]
        public void NormalizeCommit_KeepsASha256ObjectName()
        {
            string sha256 = new string('a', 64);
            Assert.Equal(sha256, BuildIdentity.NormalizeCommit(sha256));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("unknown")]
        [InlineData("8c5a3f3")]                                              // a short SHA is not a stamp
        [InlineData("'git' is not recognized as an internal or external command")]
        [InlineData("fatal: not a git repository (or any of the parent directories): .git")]
        [InlineData("8c5a3f3e0b1d2c4f5a6b7c8d9e0f1a2b3c4d5e6g")]           // 'g' is not hex
        public void NormalizeCommit_AnythingElseIsUnknown(string raw)
        {
            Assert.Equal(BuildIdentity.Unknown, BuildIdentity.NormalizeCommit(raw));
        }

        [Fact]
        public void ShortCommit_IsGitsSevenCharacterForm()
        {
            Assert.Equal("8c5a3f3", BuildIdentity.ShortCommit(Full));
            Assert.Equal(BuildIdentity.Unknown, BuildIdentity.ShortCommit("not a sha"));
        }

        [Theory]
        [InlineData("8c5a3f3")]
        [InlineData("fatal: not a git repository")]
        public void FormatLine_WithAnInvalidCommit_SaysUnknownForBoth(string commit)
        {
            Assert.StartsWith("Build: commit unknown (unknown) |", BuildIdentity.FormatLine(commit, "1.0.1.86", "Debug"));
        }

        [Fact]
        public void ResolveCommit_ReadsTheStampFromItsKey()
        {
            Assert.Equal(Full, BuildIdentity.ResolveCommit(AssemblyWithMetadata(
                ("other.Key", new string('b', 40)),
                (BuildIdentity.CommitMetadataKey, Full.ToUpperInvariant()))));
        }

        [Fact]
        public void ResolveCommit_IgnoresMetadataUnderAnotherKey()
        {
            Assert.Equal(BuildIdentity.Unknown, BuildIdentity.ResolveCommit(AssemblyWithMetadata(
                ("other.Key", new string('b', 40)))));
        }

        [Fact]
        public void ResolveCommit_OnAnAssemblyWithNoStamp_IsUnknown()
        {
            // The test assembly is not built by mbiXaddin.csproj, so it carries no stamp.
            Assert.Equal(BuildIdentity.Unknown, BuildIdentity.ResolveCommit(typeof(BuildIdentityTests).Assembly));
            Assert.Equal(BuildIdentity.Unknown, BuildIdentity.ResolveCommit(null));
        }

        /// <summary>An in-memory assembly carrying the given AssemblyMetadata pairs, in order.</summary>
        private static Assembly AssemblyWithMetadata(params (string Key, string Value)[] pairs)
        {
            var ctor = typeof(AssemblyMetadataAttribute).GetConstructor(new[] { typeof(string), typeof(string) });
            var attrs = pairs.Select(p => new CustomAttributeBuilder(ctor, new object[] { p.Key, p.Value })).ToArray();
            return AssemblyBuilder.DefineDynamicAssembly(
                new AssemblyName("BuildIdentityProbe" + Guid.NewGuid().ToString("N")), AssemblyBuilderAccess.Run, attrs);
        }

        [Fact]
        public void TheBuildTargetStampsTheKeyTheReaderLooksFor()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, "Could not locate the repository root.");

            string csproj = File.ReadAllText(Path.Combine(dir.FullName, "mbiXaddin", "mbiXaddin.csproj"));

            Assert.Contains("<Target Name=\"StampBuildCommit\"", csproj);
            Assert.Contains("&quot;" + BuildIdentity.CommitMetadataKey + "&quot;", csproj);
        }
    }
}
