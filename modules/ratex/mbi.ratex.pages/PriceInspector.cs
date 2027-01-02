using System.Collections.Generic;
using System.Globalization;
using mbi.platform.projects;
using mbi.ratex.core;
using mbi.ratex.project;
using mbi.window.pages;
using static mbi.ratex.project.QuickPriceProduct;

namespace mbi.ratex.pages
{
    internal static class PriceInspector
    {
        private static string Money(decimal value) => value.ToString("N2", CultureInfo.CurrentCulture);
        private static string N(decimal value) => value.ToString("#,##0.####", CultureInfo.CurrentCulture);
        private static FactSection Section(string name, params Fact[] facts) => new FactSection(name, facts);
        private static FactSection Words(string title, string words) => new FactSection(title, note: words);
        private static bool IsFuel(string column) => column == Litres || column == Diesel;
        private static bool IsLabour(string column) => column == Workers || column == Wage;

        private static string Title(string page)
        {
            switch (page)
            {
                case ResourcesPage: return "Crew and fuel";
                case ProductionPage: return "Productivity";
                case PricePage: return "Price breakdown";
                default: return "Mechanical excavation";
            }
        }

        internal static FactsBody Details(string page, string field, ExcavationPrice p, bool current, ProjectFileResults last, string currency)
        {
            var i = p.Input;
            var sections = new List<FactSection>();
            string cost = Money(p.Unit) + " " + currency + "/m³";
            if (!current)
            {
                var rates = new List<Fact>();
                if (last != null)
                    rates.Add(new Fact("Last rate", Money((decimal)last.Sheets.Sheets[0].Blocks[0].Table.Rows[0][3].Number) + " " + currency + "/m³"));
                rates.Add(new Fact("New rate", cost, true));
                rates.Add(new Fact("New total", Money(p.Total) + " " + currency));
                sections.Add(new FactSection("Preview", rates, true, "Press RateX to update the breakdown."));
            }

            switch (page)
            {
                case ResourcesPage:
                    sections.Add(Section("Cost per hour · " + currency,
                        new Fact("Excavator", Money(i.Hire), field == Hire),
                        new Fact("Diesel", Money(p.FuelHourly), IsFuel(field)),
                        new Fact("Labour", Money(p.LabourHourly), IsLabour(field)),
                        new Fact("Total", Money(p.Hourly))));
                    string name = IsFuel(field) ? "Diesel" : IsLabour(field) ? "Labour" : "Excavator";
                    decimal hourly = IsFuel(field) ? p.FuelHourly : IsLabour(field) ? p.LabourHourly : i.Hire;
                    decimal rate = IsFuel(field) ? p.Fuel : IsLabour(field) ? p.Labour : p.Equipment;
                    string basis = IsFuel(field) ? $"{N(i.Litres)} L/h × {N(i.Diesel)} {currency}/L" :
                        IsLabour(field) ? $"{N(i.Workers)} × {N(i.Wage)} {currency}/h" : "Hire includes the operator.";
                    sections.Add(Words(name + " per m³", basis + $"\n{Money(hourly)} {currency}/h ÷ {N(p.Output)} m³/h ≈ {Money(rate)} {currency}/m³"));
                    if (current) sections.Add(Section("All resources", new Fact("Unit cost", cost)));
                    break;
                case ProductionPage:
                    sections.Add(Section("Output", new Fact("From cycle", N(p.Estimate) + " m³/h"),
                        new Fact(i.Override.HasValue ? "Manual rate" : "Used for pricing", N(p.Output) + " m³/h", field != Hours),
                        new Fact("Per day", N(p.Daily) + " m³", field == Hours)));
                    sections.Add(Words("In-place volume per hour",
                        $"{N(i.Bucket)} × {N(i.Fill)}% × (3,600 ÷ {N(i.Seconds)}) × {N(i.Efficiency)}% ÷ {N(i.Swell)} = {N(p.Estimate)} m³/h"));
                    if (i.Override.HasValue)
                        sections.Add(Words("Manual output in use", "Clear Output override to use the calculated production rate."));
                    if (current) sections.Add(Section("Direct cost", new Fact("Unit cost", cost)));
                    break;
                case PricePage:
                    sections.Add(Words("Unit cost",
                        $"{Money(p.Equipment)} + {Money(p.Fuel)} + {Money(p.Labour)} = {cost}"));
                    sections.Add(Words("Total cost", $"{N(i.Quantity)} m³ × {cost} = {Money(p.Total)} {currency}"));
                    sections.Add(Words("Pricing basis", "Direct cost only. Excludes haulage, disposal, overhead and profit."));
                    break;
                default:
                    if (current)
                        sections.Add(new FactSection("Direct cost", new[] {
                            new Fact("Unit rate", cost, field != "Total"),
                            new Fact("Total", Money(p.Total) + " " + currency, field == "Total")
                        }, true));
                    sections.Add(Section("Basis", new Fact("Crew cost", Money(p.Hourly) + " " + currency + "/h"),
                        new Fact("Productivity", N(p.Output) + " m³/h")));
                    sections.Add(Words("Included", "Excavation and loading in common soil with a 30 t excavator."));
                    sections.Add(Words("Excluded", "Haulage, disposal, overhead and profit."));
                    break;
            }
            if (page != PricePage && field != null) sections.Add(Words(field, Hint(field, currency)));
            return new FactsBody(Title(page) + " · " + Item, sections);
        }

