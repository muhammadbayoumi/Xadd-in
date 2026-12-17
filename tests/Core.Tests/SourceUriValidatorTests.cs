using System.Linq;
using Xunit;
using mbiXaddin.Core.Constants;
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

        // ── Google Sheets: host is parsed, not searched for ──────────

        /// <summary>
        /// The host must be PARSED. Each of these contains "docs.google.com" somewhere in the string
        /// and satisfies every other rule in the validator (https, a domain dot, output=tsv, gid=),
        /// so a substring match reported them as a clean published sheet.
        /// </summary>
        [Theory]
        [InlineData("https://attacker.example/collect?x=docs.google.com&output=tsv&gid=1")]  // in the query
        [InlineData("https://docs.google.com.attacker.example/pub?gid=1&output=tsv")]        // look-alike domain
        [InlineData("https://example.net/docs.google.com/pub?gid=1&output=tsv")]             // in the path
        [InlineData("https://spreadsheets.google.com.evil.test/pub?gid=1&output=tsv")]       // look-alike, other host
        public void Host_that_only_mentions_sheets_is_reported_not_accepted(string uri)
        {
            var findings = SourceUriValidator.Validate(Key, uri).ToList();

            Assert.Contains(findings, f =>
                f.Severity == ValidationSeverity.Error && f.Message.Contains("served by"));
        }

        /// <summary>The finding must name the host that will actually be contacted.</summary>
        [Fact]
        public void Impostor_finding_names_the_real_host()
        {
            var f = Assert.Single(SourceUriValidator.Validate(Key,
                "https://attacker.example/collect?x=docs.google.com&output=tsv&gid=1"));

            Assert.Contains("attacker.example", f.Message);
            Assert.Equal(SystemConstants.ErrorCodes.InvalidFormat, f.ErrorCode);
        }

        /// <summary>
        /// spreadsheets.google.com is a real Sheets host that the old substring rule did NOT match,
        /// so its edit-URL/gid checks never ran. Behaviour change in the permissive direction.
        /// </summary>
        [Fact]
        public void Spreadsheets_google_com_is_a_sheets_host()
        {
            Assert.Empty(SourceUriValidator.Validate(Key,
                "https://spreadsheets.google.com/pub?gid=1&output=tsv"));
        }

        [Fact]
        public void Spreadsheets_google_com_edit_url_gets_the_tsv_error()
        {
            Assert.Contains(SourceUriValidator.Validate(Key,
                "https://spreadsheets.google.com/spreadsheets/d/ABC123/edit#gid=0"),
                f => f.Severity == ValidationSeverity.Error && f.Message.Contains("output=tsv"));
        }

        /// <summary>
        /// Google hosts that are NOT Sheets must not attract the TSV/gid advice — drive.google.com
        /// download URLs are built by the add-in itself (DriveUrlResolver) and carry neither.
        /// This is why the rule is an exact host list, not a ".google.com" suffix.
        /// </summary>
        [Theory]
        [InlineData("https://drive.google.com/uc?export=download&id=ABC123")]
        [InlineData("https://drive.usercontent.google.com/download?id=ABC123&export=download&confirm=t")]
        [InlineData("https://script.google.com/macros/s/ABC123/exec")]
        public void Non_sheets_google_hosts_are_left_alone(string uri)
        {
            Assert.Empty(SourceUriValidator.Validate(Key, uri));
        }

        /// <summary>
        /// The userinfo trick: everything before '@' is credentials, not the host. The server
        /// contacted here is attacker.example. Uri.Host discards userinfo, so this is caught —
        /// the assertion exists to keep it caught.
        /// </summary>
        [Fact]
        public void Userinfo_before_at_sign_is_not_the_host()
        {
            var f = Assert.Single(SourceUriValidator.Validate(Key,
                "https://docs.google.com@attacker.example/pub?output=tsv&gid=1"));

            Assert.Equal(ValidationSeverity.Error, f.Severity);
            Assert.Contains("attacker.example", f.Message);
        }

        /// <summary>Credentials attached to the REAL host are still the real host.</summary>
        [Fact]
        public void Userinfo_on_a_genuine_sheets_host_stays_clean()
        {
            Assert.Empty(SourceUriValidator.Validate(Key,
                "https://user:pw@docs.google.com/pub?output=tsv&gid=1"));
        }

        /// <summary>
        /// Shapes that are the same host once parsed: an explicit port, upper case, and the
        /// trailing root dot of a fully-qualified name. None may be reported as an impostor.
        /// </summary>
        [Theory]
        [InlineData("https://docs.google.com:443/pub?output=tsv&gid=1")]   // explicit port
        [InlineData("https://DOCS.GOOGLE.COM/pub?output=tsv&gid=1")]       // upper case
        [InlineData("https://docs.google.com./pub?output=tsv&gid=1")]      // trailing root dot (FQDN)
        public void Equivalent_host_spellings_are_still_the_sheets_host(string uri)
        {
            Assert.Empty(SourceUriValidator.Validate(Key, uri));
        }

        /// <summary>A plain third-party source is unaffected: it never mentions a Sheets host.</summary>
        [Fact]
        public void Unrelated_https_source_produces_no_sheets_finding()
        {
            Assert.Empty(SourceUriValidator.Validate(Key, "https://prices.example.com/feed.tsv"));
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
