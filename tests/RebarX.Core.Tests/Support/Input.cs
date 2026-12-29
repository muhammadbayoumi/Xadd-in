using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests.Support
{
    /// <summary>
    /// A valid project to vary: one pile type P1 (1000 mm, cover 75, cage 12 m, 2 piles), 16T20 full length, a T10
    /// spiral at 150 with its end turns, T16 rings at 2.5 m and one at the bottom; two piles listed, each 12 m from cut-off
    /// to toe; laps 40, 60 and 40 bar diameters; 12 m stock bars. It names BS 8666:2005, as <see cref="With"/> does: the
    /// suite's ring lengths were worked out under it, so they hold a 2005 project to the schedule it had before a new
    /// project moved to 2020 (#1555). EditionTests holds 2020. Its crane lifts any cage, so each pile is one cage and its laps
    /// and turns are the ones the suite's other rules ask for; CageTests and the vectors hold the split (#1222).
    /// </summary>
    internal sealed class Input
    {
        public PilePreferences Preferences = new PilePreferences(12000, 40, 60, 40, 100, barShapeReference: BarShapeReference.Bs8666Of2005,
                                                                   maxLiftedCageLength: AnyCage, bottomCover: 75);

        /// <summary>A crane that lifts every cage: the longest RebarX takes.</summary>
        public const double AnyCage = PileTables.MaxCageLength;

        public List<PileTypeRow> Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 12000, 2) };

        public List<LongitudinalZoneRow> Longitudinal = new List<LongitudinalZoneRow>
        {
            new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20),
        };

        public List<SpiralZoneRow> Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) };

        public List<RingZoneRow> Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) };

        public List<PileRow> Piles = new List<PileRow>
        {
            // Their toes are 75 below the 12 m cage, so its last ring and turn stand at its end; HeadRuleTests holds the rule (#1561).
            new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -14.575),
            new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.575),
        };

        /// <summary>The same with its cage on the toe and no bottom cover, for the tests of levels and lengths: its last ring and turn rise 75, Z-06 (#1561).</summary>
        public static Input OnItsToe()
        {
            var input = new Input { Preferences = new PilePreferences(12000, 40, 60, 40, 100, barShapeReference: BarShapeReference.Bs8666Of2005, maxLiftedCageLength: AnyCage) };
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -14.5);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.5);
            return input;
        }

        /// <summary>The pile caps table (#788): none, so no pile stands under a cap.</summary>
        public List<PileCapRow> Caps = new List<PileCapRow>();

        /// <summary>Builds the schedule, and holds it to the invariants every schedule obeys.</summary>
        public PileSchedule Build()
        {
            PileSchedule schedule = PileSchedule.Build(new PileProject(Preferences, Types, Longitudinal, Spiral, Rings, Piles, Caps));
            Expect.Consistent(schedule);
            return schedule;
        }

        public static PilePreferences With(double stock = 12000, double lapLong = 40, double lapSpiral = 60,
                                        double lapRing = 40, double minimum = 100,
                                        BarPastSizeChange pastSize = BarPastSizeChange.Larger,
                                        AddedBarsStart addedStart = AddedBarsStart.OneLapAbove,
                                        LapClearSpacing lapSpacing = LapClearSpacing.PairAsOneBar,
                                        RingDistribution rings = RingDistribution.FromTopWithBottomRing,
                                        SpiralEndTurns endTurns = SpiralEndTurns.OneAndAHalf,
                                        bool? roundAsCode = PilePreferences.DefaultRoundAsCode,
                                        BarShapeReference shapes = BarShapeReference.Bs8666Of2005,
                                        KeyPlanPiles keyPlan = KeyPlanPiles.Type, double projection = 0,
                                        double embedment = double.NaN,
                                        BarsPastZoneChange pastChange = BarsPastZoneChange.None,
                                        double pastChangeLength = double.NaN,
                                        BundleLapStagger stagger = BundleLapStagger.OnePointThreeLaps,
                                        string steel = null, string concrete = null, double lifted = AnyCage, bool showLapSections = PilePreferences.DefaultShowLapSections)
        {
            return new PilePreferences(stock, lapLong, lapSpiral, lapRing, minimum, pastSize, addedStart, lapSpacing,
                                    rings, endTurns, roundAsCode, shapes, keyPlan, projection: projection, embedment: embedment,
                                    barsPastZoneChange: pastChange, barsPastZoneChangeLength: pastChangeLength,
                                    bundleLapStagger: stagger, steelGrade: steel, concreteGrade: concrete, maxLiftedCageLength: lifted, bottomCover: 75, showLapSections: showLapSections);
        }

        /// <summary>P1's longitudinal zones, each (from, to, count, bar), in place of the one full-length zone.</summary>
        public Input WithLongitudinal(params double[] zones)
        {
            Longitudinal.Clear();
            for (int i = 0; i < zones.Length / 4; i++)
                Longitudinal.Add(new LongitudinalZoneRow(i, "P1", zones[4 * i], zones[4 * i + 1], zones[4 * i + 2], zones[4 * i + 3]));
            return this;
        }
    }

    internal static class Expect
    {
        /// <summary>The one issue of a rule, which must be the only one of it.</summary>
        public static Issue Single(PileSchedule schedule, string rule)
        {
            var found = schedule.Issues.Where(i => i.RuleId == rule).ToList();
            Assert.True(found.Count == 1, "Expected one " + rule + ", found " + found.Count + ": " + Describe(schedule));
            return found[0];
        }

        /// <summary>
        /// No issue other than those of <paramref name="rules"/>.
        /// The detailing checks, D-01 to D-08 (#1522), are set aside: the
        /// piles of the other rules are drawn small or thin on purpose, and DetailingRulesTests and the vectors hold the checks.
        /// </summary>
        public static void Only(PileSchedule schedule, params string[] rules)
        {
            var other = schedule.Issues.Where(i => !rules.Contains(i.RuleId) && !i.RuleId.StartsWith("D-", StringComparison.Ordinal)).ToList();
            Assert.True(other.Count == 0, "Unexpected issues: " + Describe(schedule));
        }

        /// <summary>
        /// The one V-01 of a value replaced (#1839): a Warning on <paramref name="field"/> with the value typed and the one
        /// used, which leaves nothing out.
        /// </summary>
        public static Issue Replaced(PileSchedule schedule, string field, string typed, string used)
        {
            Issue issue = Single(schedule, PileRules.ValueImpossible);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal((field, typed, used), (issue.Data["field"], issue.Data["value"], issue.Data["used"]));
            Assert.Empty(issue.Blocks);
            Assert.True(schedule.IsComplete, Describe(schedule));
            return issue;
        }

        /// <summary>
        /// The schedule is <paramref name="expected"/>, built from the values used (#1839): the same types, with the same bars,
        /// and the same issues but V-01 and <paramref name="rule"/>, which tell of the values replaced.
        /// </summary>
        public static void BuiltAs(PileSchedule expected, PileSchedule schedule, string rule = null)
        {
            string Bar(ScheduleBar b) => string.Join(" | ", b.Mark, b.Role, b.ShapeCode, b.ShapeReference, b.Bar, b.Length, b.PerPile,
                                                     b.Total, b.A, b.B, b.C);
            string Place(BarPlacement p) => string.Join(" | ", p.Mark, p.PerPile, p.From, p.To, p.Run, p.Table, p.Row);
            string Text(Issue i) => i.RuleId + " " + i.Severity + " {" + string.Join(", ", i.Data.Select(d => d.Key + "=" + d.Value)) + "}";
            IEnumerable<string> Others(PileSchedule s) =>
                s.Issues.Where(i => i.RuleId != PileRules.ValueImpossible && i.RuleId != rule).Select(Text);

            Assert.Equal(expected.Types.Select(t => t.Mark), schedule.Types.Select(t => t.Mark));
            Assert.All(expected.Types, t => Assert.NotEmpty(t.Bars));
            Assert.Equal(expected.Types.SelectMany(t => t.Bars).Select(Bar), schedule.Types.SelectMany(t => t.Bars).Select(Bar));
            Assert.Equal(expected.Types.SelectMany(t => t.Placements).Select(Place), schedule.Types.SelectMany(t => t.Placements).Select(Place));
            Assert.Equal(Others(expected), Others(schedule));
        }

        /// <summary>
        /// The schedule obeys its issues: each type stops exactly the bar types its issues leave out, by its mark or for
        /// every type; a stopped bar type has no bars; every bar carries its type's number of piles; and each pile belongs
        /// to the scheduled type it names, or to none. The key plan is drawn for every type unless an Error blocks it.
        /// </summary>
        public static void Consistent(PileSchedule schedule)
        {
            foreach (PileTypeSchedule type in schedule.Types)
            {
                var stopped = schedule.Issues.SelectMany(i => i.Blocks)
                                             .Where(k => k.Subject == null || k.Subject == type.Mark)
                                             .Where(k => k.Kind != OutputKind.KeyPlan)
                                             .Select(k => Role(k.Kind))
                                             .Distinct().OrderBy(r => r).ToList();
                Assert.True(stopped.SequenceEqual(type.Blocked),
                            type.Mark + ": the issues stop [" + string.Join(", ", stopped) + "], the schedule stops ["
                            + string.Join(", ", type.Blocked) + "]: " + Describe(schedule));
                foreach (BarRole role in type.Blocked)
                    Assert.True(type.Bars.All(b => b.Role != role), type.Mark + ": the stopped " + role + " bars are listed.");
                Assert.True(type.Bars.All(b => b.Piles == type.Piles && b.Total == (long)b.PerPile * type.Piles),
                            type.Mark + ": a bar does not carry the type's " + type.Piles + " piles.");
                bool planBlocked = schedule.Issues.Any(i => i.Blocks.Any(k => k.Kind == OutputKind.KeyPlan
                                                                              && (k.Subject == null || k.Subject == type.Mark)));
                Assert.True(planBlocked == (schedule.KeyPlan(type) == null),
                            type.Mark + ": the key plan is " + (planBlocked ? "blocked but drawn." : "not blocked but not drawn."));
                ZonesAgree(schedule, type);
            }
            foreach (SchedulePile pile in schedule.Piles)
            {
                PileTypeSchedule named = schedule.Types.SingleOrDefault(
                    t => string.Equals(t.Mark, (pile.Row.Type ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                Assert.True((named == null ? null : named.Mark) == pile.TypeMark,
                            "Pile " + pile.Row.Mark + " of type '" + pile.Row.Type + "' belongs to " + (pile.TypeMark ?? "none") + ".");
            }
        }

        /// <summary>
        /// The zones' results (#1422): one for each zone row, in the order of the zone lists, each naming its table and row;
        /// only a longitudinal zone of 2 bars or more has a clear spacing, and only a spiral zone turns and a length, every
        /// spiral zone when the spiral is not stopped and none when it is, both 0, with no bar, where the zone ends at or above
        /// the first turn's level; stopped longitudinal bars have no clear spacing;
        /// and S-01 warns a zone whose bars are not stopped on the very clear spacing the zone carries.
        /// </summary>
        private static void ZonesAgree(PileSchedule schedule, PileTypeSchedule type)
        {
            var rows = type.LongitudinalZones.Select(z => (Table: PileTables.Longitudinal, Zone: (PileZoneRow)z))
                .Concat(type.SpiralZones.Select(z => (Table: PileTables.Spiral, Zone: (PileZoneRow)z)))
                .Concat(type.RingZones.Select(z => (Table: PileTables.Rings, Zone: (PileZoneRow)z)))
                .ToList();
            Assert.True(rows.Count == type.Zones.Count,
                        type.Mark + ": " + rows.Count + " zone rows, but " + type.Zones.Count + " zones with results.");
            for (int i = 0; i < rows.Count; i++)
            {
                CageZone zone = type.Zones[i];
                PileZoneRow row = rows[i].Zone;
                string where = type.Mark + ", zone " + i + " (" + zone.Table + " row " + zone.Row + ")";
                Assert.True(zone.Table == rows[i].Table && zone.Row == row.Row && zone.From.Equals(row.From) && zone.To.Equals(row.To),
                            where + " is not " + rows[i].Table + " row " + row.Row + ", " + row.From + " to " + row.To + ".");
                bool spiral = rows[i].Table == PileTables.Spiral;
                var longitudinal = row as LongitudinalZoneRow;
                Assert.True(zone.ClearSpacing == null
                            || (longitudinal != null && longitudinal.Count >= 2 && !type.IsBlocked(BarRole.Longitudinal)
                                && !double.IsNaN(zone.ClearSpacing.Value)),
                            where + " has a clear spacing of " + zone.ClearSpacing + ".");
                bool helix = spiral && !type.IsBlocked(BarRole.Spiral);
                Assert.True(helix == zone.Turns.HasValue && helix == zone.SpiralLength.HasValue,
                            where + ": turns " + zone.Turns + ", length " + zone.SpiralLength + ".");
                // Z-06 gives the lowest level a turn may stand at, where the cage goes below it (#1561).
                Issue end = schedule.Issues.FirstOrDefault(x => x.RuleId == PileRules.TransverseAboveToe && x.Data["type"] == type.Mark);
                double first = schedule.Preferences.TransverseBelowHead == false ? 0 : PilePreferences.FirstTransverseBelowHead;
                bool wound = row.To > first + BarCutting.Tolerance
                             && (end == null || rows.Any(r => r.Table == PileTables.Spiral && r.Zone.To > type.Row.CageLength + BarCutting.Tolerance)     // made as typed
                                 || Math.Max(first, row.From) < double.Parse(end.Data["last"], CultureInfo.InvariantCulture) - BarCutting.Tolerance);
                Assert.True(!helix || (wound ? zone.Turns.Value > 0 && zone.SpiralLength.Value > 0
                                             : zone.Turns.Value == 0 && zone.SpiralLength.Value == 0 && zone.Marks.Count == 0),
                            where + ": turns " + zone.Turns + ", length " + zone.SpiralLength + ".");
            }
            // Check Z-09 independently: a gap wider than typed, or no gap as typed. A shorter last gap alone stays silent (#2470).
            var changed = new List<int>();
            foreach (var zone in type.RingZones)
            {
                var levels = type.Rings.Where(r => !r.Placement.InCap && (r.Placement.Row == zone.Row || Math.Abs(r.At - zone.From) <= BarCutting.Tolerance))
                    .Select(r => r.At).OrderBy(at => at).ToList();
                var steps = levels.Zip(levels.Skip(1), (a, b) => b - a).ToList();
                if (steps.Any(g => g > zone.Spacing + BarCutting.Tolerance)
                    || steps.Count > 0 && steps.All(g => Math.Abs(g - zone.Spacing) > BarCutting.Tolerance))
                    changed.Add(zone.Row);
            }
            var gaps = schedule.Issues.Where(i => i.RuleId == PileRules.RingGapsDiffer && i.Data["type"] == type.Mark).ToList();
            Assert.Equal(changed.Count == 0 ? 0 : 1, gaps.Count);
            if (changed.Count > 0)
            {
                Assert.Equal(IssueSeverity.Warning, gaps[0].Severity);
                Assert.Equal(changed.Count, gaps[0].Cells.Count);
                for (int i = 0; i < changed.Count; i++) Cell(gaps[0].Cells[i], PileTables.Rings, changed[i], PileTables.Spacing);
            }
            foreach (Issue issue in schedule.Issues.Where(i => i.RuleId == PileRules.BarsOutsideZone && i.Data["type"] == type.Mark))
            {
                Assert.Equal(IssueSeverity.Warning, issue.Severity);
                // One cell a zone, though two groups of its bars can each have an entry (#2191).
                List<double> levels = Enumerable.Range(1, (int)Number(issue, "zones"))
                    .Select(i => Number(issue, "typed" + i.ToString(CultureInfo.InvariantCulture))).Distinct().ToList();
                Assert.Equal(levels.Count, issue.Cells.Count);
                for (int i = 0; i < issue.Cells.Count; i++)
                {
                    double typed = levels[i];
                    string problem = issue.Data["problem"];
                    var zone = type.LongitudinalZones.Single(z => (problem == "added" || problem == "lapAbove" ? z.From : z.To) == typed);
                    Cell(issue.Cells[i], PileTables.Longitudinal, zone.Row,
                        problem.StartsWith("lap", StringComparison.Ordinal) ? PileTables.To : PileTables.Count);
                }
            }
            // The model gives each affected spiral zone's typed bounds. Check the source cells against those same rows.
            foreach (Issue issue in schedule.Issues.Where(i => (i.RuleId == PileRules.SpiralPitchRounded || i.RuleId == PileRules.EmptySpiralZone)
                                                               && i.Data["type"] == type.Mark))
            {
                Assert.Equal(Number(issue, "zones"), (double)issue.Cells.Count);
                for (int i = 0; i < issue.Cells.Count; i++)
                {
                    string n = (i + 1).ToString(CultureInfo.InvariantCulture);
                    SpiralZoneRow row = type.SpiralZones.Single(z => z.From == Number(issue, "from" + n) && z.To == Number(issue, "to" + n));
                    Cell(issue.Cells[i], PileTables.Spiral, row.Row, issue.RuleId == PileRules.SpiralPitchRounded ? PileTables.Pitch : PileTables.To);
                }
            }
            if (type.IsBlocked(BarRole.Longitudinal)) return;
            foreach (Issue issue in schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing && !i.Data.ContainsKey("lap")
                                                               && i.Data["type"] == type.Mark))
            {
                double from = Number(issue, "from"), to = Number(issue, "to");
                CageZone zone = type.Zones.Single(z => z.Table == PileTables.Longitudinal && z.Row == issue.Cells[0].Row
                                                       && z.From <= from && from < to && to <= z.To);
                // A bundle change or an early start can put the tightest gap on only part of this zone.
                if (zone.From != from || zone.To != to)
                {
                    double at = (from + to) / 2;
                    int actual = type.Lines.SelectMany(l => l.Bars).Count(b => b.From < at && at < b.To);
                    Assert.Equal(Number(issue, "count"), (double)actual);
                    // A lap can also leave the zone's own count on only part of the zone (#2280).
                    var bars = type.Lines.SelectMany(l => l.Bars);
                    if (from != zone.From) Assert.Contains(bars, b => b.From == from || b.To == from);
                    if (to != zone.To) Assert.Contains(bars, b => b.From == to || b.To == to);
                }
                Assert.True(zone.ClearSpacing == Number(issue, "clear"),
                            type.Mark + ": S-01 warns at " + issue.Data["clear"] + " mm, the zone carries " + zone.ClearSpacing + ".");
            }
        }

        private static double Number(Issue issue, string key)
        {
            return double.Parse(issue.Data[key], CultureInfo.InvariantCulture);
        }

        private static BarRole Role(OutputKind kind)
        {
            if (kind == OutputKind.LongitudinalBars) return BarRole.Longitudinal;
            if (kind == OutputKind.SpiralBars) return BarRole.Spiral;
            return BarRole.Ring;
        }

        public static string Describe(PileSchedule schedule)
        {
            return string.Join("; ", schedule.Issues.Select(i => i.RuleId + " " + i.Severity + " {"
                + string.Join(", ", i.Data.Select(d => d.Key + "=" + d.Value)) + "}"));
        }

        public static PileTypeSchedule Type(PileSchedule schedule, string mark)
        {
            PileTypeSchedule type = schedule.Types.SingleOrDefault(t => t.Mark == mark);
            Assert.True(type != null, "No pile type " + mark + " in the schedule.");
            return type;
        }

        public static IEnumerable<ScheduleBar> Bars(PileTypeSchedule type, BarRole role)
        {
            return type.Bars.Where(b => b.Role == role);
        }

        /// <summary>Where the type's bars of a role stand (#1459).</summary>
        public static IEnumerable<BarPlacement> Placed(PileTypeSchedule type, BarRole role) => type.Placements.Where(p => p.Role == role);

        public static void Blocks(Issue issue, params (OutputKind Kind, string Subject)[] keys)
        {
            var actual = issue.Blocks.Select(b => (b.Kind, b.Subject)).OrderBy(k => k.Kind).ThenBy(k => k.Subject).ToList();
            var expected = keys.OrderBy(k => k.Kind).ThenBy(k => k.Subject).ToList();
            Assert.Equal(expected, actual);
        }

        public static void Cell(SourceRef cell, string table, int row, string column)
        {
            Assert.Equal(table, cell.Table);
            Assert.Equal(row, cell.Row);
            Assert.Equal(column, cell.Column);
        }
    }
}
