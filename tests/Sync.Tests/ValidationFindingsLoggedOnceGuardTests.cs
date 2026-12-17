using System;
using System.IO;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// #700 / part L2 of #706: ValidationOrchestrator logs each finding once, at its own level (Core.Tests'
    /// ValidationFindingLogTests run it). Its two config callers used to log every finding AGAIN, at Warning,
    /// through ValidationLogBridge. Neither caller can be linked into net8, so this reads their source: they
    /// must not route the validator's findings to the log a second time, and the fetch must tell the
    /// validator that the row is kept (so its verdict does not claim a rejection).
    ///
    /// The weak kind of test (source text): it sees a direct call, not one added through a new helper.
    /// </summary>
    public class ValidationFindingsLoggedOnceGuardTests
    {
        private static readonly string[] Metadata = { "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata" };

        private static string Scrubbed(params string[] parts) => SourceTextGuard.ReadScrubbed(parts);

        [Fact]
        public void The_metadata_fetch_does_not_log_the_validators_findings_again()
        {
            foreach (var file in new[] { "MetadataOrchestrator.cs", "MetadataOrchestrator.Tier1Schema.cs" })
            {
                string code = Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], file);
                Assert.DoesNotContain("ValidationLogBridge", code);
            }
        }

        [Fact]
        public void The_sync_does_not_log_the_context_findings_again()
        {
            string code = Scrubbed("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs");

            Assert.DoesNotContain("ValidationLogBridge", code);
        }

        [Fact]
        public void The_metadata_fetch_tells_the_validator_the_row_is_kept()
        {
            string dense = SourceTextGuard.Dense(
                Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], "MetadataOrchestrator.cs"));
            string body = SourceTextGuard.Body(dense, "privatevoidValidateAndAlertBatch<T>(");

            Assert.Contains("FailureOutcome=MetadataRowKeptOutcome", body);
            Assert.Contains("SourceTable=sourceTable", body);
        }

        [Fact]
        public void The_kept_outcome_does_not_claim_a_rejection()
        {
            // Read unscrubbed: the outcome is a string literal.
            string path = Path.Combine(SourceTextGuard.RepoRoot(),
                Path.Combine(Metadata), "MetadataOrchestrator.cs");
            string source = File.ReadAllText(path);
            int at = source.IndexOf("MetadataRowKeptOutcome =", StringComparison.Ordinal);
            Assert.True(at >= 0, "MetadataRowKeptOutcome is gone - re-anchor this guard.");
            string line = source.Substring(at, source.IndexOf('\n', at) - at);

            Assert.Contains("kept", line, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("reject", line, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void The_sync_passes_its_outcome_and_writes_no_verdict_of_its_own()
        {
            string dense = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"));

            Assert.Contains("_validator.ValidateContext(context,SyncSkippedOutcome)", dense);
            // The verdict is the validator's one line; the sync used to add "failed validation … sync skipped".
            string source = File.ReadAllText(Path.Combine(SourceTextGuard.RepoRoot(),
                "mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"));
            Assert.DoesNotContain("failed validation with", source);
        }

        [Theory]
        [InlineData("MetadataOrchestrator.Tier1Schema.cs", "privateboolCachedTableHasRows(")]
        [InlineData("MetadataOrchestrator.cs", "privateboolHasNoUsableSources(")]
        public void The_cache_checks_log_their_catch(string file, string signature)
        {
            string dense = SourceTextGuard.Dense(
                Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], file));
            string body = SourceTextGuard.Body(dense, signature);
            int at = body.IndexOf("catch", StringComparison.Ordinal);

            Assert.True(at >= 0, signature + " has no catch any more - re-anchor this guard.");
            Assert.Contains("_log.LogWarning(", body.Substring(at));
        }

        [Fact]
        public void Icon_failures_reach_the_log_from_callers_that_pass_no_logger()
        {
            string ribbon = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "mbiXRibbon.cs"));
            Assert.Contains("IconRef.Initialize(_logger);", ribbon);

            string icon = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "Infrastructure", "Icon", "RibbonControlAccessor.cs"));
            string trace = SourceTextGuard.Body(icon, "privatestaticvoidTrace(");
            Assert.Contains("logger=logger??_fallbackLogger;", trace);
            Assert.Contains("logger.LogWarning(", trace);
        }
    }
}
