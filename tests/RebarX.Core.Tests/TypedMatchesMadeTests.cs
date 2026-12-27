using System;
using System.Collections.Generic;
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
                        bool Matches(double at)
                        {
                            var crossing = type.Lines.Select(l => l.Bars.Where(b => b.From < at && at < b.To).ToList())
                                .Where(line => line.Any()).ToList();
                            return crossing.Count == z.Count && crossing.All(line => line.All(b => b.Bar == z.Bar));
                        }
                        Check(levels.Zip(levels.Skip(1), (a, b) => (a + b) / 2).Any(Matches) ||
                              On("Z-04", PileTables.Longitudinal, z.Row, PileTables.Count) ||
                              On("Z-04", PileTables.Longitudinal, z.Row, PileTables.Bar) ||
                              On("V-01", PileTables.Longitudinal, z.Row, PileTables.Count) ||
                              visible.Any(i => Mine(i) && i.RuleId == "Z-10" && Enumerable.Range(1, int.Parse(i.Data["zones"]))
                                  .Any(n => Inside(i, n, z))), $"main row {z.Row} count/bar");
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
                    Check(rings.Any(r => Math.Abs(r.At - first) < Tol), label + "from");
                    Check(Math.Abs(own.Last().At - z.To) < Tol || Toe("rings"), label + "to");
                    Check(own.Zip(own.Skip(1), (a, b) => b.At - a.At).All(g => Math.Abs(g - z.Spacing) < Tol) ||
                          On("Z-09", PileTables.Rings, z.Row, PileTables.Spacing), label + "spacing");
                    double lap = input.Preferences.LapRing;
                    Check(double.IsNaN(lap) || own.All(r => Math.Abs(r.Placement.Bar.B.Value - lap * z.Bar) < Tol) ||
                          visible.Any(i => Mine(i) && i.RuleId == "K-17" && i.Cells.Any(c => c.Table == PileTables.Settings &&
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

        private static bool Inside(Issue issue, int n, LongitudinalZoneRow zone)
        {
            double Read(string key) => double.Parse(issue.Data[key + n], System.Globalization.CultureInfo.InvariantCulture);
            return Math.Min(Read("typed"), Read("used")) < zone.To && Math.Max(Read("typed"), Read("used")) > zone.From;
        }
    }
}
