using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.ratex.core
{
    /// <summary>One proposed estimate. Availability and FX are illustrative until a data provider is connected.</summary>
    public sealed class PricingDraft
    {
        public const string National = "National average", All = "All sources";
        public static readonly System.Collections.ObjectModel.ReadOnlyCollection<string> Countries = Array.AsReadOnly(new[] { "Egypt", "Saudi Arabia", "UAE" });
        public static readonly System.Collections.ObjectModel.ReadOnlyCollection<string> Currencies = Array.AsReadOnly(new[] { "EGP", "SAR", "AED", "USD", "EUR" });
        public static readonly IReadOnlyList<string> Sites = Array.AsReadOnly(new[] { "Standard", "Restricted access", "Difficult terrain" });
        public static readonly IReadOnlyList<string> Sources = new[] { All }.Concat(ExampleCatalogue.Items.SelectMany(i =>
            i.Descriptions.Skip(1)).Select(d => d.Name).Distinct()).ToList().AsReadOnly();
        private static readonly string[][] Cities = {
            new[] { National, "Cairo", "Giza", "Alexandria", "Suez" },
            new[] { National, "Riyadh", "Jeddah", "Dammam" },
            new[] { "Dubai", "Abu Dhabi", "Al Ain" }
        };
        private static readonly string[] Costs = { "transport", "overhead", "profit", "tax" };
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private readonly Dictionary<string, string> _values = new Dictionary<string, string> {
            ["country"] = "Egypt", ["location"] = National, ["currency"] = "EGP", ["source"] = All,
            ["hours"] = "8", ["shifts"] = "1", ["site"] = "Standard",
            ["transport"] = "0", ["overhead"] = "0", ["profit"] = "0", ["tax"] = "0"
        };

        public PricingDraft(DateTime today, IReadOnlyDictionary<string, string> last = null)
        {
            Today = today.Date;
            _values["mode"] = "Today";
            _values["date"] = Iso(Today);
            _values["consent"] = "no";
            if (last == null) return;
            var defaults = Preferences();
            foreach (var key in defaults.Keys)
                if (last.TryGetValue(key, out string value) && value != null && value.Length <= 80) _values[key] = value;
            if (AvailabilityError != null || WorkError != null)
                foreach (var pair in defaults) _values[pair.Key] = pair.Value;
        }

        public static string Iso(DateTime date) => date.ToString("yyyy-MM-dd", Invariant);
        public string this[string name] => _values[name];
        public DateTime Today { get; }
        public DateTime Date => DateTime.TryParseExact(this["date"], "yyyy-MM-dd", Invariant, DateTimeStyles.None, out var date) ? date : DateTime.MinValue;
        private int Market => Countries.IndexOf(this["country"]);
        public string LocalCurrency => Currencies[Market];
        public IReadOnlyList<string> Locations => Cities[Market];
        public bool NoLocalData => this["location"] == "Dammam" || this["location"] == "Suez" || this["location"] == "Al Ain";
        public bool NeedsConsent => NoLocalData && Locations.Contains(National) && AvailabilityError == null;
        public bool Ready => AvailabilityError == null && WorkError == null && (!NeedsConsent || this["consent"] == "yes");

        public IReadOnlyDictionary<string, string> Preferences() => _values
            .Where(p => p.Key != "date" && p.Key != "mode" && p.Key != "consent")
            .ToDictionary(p => p.Key, p => p.Value);

        public void Change(string field, string value)
        {
            if (!_values.ContainsKey(field) || value == null || value.Length > 80) return;
            switch (field)
            {
                case "country":
                    if (!Countries.Contains(value)) return;
                    _values[field] = value;
                    _values["currency"] = LocalCurrency;
                    _values["location"] = Locations.Contains(National) ? National : "";
                    break;
                case "mode":
                    if (value != "Today" && value != "Specific date") return;
                    _values["date"] = Iso(value == "Today" ? Today : Today.AddDays(-1));
                    break;
                case "date": if (this["mode"] != "Specific date") return; break;
                case "consent": if (!NeedsConsent) return; break;
            }
            if (field == "country" || field == "location" || field == "currency" || field == "mode" || field == "date")
                _values["consent"] = "no";
            _values[field] = value;
        }

        public string AvailabilityError
        {
            get
            {
                if (!Countries.Contains(this["country"]) || !Currencies.Contains(this["currency"])) return "Choose a country and currency.";
                if (!Locations.Contains(this["location"])) return "Choose a city to check local prices.";
                if (Date == DateTime.MinValue || Date > Today || (this["mode"] != "Today" && Date == Today))
                    return "Choose a past date or select Today.";
                if (Date < Today.AddDays(-730)) return "No sample prices for this date. Choose a more recent date.";
                if (NoLocalData && !Locations.Contains(National)) return "No local or national prices for " + this["location"] + ". Choose another city.";
                if (LocalCurrency != this["currency"] && Date < Today.AddDays(-365)) return "No sample exchange rate. Choose " + LocalCurrency + " or a more recent date.";
                return null;
            }
        }

        private decimal Number(string field) => decimal.TryParse(this[field], NumberStyles.AllowDecimalPoint,
            Invariant, out decimal value) ? value : -1;
        public decimal HoursPerDay => Number("hours") * Number("shifts");
        public string WorkError
        {
            get
            {
                if (!Sources.Contains(this["source"]) || !Sites.Contains(this["site"])) return "Choose a valid source and site condition.";
                decimal hours = Number("hours"), shifts = Number("shifts");
                if (hours < .5m || hours > 24 || hours % .5m != 0) return "Enter hours from 0.5 to 24 in half-hour steps.";
                if (shifts < 1 || shifts > 24 || shifts % 1 != 0) return "Enter a whole number of shifts from 1 to 24.";
                if (HoursPerDay > 24) return "Hours per shift × shifts per day cannot exceed 24 hours.";
                if (Costs.Any(k => Number(k) < 0 || Number(k) % .01m != 0)) return "Enter non-negative percentages with up to two decimal places.";
                return null;
            }
        }

        // The example catalogue uses the same equipment mix in each market. Prices are in local units per display unit.
        public decimal Fx
        {
            get
            {
                var quotes = Today == Date ? new[] { 50m, 3.75m, 3.6725m, 1m, .92m } : new[] { 48.5m, 3.75m, 3.6725m, 1m, .93m };
                return quotes[Market] / quotes[Currencies.IndexOf(this["currency"])];
            }
        }
        public decimal SampleFactor => new[] { 1m, .6m, .68m }[Market] / Fx;
    }
}
