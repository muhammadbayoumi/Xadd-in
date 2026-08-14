using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Network;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The plans picker in the activation dialog shipped EMPTY on every machine from 2026-03-16 until
    /// this suite existed: commit 4a7a321 dropped the one call that populated it, and nothing anywhere
    /// could notice. These tests are the notice.
    ///
    /// Two rules are pinned here, and they are the whole design:
    ///   1. FetchAsync NEVER throws and NEVER invents a plan. Every failure is an empty list, because the
    ///      picker's "No plans available" is the honest answer and a remembered price is not — the owner
    ///      edits prices whenever they like, and this list is read by somebody about to pay.
    ///   2. Money is formatted with the INVARIANT culture. The add-in runs on machines set to every
    ///      locale in the region; a price that renders differently per machine is a support incident.
    /// </summary>
    public class LicensePlanCatalogTests
    {
        private const string Url = "https://example.invalid/plans.json";

        private const string TwoPlans = @"{
            ""plans"": [
                { ""id"":""prem-m"", ""name"":""Premium"", ""period"":""monthly"", ""price"":19,  ""currency"":""USD"" },
                { ""id"":""prem-y"", ""name"":""Premium"", ""period"":""yearly"",  ""price"":190, ""currency"":""USD"" }
            ]
        }";

        /// <summary>Returns whatever it was given; records the URL it was asked for.</summary>
        private sealed class FakeFetcher : IRemoteTextFetcher
        {
            private readonly Func<CancellationToken, Task<string>> _impl;
            public string LastUrl;

            public FakeFetcher(string payload) => _impl = _ => Task.FromResult(payload);
            public FakeFetcher(Func<CancellationToken, Task<string>> impl) => _impl = impl;

            public Task<string> DownloadStringAsync(string url, CancellationToken ct = default)
            {
                LastUrl = url;
                return _impl(ct);
            }
        }

        private static Task<IReadOnlyList<LicensePlan>> Fetch(
            IRemoteTextFetcher http, string url = Url, CancellationToken ct = default)
            => LicensePlanCatalog.FetchAsync(http, url, logger: null, ct: ct);

        // ── The happy path ────────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task A_valid_document_yields_every_plan()
        {
            var plans = await Fetch(new FakeFetcher(TwoPlans));

            Assert.Equal(2, plans.Count);
            Assert.Equal("Premium", plans[0].Name);
            Assert.Equal(190m, plans[1].Price);
        }

        [Fact]
        public async Task The_url_it_is_given_is_the_url_it_asks_for()
        {
            // The URL is a parameter precisely so this file can be tested at all — so prove it is used
            // rather than some compiled-in default.
            var http = new FakeFetcher(TwoPlans);
            await Fetch(http, "https://elsewhere.invalid/other.json");

            Assert.Equal("https://elsewhere.invalid/other.json", http.LastUrl);
        }

        // ── Every failure is an empty list, never an exception and never a stale plan ──────────────

        [Theory]
        [InlineData(null)]                              // nothing came back
        [InlineData("")]                                // empty body
        [InlineData("   ")]                             // whitespace body
        [InlineData("not json at all")]                 // malformed
        [InlineData("<html><body>404</body></html>")]   // a web page, not data
        [InlineData("{}")]                              // valid JSON, no plans key
        [InlineData(@"{""plans"":[]}")]                 // present but empty
        [InlineData(@"{""plans"":[{""price"":10}]}")]   // a plan with no name is not a plan
        public async Task Anything_unusable_is_an_empty_list(string payload)
        {
            var plans = await Fetch(new FakeFetcher(payload));
            Assert.Empty(plans);
        }

        [Fact]
        public async Task A_throwing_fetcher_is_an_empty_list_not_an_exception()
        {
            // This runs on a UI-initiated click path. An escaping exception would surface as a crash
            // dialog instead of a picker that simply says there is nothing to show.
            var http = new FakeFetcher(_ => throw new InvalidOperationException("server on fire"));

            var plans = await Fetch(http);
            Assert.Empty(plans);
        }

        [Fact]
        public async Task A_cancelled_read_is_an_empty_list_not_an_exception()
        {
            // Nothing imposes a deadline on this read any more — the dialog opens first and fills its
            // picker when the answer lands, so there is no caller standing on a stopwatch. A token can
            // still be cancelled (Excel shutting down, the dialog closing), and when it is, an
            // OperationCanceledException must NOT escape: the answer is simply "no plans".
            //
            // The deadline that used to live here is exactly what broke the feature. A six-second budget
            // could not contain HttpClientService's 5xx retry schedule (~2s then ~4s), so a single 503
            // from raw.githubusercontent.com guaranteed an empty picker after six seconds of nothing.
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                var http = new FakeFetcher(ct => Task.FromCanceled<string>(ct));

                var plans = await Fetch(http, Url, cts.Token);
                Assert.Empty(plans);
            }
        }

        [Fact]
        public async Task A_missing_fetcher_or_url_is_an_empty_list()
        {
            Assert.Empty(await Fetch(null));
            Assert.Empty(await Fetch(new FakeFetcher(TwoPlans), url: null));
            Assert.Empty(await Fetch(new FakeFetcher(TwoPlans), url: "  "));
        }

        [Fact]
        public void Nothing_is_remembered_between_reads()
        {
            // There is no cache and no embedded fallback by design, so a good read followed by a bad one
            // must yield NOTHING — not the previous list. Losing this is how a stale price reaches a
            // customer.
            var good = LicensePlanCatalog.FetchAsync(new FakeFetcher(TwoPlans), Url).GetAwaiter().GetResult();
            var bad = LicensePlanCatalog.FetchAsync(new FakeFetcher("{}"), Url).GetAwaiter().GetResult();

            Assert.Equal(2, good.Count);
            Assert.Empty(bad);
        }

        // ── Money and labels ──────────────────────────────────────────────────────────────────────

        [Theory]
        [InlineData("yearly", 190, "USD", "$190 / year")]
        [InlineData("monthly", 19, "USD", "$19 / month")]
        [InlineData("monthly", 19.5, "USD", "$19.50 / month")]
        [InlineData("yearly", 190, "EGP", "E£190 / year")]
        [InlineData("yearly", 190, "", "190 / year")]
        [InlineData("yearly", 190, "SAR", "SAR 190 / year")]   // unknown code falls back to the code itself
        public void PriceText_reads_as_money(string period, decimal price, string currency, string expected)
        {
            var plan = new LicensePlan { Name = "Premium", Period = period, Price = price, Currency = currency };
            Assert.Equal(expected, plan.PriceText);
        }

        [Fact]
        public void PriceText_ignores_the_machine_culture()
        {
            // A German or Arabic Windows groups and separates numbers differently. The price shown to a
            // customer must not depend on which machine happens to be reading it.
            var original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                var plan = new LicensePlan { Name = "Premium", Period = "yearly", Price = 1900m, Currency = "USD" };

                Assert.Equal("$1,900 / year", plan.PriceText);
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        [Theory]
        [InlineData("yearly", "Premium — yearly")]
        [InlineData("annual", "Premium — yearly")]
        [InlineData("mo", "Premium — monthly")]
        [InlineData("", "Premium — ")]
        public void DisplayName_normalises_the_period(string period, string expected)
        {
            var plan = new LicensePlan { Name = "  Premium  ", Period = period };
            Assert.Equal(expected, plan.DisplayName);
        }
    }
}
