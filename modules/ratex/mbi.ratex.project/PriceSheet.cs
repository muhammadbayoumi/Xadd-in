using System.Collections.Generic;
using System.Globalization;
using mbi.platform.editing;
using mbi.ratex.core;
using static mbi.ratex.project.QuickPriceProduct;
using static mbi.platform.editing.CellValue;

namespace mbi.ratex.project
{
    /// <summary>One description of the result for both the window and the workbook.</summary>
    public static class PriceSheet
    {
        public const string Items = "RateX_Items", Costs = "RateX_Costs", Production = "RateX_Output";
        public const string Description = "Mechanical excavation and loading";
        private static ResultColumn Text(string name) => new ResultColumn(name, ResultColumnKind.Text);
        private static ResultColumn Number(string name, string format = "#,##0.00") =>
            new ResultColumn(name, ResultColumnKind.Number, format);

        public static IReadOnlyList<ResultBlock> Blocks(ExcavationPrice price, PricingInputs pricing)
        {
            var input = price.Input;
            var currency = pricing.Currency;
            string N(decimal x) => x.ToString("#,##0.####", CultureInfo.InvariantCulture);
            var items = new ResultTable(Items, new[] {
                Text("Code"), Text("Description"), Number("Qty (m³)", "#,##0.####"), Number(currency + "/m³"), Number("Total (" + currency + ")")
            }, new[] { new[] { FromText(Item), FromText(Description),
                Value(input.Quantity), Value(price.Unit), Value(price.Total) } });
            var costs = new ResultTable(Costs, new[] { Text("Resource"), Text("Basis"), Number(currency + "/h"), Number(currency + "/m³") },
                new[] {
                    new[] { FromText("Excavator"), FromText("Hire with operator"), Value(input.Hire), Value(price.Equipment) },
                    new[] { FromText("Diesel"), FromText($"{N(input.Litres)} L/h × {N(input.Diesel)} {currency}/L"), Value(price.FuelHourly), Value(price.Fuel) },
                    new[] { FromText("Labour"), FromText($"{N(input.Workers)} × {N(input.Wage)} {currency}/h"), Value(price.LabourHourly), Value(price.Labour) }
                }, new[] { FromText("Direct cost"), CellValue.Empty, Value(price.Hourly), Value(price.Unit) });
            var output = new ResultTable(Production, new[] { Text("Method"), Number("Calculated (m³/h)", "0.####"),
                Number("Used (m³/h)", "0.####"), Number("Daily (m³)", "#,##0.####") },
                new[] { new[] { FromText(input.Override.HasValue ? "Manual output" : "Cycle time"),
                    Value(price.Estimate), Value(price.Output), Value(price.Daily) } });
            return new[] {
                new ResultBlock("Direct cost", new[] { pricing.Label + " · Example rates. Excludes haulage and disposal." }, items),
                new ResultBlock("Cost per cubic metre", new[] { $"Hourly cost divided by {N(price.Output)} m³/h. Each component is rounded to two decimals." }, costs),
                new ResultBlock("Productivity", new[] { $"{N(input.Hours)} hours per day · Soil volume measured before excavation." }, output)
            };
        }
    }
}
