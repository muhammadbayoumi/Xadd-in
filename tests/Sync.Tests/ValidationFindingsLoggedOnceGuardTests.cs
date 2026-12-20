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
        public void The_metadata_fetch_tells_the_validator_what_happens_to_the_row()
        {
            string dense = SourceTextGuard.Dense(
                Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], "MetadataOrchestrator.cs"));
            string body = SourceTextGuard.Body(dense, "privateList<T>KeepRowsWithoutCriticalFindings<T>(");

            Assert.Contains("FailureOutcome=MetadataRowKeptOutcome", body);
            Assert.Contains("CriticalOutcome=MetadataRowDroppedOutcome", body);
            Assert.Contains("SourceTable=sourceTable", body);
        }

        [Fact]
        public void The_metadata_fetch_leaves_out_the_rows_the_rule_drops()
        {
            // #729: the fetch runs ConfigRowRule.LeaveOutCriticalRows on the fetched list itself (Core.Tests'
            // ConfigRowRuleTests run it), so nothing it leaves out is saved or registered.
            string dense = SourceTextGuard.Dense(
                Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], "MetadataOrchestrator.cs"));
            string body = SourceTextGuard.Body(dense, "privateList<T>KeepRowsWithoutCriticalFindings<T>(");

            Assert.Contains("varleftOut=ConfigRowRule.LeaveOutCriticalRows(_validator,rows,", body);
            Assert.DoesNotContain("returnnewList<T>();}", body.Substring(0, body.IndexOf("catch", StringComparison.Ordinal)));
        }

        [Theory]
        [InlineData("rawDefs", "defsLeftOut")]
        [InlineData("rawCols", "colsLeftOut")]
        [InlineData("rawSources", "sourcesLeftOut")]
        [InlineData("rawMaps", "mapsLeftOut")]
        public void The_completeness_gate_counts_the_rows_left_out(string raw, string leftOut)
        {
            // #749 gate, arch-req SHOULD-2: a tab whose every row is Critical must not read "raw errors: 0" alone.
            string meta = SourceTextGuard.Dense(
                Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], "MetadataOrchestrator.cs"));
            var calls = SourceTextGuard.CallArguments(meta, "CollectCriticalFailure(");
            Assert.Contains(calls, c => c.EndsWith("," + raw + "," + leftOut + ".Count"));
        }

        [Fact]
        public void The_keys_left_out_reach_the_orphan_cleanup_of_a_fresh_sync()
        {
            // The owner's answer on #729: a left-out row's local data is kept. Core.Tests'
            // ReconciliationExecutorGateTests run the cleanup with the keys; this holds the wiring.
            string meta = SourceTextGuard.Dense(
                Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], "MetadataOrchestrator.cs"));
            string run = SourceTextGuard.Body(meta, "privateasyncTaskRunOnlinePipeline(");
            Assert.Contains("LastLeftOut=LeftOutConfigKeys.None;", run);
            // A source left out as a repeated SOURCE_KEY is kept the same way (#967).
            Assert.Contains("LastLeftOut=newLeftOutConfigKeys(defsLeftOut.Select(d=>(d.ENTITY_KEY,d.DISPLAY_NAME)),sourcesLeftOut.Concat(sourceRepeatsLeftOut).Select(src=>(src.TARGET_ENTITY_KEY,src.SOURCE_KEY)));", run);
            // A blank link is not a reason to leave a source out: the read-back cannot see it (r2 MUST-1).
            Assert.Contains("KeepRowsWithoutCriticalFindings(rawSources.Valid,", run);
            Assert.Contains(",SourceSkipValidationFields);", run.Substring(run.IndexOf("KeepRowsWithoutCriticalFindings(rawSources.Valid,", StringComparison.Ordinal)));
            Assert.Contains("DropIgnoresFields=dropIgnoresFields", SourceTextGuard.Body(meta, "privateList<T>KeepRowsWithoutCriticalFindings<T>("));
            Assert.True(run.IndexOf("LastLeftOut=LeftOutConfigKeys.None;", StringComparison.Ordinal)
                        < run.IndexOf("KeepRowsWithoutCriticalFindings(", StringComparison.Ordinal),
                "LastLeftOut must be reset before this run's filter.");

            string sync = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"));
            // On every run, not only a Fresh one: a cache load reads the keys back (#749 gate r3).
            Assert.Contains("_reconciler.Reconcile(report,gate,tierNow,metaOutcome,_metaOrchestrator.LastLeftOut);", sync);

            // Saved with the freshness marker of the generation that left them out, and read back on a cache load.
            int marker = run.IndexOf("EntityKey=MetaSyncKey,", StringComparison.Ordinal);
            Assert.True(marker >= 0, "The freshness marker is gone - re-anchor this guard.");
            Assert.Contains("EntityKey=LeftOutStateKey,SourceKey=", run.Substring(marker));
            Assert.Contains("SourceVersion=LastLeftOut.Serialize()", run.Substring(marker));
            string load = SourceTextGuard.Body(meta, "publicboolLoadFromSqlite(");
            Assert.True(load.IndexOf("LastLeftOut=ReadLeftOutKeys();", StringComparison.Ordinal)
                        > load.IndexOf("BuildAndRegister(", StringComparison.Ordinal),
                "LoadFromSqlite must read the left-out keys back after it registers the cache.");
            Assert.Contains("LeftOutConfigKeys.Parse(_db.GetSyncState(LeftOutStateKey)?.SourceVersion)",
                SourceTextGuard.Body(meta, "privateLeftOutConfigKeysReadLeftOutKeys("));

            // Ingestion would empty a registered table with no sources; one whose sources were left out keeps its rows.
            string ingest = SourceTextGuard.Body(sync, "privateasyncTask<EntitySyncResult>IngestEntitySafeAsync(");
            int guard = ingest.IndexOf("if(!context.HasActiveSources&&_metaOrchestrator.LastLeftOut.HasSourcesLeftOutFor(context.EntityKey))", StringComparison.Ordinal);
            Assert.True(guard >= 0, "The left-out-sources guard is gone.");
            Assert.True(guard < ingest.IndexOf("_ingestion.IngestEntityAsync(", StringComparison.Ordinal), "The guard must come before ingestion.");
            Assert.Contains("Skipped=true", ingest.Substring(guard, 400));
        }

        [Fact]
        public void Every_tab_is_filtered_before_the_gate_the_save_and_the_registry()
        {
            string dense = SourceTextGuard.Dense(
                Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], "MetadataOrchestrator.cs"));
            string body = SourceTextGuard.Body(dense, "privateasyncTaskRunOnlinePipeline(");

            int gate = body.IndexOf("CollectCriticalFailure(", StringComparison.Ordinal);
            int save = body.IndexOf("PersistTier1ToSqlite(", StringComparison.Ordinal);
            int build = body.IndexOf("BuildAndRegister(", StringComparison.Ordinal);
            Assert.True(gate >= 0 && save > gate && build > save, "The pipeline's order changed - re-anchor this guard.");

            foreach (var tab in new[] { "rawDefs", "rawCols", "rawSources", "rawMaps", "rawViews", "rawRibbonControls" })
            {
                int at = body.IndexOf("KeepRowsWithoutCriticalFindings(" + tab + ".Valid,", StringComparison.Ordinal);
                Assert.True(at >= 0 && at < gate, tab + " must be filtered before the completeness gate.");
            }
        }

        [Fact]
        public void The_kept_outcome_does_not_claim_a_rejection_and_the_dropped_one_says_left_out()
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

            int dropAt = source.IndexOf("MetadataRowDroppedOutcome =", StringComparison.Ordinal);
            Assert.True(dropAt >= 0, "MetadataRowDroppedOutcome is gone - re-anchor this guard.");
            string dropped = source.Substring(dropAt, source.IndexOf(';', dropAt) - dropAt);
            Assert.Contains("left out", dropped, StringComparison.OrdinalIgnoreCase);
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
        [InlineData("MetadataOrchestrator.Tier1Schema.cs", "privateboolCachedTableHasRows(", "CfgCacheUnreadable")]
        [InlineData("MetadataOrchestrator.cs", "privateboolHasNoUsableSources(", "CfgRegistryUnreadable")]
        public void The_cache_checks_log_their_catch(string file, string signature, string code)
        {
            string dense = SourceTextGuard.Dense(
                Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], file));
            string body = SourceTextGuard.Body(dense, signature);
            int at = body.IndexOf("catch", StringComparison.Ordinal);

            Assert.True(at >= 0, signature + " has no catch any more - re-anchor this guard.");
            Assert.Contains("_log.LogWarning(", body.Substring(at));
            Assert.Contains("FindingCodes.Suffix(FindingCodes." + code + ")", body.Substring(at));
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
            // Initialize must keep the logger it is given, or the line above has nothing to fall back to.
            Assert.Contains("publicstaticvoidInitialize(ILoggerServicelogger)=>_fallbackLogger=logger;", icon);
        }

        [Fact]
        public void A_missing_icon_file_is_one_line_with_its_own_code()
        {
            // r2 tests SHOULD-3: a dotted name that is no file gets its one CFG_ICON_NOT_FOUND line, and only
            // then does the Office-id attempt run quietly (quiet whenever, and only when, that line was written).
            string icon = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "Infrastructure", "Icon", "RibbonControlAccessor.cs"));
            string apply = SourceTextGuard.Body(icon, "publicstaticboolApply(");

            int miss = apply.IndexOf("if(fileMiss!=null)Trace(logger,", StringComparison.Ordinal);
            Assert.True(miss >= 0, "The file-miss line is gone.");
            int code = apply.IndexOf("FindingCodes.Suffix(FindingCodes.CfgIconNotFound)", miss, StringComparison.Ordinal);
            Assert.True(code >= 0 && code < apply.IndexOf("TrySetOfficeId(", miss, StringComparison.Ordinal),
                "The file-miss line must carry CFG_ICON_NOT_FOUND.");
            Assert.Contains("quiet:fileMiss!=null);", apply);
        }

        [Fact]
        public void The_cache_read_back_reviews_each_row_and_skips_the_ones_it_drops()
        {
            // r2 tests SHOULD-2: CacheReadBackReview decides (Core.Tests run it); ReadEntities must ask it about
            // every validatable row and leave out a row it drops.
            string dense = SourceTextGuard.Dense(
                Scrubbed(Metadata[0], Metadata[1], Metadata[2], Metadata[3], Metadata[4], "MetadataOrchestrator.Tier1Schema.cs"));
            string body = SourceTextGuard.Body(dense, "privateList<T>ReadEntities<T>(");

            Assert.Contains(
                "if(entityisIValidatableEntityvalidatable){if(!_readBackReview.Review(validatable,tab,skipValidationFields,_log,SourceName,outboolhadFindings)){rejected++;continue;}",
                body);
        }

        [Fact]
        public void The_sync_outcome_says_the_sync_is_skipped_and_the_sync_adds_no_warnings_verdict()
        {
            // r2 tests SHOULD-5. Read unscrubbed: the outcome is a string literal.
            string source = File.ReadAllText(Path.Combine(SourceTextGuard.RepoRoot(),
                "mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"));
            int at = source.IndexOf("SyncSkippedOutcome =", StringComparison.Ordinal);
            Assert.True(at >= 0, "SyncSkippedOutcome is gone - re-anchor this guard.");
            string line = source.Substring(at, source.IndexOf('\n', at) - at);

            string value = line.Substring(line.IndexOf('=') + 1);
            Assert.Contains("\"", value);
            Assert.Contains("sync is skipped", value, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("passed validation with", source);
        }

        [Fact]
        public void The_sampled_raw_row_check_states_its_outcome()
        {
            string dense = SourceTextGuard.Dense(Scrubbed("mbiXaddin", "Infrastructure", "Services", "Ingestion",
                "DataIngestionService.Mapping.cs"));
            var calls = SourceTextGuard.CallArguments(dense, "_validator.ValidateRawRow(");

            var call = Assert.Single(calls);
            Assert.Equal(5, call.Split(',').Length);
        }
    }
}
