using System;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Keeps the product version in ONE place.
    ///
    /// The add-in shipped two version series that had silently diverged: AssemblyFileVersion 1.0.1.50 (what
    /// UpdatePolicy.Decide compares against Identity.Version) and ApplicationVersion 1.0.0.50 (what names
    /// the .vsto identity, the publish folder and the release zip). Nothing kept them in step, and the live
    /// version.json still shows the damage — it advertises 1.0.1.50 while pointing at asset 1.0.0.50.zip.
    ///
    /// Shipping a mismatch is not a cosmetic bug. If the manifest promises a version the installed artifact
    /// never reports, the update check succeeds, installs, and fires again on the next startup — forever.
    /// Commit e8dde0c did exactly that and was reverted an hour later.
    ///
    /// A legacy (non-SDK) project cannot generate assembly attributes from an MSBuild property without a
    /// custom build step, and adding one to a VSTO publish pipeline is riskier than a test that cannot be
    /// ignored. So AssemblyInfo.cs is still hand-edited — and this is what makes that safe.
    ///
    /// The module assemblies under platform/ and modules/ carry the same version. Guard G10 holds that in
    /// Modules.Tests (ProjectRuleTests), on the one list of production projects, and not here (#127, 2026-12-09).
    /// </summary>
    public class VersionConsistencyTests
    {
        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;

            Assert.True(dir != null, "Could not locate the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        private static string ReadRepoFile(params string[] parts)
        {
            string path = Path.Combine(RepoRoot(), Path.Combine(parts));
            Assert.True(File.Exists(path), "Expected a file at " + path);
            return File.ReadAllText(path);
        }

        private static string addinVersion()
        {
            var m = Regex.Match(ReadRepoFile("Directory.Build.props"),
                                @"<addinVersion>\s*([^<\s]+)\s*</addinVersion>");
            Assert.True(m.Success, "Directory.Build.props does not declare <addinVersion>.");
            return m.Groups[1].Value;
        }

        [Fact]
        public void addinVersion_IsAFourPartVersion()
        {
            string raw = addinVersion();

            Assert.True(Version.TryParse(raw, out Version parsed), $"addinVersion '{raw}' is not a valid version.");
            Assert.True(parsed.Revision >= 0,
                $"addinVersion '{raw}' must have four parts — ClickOnce and AssemblyFileVersion both expect a.b.c.d.");
        }

        [Fact]
        public void AssemblyAttributes_MatchaddinVersion()
        {
            string expected = addinVersion();
            string info = ReadRepoFile("mbiXaddin", "Properties", "AssemblyInfo.cs");

            // Only uncommented attributes count — AssemblyInfo.cs keeps a commented-out "1.0.*" example.
            var file = Regex.Match(info, @"^\s*\[assembly:\s*AssemblyFileVersion\(""([^""]+)""\)\]",
                                   RegexOptions.Multiline);
            var asm = Regex.Match(info, @"^\s*\[assembly:\s*AssemblyVersion\(""([^""]+)""\)\]",
                                  RegexOptions.Multiline);

            Assert.True(file.Success, "AssemblyInfo.cs has no active AssemblyFileVersion attribute.");
            Assert.True(asm.Success, "AssemblyInfo.cs has no active AssemblyVersion attribute.");

            // AssemblyFileVersion is the one UpdatePolicy compares, via Identity.Version.
            Assert.True(file.Groups[1].Value == expected,
                $"AssemblyFileVersion is {file.Groups[1].Value} but addinVersion is {expected}. " +
                "A manifest advertising a version the installed artifact never reports reinstalls forever.");

            Assert.True(asm.Groups[1].Value == expected,
                $"AssemblyVersion is {asm.Groups[1].Value} but addinVersion is {expected}.");
        }

        [Fact]
        public void ClickOnceProperties_DeriveFromaddinVersion_RatherThanRepeatingIt()
        {
            string csproj = ReadRepoFile("mbiXaddin", "mbiXaddin.csproj");

            // Literal values here are how the two series diverged in the first place: the property must be
            // referenced, so there is nothing to forget to update.
            Assert.Contains("<ApplicationVersion>$(addinVersion)</ApplicationVersion>", csproj);
            Assert.Contains("$(addinVersion)", Regex.Match(csproj, @"<PublishUrl>[^<]*</PublishUrl>").Value);
        }

        [Fact]
        public void ReleaseManifest_DefaultsToAnOptionalUserInitiatedUpdate()
        {
            // The root version.json mirrors an earlier release. Check the generator that writes the next one.
            var workflow = ReadRepoFile(".github", "workflows", "release.yml");
            var manifest = Regex.Match(workflow, @"(?ms)^\s*\$manifest\s*=\s*\[ordered\]@\{(.*?)^\s*\}");
            Assert.True(manifest.Success, "Could not find the release manifest in release.yml.");
            Assert.Matches(@"(?m)^\s*isRequired\s*=\s*\$false\s*$", manifest.Groups[1].Value);
            Assert.Matches(@"(?m)^\s*isBackground\s*=\s*\$false\s*$", manifest.Groups[1].Value);
        }

        [Fact]
        public void addinVersion_IsNotBelowThePublishedRelease()
        {
            // version.json is the manifest clients actually poll. Building a version at or below what is
            // already published means either the release does nothing, or — worse — a client on the newer
            // published build gets told to "update" down to this one.
            var manifest = JObject.Parse(ReadRepoFile("version.json"));
            string publishedRaw = (string)manifest["version"];

            Assert.False(string.IsNullOrWhiteSpace(publishedRaw),
                "version.json has no 'version' field — UpdateService deserializes that exact name.");
            Assert.True(Version.TryParse(publishedRaw, out Version published),
                $"version.json declares an unparseable version '{publishedRaw}'.");

            var current = Version.Parse(addinVersion());

            Assert.True(current >= published,
                $"addinVersion {current} is below the published {published} in version.json. " +
                "Bump addinVersion, or you are about to build something older than what users already have.");
        }
    }
}