        private static string Hint(string field, string currency)
        {
            switch (field)
            {
                case Quantity: return "Enter the soil volume before excavation. Use 1 m³ for a unit price.";
                case Hire: return "Include the excavator operator. Leave fuel out of the hourly hire rate.";
                case Litres: return "Enter average fuel consumption per operating hour.";
                case Diesel: return "Enter the delivered price of one litre in " + currency + ".";
                case Workers: return "Count the additional workers only. The operator is included in hire.";
                case Wage: return "Enter the hourly cost of one worker.";
                case Output: return "Enter measured m³/h or leave blank to use the cycle calculation.";
                case Hours: return "Changes the daily volume only. The hourly cost stays the same.";
                case Bucket: return "Enter bucket capacity in cubic metres of loose material.";
                case Fill: return "Enter the percentage of bucket capacity moved per cycle.";
                case Cycle: return "Enter seconds for one complete dig, swing, dump and return cycle.";
                case Efficiency: return "Enter the productive share of one hour as a percentage up to 100.";
                case Swell: return "Divide loose volume by in-place volume. For 20% swell, enter 1.2.";
                case "Productivity": return "Open Productivity to change output or adjust cycle factors.";
                case "Total": return "Quantity multiplied by the unit cost. Change Quantity to update the total.";
                default: return "Open Price breakdown to see how each resource contributes to the rate.";
            }
        }

        internal static FactsBody Help(string page, string field, string currency)
        {
            var sections = new List<FactSection>();
            if (field != null) sections.Add(Words("Selected column", Hint(field, currency)));
            if (page == ItemsPage) sections.Add(Words("Quick price", "Change Quantity in the table. Use the example rates or adjust Crew and fuel and Productivity."));
            if (page == ResourcesPage) sections.Add(Words("Hourly cost", "Add hire, fuel and labour. Select any input to see its cost per m³ in Details."));
            if (page == ProductionPage) sections.Add(Words("Two ways to price", "Use the cycle factors for a calculated rate or enter measured output. Hours per day affects daily volume only."));
            sections.Add(Words("Update the price", "Press RateX in the bottom bar after editing. Price breakdown shows the calculated totals."));
            return new FactsBody(field ?? Title(page), sections);
        }

        internal static FactsBody Sources(string page, string field, ExcavationPrice price, string label)
        {
            string origin;
            if (page == ResourcesPage)
                origin = IsFuel(field) ? "The example has no fuel invoice or consumption log." :
                    IsLabour(field) ? "The example has no payroll record or crew report." :
                    "The example has no equipment rental quotation.";
            else if (page == ProductionPage)
                origin = price?.Input.Override != null ? "Manual output entered in this project." :
                    "Calculated from project cycle factors. No field production study is attached.";
            else origin = "Illustrative excavation and loading item. No specification document is attached.";
            return new FactsBody("Sources · " + Item, new[] {
                Words(field ?? Title(page), origin),
                Words("Example project", label + ". Inputs are for review only. No verified market data is connected.")
            });
        }
    }
}
