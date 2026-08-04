using System;
using System.IO;
using System.Linq;
using mbiXaddin.Core;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Pins the endpoint catalog's two load-bearing properties: it NEVER throws, and it never silently
    /// ships different URLs than the ones authored in Core/endpoints.json.
    ///
    /// Why never-throws is load-bearing, not defensive style: Endpoints has no static constructor, so its
    /// initializers run lazily at first field access — which happens inside HttpClientService's STATIC
    /// constructor, whose catch-all only Debug.WriteLines and which assigns _client afterwards. An escaping
    /// exception becomes a swallowed TypeInitializationException, _client stays null, and the add-in boots
    /// looking healthy and permanently offline. A typo in a JSON file must never be able to cause that.
    /// </summary>
    public class EndpointCatalogTests
    {
        private static string AuthoredJson()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;

            Assert.True(dir != null, "Could not locate the repository root from " + AppContext.BaseDirectory);

            string path = Path.Combine(dir.FullName, "mbiXaddin", "Core", "endpoints.json");
            Assert.True(File.Exists(path), "Expected the authored endpoints file at " + path);
            return File.ReadAllText(path);
        }

        // ── The shipped file ───────────────────────────────────────────────────────────────────────────

        [Fact]
        public void TheAuthoredFile_ParsesWithNoFallbacks()
        {
            var catalog = EndpointCatalog.Parse(AuthoredJson());

            // A single diagnostic means some value in the shipped JSON is malformed and the add-in is
            // quietly running on a compiled literal instead.
            Assert.True(catalog.Diagnostics.Count == 0,
                "endpoints.json did not fully validate: " + string.Join(" | ", catalog.Diagnostics));
        }

        [Fact]
        public void TheAuthoredFile_SuppliesEveryValue()
        {
            var c = EndpointCatalog.Parse(AuthoredJson());

            Assert.NotNull(c.VersionCheck);
            Assert.NotNull(c.LicenseApi);
            Assert.NotNull(c.SysDefinitions);
            Assert.NotNull(c.SysSchemaRules);
            Assert.NotNull(c.SysDataSources);
            Assert.NotNull(c.SysDataMap);
            Assert.NotNull(c.SysExportViews);
            Assert.NotNull(c.SysRibbonControls);
            Assert.NotNull(c.IconsMap);
            Assert.NotNull(c.Plans);
            Assert.NotNull(c.Website);
            Assert.False(string.IsNullOrEmpty(c.IconsBase));
            Assert.NotNull(c.SupportWhatsApp);
        }

        /// <summary>
        /// The compiled baseline exists to make the type-initializer trap unreachable — but only if it
        /// agrees with the authored file. If the two drift, a malformed JSON silently redirects the add-in
        /// to a DIFFERENT server than the one anyone reviewed. That is precisely the packaged-vs-published
        /// drift class that motivated mirroring the assets in the first place.
        /// </summary>
        [Fact]
        public void CompiledDefaults_MatchTheAuthoredFileExactly()
        {
            var authored = EndpointCatalog.Parse(AuthoredJson());
            var defaults = EndpointCatalog.Defaults();

            Assert.Equal(defaults.VersionCheck, authored.VersionCheck);
            Assert.Equal(defaults.LicenseApi, authored.LicenseApi);
            Assert.Equal(defaults.SysDefinitions, authored.SysDefinitions);
            Assert.Equal(defaults.SysSchemaRules, authored.SysSchemaRules);
            Assert.Equal(defaults.SysDataSources, authored.SysDataSources);
            Assert.Equal(defaults.SysDataMap, authored.SysDataMap);
            Assert.Equal(defaults.SysExportViews, authored.SysExportViews);
            Assert.Equal(defaults.SysRibbonControls, authored.SysRibbonControls);
            Assert.Equal(defaults.IconsMap, authored.IconsMap);
            Assert.Equal(defaults.IconsBase, authored.IconsBase);
            Assert.Equal(defaults.Plans, authored.Plans);
            Assert.Equal(defaults.Website, authored.Website);
            Assert.Equal(defaults.SupportWhatsApp, authored.SupportWhatsApp);
        }

        [Fact]
        public void ComposedUris_KeepTheShapeTheServerExpects()
        {
            var c = EndpointCatalog.Parse(AuthoredJson());

            // The sheet URLs must keep the export parameters. A URL missing output=tsv is what made Google
            // serve an HTML viewer page that the pipeline committed as 80 all-null rows.
            Assert.Contains("output=tsv", c.SysDefinitions.ToString());
            Assert.Contains("single=true", c.SysDefinitions.ToString());
            Assert.Contains("gid=", c.SysDefinitions.ToString());

            // IconService concatenates a filename straight onto this, so the trailing slash is structural.
            Assert.EndsWith("/", c.IconsBase);
        }

        // ── Totality: every one of these must produce a usable catalog ────────────────────────────────

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not json at all")]
        [InlineData("{ \"bases\": ")]
        [InlineData("[]")]
        [InlineData("{}")]
        [InlineData("{ \"bases\": null, \"paths\": null }")]
        [InlineData("{ \"bases\": { \"githubRaw\": 12345 } }")]
        public void MalformedInput_YieldsTheCompiledBaseline_WithoutThrowing(string json)
        {
            var c = EndpointCatalog.Parse(json);
            var d = EndpointCatalog.Defaults();

            Assert.NotNull(c.VersionCheck);
            Assert.Equal(d.VersionCheck, c.VersionCheck);
            Assert.Equal(d.SysDefinitions, c.SysDefinitions);
            Assert.NotEmpty(c.Diagnostics);
        }

        // ── Per-key fallback: one bad value must not take the others down ─────────────────────────────

        [Fact]
        public void ABadBase_FallsBackAlone()
        {
            string json = AuthoredJson().Replace(
                "\"googleScriptExec\": \"https://script.google.com",
                "\"googleScriptExec\": \"ftp://script.google.com");

            var c = EndpointCatalog.Parse(json);
            var d = EndpointCatalog.Defaults();

            Assert.Equal(d.LicenseApi, c.LicenseApi);                 // the bad one fell back
            Assert.Single(c.Diagnostics);
            Assert.Contains("bases.googleScriptExec", c.Diagnostics[0]);

            // Everything else still came from the file, unaffected.
            Assert.Equal(d.VersionCheck, c.VersionCheck);
            Assert.Equal(d.SysDefinitions, c.SysDefinitions);
        }

        [Fact]
        public void ANonNumericGid_FallsBackAlone()
        {
            string json = AuthoredJson().Replace("\"sysDataMap\": \"2085184385\"", "\"sysDataMap\": \"oops\"");
            var c = EndpointCatalog.Parse(json);

            Assert.Single(c.Diagnostics);
            Assert.Contains("sheetGids.sysDataMap", c.Diagnostics[0]);
            Assert.Equal(EndpointCatalog.Defaults().SysDataMap, c.SysDataMap);
        }

        [Theory]
        [InlineData("version.json")]                          // not rooted: would concatenate into garbage
        [InlineData("https://evil.example.com/version.json")] // absolute: would escape the github base
        [InlineData("")]
        public void APathThatIsNotARootedRelativePath_FallsBack(string bad)
        {
            string json = AuthoredJson().Replace("\"versionCheck\": \"/version.json\"",
                                                 "\"versionCheck\": \"" + bad + "\"");
            var c = EndpointCatalog.Parse(json);

            Assert.Contains(c.Diagnostics, m => m.Contains("paths.versionCheck"));
            Assert.Equal(EndpointCatalog.Defaults().VersionCheck, c.VersionCheck);
        }

        [Fact]
        public void ADiagnosticNamesTheKeyAndWhatWasExpected()
        {
            var c = EndpointCatalog.Parse("{ \"bases\": { \"githubRaw\": \"nonsense\" } }");
            string first = c.Diagnostics.First(m => m.Contains("bases.githubRaw"));

            // The message has to be actionable on its own — it is the only trace a fallback leaves.
            Assert.Contains("nonsense", first);
            Assert.Contains("absolute http(s) URL", first);
            Assert.Contains("compiled default", first);
        }

        [Fact]
        public void ATrailingSlashOnTheBase_DoesNotDoubleUpInComposedUrls()
        {
            string json = AuthoredJson().Replace(
                "/muhammadbayoumi/mbi-addin/main\"",
                "/muhammadbayoumi/mbi-addin/main/\"");

            var c = EndpointCatalog.Parse(json);

            Assert.Empty(c.Diagnostics);
            Assert.DoesNotContain("main//", c.VersionCheck.ToString());
            Assert.Equal(EndpointCatalog.Defaults().VersionCheck, c.VersionCheck);
        }
    }
}
