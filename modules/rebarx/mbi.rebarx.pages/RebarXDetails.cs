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
    /// <summary>The selected input row and the core's results for it, in the tables' units.</summary>
    internal static class RebarXDetails
    {
        internal static FactsBody Of(RebarXRead read, string page, PageSelection chosen, NumberFormatInfo numbers)
        {
            bool cage = page == RebarXPages.CagePage, piles = page == RebarXPages.PilesPage;
            if (read != null && chosen?.SheetRow != null)
            {
                string table = chosen.TableId;
                bool zone = table == PileTables.Longitudinal || table == PileTables.Spiral || table == PileTables.Rings;
                if ((cage && zone) || (piles && table == PileTables.Piles))
                {
                    var rows = Rows(read, RebarXTables.Find(table));
                    int i = IndexOf(rows, chosen);
                    if (i >= 0) return cage ? Zone(read, table, i, rows[i], numbers) : Pile(read, rows[i], numbers, chosen.Column);
                }
            }
            if (piles) return Pile(read, null, numbers, chosen?.Column);
            return new FactsBody("Details", new FactSection[0], cage ? "Select a zone to see its numbers here."
                : "Select a zone in Cage or a pile in Piles to see its numbers here.");
        }

        // After rows were added or removed above it, another row stands at the kept place until the window tells the right one (#2627).
        private static int IndexOf(IReadOnlyList<RowSnapshot> rows, PageSelection chosen)
        {
            var same = Enumerable.Range(0, rows.Count).Where(i => string.Equals(rows[i].Key ?? "", chosen.Key ?? "", StringComparison.Ordinal)).ToList();
            int at = same.FindIndex(i => rows[i].SheetRow == chosen.SheetRow);
            return at >= 0 ? same[at] : same.Count == 1 && chosen.Key != null ? same[0] : -1;
        }

        private static IReadOnlyList<RowSnapshot> Rows(RebarXRead read, TableSchema schema) =>
            read.Reads.TryGetValue(schema, out var result) ? result.Snapshot?.Rows ?? new RowSnapshot[0] : new RowSnapshot[0];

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

        private static FactsBody Pile(RebarXRead read, RowSnapshot row, NumberFormatInfo numbers, string column)
        {
            var problems = row == null ? null : read.Reads[RebarXTables.Piles].Snapshot.Problems;
            var guide = new FactSection(null, sketches: PileGuide.Of(row, numbers, problems),
                note: row == null ? "Select a pile to see its numbers here." : null);
            var words = RebarXHelp.EveryColumn(new TablePart(RebarXTables.Piles), column, out _);
            if (row == null) return new FactsBody("Details", new[] { guide, words });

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
            string title = row["Pile"].IsBlank ? "Pile" : "Pile " + Typed(row["Pile"]);
            var values = new FactSection(null, facts, note: facts.Count == 0 ? "This pile has no numbers yet." : null);
            return new FactsBody(title, new[] { guide, values, words });
        }
    }
}
