using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// #862 (#279): a table read from the local store whose data never arrived says so under its headers.
    /// ExportEngine carries Office and no test project compiles it, so its wiring is asserted on the source text.
    /// </summary>
    public class NoDataNoticeGuardTests
    {
        private static string Scrubbed()
            => SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Engines", "ExportEngine.cs");

        private static string Dense() => SourceTextGuard.Dense(Scrubbed());

        [Fact]
        public void The_line_is_the_owners_sentence()
        {
            string raw = File.ReadAllText(Path.Combine(
                SourceTextGuard.RepoRoot(), "mbiXaddin", "Infrastructure", "Engines", "ExportEngine.cs"));
            Assert.Contains("private const string NoDataYetText = \"\\u26A0 No data yet. Sync the data from the ribbon, then open this table again.\";", raw);
        }

        [Fact]
        public void Only_store_reads_ask_for_the_notice()
        {
            var calls = SourceTextGuard.CallArguments(Scrubbed(), "RenderInternal(")
                .Select(SourceTextGuard.Dense)
                .Where(a => !a.StartsWith("Worksheetsheet", StringComparison.Ordinal))
                .ToList();
            Assert.Equal(8, calls.Count);

            var outside = calls.Where(a => a.Contains("UnifyFrom")).ToList();
            var store = calls.Where(a => !a.Contains("UnifyFrom")).ToList();
            Assert.Equal(4, outside.Count);
            Assert.Equal(4, store.Count);
            Assert.All(outside, a => Assert.DoesNotContain("fromStore", a));
            Assert.All(store, a => Assert.EndsWith("fromStore:true", a));
        }

        [Fact]
        public void The_notice_needs_no_rows_and_no_arrival()
        {
            string body = SourceTextGuard.Body(Dense(),
                "privatevoidRenderInternal(Worksheetsheet,TableMetadataContextctx,UnifiedDatadata,ExportViewEntityview=null,boolfromStore=false)");
            Assert.Contains("if(fromStore&&rowsWritten==0&&!DataArrived(entityKey))", body);
        }

        [Fact]
        public void Arrival_is_read_from_the_sync_state()
        {
            string body = SourceTextGuard.Body(Dense(), "privateboolDataArrived(stringentityKey)");
            Assert.Contains("SyncStatus.DataArrived(_db.GetEntitySyncStates(entityKey)", body);
        }

        [Fact]
        public void The_notice_is_written_under_the_headers()
        {
            string body = SourceTextGuard.Body(Dense(),
                "privatevoidApplyNoDataNotice(Worksheetsheet,stringentityKey,intcolCount)");
            Assert.Contains("WriteBannerLine(sheet,2,", body);
            Assert.Contains("NoDataYetText", body);
        }
    }
}
