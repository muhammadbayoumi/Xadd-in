using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Validation;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// #700 / part L2 of #706: each config finding reaches the log exactly ONCE, at the finding's own level
    /// (answer A keeps today's levels), naming the tab, the key and the code; and no verdict line claims a
    /// row was rejected when the caller keeps it. These run the real ValidationOrchestrator against a
    /// recording logger, so a second logging path inside it, or a finding that is never logged, fails here.
    /// The callers (MetadataOrchestrator, SyncManager) cannot be linked into net8; Sync.Tests'
    /// ValidationFindingsLoggedOnceGuardTests holds them to not logging the findings again.
    /// </summary>
    public class ValidationFindingLogTests
    {
        private const string KeptOutcome = "The row is kept, saved and registered; fix it in the sheet.";

        private static (RecordingLogger log, EntityBatchSummary summary) ValidateDefinitions(params TableDefinitionEntity[] defs)
        {
            var log = new RecordingLogger();
            var summary = new ValidationOrchestrator(log).ValidateBatch(defs, new ValidationContext
            {
                SourceTable = "SYS_DEFINITIONS",
                FailureOutcome = KeptOutcome,
            });
            return (log, summary);
        }

        private static List<(Severity Level, string Message)> LinesNaming(RecordingLogger log, string findingMessage) =>
            log.Lines.Where(l => l.Message.Contains(findingMessage)).ToList();

        [Fact]
        public void An_error_finding_is_logged_once_at_Error_with_tab_key_and_code()
        {
            var def = new TableDefinitionEntity { ENTITY_KEY = "T_DIESEL", DISPLAY_NAME = "" };
            var (log, summary) = ValidateDefinitions(def);

            var finding = summary.FailedReports.Single().Results.Single(r => r.FieldName == "DISPLAY_NAME");
            var lines = LinesNaming(log, finding.Message);

            Assert.Single(lines);
            Assert.Equal(Severity.Error, lines[0].Level);
            Assert.StartsWith("SYS_DEFINITIONS: 'T_DIESEL' DISPLAY_NAME → ", lines[0].Message);
            Assert.EndsWith("(" + finding.ErrorCode + ")", lines[0].Message);
        }

        [Fact]
        public void A_critical_finding_is_logged_once_at_Critical()
        {
            var def = new TableDefinitionEntity { ENTITY_KEY = "", DISPLAY_NAME = "Diesel" };
            var (log, summary) = ValidateDefinitions(def);

            var finding = summary.FailedReports.Single().Results.Single(r => r.FieldName == "ENTITY_KEY");
            var lines = LinesNaming(log, finding.Message);

            Assert.Single(lines);
            Assert.Equal(Severity.Critical, lines[0].Level);
            // The early stop is not a second Critical line about the same cell: besides the row's verdict, the
            // finding's own line is the only Critical one (it was followed by "✗ CRITICAL field … stopping").
            Assert.Single(log.Lines, l => l.Level == Severity.Critical && !l.Message.Contains("failed validation"));
        }

        [Fact]
        public void Every_finding_of_a_batch_is_logged_exactly_once()
        {
            var (log, summary) = ValidateDefinitions(
                new TableDefinitionEntity { ENTITY_KEY = "T_A", DISPLAY_NAME = "" },
                new TableDefinitionEntity { ENTITY_KEY = "T_B", DISPLAY_NAME = "B" });

            foreach (var report in summary.Reports)
                foreach (var finding in report.Results.Where(r => !r.IsValid))
                    Assert.Single(LinesNaming(log, finding.Message));
        }

        [Fact]
        public void The_verdict_states_the_callers_outcome_and_never_claims_a_rejection()
        {
            var (log, _) = ValidateDefinitions(new TableDefinitionEntity { ENTITY_KEY = "T_DIESEL", DISPLAY_NAME = "" });

            var verdict = Assert.Single(log.Lines, l => l.Message.Contains("failed validation"));
            Assert.Equal(Severity.Error, verdict.Level);
            Assert.Contains(KeptOutcome, verdict.Message);
            Assert.DoesNotContain(log.Lines, l => l.Message.IndexOf("rejected", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [Fact]
        public void A_sync_time_context_finding_is_logged_once_and_says_the_sync_is_skipped()
        {
            var log = new RecordingLogger();
            var ctx = new TableMetadataContext(
                new TableDefinitionEntity { ENTITY_KEY = "T_EMPTY", DISPLAY_NAME = "Empty" },
                new List<SchemaRuleEntity>(), new List<DataSourceEntity>(), new List<DataMapEntity>());

            var report = new ValidationOrchestrator(log).ValidateContext(ctx, "The table's data sync is skipped.");

            var errors = report.Results.Where(r => !r.IsValid && r.Severity >= ValidationSeverity.Error).ToList();
            Assert.NotEmpty(errors);
            foreach (var finding in errors)
                Assert.Single(LinesNaming(log, finding.Message));
            Assert.Contains(log.Lines, l => l.Message.Contains("failed validation") && l.Message.Contains("data sync is skipped"));
        }

        [Fact]
        public void A_critical_verdict_states_the_outcome_and_never_claims_a_rejection()
        {
            var (log, _) = ValidateDefinitions(new TableDefinitionEntity { ENTITY_KEY = "", DISPLAY_NAME = "Diesel" });

            var verdict = Assert.Single(log.Lines, l => l.Message.Contains("failed validation"));
            Assert.Equal(Severity.Critical, verdict.Level);
            Assert.Contains(KeptOutcome, verdict.Message);
            Assert.DoesNotContain(log.Lines, l => l.Message.IndexOf("rejected", StringComparison.OrdinalIgnoreCase) >= 0
                                               || l.Message.IndexOf("ABORTED", StringComparison.Ordinal) >= 0);
        }

        [Fact]
        public void A_warning_finding_is_logged_once_at_Warn()
        {
            // No ENTITY_TYPE is a Warn finding: answer A keeps it for the owner's Debug build.
            var (log, summary) = ValidateDefinitions(new TableDefinitionEntity { ENTITY_KEY = "T_X", DISPLAY_NAME = "X" });

            var finding = summary.Reports.Single().Results.Single(r => r.FieldName == "ENTITY_TYPE");
            var line = Assert.Single(LinesNaming(log, finding.Message));
            Assert.Equal(Severity.Warn, line.Level);
        }

        [Fact]
        public void Without_an_outcome_the_verdict_claims_none()
        {
            var log = new RecordingLogger();
            new ValidationOrchestrator(log).ValidateBatch(new[] { new TableDefinitionEntity { ENTITY_KEY = "T_X", DISPLAY_NAME = "" } });

            var verdict = Assert.Single(log.Lines, l => l.Message.Contains("failed validation"));
            Assert.EndsWith("warning(s).", verdict.Message);
        }

        [Fact]
        public void A_definition_finding_is_logged_once_across_the_fetch_and_the_sync()
        {
            // The fetch validates the row (ValidateBatch), the sync validates its context (ValidateContext),
            // and ValidateCompleteness repeats Definition.Validate(): the finding must still have ONE line.
            var log = new RecordingLogger();
            var validator = new ValidationOrchestrator(log);
            var def = new TableDefinitionEntity { ENTITY_KEY = "T_DIESEL", DISPLAY_NAME = "" };

            var summary = validator.ValidateBatch(new[] { def }, new ValidationContext { SourceTable = "SYS_DEFINITIONS" });
            validator.ValidateContext(new TableMetadataContext(def,
                new List<SchemaRuleEntity>(), new List<DataSourceEntity>(), new List<DataMapEntity>()));

            var finding = summary.Reports.Single().Results.Single(r => r.FieldName == "DISPLAY_NAME");
            Assert.Single(LinesNaming(log, finding.Message));
        }

        [Fact]
        public void The_cache_read_back_logs_each_finding_once_per_session_at_Warn()
        {
            var log = new RecordingLogger();
            var review = new CacheReadBackReview();
            var def = new TableDefinitionEntity { ENTITY_KEY = "T_DIESEL", DISPLAY_NAME = "" };

            bool keptFirst = review.Review(def, "SYS_DEFINITIONS", null, log, "Test", out bool hadFindings);
            bool keptAgain = review.Review(def, "SYS_DEFINITIONS", null, log, "Test", out _);

            Assert.True(keptFirst);
            Assert.True(keptAgain);
            Assert.True(hadFindings);
            var finding = def.Validate().Single(r => r.FieldName == "DISPLAY_NAME");
            var line = Assert.Single(LinesNaming(log, finding.Message));
            Assert.Equal(Severity.Warn, line.Level);
            Assert.StartsWith("SYS_DEFINITIONS: 'T_DIESEL' DISPLAY_NAME → ", line.Message);
            Assert.Contains("read back from the cache, the row is kept", line.Message);
        }

        [Fact]
        public void The_cache_read_back_drops_a_critical_row_and_says_so()
        {
            var log = new RecordingLogger();
            bool kept = new CacheReadBackReview().Review(
                new TableDefinitionEntity { ENTITY_KEY = "", DISPLAY_NAME = "X" }, "SYS_DEFINITIONS", null, log, "Test", out _);

            Assert.False(kept);
            Assert.Contains(log.Lines, l => l.Level == Severity.Warn && l.Message.Contains("dropped from the cache load"));
        }

        [Fact]
        public void The_cache_read_back_ignores_the_fields_it_does_not_cache()
        {
            var log = new RecordingLogger();
            bool kept = new CacheReadBackReview().Review(
                new TableDefinitionEntity { ENTITY_KEY = "", DISPLAY_NAME = "X" }, "SYS_DEFINITIONS",
                new HashSet<string> { "ENTITY_KEY" }, log, "Test", out _);

            Assert.True(kept);
            Assert.DoesNotContain(log.Lines, l => l.Message.Contains("ENTITY_KEY →"));
        }

        [Fact]
        public void A_clean_row_writes_no_read_back_line()
        {
            var log = new RecordingLogger();
            bool kept = new CacheReadBackReview().Review(
                new TableDefinitionEntity { ENTITY_KEY = "T_X", DISPLAY_NAME = "X", ENTITY_TYPE = EntityType.REFERENCE },
                "SYS_DEFINITIONS", null, log, "Test", out bool hadFindings);

            Assert.True(kept);
            Assert.False(hadFindings);
            Assert.Empty(log.Lines);
        }

        [Fact]
        public void The_cache_read_back_line_has_the_same_shape_with_its_outcome_before_the_code()
        {
            var finding = ValidationResult.Fail("DISPLAY_NAME", "Entity 'T_DIESEL' is missing a DISPLAY_NAME.", "ERR_FORMAT");

            string line = ValidationReportLogger.FormatFinding("SYS_DEFINITIONS", "T_DIESEL", finding,
                "read back from the cache, the row is kept");

            Assert.Equal(
                "SYS_DEFINITIONS: 'T_DIESEL' DISPLAY_NAME → Entity 'T_DIESEL' is missing a DISPLAY_NAME.; " +
                "read back from the cache, the row is kept (ERR_FORMAT)",
                line);
        }

        [Fact]
        public void A_view_config_that_does_not_read_is_one_Warn_finding()
        {
            var view = new ExportViewEntity
            {
                VIEW_KEY = "V1", ENTITY_KEY = "T_DIESEL", LABEL = "View",
                VIEW_CONFIG_RAW = "{\"HeaderText\": {\"not\": \"a text\"}}",
            };

            var unreadable = view.Validate().Where(r => r.ErrorCode == "CFG_BAG_UNREADABLE").ToList();

            var finding = Assert.Single(unreadable);
            Assert.Equal(ValidationSeverity.Warning, finding.Severity);
            Assert.Equal("VIEW_CONFIG", finding.FieldName);
        }

        [Fact]
        public void A_view_config_syntax_error_stays_one_finding()
        {
            var view = new ExportViewEntity
            {
                VIEW_KEY = "V1", ENTITY_KEY = "T_DIESEL", LABEL = "View",
                VIEW_CONFIG_RAW = "{\"HeaderText\": ",
            };

            var findings = view.Validate().Where(r => r.FieldName == "VIEW_CONFIG").ToList();

            var syntax = Assert.Single(findings);
            Assert.Equal(ValidationSeverity.Error, syntax.Severity);
        }

        // ── The read-back: one line per finding, never one per row or one per message (r2 tests SHOULD-1) ──

        private sealed class RowA : IValidatableEntity
        {
            public List<ValidationResult> Findings = new List<ValidationResult>();
            public IEnumerable<ValidationResult> Validate() => Findings;
        }

        private sealed class RowB : IValidatableEntity
        {
            public List<ValidationResult> Findings = new List<ValidationResult>();
            public IEnumerable<ValidationResult> Validate() => Findings;
        }

        [Fact]
        public void The_cache_read_back_logs_every_finding_of_a_row_not_only_the_first()
        {
            var log = new RecordingLogger();
            var row = new RowA
            {
                Findings =
                {
                    ValidationResult.Fail("LABEL", "LABEL is empty.", "ERR_FORMAT"),
                    ValidationResult.Warn("ORDER", "ORDER is not a number.", "ERR_TYPE"),
                },
            };

            bool kept = new CacheReadBackReview().Review(row, "SYS_RIBBON_CONTROLS", null, log, "Test", out _);

            Assert.True(kept);
            Assert.Single(LinesNaming(log, "LABEL is empty."));
            Assert.Single(LinesNaming(log, "ORDER is not a number."));
        }

        [Fact]
        public void The_cache_read_back_logs_the_same_finding_once_for_each_row_it_is_on()
        {
            // Two rows (two keys) with the same field and message are two findings, not one.
            var log = new RecordingLogger();
            var review = new CacheReadBackReview();
            var same = ValidationResult.Fail("LABEL", "LABEL is empty.", "ERR_FORMAT");

            review.Review(new RowA { Findings = { same } }, "SYS_RIBBON_CONTROLS", null, log, "Test", out _);
            review.Review(new RowB { Findings = { same } }, "SYS_RIBBON_CONTROLS", null, log, "Test", out _);

            var lines = LinesNaming(log, "LABEL is empty.");
            Assert.Equal(2, lines.Count);
            Assert.Contains(lines, l => l.Message.StartsWith("SYS_RIBBON_CONTROLS: 'RowA' LABEL → "));
            Assert.Contains(lines, l => l.Message.StartsWith("SYS_RIBBON_CONTROLS: 'RowB' LABEL → "));
        }

        [Fact]
        public void The_cache_read_back_drops_a_row_that_does_not_read()
        {
            Assert.False(new CacheReadBackReview().Review(null, "SYS_DEFINITIONS", null, new RecordingLogger(), "Test", out bool had));
            Assert.False(had);
        }

        // ── ValidationLogBridge: the sampled raw-row check's one recorded line (r2 tests SHOULD-4) ──

        [Fact]
        public void The_bridge_logs_a_finding_once_at_Warn_in_the_one_shape_naming_the_source()
        {
            var log = new RecordingLogger();
            var finding = ValidationResult.Fail("QTY", "QTY is not a number.", "ERR_TYPE");

            ValidationLogBridge.Raise(log, "T_DIESEL", "SRC_1", finding);

            var line = Assert.Single(log.Lines);
            Assert.Equal(Severity.Warn, line.Level);
            Assert.Equal("'T_DIESEL/SRC_1' QTY → QTY is not a number. (ERR_TYPE)", line.Message);
        }

        [Fact]
        public void The_bridge_names_only_the_entity_when_there_is_no_source()
        {
            var log = new RecordingLogger();

            ValidationLogBridge.Raise(log, "T_DIESEL", null, ValidationResult.Fail("QTY", "QTY is not a number.", "ERR_TYPE"));

            Assert.StartsWith("'T_DIESEL' QTY → ", Assert.Single(log.Lines).Message);
        }

        [Fact]
        public void A_config_cell_is_named_tab_key_field()
        {
            Assert.Equal("SYS_EXPORT_VIEWS: 'T_X.V_Y' ICON", ConfigCell.Name("SYS_EXPORT_VIEWS", "T_X.V_Y", "ICON"));
            Assert.Equal("'T_X' ICON", ConfigCell.Name(null, "T_X", "ICON"));
        }

        private sealed class RecordingLogger : ILoggerService
        {
            public readonly List<(Severity Level, string Message)> Lines = new List<(Severity, string)>();

            public void LogTrace(string message, string source = null) => Lines.Add((Severity.Trace, message));
            public void LogDebug(string message, string source = null) => Lines.Add((Severity.Debug, message));
            public void LogInfo(string message, string source = null) => Lines.Add((Severity.Info, message));
            public void LogWarning(string message, string source = null) => Lines.Add((Severity.Warn, message));
            public void LogError(string message, Exception ex = null, string source = null) => Lines.Add((Severity.Error, message));
            public void LogCritical(string message, Exception ex = null, string source = null) => Lines.Add((Severity.Critical, message));
            public void AddSink(ILogSink sink) { }
            public void RemoveSink(ILogSink sink) { }
            public string GetBreadcrumbs() => string.Empty;
            public void Dispose() { }
        }
    }
}
