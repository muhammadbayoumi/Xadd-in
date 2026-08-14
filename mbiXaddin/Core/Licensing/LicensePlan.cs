/* ========================================================================================================
 * FILE: LicensePlan.cs  (Core.Licensing)
 * --------------------------------------------------------------------------------------------------------
 * The purchasable license plans (name + price), surfaced in the LicenseActivationDialog picker.
 *
 * ONE SOURCE, READ LIVE, NEVER REMEMBERED.
 * The plans are fetched from the remote plans.json each time the activation dialog is about to open.
 * There is no local cache and no embedded fallback, and both absences are deliberate:
 *
 *   - Prices and plan names change whenever the owner edits them. A remembered price put in front of
 *     somebody who is about to pay is worse than no price, so a stale list never beats an empty one.
 *   - The dialog is only ever reached ONLINE. SubscriptionCommand probes the network and returns with
 *     the offline message long before this branch, so reading live costs nothing a cache would have
 *     saved — the offline case never gets this far.
 *
 * FetchAsync therefore answers with an EMPTY list for every failure, and the picker's own empty state
 * ("No plans available — see our website") is the honest result whenever the server cannot be read.
 *
 * The URL is a PARAMETER rather than a read of Endpoints.PlansUri. That keeps this file clear of the
 * endpoint catalog (an embedded resource, which a linked copy could never load) so it can be file-linked
 * into the net8 test projects — which is the only reason the fetch and the parse are covered at all.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Network;
using Newtonsoft.Json;

namespace mbiXaddin.Core.Licensing
{
    public sealed class LicensePlan
    {
        [JsonProperty("id")] public string Id { get; set; }
        [JsonProperty("name")] public string Name { get; set; }        // e.g. "Premium"
        [JsonProperty("period")] public string Period { get; set; }    // "monthly" | "yearly"
        [JsonProperty("price")] public decimal Price { get; set; }
        [JsonProperty("currency")] public string Currency { get; set; } // ISO code, e.g. "USD"
        [JsonProperty("description")] public string Description { get; set; }

        /// <summary>"Premium — yearly" — the picker's primary line.</summary>
        [JsonIgnore]
        public string DisplayName => $"{(Name ?? "").Trim()} — {PeriodLabel}";

        /// <summary>"$190 / year" — the cost line. Formatted with the invariant culture (never machine culture).</summary>
        [JsonIgnore]
        public string PriceText
        {
            get
            {
                string amount = Price == Math.Truncate(Price)
                    ? ((long)Price).ToString("N0", CultureInfo.InvariantCulture)
                    : Price.ToString("N2", CultureInfo.InvariantCulture);
                return $"{CurrencySymbol}{amount} / {PeriodUnit}";
            }
        }

        [JsonIgnore]
        private string PeriodLabel
        {
            get
            {
                string p = (Period ?? "").Trim().ToLowerInvariant();
                if (p.StartsWith("year") || p.StartsWith("annual") || p == "yr") return "yearly";
                if (p.StartsWith("month") || p == "mo") return "monthly";
                return string.IsNullOrEmpty(p) ? "" : Period.Trim();
            }
        }

        [JsonIgnore]
        private string PeriodUnit
        {
            get
            {
                string label = PeriodLabel;
                if (label == "yearly") return "year";
                if (label == "monthly") return "month";
                return string.IsNullOrEmpty(label) ? "license" : label;
            }
        }

        [JsonIgnore]
        private string CurrencySymbol
        {
            get
            {
                switch ((Currency ?? "").Trim().ToUpperInvariant())
                {
                    case "USD": return "$";
                    case "EUR": return "€";
                    case "GBP": return "£";
                    case "EGP": return "E£";
                    case "": return "";
                    default: return Currency.Trim().ToUpperInvariant() + " ";
                }
            }
        }
    }

    /// <summary>Root of plans.json: <c>{ "plans": [ … ] }</c>.</summary>
    internal sealed class LicensePlanFile
    {
        [JsonProperty("plans")] public List<LicensePlan> Plans { get; set; }
    }

    public static class LicensePlanCatalog
    {
        private const string SourceName = "LicensePlanCatalog";

        // There is deliberately NO timeout constant here any more.
        //
        // It was a six-second "patience budget" imposed by the caller while it awaited this read, and the
        // arithmetic never worked: HttpClientService retries a 5xx three times with ~2s then ~4s of
        // backoff, so the schedule could not fit inside six seconds. plans.json is served by
        // raw.githubusercontent.com, which answers 503 under load, and the result was observed twice in
        // one session — six seconds of nothing, then an empty picker, with the retry that would have
        // rescued it killed by our own token.
        //
        // Nobody awaits this now: the dialog opens at once and fills its picker when the read lands, so
        // the read is bounded by HttpClientService's own retry schedule and its 60s client timeout, which
        // is the right place for that bound to live.

        /// <summary>
        /// Reads the plan list from <paramref name="url"/>, live. Returns an EMPTY list for every
        /// failure — unreachable server, timeout, HTTP error, malformed or empty JSON — and never
        /// throws. There is deliberately nothing to fall back to; see the note at the top of this file.
        /// </summary>
        public static async Task<IReadOnlyList<LicensePlan>> FetchAsync(
            IRemoteTextFetcher http, string url, ILoggerService logger = null, CancellationToken ct = default)
        {
            if (http == null || string.IsNullOrWhiteSpace(url)) return new List<LicensePlan>();

            try
            {
                var parsed = TryParse(await http.DownloadStringAsync(url, ct).ConfigureAwait(false));
                if (parsed == null)
                {
                    logger?.LogWarning("Plans unavailable — the server returned nothing usable.", SourceName);
                    return new List<LicensePlan>();
                }

                logger?.LogInfo($"Plans read from the server ({parsed.Count}).", SourceName);
                return parsed;
            }
            catch (Exception ex)
            {
                // Catches the patience budget expiring (OperationCanceledException) along with everything
                // else. The picker falls to its empty state, which is the whole intended answer here.
                logger?.LogWarning($"Plans could not be read: {ex.Message}", SourceName);
                return new List<LicensePlan>();
            }
        }

        private static List<LicensePlan> TryParse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var file = JsonConvert.DeserializeObject<LicensePlanFile>(json);
                var plans = file?.Plans?.Where(p => p != null && !string.IsNullOrWhiteSpace(p.Name)).ToList();
                return (plans != null && plans.Count > 0) ? plans : null;
            }
            catch { return null; }
        }
    }
}
