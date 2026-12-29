using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>Every departure from the typed steel needs a visible finding on its row or pile type.</summary>
    public class TypedMatchesMadeTests
    {
        private const double Tol = BarCutting.Tolerance;

        /// <summary>Compare the input itself with the lines, stretches and rings made for every vector.</summary>
        [Theory]
        [MemberData(nameof(PileVectorTheories.AllCaseIds), MemberType = typeof(PileVectorTheories))]
        public void Every_difference_is_reported(string id)
        {
            var input = PileVectorTheories.CaseInput(id);
            var schedule = PileSchedule.Build(input);
            var missing = new List<string>();
            double head = input.Preferences.TransverseBelowHead == false ? 0 : PilePreferences.FirstTransverseBelowHead;
            foreach (var type in schedule.Types)
            {
                var visible = schedule.Issues.Where(i => i.Severity == IssueSeverity.Warning || i.Severity == IssueSeverity.Error);
                bool Mine(Issue i) => i.Data.TryGetValue("type", out var mark) && mark == type.Mark;
                bool On(string rule, string table, int row, string column) => visible.Any(i => i.RuleId == rule &&
                    i.Cells.Any(c => c.Table == table && c.Row == row && c.Column == column));
                bool Toe(string part) => visible.Any(i => Mine(i) && i.RuleId == "Z-06" &&
                    (i.Data["part"] == part || i.Data["part"] == "both"));
                void Check(bool ok, string field)
                {
                    if (!ok) missing.Add(type.Mark + " " + field);
                }

                var row = type.Row;
                Check((!row.Piles.HasValue || row.Piles == type.Piles ||
                       On("P-06", PileTables.Types, row.Row, PileTables.PileCount) ||
                       On("V-01", PileTables.Types, row.Row, PileTables.PileCount)) &&
                      type.Bars.All(b => b.Piles == type.Piles && b.Total == (long)b.PerPile * type.Piles) &&
                      (type.Piles != 0 || !type.Bars.Any() || On("P-03", PileTables.Types, row.Row, PileTables.PileCount)),
                      "pile count");

                if (!type.IsBlocked(BarRole.Longitudinal))
                {
                    var bars = type.Lines.SelectMany(l => l.Bars).ToList();
                    Check(bars.Any() && Math.Abs(bars.Max(b => b.To) - row.CageLength) < Tol ||
                          visible.Any(i => Mine(i) && i.RuleId == "Z-01" && i.Data["role"] == "longitudinal"),
                          "cage length");
                    foreach (var z in input.Longitudinal.Where(z => z.Type == type.Mark))
                    {
                        var levels = bars.SelectMany(b => new[] { b.From, b.To }).Where(x => x > z.From && x < z.To)
                            .Concat(new[] { z.From, z.To }).Distinct().OrderBy(x => x).ToArray();
                        // At every level of the zone, each typed bar is there at its typed size. A line can also hold the bar it
                        // laps with, of the zone beside it, but no line is there that was not typed, except those Z-10 counts.
                        bool Matches(double at)
                        {
                            var crossing = type.Lines.Select(l => l.Bars.Where(b => b.From < at && at < b.To).ToList())
                                .Where(line => line.Any()).ToList();
                            int moved = visible.Where(i => Mine(i) && i.RuleId == "Z-10").Sum(i => MovedAcross(i, at));
                            int sized = crossing.Count(line => line.Any(b => b.Bar == z.Bar));
                            return crossing.Count >= z.Count && crossing.Count <= z.Count + moved && sized >= z.Count;
                        }
                        Check(levels.Zip(levels.Skip(1), (a, b) => (a + b) / 2).All(Matches) ||
                              On("Z-04", PileTables.Longitudinal, z.Row, PileTables.Count) ||
                              On("Z-04", PileTables.Longitudinal, z.Row, PileTables.Bar) ||
                              On("V-01", PileTables.Longitudinal, z.Row, PileTables.Count), $"main row {z.Row} count/bar");
                    }
                }

                if (!type.IsBlocked(BarRole.Spiral))
                {
                    foreach (var z in input.Spiral.Where(z => z.Type == type.Mark))
                    {
                        var zone = type.Zones.Single(a => a.Table == PileTables.Spiral && a.Row == z.Row);
                        var stretches = zone.SpiralStretches.Where(s => s.To > 0).ToList();
                        string label = $"spiral row {z.Row} ";
                        if (!stretches.Any())
                        {
                            Check(On("Z-08", PileTables.Spiral, z.Row, PileTables.To), label + "missing");
                            continue;
                        }
                        Check(zone.Placements.Any() && zone.Placements.All(p => p.Bar.Bar == z.Bar), label + "bar");
                        Check(zone.Placements.All(p => Math.Abs(p.Bar.B.Value - z.Pitch) < Tol) ||
                              On("Z-07", PileTables.Spiral, z.Row, PileTables.Pitch), label + "pitch");
                        Check(Math.Abs(stretches.First().From - Math.Max(head, z.From)) < Tol, label + "from");
                        Check(Math.Abs(stretches.Last().To - z.To) < Tol || Toe("spiral"), label + "to");
                    }
                }

                if (type.IsBlocked(BarRole.Ring)) continue;
                var rings = type.Rings.Where(r => !r.Placement.InCap).ToList();
                foreach (var z in input.Rings.Where(z => z.Type == type.Mark))
                {
                    var own = rings.Where(r => r.Placement.Row == z.Row).OrderBy(r => r.At).ToList();
                    string label = $"rings row {z.Row} ";
                    if (!own.Any())
                    {
                        Check(On("Z-05", PileTables.Rings, z.Row, PileTables.To), label + "missing");
                        continue;
                    }
                    Check(own.All(r => r.Bar == z.Bar), label + "bar");
                    double first = Math.Max(head, z.From);
                    // The ring left out at the cage's end (#298): the rings stand where the finding says.
                    Issue end = visible.SingleOrDefault(i => i.RuleId == "Z-13" && i.Cells.Any(c => c.Table == PileTables.Rings && c.Row == z.Row));
                    bool leftOut = end != null;
                    if (leftOut)
                    {
                        Check(Math.Abs(type.Row.CageLength - own.Last().At - double.Parse(end.Data["bottom"], CultureInfo.InvariantCulture)) < Tol, label + "room at the bottom");
                        Check(z.From == 0 == end.Data.ContainsKey("top"), label + "ends named");
                        if (z.From == 0) Check(Math.Abs(own[0].At - double.Parse(end.Data["top"], CultureInfo.InvariantCulture)) < Tol, label + "room at the top");
                    }
                    Check(rings.Any(r => Math.Abs(r.At - first) < Tol) || leftOut && z.From == 0, label + "from");
                    // From the top, the typed Spacing sets the last ring: less than one spacing above the zone's end.
                    double least = input.Preferences.RingDistribution == RingDistribution.FromTop ? z.Spacing : Tol;
                    Check(Math.Abs(own.Last().At - z.To) < least || Toe("rings") || leftOut, label + "to");
                    // A ring on the zone's own top can be the zone above's: the gap below it is still this zone's.
                    var levels = rings.Where(r => r.Placement.Row == z.Row || Math.Abs(r.At - z.From) < Tol).Select(r => r.At).ToList();
                    var steps = levels.Zip(levels.Skip(1), (a, b) => b - a).ToList();
                    // The owner's one exception (#2470): after a gap as typed, a shorter last gap only shows on the drawing.
                    if (steps.Count > 1 && steps.Last() < z.Spacing) steps.RemoveAt(steps.Count - 1);
                    Check(steps.All(g => Math.Abs(g - z.Spacing) < Tol) ||
                          On("Z-09", PileTables.Rings, z.Row, PileTables.Spacing), label + "spacing");
                    double lap = input.Preferences.LapRing;
                    Check(double.IsNaN(lap) || own.All(r => Math.Abs(r.Placement.Bar.B.Value - lap * z.Bar) < Tol) ||
                          visible.Any(i => (Mine(i) && i.RuleId == "K-17" || i.RuleId == "V-01") && i.Cells.Any(c => c.Table == PileTables.Settings &&
                              c.Column == PileTables.LapRing)), label + "lap");
                }
            }
            Assert.True(missing.Count == 0, id + " " + string.Join(", ", missing));
        }

        /// <summary>Count cells identify the run that moved, even where some of the zone still matches.</summary>
        [Theory]
        [InlineData("spacing-lower-cage", "added", 1, "10000", "8800")]
        [InlineData("count-drop-one-lap", "past", 0, "20900", "22300")]
        public void Extensions_mark_the_changed_count(string id, string problem, int row, string typed, string used)
        {
            var issue = Assert.Single(PileVectorTheories.Schedule(id).Issues, i => i.RuleId == "Z-10");
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal(problem, issue.Data["problem"]);
            Assert.Equal(typed, issue.Data["typed1"]);
            Assert.Equal(used, issue.Data["used1"]);
            var cell = Assert.Single(issue.Cells);
            Assert.Equal(PileTables.Longitudinal, cell.Table);
            Assert.Equal(row, cell.Row);
            Assert.Equal(PileTables.Count, cell.Column);
        }

        /// <summary>The bars that Z-10 says are at this level though their own zone is not.</summary>
        private static int MovedAcross(Issue issue, double at)
        {
            double Read(string key, int n) => double.Parse(issue.Data[key + n], System.Globalization.CultureInfo.InvariantCulture);
            return Enumerable.Range(1, int.Parse(issue.Data["zones"]))
                .Where(n => Math.Min(Read("typed", n), Read("used", n)) < at && at < Math.Max(Read("typed", n), Read("used", n)))
                .Sum(n => (int)Read("count", n));
        }
    }
}
