using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.ratex.core;
using static mbi.ratex.project.QuickPriceProduct;
using static mbi.platform.editing.CellValue;

namespace mbi.ratex.project
{
    public sealed class BillLine
    {
        public string Id { get; }
        public string Code { get; }
        public string Description { get; }
        public string Unit { get; }
        public string Method { get; }
        public decimal Amount { get; }
        public ItemCost Cost { get; }
        public string Search { get; }
        public string Master { get; }
        public string Source { get; }
        public string Edition { get; }
        public string DescriptionKey => Master.Length == 0 ? "" : Master + "@" + Source + "@" + Edition;
        public bool AwaitingPrice => Cost == null && Master.Length > 0 && Kind != "excavation";
        internal string Kind { get; }
        internal RowRef Reference { get; }

        internal BillLine(string id, string code, string description, string unit, string method,
            ItemCost cost, string search = "", decimal amount = 1, string kind = "line", RowRef reference = null,
            string master = "", string source = "", string edition = "")
        {
            Id = id;
            Code = code;
            Description = description;
            Unit = unit;
            Method = method;
            Cost = cost;
            Amount = amount;
            Search = search;
            Kind = kind;
            Reference = reference;
            Master = master;
            Source = source;
            Edition = edition;
        }
    }

    // A bill line, a catalogue entry and a saved favorite have separate identities.
    // Only the original excavation follows the shared excavation input record.
    public sealed class ItemBook
    {
        private static ColumnSpec Text(string header) => new ColumnSpec(header, ColumnType.Text, true);
        private static ColumnSpec Number(string header) => new ColumnSpec(header, ColumnType.Number, header == Quantity);
        internal static readonly TableSchema Schema = new TableSchema("bill", "RateX_Lines", new[] { "Id" },
            new[] { Text("Id"), Text("Kind"), Text("Code"), Text("Description"), Text("Unit"), Text("Method"),
                Number(Quantity), Number("Material"), Number("Equipment"), Number("Fuel"), Number("Labour"), Number("Output"),
                new ColumnSpec("Master ID", ColumnType.Text, false), new ColumnSpec("Source", ColumnType.Text, false),
                new ColumnSpec("Edition", ColumnType.Text, false) },
            new TableSheetLayout("Items"));
        private readonly IProject _project;
        private const string Linked = "excavation", Favorite = "favorite";
        private const string Method = "Mechanical excavation with loading";
        private static BillLine Excavator(ExcavationPrice price) => new BillLine(Item, Item, PriceSheet.Description,
            "m³", Method, price == null ? null : ItemCost.From(price), "dig earthwork حفر تحميل حفار");
        internal static IReadOnlyDictionary<string, CellValue> First(Excavation initial) =>
            Cells("initial", Linked, WithMaster(Excavator(initial.Price())), initial.Quantity);

        public ItemBook(IProject project) { _project = project; }

        private static BillLine WithMaster(BillLine line) => new BillLine(line.Id, line.Code, line.Description,
            line.Unit, line.Method, line.Cost, line.Search, master: line.Code, source: "RateX");

        public IReadOnlyList<BillLine> Library(ExcavationPrice price)
        {
            var factor = PricingInputs.Read(_project.Edits.Current).Factor;
            ItemCost Quote(decimal material, decimal equipment, decimal fuel, decimal labour, decimal output) =>
                new ItemCost(material * factor, equipment * factor, fuel * factor, labour * factor, output);
            return new[] {
                Excavator(price),
                new BillLine("FIL-0001", "FIL-0001", "Fill and compaction", "m³", "Spread and compact in layers",
                    Quote(120, 1300, 600, 350, 50), "backfill embankment ردم دمك"),
                new BillLine("BAS-0001", "BAS-0001", "Aggregate base course", "m³", "Grade and roll aggregate",
                    Quote(680, 1500, 300, 200, 50), "crushed stone basecourse طبقة أساس اساس سن"),
                new BillLine("PRI-0001", "PRI-0001", "Bituminous prime coat", "m²", "Spray with distributor",
                    Quote(45, 1000, 300, 200, 500), "bitumen MC1 رش تشريب بيتومين"),
                new BillLine("ASP-0001", "ASP-0001", "Asphalt wearing course", "m²", "Pave and compact hot mix",
                    Quote(348, 6000, 1800, 600, 200), "surface asphalt اسفلت أسفلت سطحية")
            }.Select(WithMaster).ToArray();
        }

