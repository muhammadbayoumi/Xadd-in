using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.validation;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    internal sealed partial class PileLayout
    {
        internal List<Finding> Warnings { get; } = new List<Finding>();

        private void Check(List<PlanLeftOut> omitted, List<PileRow> hidden, PileSchedule schedule)
        {
            string Name(PileRow p) => string.IsNullOrWhiteSpace(p.Mark)
                ? "row " + N(input.Find(new SourceRef(PileTables.Piles, p.Row, null)).SheetRow) : p.Mark;
            void Warn(string rule, string text, string advice, IEnumerable<PileRow> rows, params string[] fields)
            {
                if (fields.Length == 0) fields = new[] { PileTables.X, PileTables.Y };
                var cells = rows.Take(3).SelectMany(row => fields
                    .Select(field => input.Find(new SourceRef(PileTables.Piles, row.Row, field))))
                    .Where(c => c != null && !string.IsNullOrEmpty(c.Key))
                    .Select(c => TableEntities.Cell(c.TableId, c.Key, c.Header)).Distinct().ToArray();
                Warnings.Add(new Finding("Layout " + rule, Severity.Warning, text, advice, null, cells, null, null));
            }
            string Names(List<PileRow> rows) => string.Join(", ", rows.Take(3).Select(Name)) +
                (rows.Count > 3 ? " and " + N(rows.Count - 3) + " more" : "");
            const string check = "Check Easting and Northing in Piles.";
            var missing = omitted.Select(o => o.Pile).ToList();
            // Only disclosures the user actually sees can replace a layout warning.
            var shown = schedule == null ? Array.Empty<Issue>() : input.Warnings.Shown(schedule.Issues).ToArray();
            var counted = new HashSet<string>(shown.Where(i => i.RuleId == PileRules.PileCountDiffers)
                .Select(i => i.Data["type"]), PileMarks.Comparer);
            var uncovered = missing.Where(p => p.HasCoordinates || !counted.Contains(PileMarks.Normalize(p.Type ?? ""))).ToList();
            if (uncovered.Count > 0)
                Warn("position", "Not on the pile layout plan: " + Names(uncovered) + ".",
                    "Fill in or correct Easting and Northing in Piles. Both must be numbers within 100 000 000 m of zero.", uncovered);
            bool Rounded(double? value) => value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value) && Math.Round(value.Value, 3) != value.Value;
            var rounded = piles.Select(p => p.Row).Concat(missing).Where(p => Rounded(p.X) || Rounded(p.Y)).ToList();
            if (rounded.Count > 0)
                Warn("precision", "Coordinates rounded on the sheet for " + Names(rounded) + ".",
                    "The table prints metres to three decimals. The plan keeps the entered coordinates.", rounded);
            var levels = piles.Select(p => p.Row).Concat(missing).Where(p => Rounded(p.CutOff) || Rounded(p.Toe)).ToList();
            if (levels.Count > 0)
                Warn("levels", "Levels rounded on the sheet for " + Names(levels) + ".",
                    "The table prints cut-off and toe levels in metres to three decimals.", levels, PileTables.CutOff, PileTables.Toe);
            var radii = piles.Select(p => (Diameter(p.Row.Type) ?? 0) / 2000).ToArray();
            var unknown = piles.Where((p, i) => radii[i] == 0).Select(p => p.Row).ToList();
            if (unknown.Count > 0)
            {
                var absent = new HashSet<int>(shown.Where(i => i.RuleId == PileRules.UnknownType)
                    .SelectMany(i => i.Cells).Where(c => c.Table == PileTables.Piles).Select(c => c.Row));
                var invalid = new HashSet<string>(shown.Where(i => i.RuleId == PileRules.ValueImpossible &&
                    i.Cells.Any(c => c.Table == PileTables.Types && c.Column == PileTables.Diameter) && i.Data.ContainsKey("type"))
                    .Select(i => i.Data["type"]), PileMarks.Comparer);
                unknown.RemoveAll(p => absent.Contains(p.Row) || invalid.Contains(PileMarks.Normalize(p.Type ?? "")));
            }
            if (unknown.Count > 0)
                Warn("diameter", "Only the centre is shown for " + Names(unknown) + ".",
                    "Check Type in Piles and Diameter in Pile types.", unknown, PileTables.Type);
            if (CompactHeight + mbi.platform.drawing.SheetBlockContent.IsoTitleBlockHeightMm() > RebarXSheet2.BlocksColumn(size).Height)
                Warn("key", "The pile types do not fit in the column.", "Use the coordinate table for types and diameters.", Array.Empty<PileRow>());
            var overlap = new HashSet<int>();
            // Sweep on the longer axis. Once even the largest neighbour is out of reach, stop.
            var bounds = mbi.platform.drawing.Bounds.Of(places);
            bool east = bounds.Width >= bounds.Height;
            double Axis(int i) => east ? places[i].X : places[i].Y;
            var order = Enumerable.Range(0, places.Count).OrderBy(Axis).ToArray();
            double largest = radii.Max();
            for (int a = 0; a < order.Length; a++)
            for (int b = a - 1; b >= 0; b--)
            {
                int i = order[a], j = order[b];
                if (Axis(i) - Axis(j) > radii[i] + largest) break;
                var delta = places[i].RelativeTo(places[j]);
                double distance = delta.X * delta.X + delta.Y * delta.Y;
                double reach = radii[i] + radii[j];
                if (distance > 0 && distance >= reach * reach) continue;
                overlap.Add(i);
                overlap.Add(j);
            }
            var clashes = overlap.OrderBy(i => i).Select(i => piles[i].Row).ToList();
            if (clashes.Count > 0)
                Warn("overlap", "Pile centres coincide or piles overlap: " + Names(clashes) + ".", check, clashes);
            if (hidden.Count > 0)
                Warn("names", Counts.Of(hidden.Count, "pile name") + (hidden.Count == 1 ? " has" : " have") +
                    " no clear space on the plan: " + Names(hidden) + ".", "Use the coordinate table for the full list.", hidden, PileTables.Pile);
            // A diameter under one paper millimetre leaves at most two outline strokes.
            if (places.Count > 1 && radii.Any(r => r > 0 && 2 * r * plan.Transform.Scale < 1))
            {
                double x = places.Average(p => p.X), y = places.Average(p => p.Y);
                int far = Enumerable.Range(0, places.Count).OrderByDescending(i =>
                    Math.Pow(places[i].X - x, 2) + Math.Pow(places[i].Y - y, 2)).First();
                var row = piles[far].Row;
                Warn("scale", "At " + Scale + " some piles print under 1 mm across. " + Name(row) +
                    " is farthest from the group.", check, new[] { row });
            }
        }
    }
}
