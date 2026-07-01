using System.Collections.Generic;
using Xunit;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Entities;

namespace Core.Tests
{
    /// <summary>
    /// Unit tests for <see cref="ConfigValidator"/> — the pure config-bag validator behind the ETL
    /// "Review Alerts" panel. Covers L1 (JSON syntax), L2 (unknown keys / typos), L3 (allowed value +
    /// hex color) and L4 (linked entity/view references).
    /// </summary>
    public class ConfigValidatorTests
    {
        private static List<ConfigIssue> New() => new List<ConfigIssue>();

        // ─────────────────────────────────────────────────────────────
        // L1 — JSON syntax
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void ValidateBag_valid_json_has_no_issue()
        {
            var issues = New();
            ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", "{\"FooterText\":\"ok\"}", issues);
            Assert.Empty(issues);
        }

        [Theory]
        [InlineData("{\"AutoFitColumns\":TRUE}")]        // uppercase boolean
        [InlineData("{\"FooterText\":\"missing quote}")] // unterminated string
        [InlineData("{\"HeaderText\":}")]                // missing value
        [InlineData("{\"a\":1 \"b\":2}")]                // missing comma between members
        public void ValidateBag_malformed_json_is_error(string raw)
        {
            var issues = New();
            ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", raw, issues);
            Assert.Contains(issues, i => i.Severity == ConfigSeverity.Error);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void ValidateBag_empty_is_not_an_error(string raw)
        {
            var issues = New();
            ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", raw, issues);
            Assert.Empty(issues);
        }

        // ─────────────────────────────────────────────────────────────
        // L2 — unknown top-level keys (typos)
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void ValidateBag_unknown_key_is_warning_with_suggestion()
        {
            var issues = New();
            ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", "{\"FotterText\":\"x\"}", issues);

            var issue = Assert.Single(issues);
            Assert.Equal(ConfigSeverity.Warning, issue.Severity);
            Assert.Equal("FotterText", issue.Field);
            Assert.Contains("FooterText", issue.Hint);   // "did you mean FooterText?"
        }

        [Fact]
        public void ValidateBag_all_known_keys_no_issue()
        {
            var issues = New();
            ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG",
                "{\"HeaderText\":\"a\",\"HeaderStyle\":\"Note\",\"FooterText\":\"b\"}", issues);
            Assert.Empty(issues);
        }

        [Fact]
        public void ValidateBag_object_shape_skips_key_check()
        {
            var issues = New();
            ConfigValidator.ValidateBag<object>("LINKED_VIEWS", "{\"anything\":1}", issues);
            Assert.Empty(issues);   // valid JSON, unknown shape -> keys not checked
        }

        // ─────────────────────────────────────────────────────────────
        // L3 — allowed value
        // ─────────────────────────────────────────────────────────────

        [Theory]
        [InlineData("Marketing")]
        [InlineData("marketing")]   // case-insensitive
        [InlineData("TableHeader")]
        [InlineData(null)]
        [InlineData("")]
        public void ValidateAllowed_valid_or_empty_no_issue(string value)
        {
            var issues = New();
            ConfigValidator.ValidateAllowed("EXPORT_CONFIG", "FooterStyle", value, ConfigVocabulary.BannerStyles, issues);
            Assert.Empty(issues);
        }

        [Fact]
        public void ValidateAllowed_unknown_value_warns_with_suggestion()
        {
            var issues = New();
            ConfigValidator.ValidateAllowed("EXPORT_CONFIG", "FooterStyle", "Marketng", ConfigVocabulary.BannerStyles, issues);

            var issue = Assert.Single(issues);
            Assert.Equal(ConfigSeverity.Warning, issue.Severity);
            Assert.Equal("FooterStyle", issue.Field);
            Assert.Contains("Marketing", issue.Hint);
        }

        // ─────────────────────────────────────────────────────────────
        // L3 — hex color
        // ─────────────────────────────────────────────────────────────

        [Theory]
        [InlineData("#4472C4")]
        [InlineData("#abc")]
        [InlineData(null)]
        [InlineData("")]
        public void ValidateHexColor_valid_or_empty_no_issue(string value)
        {
            var issues = New();
            ConfigValidator.ValidateHexColor("UX_CONFIG", "TabColor", value, issues);
            Assert.Empty(issues);
        }

        [Theory]
        [InlineData("blue")]
        [InlineData("#12")]
        [InlineData("4472C4")]   // missing '#'
        [InlineData("#GG0000")]  // non-hex digits
        public void ValidateHexColor_invalid_warns(string value)
        {
            var issues = New();
            ConfigValidator.ValidateHexColor("UX_CONFIG", "TabColor", value, issues);
            Assert.Single(issues);
        }

        // ─────────────────────────────────────────────────────────────
        // L4 — linked entity / view references
        // ─────────────────────────────────────────────────────────────

        private static readonly ISet<string> KnownEntities = new HashSet<string> { "T_UNITS", "T_RATES" };
        private static readonly ISet<string> KnownViews = new HashSet<string> { "METRIC" };

        [Fact]
        public void ValidateLink_known_entity_no_issue()
        {
            var issues = New();
            ConfigValidator.ValidateLink("x", new LinkedEntityRef { EntityKey = "T_UNITS" }, KnownEntities, KnownViews, issues);
            Assert.Empty(issues);
        }

        [Fact]
        public void ValidateLink_unknown_entity_warns()
        {
            var issues = New();
            ConfigValidator.ValidateLink("x", new LinkedEntityRef { EntityKey = "T_NOPE" }, KnownEntities, KnownViews, issues);
            Assert.Contains(issues, i => i.Field == "EntityKey" && i.Severity == ConfigSeverity.Warning);
        }

        [Fact]
        public void ValidateLink_unknown_view_warns()
        {
            var issues = New();
            ConfigValidator.ValidateLink("x",
                new LinkedEntityRef { EntityKey = "T_UNITS", ViewKey = "NOPE" }, KnownEntities, KnownViews, issues);
            Assert.Contains(issues, i => i.Field == "ViewKey");
        }

        [Fact]
        public void ValidateLink_null_known_sets_are_skipped()
        {
            var issues = New();
            ConfigValidator.ValidateLink("x", new LinkedEntityRef { EntityKey = "anything" }, null, null, issues);
            Assert.Empty(issues);
        }

        // ─────────────────────────────────────────────────────────────
        // ConfigVocabulary
        // ─────────────────────────────────────────────────────────────

        [Theory]
        [InlineData("#fff", true)]
        [InlineData("#4472C4", true)]
        [InlineData("#12345", false)]   // 5 digits
        [InlineData("red", false)]
        [InlineData(null, false)]
        public void IsHexColor_works(string value, bool expected) =>
            Assert.Equal(expected, ConfigVocabulary.IsHexColor(value));
    }
}
