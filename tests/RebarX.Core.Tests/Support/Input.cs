using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests.Support
{
    /// <summary>
    /// A valid project to vary: one pile type P1 (1000 mm, cover 75, cage 12 m, 2 piles), 16T20 full length, a T10
    /// spiral at 150 with its end turns, T16 rings at 2.5 m and one at the bottom; two piles listed, each 12 m from cut-off
    /// to toe; laps 40, 60 and 40 bar diameters; 12 m stock bars.
    /// </summary>
    internal sealed class Input
    {
        public PilePreferences Preferences = new PilePreferences(12000, 40, 60, 40, 100);

        public List<PileTypeRow> Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 12000, 2) };

        public List<LongitudinalZoneRow> Longitudinal = new List<LongitudinalZoneRow>
        {
            new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20),
        };

        public List<SpiralZoneRow> Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) };

        public List<RingZoneRow> Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) };

        public List<PileRow> Piles = new List<PileRow>
        {
            new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -14.5),
            new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.5),
        };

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
                                        SizeChangeLapBar lapBar = SizeChangeLapBar.Larger,
                                        SizeChangeLapPosition lapPosition = SizeChangeLapPosition.UpperBarsRunDown,
                                        AddedBarsStart addedStart = AddedBarsStart.OneLapAbove,
                                        LapClearSpacing lapSpacing = LapClearSpacing.PairAsOneBar,
                                        RingDistribution rings = RingDistribution.FromTopWithBottomRing,
                                        SpiralEndTurns endTurns = SpiralEndTurns.OneAndAHalf,
                                        CutLengthRounding rounding = CutLengthRounding.TwentyFiveMm,
                                        BarShapeReference shapes = BarShapeReference.Bs8666Of2005,
                                        KeyPlanPiles keyPlan = KeyPlanPiles.Type, double projection = double.NaN,
                                        double embedment = double.NaN)
        {
            return new PilePreferences(stock, lapLong, lapSpiral, lapRing, minimum, lapBar, lapPosition, addedStart, lapSpacing,
                                    rings, endTurns, rounding, shapes, keyPlan, projection: projection, embedment: embedment);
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

        /// <summary>No issue other than those of <paramref name="rules"/>.</summary>
        public static void Only(PileSchedule schedule, params string[] rules)
        {
            var other = schedule.Issues.Where(i => !rules.Contains(i.RuleId)).ToList();
            Assert.True(other.Count == 0, "Unexpected issues: " + Describe(schedule));
        }

        /// <summary>
        /// The schedule obeys its Errors: each type stops exactly the bar types its Errors block, by its mark or for
        /// every type; a stopped bar type has no bars; every bar carries its type's number of piles; and each pile belongs
        /// to the scheduled type it names, or to none. The key plan is drawn for every type unless an Error blocks it.
        /// </summary>
        public static void Consistent(PileSchedule schedule)
        {
            foreach (PileTypeSchedule type in schedule.Types)
            {
                var stopped = schedule.Issues.Where(i => i.Severity == IssueSeverity.Error)
                                             .SelectMany(i => i.Blocks)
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
                bool planBlocked = schedule.Issues.Any(i => i.Severity == IssueSeverity.Error
                                                            && i.Blocks.Any(k => k.Kind == OutputKind.KeyPlan
                                                                                 && (k.Subject == null || k.Subject == type.Mark)));
                Assert.True(planBlocked == (schedule.KeyPlan(type) == null),
                            type.Mark + ": the key plan is " + (planBlocked ? "blocked but drawn." : "not blocked but not drawn."));
            }
            foreach (SchedulePile pile in schedule.Piles)
            {
                PileTypeSchedule named = schedule.Types.SingleOrDefault(
                    t => string.Equals(t.Mark, (pile.Row.Type ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                Assert.True((named == null ? null : named.Mark) == pile.TypeMark,
                            "Pile " + pile.Row.Mark + " of type '" + pile.Row.Type + "' belongs to " + (pile.TypeMark ?? "none") + ".");
            }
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
