using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;
using Xunit.Sdk;

namespace Sync.Tests
{
    /// <summary>
    /// #291's fix: System.Data.SQLite's first connection runs <c>SQLiteFunction</c>'s static scan, which calls
    /// <c>GetTypes()</c> on every loaded assembly to find <c>[SQLiteFunction]</c> types. Typing <c>mbiXaddin.dll</c>
    /// resolves the interfaces of its <c>PlatformBridge/</c> classes, so <c>mbi.platform</c> loaded at start-up and
    /// the start-up audit (G1a) logged an Error at every Excel start (#291 -7777844372). The add-in ships
    /// <c>System.Data.SQLite.dll.config</c> with <c>No_SQLiteFunctions</c> beside the DLL, which only our copy of
    /// SQLite reads, so the scan never runs.
    ///
    /// Three guards hold it: the file holds the key, the csproj ships the file through ClickOnce (Content,
    /// copied to the output, PublishState Include, like the two SQLite.Interop.dll items), and no production
    /// type carries <c>[SQLiteFunction]</c>, which the setting would silently stop registering.
    /// </summary>
    public class SqliteFunctionScanGuardTests
    {
        private const string ConfigName = "System.Data.SQLite.dll.config";
        private static readonly XNamespace Msb = "http://schemas.microsoft.com/developer/msbuild/2003";

        // ── the config file holds the key ──

        /// <summary>
        /// The file's appSettings hold <c>No_SQLiteFunctions</c> with a value. SQLite skips the scan when the
        /// setting has any value; the guard asks for "1", the value the diagnosis probed.
        /// </summary>
        private static void AssertConfigTurnsScanOff(string configXml)
        {
            XDocument doc = XDocument.Parse(configXml);
            Assert.Equal("configuration", doc.Root.Name.LocalName);

            var keys = doc.Root.Elements("appSettings").Elements("add")
                .Where(e => (string)e.Attribute("key") == "No_SQLiteFunctions")
                .ToList();

            Assert.True(keys.Count == 1,
                $"{ConfigName} must hold exactly one appSettings add with key No_SQLiteFunctions; found {keys.Count}.");
            Assert.Equal("1", (string)keys[0].Attribute("value"));
        }

        [Fact]
        public void TheShippedConfigTurnsTheFunctionScanOff()
        {
            string path = Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin", ConfigName);
            Assert.True(File.Exists(path), $"Expected {path}");
            AssertConfigTurnsScanOff(File.ReadAllText(path));
        }

        [Fact]
        public void SelfTestConfigPassesThePlantedFile()
        {
            AssertConfigTurnsScanOff(
                "<configuration><appSettings><add key=\"No_SQLiteFunctions\" value=\"1\"/></appSettings></configuration>");
        }

        [Fact]
        public void SelfTestConfigCatchesAMisspelledKey()
        {
            Assert.ThrowsAny<XunitException>(() => AssertConfigTurnsScanOff(
                "<configuration><appSettings><add key=\"No_SQLiteFunction\" value=\"1\"/></appSettings></configuration>"));
        }

        [Fact]
        public void SelfTestConfigCatchesTheKeyOutsideAppSettings()
        {
            Assert.ThrowsAny<XunitException>(() => AssertConfigTurnsScanOff(
                "<configuration><connectionStrings><add key=\"No_SQLiteFunctions\" value=\"1\"/></connectionStrings></configuration>"));
        }

        [Fact]
        public void SelfTestConfigCatchesAnEmptyValue()
        {
            Assert.ThrowsAny<XunitException>(() => AssertConfigTurnsScanOff(
                "<configuration><appSettings><add key=\"No_SQLiteFunctions\"/></appSettings></configuration>"));
        }

        // ── the csproj ships the file ──

        /// <summary>
        /// One Content item names the file, is copied to the output, and is published as a file ClickOnce
        /// installs (PublishState Include). A None item, or Content left to ClickOnce's default, does not reach
        /// the user's install folder.
        /// </summary>
        private static void AssertConfigShipped(string csprojXml)
        {
            XDocument doc = XDocument.Parse(csprojXml);

            var items = doc.Descendants()
                .Where(e => e.Name.LocalName != "Project"
                            && string.Equals((string)e.Attribute("Include"), ConfigName, StringComparison.OrdinalIgnoreCase))
                .ToList();

            Assert.True(items.Count == 1, $"mbiXaddin.csproj must name {ConfigName} exactly once; found {items.Count}.");
            XElement item = items[0];
            Assert.Equal("Content", item.Name.LocalName);

            string Child(string name) => item.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();

            Assert.Contains(Child("CopyToOutputDirectory"), new[] { "PreserveNewest", "Always" });
            Assert.Equal("Include", Child("PublishState"));
        }

        private static string PlantedProject(string item)
            => "<Project ToolsVersion=\"15.0\" xmlns=\"" + Msb.NamespaceName + "\"><ItemGroup>" + item
               + "</ItemGroup></Project>";

        [Fact]
        public void TheCsprojShipsTheConfigThroughClickOnce()
        {
            string path = Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin", "mbiXaddin.csproj");
            AssertConfigShipped(File.ReadAllText(path));
        }

