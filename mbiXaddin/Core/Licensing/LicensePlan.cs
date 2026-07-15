/* ========================================================================================================
 * FILE: LicensePlan.cs  (Core.Licensing)
 * --------------------------------------------------------------------------------------------------------
 * The purchasable license plans (name + price), surfaced in the LicenseActivationDialog picker.
 *
 * Data source (external ONLY — owner-authored JSON, same model as icons_map.json / sheets_map.json):
 *   1. A LOCAL cache file  → %LocalAppData%\<vendor>\<app>\plans.json   (read synchronously)
 *   2. A REMOTE file       → Endpoints.PlansUri (GitHub raw), fetched in the background → written to (1)
 *
 * There is deliberately NO embedded/hardcoded plan list — the remote plans.json is the single source of
 * truth. GetPlans() reads the cache only (never the network); it returns an empty list until the first
 * successful RefreshFromRemoteAsync() has populated the cache (called fire-and-forget at startup).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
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

        private static string CachePath => Path.Combine(Paths.LocalRoot, "plans.json");

        /// <summary>
        /// The plans to show, resolved synchronously from the local cache file (populated by
        /// RefreshFromRemoteAsync). Returns an EMPTY list — never a hardcoded fallback — when the cache is
        /// missing or invalid. Never throws.
        /// </summary>
        public static IReadOnlyList<LicensePlan> GetPlans()
        {
            return TryParse(TryReadCache()) ?? new List<LicensePlan>();
        }

        /// <summary>
        /// Fetches plans.json from <see cref="Endpoints.PlansUri"/> and, if valid, writes it to the local
        /// cache so the next GetPlans() picks it up. Best-effort: any failure (offline, 404 before the owner
        /// publishes the file, malformed JSON) is swallowed and the current cache/default is kept. Safe to
        /// call fire-and-forget from a background thread at startup.
        /// </summary>
        public static async Task RefreshFromRemoteAsync(IHttpClientService http, ILoggerService logger = null)
        {
            if (http == null) return;
            try
            {
                string json = await http.DownloadStringAsync(Endpoints.PlansUri.AbsoluteUri).ConfigureAwait(false);
                var parsed = TryParse(json);
                if (parsed == null || parsed.Count == 0)
                {
                    logger?.LogDebug("Remote plans.json missing or empty — keeping current plans.", SourceName);
                    return;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(CachePath));
                File.WriteAllText(CachePath, json);
                logger?.LogInfo($"License plans refreshed from remote ({parsed.Count} plans).", SourceName);
            }
            catch (Exception ex)
            {
                logger?.LogDebug($"License plans refresh skipped: {ex.Message}", SourceName);
            }
        }

        private static string TryReadCache()
        {
            try { return File.Exists(CachePath) ? File.ReadAllText(CachePath) : null; }
            catch { return null; }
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
