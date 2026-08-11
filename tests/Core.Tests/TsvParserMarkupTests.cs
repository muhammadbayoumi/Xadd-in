using Newtonsoft.Json;
using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// A parser handed something that is not TSV must FAIL, not degenerate.
    ///
    /// <para>
    /// The live failure: a captive portal (hotel, airport, corporate wifi) answers the metadata URL with
    /// 200 OK and an HTML login page. Nothing checks Content-Type, so the body reaches Parse. Multi-line
    /// HTML clears the `lines.Length &lt; 2` guard; the header row maps no known column, so every cell is
    /// skipped by `continue` — and the row is STILL added to Valid, with Errors empty. Both downstream
    /// guards test FetchFailed and Valid.Count, so ~80 blank rows read as a successful fetch: TIER-1 is
    /// truncated and refilled with nothing, and the 24-hour freshness marker then vouches for it.
    /// </para>
    /// </summary>
    public class TsvParserMarkupTests
    {
        private sealed class Row
        {
            [JsonProperty("id")] public int Id { get; set; }
            [JsonProperty("name")] public string Name { get; set; }
        }

        private const string CaptivePortalHtml =
            "<!DOCTYPE html>\n" +
            "<html><head><title>Sign in to WiFi</title></head>\n" +
            "<body>\n" +
            "<h1>Please sign in</h1>\n" +
            "<form action=\"/login\"><input name=\"user\"></form>\n" +
            "</body></html>";

        [Fact]
        public void An_html_login_page_is_reported_as_a_failure_not_as_rows()
        {
            var r = TsvParser.Parse<Row>(CaptivePortalHtml);

            // The whole defect in one assertion: today this is 5 blank Rows and zero errors.
            Assert.Empty(r.Valid);
            Assert.True(r.FetchFailed,
                "A response whose header row matches no known column is not data — it must set " +
                "FailReason so the caller falls back to cache instead of persisting it.");
        }

        [Fact]
        public void A_header_row_that_maps_no_column_fails_even_when_it_is_not_markup()
        {
            // The general case behind the specific one: any garbled or wrong-sheet response whose header
            // matches nothing produces blank rows. Closing only the HTML case would leave this open.
            var r = TsvParser.Parse<Row>("alpha\tbeta\tgamma\n1\t2\t3\n4\t5\t6");

            Assert.Empty(r.Valid);
            Assert.True(r.FetchFailed);
        }

        [Fact]
        public void One_recognised_column_among_unknown_ones_is_still_data()
        {
            // The guard must key on "nothing matched", not "something didn't match" — a sheet that gains
            // a column the client does not know about yet is normal and must keep working.
            var r = TsvParser.Parse<Row>("id\tunknown_new_column\n7\tvalue");

            Assert.Single(r.Valid);
            Assert.Equal(7, r.Valid[0].Id);
            Assert.False(r.FetchFailed);
        }

        [Fact]
        public void A_real_tsv_still_parses_and_does_not_report_failure()
        {
            // Proves the fix is a filter, not a wall.
            var r = TsvParser.Parse<Row>("id\tname\n1\tAlpha\n2\tBeta");

            Assert.Equal(2, r.Valid.Count);
            Assert.False(r.FetchFailed);
        }

        [Fact]
        public void A_header_only_response_is_empty_but_not_a_failure()
        {
            // Headers with no data rows is legitimate — nothing to persist, nothing wrong. It must not be
            // turned into a failure, because a failure triggers the cache fallback.
            var r = TsvParser.Parse<Row>("id\tname\n");

            Assert.Empty(r.Valid);
            Assert.False(r.FetchFailed);
        }

        [Fact]
        public void Empty_input_is_unchanged_and_still_not_a_failure()
        {
            foreach (var tsv in new[] { null, "", "   " })
            {
                var r = TsvParser.Parse<Row>(tsv);
                Assert.Empty(r.Valid);
                Assert.False(r.FetchFailed);
            }
        }
    }
}
