using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Newtonsoft.Json;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Validation;

namespace Core.Tests
{
    /// <summary>
    /// Unit tests for <see cref="SchemaIntegrityCheck"/> — the pure model-vs-DDL drift guard.
    /// Uses small fake entities (not the real ones) so the net8 dependency closure stays tiny;
    /// the real six entities are exercised by the CI drift test against the live DDL.
    /// </summary>
    public class SchemaIntegrityCheckTests
    {
        // Mirrors the real entities' shape: [JsonProperty] names, plain properties,
        // [JsonIgnore] computed members that must never count as columns.
        private sealed class FakeEntity
        {
            [JsonProperty("ENTITY_KEY")] public string Key { get; set; }
            [JsonProperty("SOURCE_URI")] public string Uri { get; set; }
            public string PlainName { get; set; }
            [JsonIgnore] public string Cached => "never-a-column";
        }

        private static ISet<string> Set(params string[] items) =>
            new HashSet<string>(items, StringComparer.OrdinalIgnoreCase);

        // ─────────────────────────────────────────────────────────────
        // GetEntityColumns — faithful to EntityToRow (JObject.FromObject)
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void GetEntityColumns_honors_JsonProperty_and_plain_names()
        {
            var cols = SchemaIntegrityCheck.GetEntityColumns(typeof(FakeEntity));
            Assert.Contains("ENTITY_KEY", cols);
            Assert.Contains("SOURCE_URI", cols);
            Assert.Contains("PlainName", cols);
            Assert.Equal(3, cols.Count);
        }

        [Fact]
        public void GetEntityColumns_skips_JsonIgnore_members()
        {
            var cols = SchemaIntegrityCheck.GetEntityColumns(typeof(FakeEntity));
            Assert.DoesNotContain("Cached", cols);
        }

        [Fact]
        public void GetEntityColumns_removes_deliberate_exclusions()
        {
            var cols = SchemaIntegrityCheck.GetEntityColumns(typeof(FakeEntity), new[] { "SOURCE_URI" });
            Assert.DoesNotContain("SOURCE_URI", cols);
            Assert.Equal(2, cols.Count);
        }

        [Fact]
        public void GetEntityColumns_is_case_insensitive()
        {
            var cols = SchemaIntegrityCheck.GetEntityColumns(typeof(FakeEntity));
            Assert.Contains("entity_key", cols);   // HashSet with OrdinalIgnoreCase
        }

        [Fact]
        public void GetEntityColumns_null_type_returns_empty()
        {
            Assert.Empty(SchemaIntegrityCheck.GetEntityColumns(null));
        }

        // ─────────────────────────────────────────────────────────────
        // Compare — both drift directions
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void Compare_matching_sets_yields_nothing()
        {
            var findings = SchemaIntegrityCheck.Compare("_SYS_X",
                Set("A", "B"), Set("a", "b"));   // case differs — still a match
            Assert.Empty(findings);
        }

        [Fact]
        public void Compare_entity_property_without_column_is_error_MISSING_COLUMN()
        {
            var findings = SchemaIntegrityCheck.Compare("_SYS_X",
                Set("A", "HEADER_TEXT"), Set("A")).ToList();

            var f = Assert.Single(findings);
            Assert.False(f.IsValid);
            Assert.Equal(ValidationSeverity.Error, f.Severity);
            Assert.Equal(SchemaIntegrityCheck.CodeMissingColumn, f.ErrorCode);
            Assert.Equal("_SYS_X.HEADER_TEXT", f.FieldName);
            Assert.Contains("crash", f.Message);
        }

        [Fact]
        public void Compare_column_without_entity_property_is_warning_DEAD_COLUMN()
        {
            var findings = SchemaIntegrityCheck.Compare("_SYS_X",
                Set("A"), Set("A", "LEGACY_COL")).ToList();

            var f = Assert.Single(findings);
            Assert.Equal(ValidationSeverity.Warning, f.Severity);
            Assert.Equal(SchemaIntegrityCheck.CodeDeadColumn, f.ErrorCode);
            Assert.Equal("_SYS_X.LEGACY_COL", f.FieldName);
        }

        [Fact]
        public void Compare_reports_both_directions_together()
        {
            var findings = SchemaIntegrityCheck.Compare("_SYS_X",
                Set("A", "NEW_PROP"), Set("A", "OLD_COL")).ToList();

            Assert.Equal(2, findings.Count);
            Assert.Contains(findings, f => f.ErrorCode == SchemaIntegrityCheck.CodeMissingColumn);
            Assert.Contains(findings, f => f.ErrorCode == SchemaIntegrityCheck.CodeDeadColumn);
        }

        // ─────────────────────────────────────────────────────────────
        // Compare — edge cases
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void Compare_empty_table_columns_means_table_absent_and_yields_nothing()
        {
            var findings = SchemaIntegrityCheck.Compare("_SYS_X", Set("A", "B"), Set());
            Assert.Empty(findings);   // fresh DB — comparison would be pure noise
        }

        [Fact]
        public void Compare_null_arguments_yield_nothing()
        {
            Assert.Empty(SchemaIntegrityCheck.Compare("_SYS_X", null, Set("A")));
            Assert.Empty(SchemaIntegrityCheck.Compare("_SYS_X", Set("A"), null));
        }
    }
}
