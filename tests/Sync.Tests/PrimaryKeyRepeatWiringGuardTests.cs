using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// #951 gate: the repeated-key warning is wired in DataIngestionService, which no test project can compile
    /// (it holds LocalDbManager and Office types). PrimaryKeyRepeatTrackerTests prove the tracker; these guards
    /// prove each sync write feeds it and logs it. Each search is bounded to one method's body, anchored on its
    /// full signature. A guard sees the text, not the behaviour: the owner's check in a Developer build's log
    /// is still the proof that the line appears.
    /// </summary>
    public class PrimaryKeyRepeatWiringGuardTests
    {
        private static string Service() => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(
            "mbiXaddin", "Infrastructure", "Services", "Ingestion", "DataIngestionService.cs"));

        private static string Mapping() => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(
            "mbiXaddin", "Infrastructure", "Services", "Ingestion", "DataIngestionService.Mapping.cs"));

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
        public void MappingPass_UsesTheReadersSheetRow_ThenShowsEveryMappedRowToTheTracker()
        {
            string body = SourceTextGuard.Body(Mapping(),
                "private(inttotalMapped,intskipped,boolwriteFailed)ExecuteMapping(");

            InOrder(body, "ExecuteMapping",
                "foreach(varcellsinrows)",
                "if(sheetRowOfCurrent!=null)currentLine=sheetRowOfCurrent();",
                "varrow=MapRow(",
                "pkRepeats?.Observe(row,sourceKey,currentLine);",
                "batcher.Add(row)");
        }

        [Fact]
        public void StreamedSource_PassesTheTrackerAndTheReadersRowNumber()
        {
            string body = SourceTextGuard.Body(Service(),
                "private(inttotalMapped,intskipped,boolwriteFailed)StreamSourceIntoSession(");

            InOrder(body, "StreamSourceIntoSession", "pkRepeats,()=>reader.LastRowNumber)");
        }

        [Fact]
        public void TheTrackerTakesItsModeFromTheOpenSession()
        {
            // Expression-bodied, so no braces: the span is the signature up to the expression's ';'.
            string code = Service();
            const string signature =
                "privatestaticPrimaryKeyRepeatTrackerNewPkRepeatTracker(TableMetadataContextcontext,LocalDbManager.SourceWriteSessionsession)=>";
            int at = code.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(at >= 0, "NewPkRepeatTracker's signature changed - re-anchor this guard.");
            string body = code.Substring(at, code.IndexOf(';', at) - at + 1);

            InOrder(body, "NewPkRepeatTracker", "session.ReplaceOnConflict,session.TruncatesFirst);");
        }

        [Fact]
        public void Rebuild_TracksItsSession_AndLogsAfterTheCommit()
        {
            string body = SourceTextGuard.Body(Service(), "privateList<IngestionResult>RebuildEntityReplaceAll(");

            InOrder(body, "RebuildEntityReplaceAll",
                "pkRepeats=NewPkRepeatTracker(context,session);",
                "StreamSourceIntoSession(context,p,session,pkRepeats)",
                "session.Commit(",
                "if(!outcome.Committed)",
                "LogPkRepeats(pkRepeats);");
        }

        [Fact]
        public void SingleSourceWrite_TracksItsSession_AndLogsAfterTheCommit()
        {
            string body = SourceTextGuard.Body(Service(), "privateIngestionResultFinalizeSourceWrite(");

            InOrder(body, "FinalizeSourceWrite",
                "pkRepeats=NewPkRepeatTracker(context,writeSession);",
                "StreamSourceIntoSession(context,prep,writeSession,pkRepeats)",
                "writeSession.Commit(",
                "if(!outcome.Committed)",
                "LogPkRepeats(pkRepeats);");
        }
    }
}
