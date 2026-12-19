using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// #702 item 1 and #967: the online config load keeps one row per key in tabs 1 to 6. ConfigKeyRepeatsTests
    /// (Core.Tests) prove the rule; MetadataOrchestrator holds LocalDbManager and cannot be compiled in a test
    /// project, so this guard pins where the rule runs: after the Critical-row rule (a left-out first row must
    /// not take a good later row with it), and before the save and the build (memory and SQLite then get the
    /// same rows). A guard sees the text, not the behaviour.
    /// </summary>
    public class ConfigKeyRepeatsWiringGuardTests
    {
        private static void InOrder(string body, string where, params string[] tokens)
        {
            int from = 0;
            foreach (var t in tokens)
            {
                int at = body.IndexOf(t, from, StringComparison.Ordinal);
                Assert.True(at >= 0, $"{where}: '{t}' is missing, or comes before the step it must follow.");
                from = at + t.Length;
            }
        }

        [Fact]
        public void OnlineLoad_KeepsOneRowPerKey_AfterTheCriticalRule_BeforeTheSaveAndTheBuild()
        {
            string code = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(
                "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.cs"));
            string body = SourceTextGuard.Body(code, "privateasyncTaskRunOnlinePipeline(");

            // Each tab's Critical rule, then each tab's key rule: no key rule may come before any Critical rule.
            InOrder(body, "RunOnlinePipeline",
                "KeepRowsWithoutCriticalFindings(rawDefs.Valid,",
                "KeepRowsWithoutCriticalFindings(rawCols.Valid,",
                "KeepRowsWithoutCriticalFindings(rawSources.Valid,",
                "KeepRowsWithoutCriticalFindings(rawMaps.Valid,",
                "KeepRowsWithoutCriticalFindings(rawViews.Valid,",
                "KeepRowsWithoutCriticalFindings(rawRibbonControls.Valid,",
                "LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawDefs));",
                "LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawCols));",
                "LogSourceKeyRepeats(ConfigKeyRepeats.KeepFirst(rawSources,sourceRepeatsLeftOut));",
                "LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawMaps));",
                "LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawViews));",
                "LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawRibbonControls));",
                "PersistTier1ToSqlite(",
                "BuildAndRegister(");
            int firstKeyRule = body.IndexOf("ConfigKeyRepeats.KeepFirst(", StringComparison.Ordinal);
            int lastCritical = body.LastIndexOf("KeepRowsWithoutCriticalFindings(", StringComparison.Ordinal);
            Assert.True(lastCritical < firstKeyRule, "a Critical rule runs after a key rule.");
        }

        [Fact]
        public void TheKeyLinesAreLoggedAtWarn_OneByOne()
        {
            string code = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(
                "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.cs"));
            string body = SourceTextGuard.Body(code, "privatevoidLogKeyRepeats(IReadOnlyList<string>lines)");

            InOrder(body, "LogKeyRepeats", "foreach(varlineinlines)", "_log.LogWarning(line,SourceName);");
        }

        // #967: a source left out as a repeat keeps its downloaded rows: it joins LastLeftOut, which the orphan
        // cleanup and the sync read (#729's rule).
        [Fact]
        public void TheSourcesLeftOutAsRepeats_JoinLastLeftOut()
        {
            string code = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(
                "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.cs"));
            string body = SourceTextGuard.Body(code, "privateasyncTaskRunOnlinePipeline(");

            InOrder(body, "RunOnlinePipeline",
                "ConfigKeyRepeats.KeepFirst(rawSources,sourceRepeatsLeftOut)",
                "LastLeftOut=newLeftOutConfigKeys(",
                "sourcesLeftOut.Concat(sourceRepeatsLeftOut)",
                "PersistTier1ToSqlite(");
        }

        // #967: tab 3's repeated SOURCE_KEY is Error (the owner): it keys the sync state and the _SRC provenance.
        [Fact]
        public void TheSourceKeyLinesAreLoggedAtError_OneByOne()
        {
            string code = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(
                "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.cs"));
            string body = SourceTextGuard.Body(code, "privatevoidLogSourceKeyRepeats(IReadOnlyList<string>lines)");

            InOrder(body, "LogSourceKeyRepeats", "foreach(varlineinlines)", "_log.LogError(line,null,SourceName);");
        }

        // #967: the two older lines that decided the same thing in other forms are gone.
        [Fact]
        public void TheOlderRepeatLinesAreGone()
        {
            // Read as written: the lines live in string literals, which ReadScrubbed blanks out.
            string code = System.IO.File.ReadAllText(System.IO.Path.Combine(SourceTextGuard.RepoRoot(),
                "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.cs"));

            Assert.DoesNotContain("[DUPLICATE]", code);
            Assert.DoesNotContain("[DUPLICATE_SOURCE_KEY]", code);
        }

        [Fact]
        public void TheParserRecordsEachRowsSheetRow()
        {
            string code = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(
                "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "TsvParser.cs"));
            string body = SourceTextGuard.Body(code, "publicstaticFetchResult<T>Parse<T>(");

            InOrder(body, "TsvParser.Parse", "intsheetRow=i+1;", "result.AddParsed(obj,sheetRow);");
            Assert.DoesNotContain("result.Valid.Add(", body);
        }
    }
}
