using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.ratex.core;
using mbi.window.pages;

namespace mbi.ratex.pages
{
    internal sealed class PricingForm : ProjectSetup
    {
        private readonly PricingDraft _draft;
        private readonly Action<PricingDraft> _start;
        public PricingForm(PricingDraft draft, Action<PricingDraft> start)
        {
            _draft = draft;
            _start = start;
        }

        public override string Layout => "pricing";
        public override void Change(string field, string value) => _draft.Change(field, value);
        public override bool Accept()
        {
            if (!_draft.Ready) return false;
            _start(_draft);
            return true;
        }

        public override IReadOnlyDictionary<string, IReadOnlyList<string>> Choices =>
            new Dictionary<string, IReadOnlyList<string>> {
                ["country"] = PricingDraft.Countries, ["currency"] = PricingDraft.Currencies,
                ["location"] = _draft.Locations, ["source"] = PricingDraft.Sources, ["site"] = PricingDraft.Sites
            };

        public override IReadOnlyDictionary<string, string> Values
        {
            get
            {
                var d = _draft;
                var values = d.Preferences().ToDictionary(p => p.Key, p => p.Value);
                string Day(DateTime date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
                foreach (string key in new[] { "date", "mode", "consent" }) values[key] = d[key];
                values["today"] = Day(d.Today);
                values["yesterday"] = PricingDraft.Iso(d.Today.AddDays(-1));
                values["state"] = d.AvailabilityError != null ? "error" : d.NeedsConsent ? "warning" : "ok";
                values["status"] = d.AvailabilityError ?? (d.NeedsConsent ? "No local rates for " + d["location"] : "Pricing data available");
                values["updated"] = d.AvailabilityError != null ? "" :
                    (d.NeedsConsent ? "National rates updated " : "Updated ") + Day(d.Date.AddDays(-2));
                values["fx"] = d.AvailabilityError != null || d.LocalCurrency == d["currency"] ? "" :
                    "1 " + d["currency"] + " = " + d.Fx.ToString("0.00##", CultureInfo.InvariantCulture) + " " +
                    d.LocalCurrency + " · Sample FX · " + Day(d.Date);
                values["workError"] = d.WorkError ?? "";
                values["daily"] = d.WorkError == null ? d.HoursPerDay.ToString("0.#", CultureInfo.InvariantCulture) + " h/day" : "";
                values["custom"] = d["hours"] != "8" || d["shifts"] != "1" || d["site"] != "Standard" ||
                    new[] { "transport", "overhead", "profit", "tax" }.Any(k => d[k] != "0") ? "yes" : "no";
                values["ready"] = d.Ready ? "yes" : "no";
                return values;
            }
        }
    }
}
