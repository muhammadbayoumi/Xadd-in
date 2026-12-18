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
    /// #729: a config row with a Critical finding is left out online too, as the cache boot already does, so
    /// one sheet gives one registry however Excel started (the owner's answer on #706, «يختفي دائماً»).
    /// The online fetch keeps ConfigRowRule.KeptRows of ValidateBatch's reports; the cache read-back keeps
    /// what CacheReadBackReview.Review keeps. These run both on the same rows and compare.
    /// Sync.Tests' ValidationFindingsLoggedOnceGuardTests hold MetadataOrchestrator to calling KeptRows on
    /// every tab before anything is saved or registered.
    /// </summary>
    public class ConfigRowRuleTests
    {
        private const string Kept = "The row is kept.";
        private const string LeftOut = "The row is left out.";

        private static TableDefinitionEntity Clean(string key) =>
            new TableDefinitionEntity { ENTITY_KEY = key, DISPLAY_NAME = "X", ENTITY_TYPE = EntityType.REF };

        private static TableDefinitionEntity WithError(string key) =>
            new TableDefinitionEntity { ENTITY_KEY = key, DISPLAY_NAME = "", ENTITY_TYPE = EntityType.REF };

        private static TableDefinitionEntity WithCritical() =>
            new TableDefinitionEntity { ENTITY_KEY = "", DISPLAY_NAME = "X", ENTITY_TYPE = EntityType.REF };

        private static List<TableDefinitionEntity> Online(IReadOnlyList<TableDefinitionEntity> rows, ILoggerService log)
        {
            var summary = new ValidationOrchestrator(log).ValidateBatch(rows, new ValidationContext
            {
                SourceTable = "SYS_DEFINITIONS",
                FailureOutcome = Kept,
                CriticalOutcome = LeftOut,
            });
            return ConfigRowRule.KeptRows(rows, summary.Reports);
        }

        private static List<TableDefinitionEntity> CacheBoot(IEnumerable<TableDefinitionEntity> rows)
        {
            var review = new CacheReadBackReview();
            var log = new Recorder();
            return rows.Where(r => review.Review(r, "SYS_DEFINITIONS", null, log, "Test", out _)).ToList();
        }

        [Fact]
        public void A_sheet_with_one_critical_row_gives_the_same_rows_online_and_from_the_cache()
        {
            var critical = WithCritical();
            var rows = new List<TableDefinitionEntity> { Clean("T_A"), WithError("T_B"), critical, Clean("T_C") };

            var online = Online(rows, new Recorder());
            var cached = CacheBoot(rows);

            Assert.Equal(cached, online);
            Assert.DoesNotContain(critical, online);
            Assert.Equal(new[] { "T_A", "T_B", "T_C" }, online.Select(r => r.ENTITY_KEY));
        }

        [Fact]
        public void The_verdict_says_left_out_for_the_critical_row_and_kept_for_the_others()
        {
            var log = new Recorder();
            Online(new List<TableDefinitionEntity> { WithError("T_B"), WithCritical() }, log);

            Assert.Contains(log.Lines, l => l.Contains("'T_B'") && l.Contains(Kept));
            Assert.DoesNotContain(log.Lines, l => l.Contains("'T_B'") && l.Contains(LeftOut));
            Assert.Contains(log.Lines, l => l.Contains(LeftOut));
            Assert.Single(log.Lines, l => l.Contains(LeftOut));
        }

        [Fact]
        public void Only_a_failing_critical_finding_leaves_a_row_out()
        {
            Assert.True(ConfigRowRule.Keeps(new[]
            {
                ValidationResult.Fail("A", "a", "E1"),
                ValidationResult.Warn("B", "b", "E2"),
            }));
            Assert.False(ConfigRowRule.Keeps(new[] { ValidationResult.Critical("A", "a", "E1") }));
            Assert.True(ConfigRowRule.Keeps(null));
        }

        [Fact]
        public void A_critical_finding_on_a_skipped_field_does_not_count()
        {
            var findings = new[] { ValidationResult.Critical("SOURCE_URI", "no link", "E1") };

            Assert.True(ConfigRowRule.Keeps(findings, new HashSet<string> { "SOURCE_URI" }));
            Assert.False(ConfigRowRule.Keeps(findings, new HashSet<string> { "OTHER" }));
        }

        [Fact]
        public void Rows_and_reports_must_pair_one_to_one()
        {
            var rows = new List<TableDefinitionEntity> { Clean("T_A"), Clean("T_B") };
            var oneReport = new ValidationOrchestrator(new Recorder()).ValidateBatch(rows.Take(1)).Reports;

            Assert.Throws<ArgumentException>(() => ConfigRowRule.KeptRows(rows, oneReport));
            Assert.Empty(ConfigRowRule.KeptRows<TableDefinitionEntity>(null, null));
        }

        private sealed class Recorder : ILoggerService
        {
            public readonly List<string> Lines = new List<string>();

            public void LogTrace(string message, string source = null) => Lines.Add(message);
            public void LogDebug(string message, string source = null) => Lines.Add(message);
            public void LogInfo(string message, string source = null) => Lines.Add(message);
            public void LogWarning(string message, string source = null) => Lines.Add(message);
            public void LogError(string message, Exception ex = null, string source = null) => Lines.Add(message);
            public void LogCritical(string message, Exception ex = null, string source = null) => Lines.Add(message);
            public void AddSink(ILogSink sink) { }
            public void RemoveSink(ILogSink sink) { }
            public string GetBreadcrumbs() => string.Empty;
            public void Dispose() { }
        }
    }
}
