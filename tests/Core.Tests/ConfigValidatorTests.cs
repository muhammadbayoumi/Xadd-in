using System.Collections.Generic;
using System.Linq;
using Xunit;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Validation;

namespace Core.Tests
{
    /// <summary>
    /// Unit tests for <see cref="ConfigValidator"/> — the pure config-bag validator, emitting
    /// <see cref="ValidationResult"/> through the one validation pipeline. Covers L1 (JSON syntax),
    /// L2 (unknown keys / typos), L3 (allowed value + hex color) and L4 (linked references).
    /// </summary>
    public class ConfigValidatorTests
    {
        // ─────────────────────────────────────────────────────────────
        // L1 — JSON syntax
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void ValidateBag_valid_json_has_no_findings()
        {
            Assert.Empty(ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", "{\"FooterText\":\"ok\"}"));
        }

        [Theory]
        [InlineData("{\"AutoFitColumns\":TRUE}")]        // uppercase boolean
        [InlineData("{\"FooterText\":\"missing quote}")] // unterminated string
        [InlineData("{\"HeaderText\":}")]                // missing value
        [InlineData("{\"a\":1 \"b\":2}")]                // missing comma between members
        public void ValidateBag_malformed_json_is_error_INVALID_JSON(string raw)
        {
            var findings = ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", raw).ToList();

            var f = Assert.Single(findings);
            Assert.False(f.IsValid);
            Assert.Equal(ValidationSeverity.Error, f.Severity);
            Assert.Equal(ConfigValidator.CodeInvalidJson, f.ErrorCode);
            Assert.Equal("EXPORT_CONFIG", f.FieldName);
            Assert.Contains("ignored at runtime", f.Message);   // consequence is stated
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void ValidateBag_empty_is_not_an_error(string raw)
        {
            Assert.Empty(ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", raw));
        }

        // ─────────────────────────────────────────────────────────────
        // L2 — unknown top-level keys (typos)
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void ValidateBag_unknown_key_is_warning_with_suggestion()
        {
            var findings = ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG", "{\"FotterText\":\"x\"}").ToList();

            var f = Assert.Single(findings);
            Assert.Equal(ValidationSeverity.Warning, f.Severity);
            Assert.Equal(ConfigValidator.CodeUnknownKey, f.ErrorCode);
            Assert.Equal("EXPORT_CONFIG.FotterText", f.FieldName);
            Assert.Contains("FooterText", f.Message);   // "did you mean FooterText?"
        }

        [Fact]
        public void ValidateBag_all_known_keys_no_findings()
        {
            Assert.Empty(ConfigValidator.ValidateBag<ExportConfig>("EXPORT_CONFIG",
                "{\"HeaderText\":\"a\",\"HeaderStyle\":\"Note\",\"FooterText\":\"b\"}"));
        }

        [Fact]
        public void ValidateBag_object_shape_skips_key_check()
        {
            Assert.Empty(ConfigValidator.ValidateBag<object>("LINKED_VIEWS", "{\"anything\":1}"));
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
        public void ValidateAllowed_valid_or_empty_no_findings(string value)
        {
            Assert.Empty(ConfigValidator.ValidateAllowed("EXPORT_CONFIG", "FooterStyle", value, ConfigVocabulary.BannerStyles));
        }

        [Fact]
        public void ValidateAllowed_unknown_value_warns_with_suggestion()
        {
            var findings = ConfigValidator.ValidateAllowed(
                "EXPORT_CONFIG", "FooterStyle", "Marketng", ConfigVocabulary.BannerStyles).ToList();

            var f = Assert.Single(findings);
            Assert.Equal(ValidationSeverity.Warning, f.Severity);
            Assert.Equal(ConfigValidator.CodeInvalidValue, f.ErrorCode);
            Assert.Equal("EXPORT_CONFIG.FooterStyle", f.FieldName);
            Assert.Contains("Marketing", f.Message);   // suggestion + allowed list
        }

        // ─────────────────────────────────────────────────────────────
        // L3 — hex color
        // ─────────────────────────────────────────────────────────────

        [Theory]
        [InlineData("#4472C4")]
        [InlineData("#abc")]
        [InlineData(null)]
        [InlineData("")]
        public void ValidateHexColor_valid_or_empty_no_findings(string value)
        {
            Assert.Empty(ConfigValidator.ValidateHexColor("UX_CONFIG", "TabColor", value));
        }

        [Theory]
        [InlineData("blue")]
        [InlineData("#12")]
        [InlineData("4472C4")]   // missing '#'
        [InlineData("#GG0000")]  // non-hex digits
        public void ValidateHexColor_invalid_warns(string value)
        {
            var f = Assert.Single(ConfigValidator.ValidateHexColor("UX_CONFIG", "TabColor", value));
            Assert.Equal(ConfigValidator.CodeInvalidColor, f.ErrorCode);
        }

        // ─────────────────────────────────────────────────────────────
        // L4 — linked entity / view references
        // ─────────────────────────────────────────────────────────────

        private static readonly ISet<string> KnownEntities = new HashSet<string> { "T_UNITS", "T_RATES" };
        private static readonly ISet<string> KnownViews = new HashSet<string> { "METRIC" };

        [Fact]
        public void ValidateLink_known_entity_no_findings()
        {
            Assert.Empty(ConfigValidator.ValidateLink("x",
                new LinkedEntityRef { EntityKey = "T_UNITS" }, KnownEntities, KnownViews));
        }

        [Fact]
        public void ValidateLink_unknown_entity_warns_BROKEN_LINK()
        {
            var findings = ConfigValidator.ValidateLink("x",
                new LinkedEntityRef { EntityKey = "T_NOPE" }, KnownEntities, KnownViews).ToList();

            Assert.Contains(findings, f =>
                f.FieldName == "x.EntityKey" && f.ErrorCode == ConfigValidator.CodeBrokenLink);
        }

        [Fact]
        public void ValidateLink_unknown_view_warns_with_consequence()
        {
            var findings = ConfigValidator.ValidateLink("x",
                new LinkedEntityRef { EntityKey = "T_UNITS", ViewKey = "NOPE" }, KnownEntities, KnownViews).ToList();

            var f = Assert.Single(findings);
            Assert.Equal("x.ViewKey", f.FieldName);
            Assert.Contains("full table is exported instead", f.Message);
        }

        [Fact]
        public void ValidateLink_null_known_sets_are_skipped()
        {
            Assert.Empty(ConfigValidator.ValidateLink("x",
                new LinkedEntityRef { EntityKey = "anything" }, null, null));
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