        [Fact]
        public void SelfTestCsprojPassesThePlantedItem()
        {
            AssertConfigShipped(PlantedProject(
                "<Content Include=\"System.Data.SQLite.dll.config\"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>"
                + "<PublishState>Include</PublishState></Content>"));
        }

        [Fact]
        public void SelfTestCsprojCatchesANoneItem()
        {
            Assert.ThrowsAny<XunitException>(() => AssertConfigShipped(PlantedProject(
                "<None Include=\"System.Data.SQLite.dll.config\"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>"
                + "<PublishState>Include</PublishState></None>")));
        }

        [Fact]
        public void SelfTestCsprojCatchesNoPublishState()
        {
            Assert.ThrowsAny<XunitException>(() => AssertConfigShipped(PlantedProject(
                "<Content Include=\"System.Data.SQLite.dll.config\"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory></Content>")));
        }

        [Fact]
        public void SelfTestCsprojCatchesPublishStateExclude()
        {
            Assert.ThrowsAny<XunitException>(() => AssertConfigShipped(PlantedProject(
                "<Content Include=\"System.Data.SQLite.dll.config\"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>"
                + "<PublishState>Exclude</PublishState></Content>")));
        }

        [Fact]
        public void SelfTestCsprojCatchesNoCopyToOutput()
        {
            Assert.ThrowsAny<XunitException>(() => AssertConfigShipped(PlantedProject(
                "<Content Include=\"System.Data.SQLite.dll.config\"><PublishState>Include</PublishState></Content>")));
        }

        [Fact]
        public void SelfTestCsprojCatchesTheFileMissing()
        {
            Assert.ThrowsAny<XunitException>(() => AssertConfigShipped(PlantedProject(
                "<Content Include=\"x64\\SQLite.Interop.dll\"><PublishState>Include</PublishState></Content>")));
        }

        // ── no production type relies on the scan ──

        /// <summary>
        /// <c>[SQLiteFunction(...)]</c>, <c>[SQLiteFunctionAttribute(...)]</c> or the namespace-qualified form, alone
        /// or in an attribute list. Matched on scrubbed source, so prose and strings that name it do not count.
        /// </summary>
        private static readonly Regex FunctionAttribute = new Regex(
            @"[\[,]\s*(?:global::)?(?:System\.Data\.SQLite\.)?SQLiteFunction(?:Attribute)?\s*[\(\],]",
            RegexOptions.CultureInvariant);

        private static IEnumerable<string> Offenders(IEnumerable<(string Name, string Source)> files)
            => files.Where(f => FunctionAttribute.IsMatch(SourceTextGuard.Scrub(f.Source))).Select(f => f.Name);

        private static IEnumerable<(string, string)> ProductionSources()
        {
            string root = SourceTextGuard.RepoRoot();
            foreach (string top in new[] { "mbiXaddin", "platform", "modules" })
            {
                string dir = Path.Combine(root, top);
                if (!Directory.Exists(dir)) continue;

                foreach (string file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(root, file);
                    string[] parts = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (parts.Contains("bin") || parts.Contains("obj")) continue;
                    yield return (rel, File.ReadAllText(file));
                }
            }
        }

        [Fact]
        public void NoProductionTypeCarriesTheSqliteFunctionAttribute()
        {
            var sources = ProductionSources().ToList();
            Assert.True(sources.Count > 100, $"Expected the production sources; read {sources.Count} files.");

            var offenders = Offenders(sources).ToList();
            Assert.True(offenders.Count == 0,
                "No_SQLiteFunctions stops SQLite registering [SQLiteFunction] types. Register the function with "
                + "SQLiteFunction.RegisterFunction instead, or revisit #291. Found in: " + string.Join(", ", offenders));
        }

        [Theory]
        [InlineData("[SQLiteFunction(Name = \"x\", Arguments = 1, FuncType = FunctionType.Scalar)] class F : SQLiteFunction { }")]
        [InlineData("[SQLiteFunctionAttribute(Name = \"x\")] class F { }")]
        [InlineData("[System.Data.SQLite.SQLiteFunction(Name = \"x\")] class F { }")]
        [InlineData("[Serializable, SQLiteFunction(Name = \"x\")] class F { }")]
        [InlineData("[global::System.Data.SQLite.SQLiteFunction] class F { }")]
        public void SelfTestAttributeCatchesEachForm(string source)
        {
            Assert.Single(Offenders(new[] { ("planted.cs", source) }));
        }

        [Theory]
        [InlineData("// [SQLiteFunction(Name = \"x\")] in a comment\nclass F { }")]
        [InlineData("class F { string s = \"[SQLiteFunction(Name = x)]\"; }")]
        [InlineData("class F { void M() { SQLiteFunction.RegisterFunction(typeof(F)); } }")]
        [InlineData("[SQLiteFunctionality] class F { }")]
        public void SelfTestAttributeIgnoresWhatIsNotTheAttribute(string source)
        {
            Assert.Empty(Offenders(new[] { ("planted.cs", source) }));
        }
    }
}