        // Resolve each approved wording against the same local pricing method. A source cannot supply cost inputs.
        private Dictionary<string, BillLine> Options(ExcavationPrice price)
        {
            var options = Library(price).ToDictionary(item => item.Id);
            foreach (var master in ExampleCatalogue.Items)
            {
                options.TryGetValue(master.Code, out var priced);
                if (priced != null && priced.Cost == null) continue;
                foreach (var source in master.Descriptions)
                {
                    string id = source.Key(master.Code);
                    options.Add(id, new BillLine(id, source.Code, source.Description, master.Unit,
                        priced?.Method ?? "Pricing inputs required", priced?.Cost, master.Aliases, master: master.Code,
                        source: source.Name, edition: source.Edition));
                }
            }
            foreach (var favorite in Lines(price, true))
                if (!options.ContainsKey(favorite.Id)) options.Add(favorite.Id, favorite);
            return options;
        }

        internal static Dictionary<string, CellValue> Cells(string id, string kind, BillLine line, decimal amount)
        {
            var cost = line.Cost;
            return new Dictionary<string, CellValue> {
                ["Id"] = FromText(id), ["Kind"] = FromText(kind), ["Code"] = FromText(line.Code),
                ["Description"] = FromText(line.Description), ["Unit"] = FromText(line.Unit),
                ["Method"] = FromText(line.Method), [Quantity] = Value(amount),
                ["Master ID"] = FromText(line.Master), ["Source"] = FromText(line.Source), ["Edition"] = FromText(line.Edition),
                ["Material"] = cost == null ? Empty : Value(cost.Material),
                ["Equipment"] = cost == null ? Empty : Value(cost.Equipment),
                ["Fuel"] = cost == null ? Empty : Value(cost.Fuel),
                ["Labour"] = cost == null ? Empty : Value(cost.Labour),
                ["Output"] = cost == null ? Empty : Value(cost.Output)
            };
        }

        private static BillLine Read(RowSnapshot row, ExcavationPrice price)
        {
            string T(string name) => row[name].Text ?? "";
            decimal N(string name) => row[name].Kind == CellKind.Number && row[name].Number >= 0 &&
                row[name].Number <= 1e12 ? (decimal)row[name].Number : -1;
            ItemCost cost = null;
            decimal amount = N(Quantity);
            if (T("Kind") == Linked && price != null)
            {
                cost = ItemCost.From(price);
                amount = price.Input.Quantity;
            }
            else if (T("Kind") != Linked && amount > 0 && N("Output") >= 0.0001m &&
                N("Material") >= 0 && N("Equipment") >= 0 && N("Fuel") >= 0 && N("Labour") >= 0)
                cost = new ItemCost(N("Material"), N("Equipment"), N("Fuel"), N("Labour"), N("Output"));
            return new BillLine(T("Id"), T("Code"), T("Description"), T("Unit"), T("Method"), cost,
                amount: amount, kind: T("Kind"), reference: new RowRef(row.Key, row.SheetRow),
                master: T("Master ID"), source: T("Source"), edition: T("Edition"));
        }

        public IReadOnlyList<BillLine> Lines(ExcavationPrice price, bool favorites = false) =>
            _project.Edits.Current.Tables[Schema.TableId].Rows.Where(r => !r["Id"].IsBlank &&
                (r["Kind"].Text == Favorite) == favorites).Select(r => Read(r, price)).ToArray();

        private static bool DecimalField(string text, out decimal n) =>
            decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n)
            && n >= 0 && n <= 1000000000;

