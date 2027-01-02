using System.Linq;
using mbi.platform.window;
using mbi.platform.editing;
using mbi.window.pages;
using static mbi.ratex.project.QuickPriceProduct;

namespace mbi.ratex.pages
{
    /// <summary>Two views of the same saved record. Each edit goes through the shared project's edit service.</summary>
    internal static class QuickPriceTables
    {
        private static TablePart View(TableSchema inputs, string caption, params string[] headers)
        {
            var schema = new TableSchema(Inputs.TableId, Inputs.DefaultName, Inputs.KeyHeaders,
                headers.Select(inputs.FindColumn).ToArray(), Inputs.Layout);
            return new TablePart(schema).KeepingRow().WithCaption(caption);
        }

        internal static TablesBody Resources(mbi.ratex.project.PricingInputs pricing) => new TablesBody(View(InputSchema(pricing.Currency),
            Item + " · Hourly costs · Example rates for " + pricing.Country,
            Hire, Litres, Diesel, Workers, Wage));

        internal static TablesBody Production() => new TablesBody(View(Inputs, Item + " · Leave Output override blank to calculate from the cycle.",
            Output, Hours, Bucket, Fill, Cycle, Efficiency, Swell));
    }
}
