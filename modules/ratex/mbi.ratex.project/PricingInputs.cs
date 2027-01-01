using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.ratex.core;

namespace mbi.ratex.project
{
    // A snapshot belongs to the project. Reopening it must not request today's FX or a new availability check.
    public sealed class PricingInputs
    {
        private static readonly string[] Keys = { "country", "location", "currency", "date", "source", "consent",
            "hours", "shifts", "site", "transport", "overhead", "profit", "tax", "fx", "factor", "updated", "provider" };

        internal static readonly TableSchema Schema = new TableSchema("pricingSetup", "RateX_Pricing", Array.Empty<string>(),
            Keys.Select(k => new ColumnSpec(k, ColumnType.Text, true)).ToArray(), new TableSheetLayout("Pricing setup"));

        private readonly RowSnapshot _row;
        private PricingInputs(RowSnapshot row) { _row = row; }
        public static PricingInputs Read(WorkbookSnapshot snapshot) => new PricingInputs(snapshot.Tables[Schema.TableId].Rows.FirstOrDefault());
        public string this[string name] => _row == null ? "" : _row[name].Text ?? "";
        public bool Configured => this["country"].Length != 0;
        public string Country => Configured ? this["country"] : "Egypt";
        public string Currency => Configured ? this["currency"] : "EGP";
        public string PreferredSource => this["source"] == PricingDraft.All ? "" : this["source"];
        public string Market => Country + " · " + Currency;
        public string Label => !Configured ? Market : Market + " · " + this["location"]
            + (this["consent"] == "yes" ? " (National average)" : "") + " · " + this["date"];
        internal decimal Factor => decimal.TryParse(this["factor"], NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out decimal factor) && factor > 0 && factor <= 100 ? factor : 1m;

        internal static IReadOnlyDictionary<string, CellValue> Cells(PricingDraft draft)
        {
            string Value(string key)
            {
                switch (key)
                {
                    case "fx": return draft.Fx.ToString(CultureInfo.InvariantCulture);
                    case "factor": return draft.SampleFactor.ToString(CultureInfo.InvariantCulture);
                    case "updated": return PricingDraft.Iso(draft.Date.AddDays(-2));
                    case "provider": return "RateX sample data v1";
                    default: return draft[key];
                }
            }
            return Keys.ToDictionary(k => k, k => CellValue.FromText(Value(k)));
        }
    }
}
