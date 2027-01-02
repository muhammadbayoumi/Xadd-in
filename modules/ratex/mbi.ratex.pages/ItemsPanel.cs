using System;
using System.Globalization;
using System.Linq;
using mbi.platform.modules;
using mbi.ratex.core;
using mbi.ratex.project;
using mbi.window.pages;

namespace mbi.ratex.pages
{
    internal sealed class ItemsPanel
    {
        private readonly ItemBook _book;
        private readonly IProject _project;
        private readonly Action _changed;
        private string _selected;
        private PricingInputs Pricing => PricingInputs.Read(_project.Edits.Current);
        private static readonly CatalogueEntry[] Catalogue = ExampleCatalogue.Items
            .Select(i => new CatalogueEntry(i.Code, i.Unit, i.Category.Split('/'), i.Aliases.Split('|'),
                i.Measurement, i.Includes, i.Excludes, i.Descriptions
                    .Select(d => (d.Key(i.Code), d.Code, d.Description, d.Name, d.Country, d.Edition)).ToArray()))
            .ToArray();
        private static string[] Fields(string currency) => new[] { "Method", "Materials or quote (" + currency + "/unit)", "Equipment (" + currency + "/h)",
            "Fuel (" + currency + "/h)", "Labour (" + currency + "/h)", "Output (units/h)" };

        internal ItemsPanel(IProject project, Action changed)
        {
            _book = new ItemBook(project);
            _project = project;
            _changed = changed;
        }

        internal int Count(ExcavationPrice price) => _book.Lines(price).Count;
        private static string N(decimal n) => n.ToString("0.############################", CultureInfo.InvariantCulture);
        private static string Money(decimal n) => n.ToString("N2", CultureInfo.InvariantCulture);
        private static ItemLine View(BillLine line, string currency)
        {
            var c = line.Cost;
            var q = N(line.Amount);
            var unit = line.Unit;
            if (c == null) return new ItemLine(line.Id, line.Code, line.Description, unit, "—", q, "—",
                line.Search, Array.Empty<string>(), new[] { "Check the pricing inputs." }, line.DescriptionKey);
            string output = N(c.Output);
            return new ItemLine(line.Id, line.Code, line.Description, unit, Money(c.Rate), q,
                Money(c.Total(line.Amount)), line.Search,
                new[] { line.Method, N(c.Material), N(c.Equipment), N(c.Fuel), N(c.Labour), output },
                new[] {
                    line.Method, $"Output · {output} {unit}/h",
                    $"Materials or quote · {Money(c.Material)} {currency}/{unit}",
                    $"Equipment · {N(c.Equipment)} ÷ {output} = {Money(c.EquipmentUnit)} {currency}/{unit}",
                    $"Fuel · {N(c.Fuel)} ÷ {output} = {Money(c.FuelUnit)} {currency}/{unit}",
                    $"Labour · {N(c.Labour)} ÷ {output} = {Money(c.LabourUnit)} {currency}/{unit}",
                    $"Total · {q} {unit} × {Money(c.Rate)} {currency}/{unit} = {Money(c.Total(line.Amount))} {currency}"
                }, line.DescriptionKey);
        }

        internal ItemListBody Body(ExcavationPrice price)
        {
            var pricing = Pricing;
            ItemLine Show(BillLine line) => View(line, pricing.Currency);
            var lines = _book.Lines(price).Select(Show).ToArray();
            if (lines.All(item => item.Key != _selected)) _selected = lines.FirstOrDefault()?.Key;
            return new ItemListBody(pricing.Label + " · Illustrative rates", lines,
                _book.Library(price).Select(Show).ToArray(), _book.Lines(price, true).Select(Show).ToArray(),
                Fields(pricing.Currency), _selected, _project.ReadOnlyReason, Apply,
                new ItemPicker(pricing.Market, Catalogue, pricing.PreferredSource));
        }

        private string Apply(string command, string key, Func<string, string> read)
        {
            string selected = key;
            if (command != "select")
            {
                string issue = _book.Apply(command, key, read, out selected);
                if (issue != null) return issue;
            }
            if (command != "pin" && command != "unpin") _selected = selected;
            _changed();
            return null;
        }

        internal FactsBody Side(string tab, ExcavationPrice price)
        {
            var pricing = Pricing;
            var rows = _book.Lines(price);
            var line = rows.FirstOrDefault(row => row.Id == _selected) ?? rows.FirstOrDefault();
            if (tab == "help") return new FactsBody("Items", new[] {
                new FactSection("Add items", note: "Use Add item to select one or more entries, or search by code or description in New item."),
                new FactSection("Adjust the estimate", note: "Edit Quantity in the table. Right-click a row to change its pricing inputs or view the calculation. Duplicates have independent rates.")
            });
            if (line == null) return new FactsBody("Items", null, "Add an item to see its details.");
            if (tab == "sources") return new FactsBody(line.Code, new[] {
                new FactSection("Description", note: line.Master.Length == 0 ? "Project item" :
                    string.Join(" · ", new[] { line.Master, line.Source, line.Edition }.Where(t => t.Length > 0))),
                new FactSection("Pricing inputs", note: "Illustrative " + pricing.Country + " library and project inputs. No verified supplier quotation or live market feed."),
                new FactSection("Method", note: line.Method)
            });
            var item = View(line, pricing.Currency);
            if (line.Cost == null) return new FactsBody(item.Description, null, "Check the pricing inputs.");
            return new FactsBody(item.Description, new[] {
                new FactSection(item.Code, new[] {
                    new Fact("Unit rate", item.Rate + " " + pricing.Currency + "/" + item.Unit),
                    new Fact("Quantity", item.Quantity + " " + item.Unit),
                    new Fact("Total", item.Total + " " + pricing.Currency, true)
                }, true),
                new FactSection("Pricing method", note: line.Method),
                new FactSection("Direct cost · " + pricing.Currency + "/" + item.Unit, new[] {
                    new Fact("Materials or quote", Money(line.Cost.Material)),
                    new Fact("Equipment", Money(line.Cost.EquipmentUnit)),
                    new Fact("Fuel", Money(line.Cost.FuelUnit)),
                    new Fact("Labour", Money(line.Cost.LabourUnit))
                }),
                new FactSection("Productivity", note: N(line.Cost.Output) + " " + item.Unit + "/h")
            });
        }
    }
}
