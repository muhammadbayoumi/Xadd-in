using System.Linq;
using Xunit;
using mbiXaddin.Core.Validation;

namespace Core.Tests
{
    /// <summary>
    /// Unit tests for <see cref="SourceUriValidator"/> — the SOURCE_URI rules extracted from
    /// DataSourceEntity.Validate(). Locks in the exact behavior of the move (Phase 2 SRP pass).
    /// </summary>
    public class SourceUriValidatorTests
    {
        private const string Key = "S_TEST";

        // ── Missing ──────────────────────────────────────────────────

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Missing_uri_is_critical(string uri)
        {
            var f = Assert.Single(SourceUriValidator.Validate(Key, uri));
            Assert.Equal(ValidationSeverity.Critical, f.Severity);
            Assert.Equal("SOURCE_URI", f.FieldName);
        }

        // ── Format ───────────────────────────────────────────────────

        [Theory]
        [InlineData("ftp://server/data.tsv")]
        [InlineData("data.tsv")]              // bare filename
        [InlineData("relative/path.csv")]     // relative path
        public void Unsupported_scheme_is_error(string uri)
        {
            var f = Assert.Single(SourceUriValidator.Validate(Key, uri));
            Assert.Equal(ValidationSeverity.Error, f.Severity);
        }

        [Fact]
        public void Http_without_domain_dot_warns()
        {
            Assert.Contains(SourceUriValidator.Validate(Key, "https://localhost/data"),
                f => f.Severity == ValidationSeverity.Warning && f.Message.Contains("domain"));
        }

        // ── Google Sheets ────────────────────────────────────────────

        [Fact]
        public void Google_edit_url_without_tsv_param_is_error()
        {
            // The classic mistake: copying the browser edit URL instead of the published TSV URL.
            var findings = SourceUriValidator.Validate(Key,
                "https://docs.google.com/spreadsheets/d/ABC123/edit#gid=0").ToList();

            Assert.Contains(findings, f =>
                f.Severity == ValidationSeverity.Error && f.Message.Contains("output=tsv"));
        }

        [Fact]
        public void Google_published_tsv_without_gid_warns()
        {
            var findings = SourceUriValidator.Validate(Key,
                "https://docs.google.com/spreadsheets/d/e/KEY/pub?output=tsv").ToList();

            Assert.Contains(findings, f =>
                f.Severity == ValidationSeverity.Warning && f.Message.Contains("gid="));
        }

        [Fact]
        public void Google_published_tsv_with_gid_is_clean()
        {
            Assert.Empty(SourceUriValidator.Validate(Key,
                "https://docs.google.com/spreadsheets/d/e/KEY/pub?gid=123456&single=true&output=tsv"));
        }

        // ── Local paths ──────────────────────────────────────────────

        [Theory]
        [InlineData("C:\\data\\prices.tsv")]
        [InlineData("/home/user/data.csv")]
        [InlineData("D:\\exports\\dump.TXT")]   // extension match is case-insensitive
        public void Local_path_with_known_extension_is_clean(string uri)
        {
            Assert.Empty(SourceUriValidator.Validate(Key, uri));
        }

        [Fact]
        public void Local_path_with_unknown_extension_warns()
        {
            Assert.Contains(SourceUriValidator.Validate(Key, "C:\\data\\prices.xlsx"),
                f => f.Severity == ValidationSeverity.Warning && f.Message.Contains("extension"));
        }
    }
}
