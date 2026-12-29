using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using mbi.window.core;
using mbi.window.pages;
using static mbi.rebarx.ui.RebarXResults;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The values of the row the user is on, in the tables' units. The guide sketches and the words of the columns are
    /// Help's alone (#2959).
    /// </summary>
    internal static class RebarXDetails
    {
        // What a row that holds nothing to show says.
        private const string NoValues = "This row has no values yet.";

        internal static FactsBody Of(RebarXRead read, string page, PageSelection chosen, NumberFormatInfo numbers)
        {
            int index;
            RowSnapshot row;
            // The New line, a row that was just removed, and a row the read does not hold yet are no row.
            if (read != null && chosen?.SheetRow != null && Found(read, chosen, out index, out row))
            {
                string table = chosen.TableId;
                bool zone = table == PileTables.Longitudinal || table == PileTables.Spiral || table == PileTables.Rings;
                // Only the table of the page in front: a zone of Cage, a pile of Piles, and so on.
                if (page == RebarXPages.CagePage && zone) return Zone(read, table, index, row, numbers);
                if (page == RebarXPages.PilesPage && table == PileTables.Piles) return Pile(read, row, numbers);
                if (page == RebarXPages.PileTypesPage && table == PileTables.Types)
                    return Type(read, index, row, numbers);
                if (page == RebarXPages.PileCapsPage && table == PileTables.Caps) return Cap(read, row, numbers);
            }
            return new FactsBody(RebarXTabs.DetailsTitle, new FactSection[0], NoRow(page));
        }

        // What Properties says where the page in front has no row to show.
        private static string NoRow(string page)
        {
            if (page == RebarXPages.PileTypesPage) return "Select a pile type to see its properties.";
            if (page == RebarXPages.CagePage) return "Select a zone to see its properties.";
            if (page == RebarXPages.PilesPage) return "Select a pile to see its properties.";
            if (page == RebarXPages.PileCapsPage) return "Select a pile cap to see its properties.";
            return "Select a row in Pile types, Cage, Piles, or Pile caps to see its properties.";
        }

        // A row's body: its values in one section, or the one line where it has none to show.
        private static FactsBody Values(string title, List<Fact> facts) =>
            new FactsBody(title, new[] { new FactSection(null, facts, note: facts.Count == 0 ? NoValues : null) });

        // Whether a row holds nothing but its name.
        private static bool NamedAlone(TableSchema schema, RowSnapshot row, string name) =>
            schema.Columns.Where(c => c.Header != name).All(c => row[c.Header].IsBlank);

        // The row a selection names in the read of its table, or false where the read holds none.
        private static bool Found(RebarXRead read, PageSelection chosen, out int index, out RowSnapshot row)
        {
            var rows = Rows(read, RebarXTables.Find(chosen.TableId));
            index = IndexOf(rows, chosen);
            row = index >= 0 ? rows[index] : null;
            return index >= 0;
        }

        // After rows were added or removed above it, another row stands at the kept place until the window tells the right one (#2627).
        private static int IndexOf(IReadOnlyList<RowSnapshot> rows, PageSelection chosen)
        {
            var same = Enumerable.Range(0, rows.Count).Where(i => string.Equals(rows[i].Key ?? "", chosen.Key ?? "", StringComparison.Ordinal)).ToList();
            int at = same.FindIndex(i => rows[i].SheetRow == chosen.SheetRow);
            return at >= 0 ? same[at] : same.Count == 1 && chosen.Key != null ? same[0] : -1;
        }

        private static TableSnapshot Snapshot(RebarXRead read, TableSchema schema)
        {
            ReadResult found;
            return read != null && schema != null && read.Reads.TryGetValue(schema, out found) ? found.Snapshot : null;
        }

        private static IReadOnlyList<RowSnapshot> Rows(RebarXRead read, TableSchema schema) =>
            Snapshot(read, schema)?.Rows ?? new RowSnapshot[0];

        internal static string Format(double? value, NumberFormatInfo numbers, string format = TableNumbers.Whole, string unit = " mm") =>
            value == null || double.IsNaN(value.Value) || double.IsInfinity(value.Value)
                ? DashText : new TableCells(RebarXTables.Piles, numbers).Shown(CellValue.FromNumber(value.Value), format) + unit;

        // A mark as the core and the sheets write it, also where the cell holds it as a number.
        private static string Typed(CellValue mark) => mark.Kind == CellKind.Error ? mark.ToString() : PileInput.Mark(mark);

        private static string Lap(string label) => label.Substring("LAP ".Length);

        private static FactsBody Zone(RebarXRead read, string table, int index, RowSnapshot row, NumberFormatInfo numbers)
        {
            bool main = table == PileTables.Longitudinal, spiral = table == PileTables.Spiral;
            string title = main ? "Longitudinal zone" : spiral ? "Spiral zone" : "Ring zone";
            var no = row["No."];
            if (no.Kind == CellKind.Number) title += " " + no.Number.ToString(TableNumbers.General, numbers);
            if (!row["Type"].IsBlank) title += " · " + Typed(row["Type"]);

            read.TryZone(table, index, out var type, out var zone);
            var bars = zone?.Placements;
            var first = bars?.FirstOrDefault()?.Bar;
            var facts = new List<Fact>();
            void Add(string name, string value) => facts.Add(new Fact(name, string.IsNullOrEmpty(value) ? DashText : value));
            string Whole(double value) => value.ToString(TableNumbers.Whole, numbers);
            Add(RebarXDerived.SpanHeader, zone == null || double.IsNaN(zone.To) ? DashText :
                zone.From.ToString(TableNumbers.General, numbers) + "–" + Format(zone.To, numbers, TableNumbers.General));

            if (main)
            {
                var laid = type?.LongitudinalZones.FirstOrDefault(z => z.Row == index);
                Add(Bars, laid == null || double.IsNaN(laid.Count) || double.IsNaN(laid.Bar) ? null :
                    Whole(laid.Count) + " " + BarShapes.TypeAndSize(laid.Bar, type.ShapeReference)
                    + (laid.BarsPerBundle > 1 ? " in bundles of " + Whole(laid.BarsPerBundle) : ""));
                Add("Bar circle (centres)", Format(zone?.BarCircle, numbers));
                Add(ClearSpacing, Format(zone?.ClearSpacing, numbers));
                Add("Steel area", Format(zone?.SteelArea, numbers, TableNumbers.Whole, " mm²"));
                if (zone != null)
                {
                    // A lap that starts above the pile head is the top zone's.
                    var laps = type.Lines.SelectMany(line => line.Laps).Where(l => zone.From <= Math.Max(0, l.From) && Math.Max(0, l.From) < zone.To)
                        .Select(l => Lap(BarLabels.Lap(l.Length, l.Bar))).Distinct();
                    string words = string.Join(", ", laps);
                    if (words.Length > 0) Add("Lap", words);
                }
            }
            else if (spiral)
            {
                Add("Shape code", first == null ? null : first.ShapeCode + ", helix");
                Add("A, outer diameter", Format(first?.A, numbers));
                Add("B, pitch", Format(first?.B, numbers));
                Add("Bar on one turn", first?.A == null || first.B == null ? null :
                    Format(BarCutting.HelixTurn(first.A.Value - first.Bar, first.B.Value), numbers, "0.0"));
                Add(Turns, Format(zone?.Turns, numbers, "0.0", ""));
                Add(SpiralLength, Format(zone?.SpiralLength, numbers));
                if (zone?.SpiralLap != null) Add("Lap", Lap(BarLabels.SpiralLap(zone.SpiralLap.Value, zone.SpiralLapInBars.Value)));
                Add(Bars, bars == null ? null : bars.Count == 0 ? Whole(0) : string.Join(" + ", bars.Select(b => Whole(b.PerPile) + " × " + Whole(b.Bar.Length))) + " mm");
                // A zone has a last bar in each cage, so only one with another after it in its cage is a full one.
                var full = bars?.GroupBy(b => b.From).FirstOrDefault(cage => cage.Count() > 1)?.First().Bar;
                if (full != null) Add("C of a full bar", Format(full.C, numbers, "0.000", " turns"));
            }
            else
            {
                var diameters = type?.Rings.Where(r => bars.Contains(r.Placement)).Select(r => r.Diameter).Distinct().Select(Whole);
                Add("Ring centre line", first == null ? null : string.Join(", ", diameters) + " mm");
                var count = RingCount(bars);
                Add(Rings, count.Kind == CellKind.Number ? Whole(count.Number) : count.Text);
                var lengths = CutLengths(bars);
                Add(CutLength, lengths.Kind == CellKind.Number ? Format(lengths.Number, numbers)
                    : lengths.Text == DashText ? DashText : lengths.Text + " mm");
                if (first?.B != null) Add("Lap", Lap(BarLabels.RingLap(first.B.Value, type.RingLapInBars)));
            }
            if (!main) Add("Bar marks", zone?.Marks == null ? null : string.Join(", ", zone.Marks));
            string note = spiral ? "One turn is measured along the helix: √((π(A − d))² + B²)."
                // By the same question as the sheet's note COVER TO THE MAIN BARS (#1839).
                : type?.IsBlocked(BarRole.Spiral) == true ? "Cover is to the main bars; the rings sit inside them."
                : "Cover is to the spiral; the bars sit inside it and the rings inside the bars.";
            return new FactsBody(title, new[] { new FactSection(null, facts, note: note) });
        }

        // A pile's values, as Details showed them (#2659). Its sketch and the words of its columns are Help's (#2959).
        private static FactsBody Pile(RebarXRead read, RowSnapshot row, NumberFormatInfo numbers)
        {
            var facts = new List<Fact>();
            double? Add(RowSnapshot source, string header, string format = TableNumbers.Whole, string unit = " mm")
            {
                if (source == null || source[header].IsBlank) return null;
                double? value = source[header].Kind == CellKind.Number ? source[header].Number : (double?)null;
                facts.Add(new Fact(header, Format(value, numbers, format, unit)));
                return value;
            }

            int typeIndex = -1;
            var types = Rows(read, RebarXTables.PileTypes);
            if (!row["Type"].IsBlank)
            {
                facts.Add(new Fact("Type", Typed(row["Type"])));
                string mark = PileInput.MarkOf(row["Type"]);
                for (int i = 0; mark.Length > 0 && i < types.Count; i++)
                    if (PileMarks.Comparer.Equals(PileInput.MarkOf(types[i]["Type"]), mark))
                    {
                        typeIndex = i;
                        break;
                    }
            }
            var type = typeIndex < 0 ? null : types[typeIndex];
            Add(type, "Diameter");
            var length = Add(type, "Cage length");
            double? Metres(string id)
            {
                var spec = RebarXTables.Spec(PileTables.Piles, id);
                return Add(row, spec.Header, spec.NumberFormat, " " + spec.Unit);
            }
            Metres(PileTables.X);
            Metres(PileTables.Y);
            var cut = Metres(PileTables.CutOff);
            var toe = Metres(PileTables.Toe);
            if (cut.HasValue && toe.HasValue && length > 0)
            {
                var levels = PileLevels.Of(cut.Value, toe.Value, length.Value, 0, null);
                facts.Add(new Fact("Cage bottom", Format(levels.CageBottom, numbers, "0.00", " m")));
                facts.Add(new Fact("Below the cage", Format(levels.GapBelowCage, numbers)));
            }
            if (!row["Cap"].IsBlank)
            {
                string key = PileInput.MarkOf(row["Cap"]);
                var cap = Rows(read, RebarXTables.PileCaps).FirstOrDefault(r => key.Length > 0 && PileMarks.Comparer.Equals(PileInput.MarkOf(r["Cap"]), key));
                string suffix = cap?["Thickness"].Kind == CellKind.Number ? ", " + Format(cap["Thickness"].Number, numbers) + " thick" : "";
                facts.Add(new Fact("Pile cap", Typed(row["Cap"]) + suffix));
            }
            if (type != null)
            {
                var schedule = read.TypeAt(typeIndex);
                var kg = schedule != null && read.IsWritten(schedule) ? BbsMasses.KgPerPile(schedule) : null;
                facts.Add(new Fact(MassPerPile, Format(kg, numbers, "0.0", " kg")));
            }
            return Values(row["Pile"].IsBlank ? "Pile" : "Pile " + Typed(row["Pile"]), facts);
        }

        // A type's own values, in the order #2959 lists them. Pile count is typed: the table's results stand after it.
        private static readonly string[] TypedOfTypes =
            { PileTables.Diameter, PileTables.Cover, PileTables.CageLength, PileTables.BottomCover, PileTables.CslTubes,
              PileTables.TestPile, PileTables.PileCount };

        // A pile type's values: its own, each as its table's cell shows it, then what comes of them. A row with its
        // name alone says so and shows nothing else, neither the values a blank cell takes nor a result.
        private static FactsBody Type(RebarXRead read, int index, RowSnapshot row, NumberFormatInfo numbers)
        {
            var schema = RebarXTables.PileTypes;
            string name = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
            string title = row[name].IsBlank ? "Pile type" : "Pile type " + Typed(row[name]);
            if (NamedAlone(schema, row, name)) return Values(title, new List<Fact>());

            var facts = new List<Fact>();
            var settings = Snapshot(read, RebarXTables.Settings);
            var piles = Snapshot(read, RebarXTables.Piles);
            foreach (string column in TypedOfTypes)
            {
                // A release build leaves some inputs out of the table (RebarXTables.ShowsUnreadInputs).
                if (RebarXTables.IsLeftOut(PileTables.Types, column)) continue;
                CellValue value = TypeCell(row, column, settings, piles);
                if (value.IsBlank) continue;
                string header = RebarXTables.HeaderOf(PileTables.Types, column);
                facts.Add(new Fact(header, Shown(schema, value, column, numbers)));
            }

            // What comes of the type, as its table's cells have it (RebarXResults.TypeColumns).
            PileTypeSchedule type = read.TypeAt(index);
            bool written = type != null && read.IsWritten(type);
            foreach (string header in new[] { MassPerPile, Mass })
            {
                ResultColumn sheet = BbsMasses.ByTypeColumns.Single(c => c.Header == header);
                double? kg = !written ? null
                    : header == MassPerPile ? BbsMasses.KgPerPile(type) : BbsMasses.TypeKg(type);
                facts.Add(new Fact(header, Format(kg, numbers, sheet.NumberFormat, " kg")));
            }
            // A row with no name is no type the core can name: its cell shows the dash.
            string mark = PileInput.MarkOf(row[name]);
            string checks = mark.Length == 0 ? DashText : ChecksText(read, mark);
            if (checks.Length > 0) facts.Add(new Fact(Checks, checks));
            return Values(title, facts);
        }

        // A type's cell as its table shows it: what was typed, or where that is blank, the value the table shows in
        // its place. These are RebarXDerived.TypeFallbacks' rules, asked of the same sources: a fallback reads rows
        // that only a table has.
        private static CellValue TypeCell(RowSnapshot row, string column, TableSnapshot settings, TableSnapshot piles)
        {
            CellValue typed = row[RebarXTables.HeaderOf(PileTables.Types, column)];
            if (!typed.IsBlank) return typed;
            bool has = settings != null && settings.Rows.Count > 0;
            if (column == PileTables.Cover) return RebarXDerived.SettingsCover(settings);
            if (column == PileTables.BottomCover)
            {
                // A blank Bottom cover is the core's 75 mm; with no Settings row read, nothing shows, as for Cover.
                string bottomCover = RebarXTables.HeaderOf(PileTables.Settings, PileTables.BottomCover);
                CellValue bottom = has ? settings.Rows[0][bottomCover] : CellValue.Empty;
                return has && bottom.Kind == CellKind.Empty ? CellValue.FromNumber(PilePreferences.DefaultBottomCover)
                    : bottom.Kind == CellKind.Number ? bottom : CellValue.Empty;
            }
            if (column == PileTables.PileCount)
                return RebarXDerived.TypeCount(piles)(row[RebarXTables.HeaderOf(PileTables.Types, PileTables.Type)]);
            if (column == PileTables.CslTubes)
            {
                // None where the Diameter is blank, no number, or outside V-01's range.
                CellValue diameter = row[RebarXTables.HeaderOf(PileTables.Types, PileTables.Diameter)];
                bool sized = diameter.Kind == CellKind.Number && diameter.Number > 0;
                return sized && diameter.Number <= PileTables.MaxDiameter
                    ? CellValue.FromNumber(CslTubes.Count(diameter.Number, null)) : CellValue.Empty;
            }
            return CellValue.Empty;
        }

        // A typed cell as the window shows it in its column, with the column's unit after it, as every value here
        // has its own. A number column that holds no number shows the dash, as a result does where there is no value.
        private static string Shown(TableSchema schema, CellValue value, string column, NumberFormatInfo numbers)
        {
            ColumnSpec spec = RebarXTables.Spec(schema.TableId, column);
            string unit = string.IsNullOrEmpty(spec.Unit) ? "" : " " + spec.Unit;
            bool number = spec.Type == ColumnType.Number || spec.Type == ColumnType.Integer;
            double? counted = value.Kind == CellKind.Number ? value.Number : (double?)null;
            return number ? Format(counted, numbers, spec.NumberFormat, unit)
                : value.Kind == CellKind.Error ? DashText : value.ToString() + unit;
        }

        // What a type's Checks cell says (RebarXResults.ChecksOf): its errors and warnings counted, or, where it has
        // neither and no zone, that its cage is not entered yet.
        private static string ChecksText(RebarXRead read, string mark)
        {
            read.Findings(mark, out int errors, out int warnings, out bool noZones);
            string words = RebarXResults.ChecksWords(errors, warnings);
            return words.Length == 0 && noZones ? RebarXResults.NoCageYet : words;
        }

        // A pile cap's thickness, and how many rows of Piles stand under it, each name read as the core reads it.
        // A row with its name alone says so and shows nothing else.
        private static FactsBody Cap(RebarXRead read, RowSnapshot row, NumberFormatInfo numbers)
        {
            var schema = RebarXTables.PileCaps;
            string name = RebarXTables.HeaderOf(PileTables.Caps, PileTables.Cap);
            string title = row[name].IsBlank ? "Pile cap" : "Pile cap " + Typed(row[name]);
            if (NamedAlone(schema, row, name)) return Values(title, new List<Fact>());

            var facts = new List<Fact>();
            CellValue thickness = row[RebarXTables.HeaderOf(PileTables.Caps, PileTables.Thickness)];
            if (!thickness.IsBlank)
                facts.Add(new Fact("Thickness", Shown(schema, thickness, PileTables.Thickness, numbers)));
            string mark = PileInput.MarkOf(row[name]);
            string cap = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Cap);
            bool Names(RowSnapshot p) => mark.Length > 0 && PileMarks.Comparer.Equals(PileInput.MarkOf(p[cap]), mark);
            facts.Add(new Fact("Piles", Rows(read, RebarXTables.Piles).Count(Names).ToString(numbers)));
            return Values(title, facts);
        }
    }
}