        public string Apply(string command, string key, Func<string, string> read, out string selected)
        {
            selected = key;
            if (!string.IsNullOrEmpty(_project.ReadOnlyReason)) return _project.ReadOnlyReason;
            var snapshot = _project.Edits.Current;
            QuickPriceProduct.Read(snapshot, out var price, out _);
            var lines = Lines(price);
            var line = lines.FirstOrDefault(l => l.Id == key);
            if (line == null && command != "add" && command != "custom" && command != "pin" && command != "unpin") return "Select a current item.";
            var batch = new EditBatch("Items · " + command);
            string table = Schema.TableId;
            int end = snapshot.Tables[table].Rows.Count;
            string Insert(BillLine entry, decimal quantity, string kind = "line", int? position = null)
            {
                string id = Guid.NewGuid().ToString("N");
                batch.InsertRow(table, position ?? end, Cells(id, kind, entry, quantity));
                return id;
            }
            void Replace(BillLine source)
            {
                foreach (var cell in Cells(key, "line", source, line.Amount))
                    if (cell.Key != "Id") batch.Set(table, line.Reference, cell.Key, cell.Value);
            }
            switch (command)
            {
                case "quantity":
                    if (!DecimalField(read("quantity"), out var quantity) || quantity < 0.0001m)
                        return "Enter a quantity from 0.0001 to 1,000,000,000.";
                    batch.Set(table, line.Reference, Quantity, Value(quantity));
                    if (line.Kind == Linked)
                    {
                        var input = snapshot.Tables[Inputs.TableId].Rows.Single();
                        batch.Set(Inputs.TableId, new RowRef(input.Key, input.SheetRow), Quantity, Value(quantity));
                    }
                    break;
                case "pin":
                    if (!Options(price).TryGetValue(key, out var saved) || !key.Contains("@")) return "Select a catalogue entry.";
                    if (Lines(price, true).Any(f => f.DescriptionKey == key)) return null;
                    Insert(saved, 1, Favorite);
                    break;
                case "unpin":
                    var favorite = Lines(price, true).FirstOrDefault(f => f.Id == key);
                    if (favorite == null) return "Favorite no longer exists.";
                    batch.DeleteRow(table, favorite.Reference);
                    break;
                case "duplicate":
                    if (line.Cost == null && !line.AwaitingPrice) return "Check the pricing inputs first.";
                    int index = snapshot.Tables[table].Rows.TakeWhile(r => r["Id"].Text != key).Count();
                    selected = Insert(line, line.Amount, position: index + 1);
                    break;
                case "favorite":
                    if (line.Cost == null && !line.AwaitingPrice) return "Check the pricing inputs first.";
                    Insert(line, 1, Favorite);
                    break;
                case "remove":
                    int at = lines.TakeWhile(l => l != line).Count();
                    selected = (lines.ElementAtOrDefault(at + 1) ?? lines.ElementAtOrDefault(at - 1))?.Id;
                    batch.DeleteRow(table, line.Reference);
                    break;
                case "add":
                case "replace":
                    var options = Options(price);
                    var ids = (read("ids") ?? "").Split('|');
                    if (command == "replace" && ids.Length != 1) return "Select one replacement.";
                    foreach (var id in ids)
                    {
                        if (!options.TryGetValue(id, out var entry) || (entry.Cost == null && !entry.AwaitingPrice))
                            return "Check the selected item's pricing inputs.";
                        if (command == "replace") Replace(entry);
                        else selected = Insert(entry, 1);
                    }
                    break;
                case "custom":
                case "settings":
                    string Field(string field) => (read(field) ?? "").Trim();
                    string code = line?.Code ?? Field("code"), description = line?.Description ?? Field("description"),
                        unit = line?.Unit ?? Field("unit"), method = Field("field0");
                    if (new[] { code, description, unit, method }.Any(s => s.Length == 0 || s.Length > 255))
                        return "Enter a code, description, unit and method (up to 255 characters each).";
                    var n = new decimal[5];
                    for (int i = 0; i < n.Length; i++)
                        if (!DecimalField(Field("field" + (i + 1)), out n[i])) return "Enter costs between 0 and 1,000,000,000.";
                    if (n[4] < 0.0001m) return "Hourly output must be at least 0.0001.";
                    var change = new BillLine("", code, description, unit, method, new ItemCost(n[0], n[1], n[2], n[3], n[4]),
                        master: line?.Master ?? "", source: line?.Source ?? "", edition: line?.Edition ?? "");
                    if (command == "settings") Replace(change);
                    else selected = Insert(change, 1);
                    break;
                default: return "Unknown item action.";
            }
            var ticket = _project.Edits.Submit(batch);
            return ticket.Status == EditStatus.Refused ? ticket.Detail ?? "Could not update this item." : null;
        }
    }
}
