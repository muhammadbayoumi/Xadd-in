using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui.drawing
{
    internal sealed partial class PileLayout
    {
        internal List<Finding> Warnings { get; } = new List<Finding>();

        // The warning of the piles with no place, without one row; null where no other is left.
        private Func<PileRow, Finding> positionWithout;

        /// <summary>
        /// The warnings while a new row is typed: a place that is not typed yet is not missed until the row is left
        /// (<see cref="TypedRow"/>), and one typed wrong is told as in any row.
        /// </summary>
        internal IEnumerable<Finding> WarningsWhile(TypedRow typed)
        {
            if (positionWithout == null || typed?.TableId != PileTables.Piles) return Warnings;
            bool Fine(double? value) => value == null || Math.Abs(value.Value) <= SitePlan.MostPlace;
            var row = input.Project.Piles.FirstOrDefault(p => (p.X == null || p.Y == null) && Fine(p.X) && Fine(p.Y) &&
                input.Find(new SourceRef(PileTables.Piles, p.Row, null)).SheetRow == typed.SheetRow);
            return row == null ? Warnings : Warnings.Select(w => w.RuleId == "Layout position" ? positionWithout(row) : w).Where(w => w != null);
        }

        private void Check(List<PlanLeftOut> omitted, List<PileRow> hidden, PileSchedule schedule)
        {
            string Name(PileRow p) => string.IsNullOrWhiteSpace(p.Mark)
                ? "row " + N(input.Find(new SourceRef(PileTables.Piles, p.Row, null)).SheetRow) : p.Mark;
            void Warn(string rule, string text, string advice, IEnumerable<PileRow> rows, params string[] fields) =>
                Warnings.Add(Warning(rule, text, advice, rows, fields));
            Finding Warning(string rule, string text, string advice, IEnumerable<PileRow> rows, params string[] fields)
            {
                if (fields.Length == 0) fields = new[] { PileTables.X, PileTables.Y };
                bool Applies(PileRow row, string field) =>
                    rule == "precision" ? Rounded(field == PileTables.X ? row.X : row.Y) :
                    rule == "levels" ? Rounded(field == PileTables.CutOff ? row.CutOff : row.Toe) : true;
                var cells = rows.Take(3).SelectMany(row => fields.Where(f => Applies(row, f))
                    .Select(field => input.Find(new SourceRef(PileTables.Piles, row.Row, field))))
                    .Where(c => c != null && !string.IsNullOrEmpty(c.Key))
                    .Select(c => TableEntities.Cell(c.TableId, c.Key, c.Header)).Distinct().ToArray();
                return new Finding("Layout " + rule, Severity.Warning, text, advice, null, cells, null, null);
            }
            string Names(List<PileRow> rows) => string.Join(", ", rows.Take(3).Select(Name)) +
                (rows.Count > 3 ? " and " + N(rows.Count - 3) + " more" : "");
            const string check = "Check Easting and Northing in Piles.";
            PileRow Farthest()
            {
                double x = places.Average(p => p.X), y = places.Average(p => p.Y);
                int far = Enumerable.Range(0, places.Count).OrderByDescending(i =>
                    Math.Pow(places[i].X - x, 2) + Math.Pow(places[i].Y - y, 2)).First();
                return piles[far].Row;
            }
            if (piles.Count == 0)
            {
                var refused = omitted.Where(p => Typed(p.Pile)).ToList();
                Finding NoPlan(List<PlanLeftOut> left) => left.Count == 0 ? null : Warning("position",
                    "No pile layout plan: " + Names(left.Select(p => p.Pile).ToList()) + ".",
                    string.Join(". ", left.Select(p => SitePlan.ReasonText(p.Reason)).Distinct()) + ". " + check, left.Select(p => p.Pile));
                positionWithout = row => NoPlan(refused.Where(p => p.Pile != row).ToList());
                Warnings.Add(NoPlan(refused));
                return;
            }
            if (plan == null)
            {
                var far = Farthest();
                Warn("scale", "No pile layout plan: the site needs a scale smaller than 1:1000000000. " +
                    Name(far) + " is farthest from the group.", check, new[] { far });
                return;
            }
            foreach (var row in shortened.Distinct())
                Warn("text", "Name shortened in the coordinate table for " + Name(row) + ".",
                    "The pile or type name is too wide at 2.5 mm. See Piles for the full name.", new[] { row }, PileTables.Pile, PileTables.Type);
            foreach (var type in input.Project.Types.Where(t => Rounded(t.Diameter) && counts.ContainsKey(PileMarks.Normalize(t.Mark)) && Diameter(t.Mark).HasValue))
            {
                var cell = input.Find(new SourceRef(PileTables.Types, type.Row, PileTables.Diameter));
                var subjects = cell == null || string.IsNullOrEmpty(cell.Key) ? Array.Empty<EntityRef>() :
                    new[] { TableEntities.Cell(cell.TableId, cell.Key, cell.Header) };
                Warnings.Add(new Finding("Layout diameter precision", Severity.Warning, "Diameter rounded on the sheet for " + type.Mark + ".",
                    "The key and table print diameters in mm to three decimals.", null, subjects, null, null));
            }
            var missing = omitted.Select(o => o.Pile).ToList();
            // Only disclosures the user actually sees can replace a layout warning.
            var shown = schedule == null ? Array.Empty<Issue>() : input.Warnings.Shown(schedule.Issues).ToArray();
            var counted = new HashSet<string>(shown.Where(i => i.RuleId == PileRules.PileCountDiffers)
                .Select(i => i.Data["type"]), PileMarks.Comparer);
            var uncovered = missing.Where(p => p.HasCoordinates || !counted.Contains(PileMarks.Normalize(p.Type ?? ""))).ToList();
            Finding NotOnPlan(List<PileRow> left) => left.Count == 0 ? null : Warning("position", "Not on the pile layout plan: " + Names(left) + ".",
                "Fill in or correct Easting and Northing in Piles. Both must be numbers within 100 000 000 m of zero.", left);
            positionWithout = row => NotOnPlan(uncovered.Where(p => p != row).ToList());
            if (uncovered.Count > 0) Warnings.Add(NotOnPlan(uncovered));
            // A formula's result misses its decimals by far less than a typed digit does: 674127.55 as 674127.54999999993.
            bool Rounded(double? value) => value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value) &&
                Math.Abs(Math.Round(value.Value, 3) - value.Value) > 1e-6;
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
            else
            {
                var stops = Stops(RebarXSheet2.BlocksColumn(size).Width);
                foreach (string type in types.Where(t => FitName(t, stops.Diameter - stops.Name - 2, out _) != t))
                    Warn("key text", "Type name shortened in the key: " + type + ".",
                        "The type name is too wide at 2.5 mm. See Type in Piles.",
                        input.Project.Piles.Where(p => PileMarks.Comparer.Equals(PileMarks.Normalize(p.Type), type)), PileTables.Type);
            }
            var overlap = new HashSet<int>();
            // Sweep on the longer axis. Once even the largest neighbour is out of reach, stop.
            var bounds = mbi.platform.drawing.Bounds.Of(places);
            bool east = bounds.Width >= bounds.Height;
            double Axis(int i) => east ? places[i].X : places[i].Y;
            // The largest circle covers all smaller ones at its centre. Every member
            // of a coincident group already belongs in the warning.
            var centres = new Dictionary<(double, double), int>();
            for (int i = 0; i < places.Count; i++)
            {
                var key = (places[i].X, places[i].Y);
                if (centres.TryGetValue(key, out int previous))
                {
                    overlap.Add(previous);
                    overlap.Add(i);
                    if (radii[previous] >= radii[i]) continue;
                }
                centres[key] = i;
            }
            var order = centres.Values.OrderBy(Axis).ToArray();
            // Subtracting survey coordinates loses a few units in the last place.
            // Allow four double roundoff units at this site's largest coordinate.
            double tolerance = 4 * 2.220446049250313e-16 * Math.Max(1, Math.Max(
                Math.Abs(origin.X) + bounds.Width, Math.Abs(origin.Y) + bounds.Height));
            double largest = radii.Max();
            for (int a = 0; a < order.Length; a++)
            for (int b = a - 1; b >= 0; b--)
            {
                int i = order[a], j = order[b];
                if (Axis(i) - Axis(j) > radii[i] + largest) break;
                var delta = places[i].RelativeTo(places[j]);
                double distance = delta.X * delta.X + delta.Y * delta.Y;
                double reach = Math.Max(0, radii[i] + radii[j] - tolerance);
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
                var row = Farthest();
                Warn("scale", "At " + Scale + " some piles print under 1 mm across. " + Name(row) +
                    " is farthest from the group.", check, new[] { row });
            }
        }
    }
}
