using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// #702 item 1: the online config load keeps one row per key in tabs 2, 4, 5 and 6. ConfigKeyRepeatsTests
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

            InOrder(body, "RunOnlinePipeline",
                "KeepRowsWithoutCriticalFindings(rawRibbonControls.Valid,",
                "LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawCols,",
                "LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawMaps,",
                "LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawViews,",
                "LogKeyRepeats(ConfigKeyRepeats.KeepFirst(rawRibbonControls,",
                "PersistTier1ToSqlite(",
                "BuildAndRegister(");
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
