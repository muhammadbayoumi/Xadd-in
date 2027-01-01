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
        private static readonly ItemPicker Picker = new ItemPicker("Egypt · EGP", ExampleCatalogue.Items
            .Select(i => new CatalogueEntry(i.Code, i.Unit, i.Category.Split('/'), i.Aliases.Split('|'),
                i.Measurement, i.Includes, i.Excludes, i.Descriptions
                    .Select(d => (d.Key(i.Code), d.Code, d.Description, d.Name, d.Country, d.Edition)).ToArray()))
            .ToArray());
        private static readonly string[] Fields = { "Method", "Materials or quote (EGP/unit)", "Equipment (EGP/h)",
            "Fuel (EGP/h)", "Labour (EGP/h)", "Output (units/h)" };

        internal ItemsPanel(IProject project, Action changed)
        {
            _book = new ItemBook(project);
            _project = project;
            _changed = changed;
        }

        internal int Count(ExcavationPrice price) => _book.Lines(price).Count;
        private static string N(decimal n) => n.ToString("0.############################", CultureInfo.InvariantCulture);
        private static string Money(decimal n) => n.ToString("N2", CultureInfo.InvariantCulture);
        private static ItemLine View(BillLine line)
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
                    $"Materials or quote · {Money(c.Material)} EGP/{unit}",
                    $"Equipment · {N(c.Equipment)} ÷ {output} = {Money(c.EquipmentUnit)} EGP/{unit}",
                    $"Fuel · {N(c.Fuel)} ÷ {output} = {Money(c.FuelUnit)} EGP/{unit}",
                    $"Labour · {N(c.Labour)} ÷ {output} = {Money(c.LabourUnit)} EGP/{unit}",
                    $"Total · {q} {unit} × {Money(c.Rate)} EGP/{unit} = {Money(c.Total(line.Amount))} EGP"
                }, line.DescriptionKey);
        }

        internal ItemListBody Body(ExcavationPrice price)
        {
            var lines = _book.Lines(price).Select(View).ToArray();
            if (lines.All(item => item.Key != _selected)) _selected = lines.FirstOrDefault()?.Key;
            return new ItemListBody("Egypt · EGP · Illustrative rates", lines,
                _book.Library(price).Select(View).ToArray(), _book.Lines(price, true).Select(View).ToArray(),
                Fields, _selected, _project.ReadOnlyReason, Apply, Picker);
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
                new FactSection("Pricing inputs", note: "Illustrative Egypt library and project inputs. No verified supplier quotation or live market feed."),
                new FactSection("Method", note: line.Method)
            });
            var item = View(line);
            if (line.Cost == null) return new FactsBody(item.Description, null, "Check the pricing inputs.");
            return new FactsBody(item.Description, new[] {
                new FactSection(item.Code, new[] {
                    new Fact("Unit rate", item.Rate + " EGP/" + item.Unit),
                    new Fact("Quantity", item.Quantity + " " + item.Unit),
                    new Fact("Total", item.Total + " EGP", true)
                }, true),
                new FactSection("Pricing method", note: line.Method),
                new FactSection("Direct cost · EGP/" + item.Unit, new[] {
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
