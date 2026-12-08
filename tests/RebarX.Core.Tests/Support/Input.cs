using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests.Support
{
    /// <summary>
    /// A valid project to vary: one pile type P1 (1000 mm, cover 75, cage 12 m), 16T20 full length, a T10 spiral at
    /// 150, T16 rings at 2.5 m, two piles; laps 40, 60 and 40 bar diameters; 12 m stock bars.
    /// </summary>
    internal sealed class Input
    {
        public PileSettings Settings = new PileSettings(12000, 40, 60, 40, 100);

        public List<PileTypeRow> Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 12000) };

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

        /// <summary>Builds the schedule, and holds it to the invariants every schedule obeys.</summary>
        public PileSchedule Build()
        {
            PileSchedule schedule = PileSchedule.Build(new PileProject(Settings, Types, Longitudinal, Spiral, Rings, Piles));
            Expect.Consistent(schedule);
            return schedule;
        }

        public static PileSettings With(double stock = 12000, double lapLong = 40, double lapSpiral = 60,
                                        double lapRing = 40, double minimum = 100)
        {
            return new PileSettings(stock, lapLong, lapSpiral, lapRing, minimum);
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
        /// every type; a stopped bar type has no bars; and the piles counted are the piles of the scheduled types.
        /// </summary>
        public static void Consistent(PileSchedule schedule)
        {
            foreach (PileTypeSchedule type in schedule.Types)
            {
                var stopped = schedule.Issues.Where(i => i.Severity == IssueSeverity.Error)
                                             .SelectMany(i => i.Blocks)
                                             .Where(k => k.Subject == null || k.Subject == type.Mark)
                                             .Select(k => Role(k.Kind))
                                             .Distinct().OrderBy(r => r).ToList();
                Assert.True(stopped.SequenceEqual(type.Blocked),
                            type.Mark + ": the issues stop [" + string.Join(", ", stopped) + "], the schedule stops ["
                            + string.Join(", ", type.Blocked) + "]: " + Describe(schedule));
                foreach (BarRole role in type.Blocked)
                    Assert.True(type.Bars.All(b => b.Role != role), type.Mark + ": the stopped " + role + " bars are listed.");
                int counted = schedule.Piles.Count(p => p.IsCounted
                                                        && string.Equals((p.Row.Type ?? "").Trim(), type.Mark,
                                                                         StringComparison.OrdinalIgnoreCase));
                Assert.True(counted == type.Piles, type.Mark + ": " + type.Piles + " piles, " + counted + " counted.");
            }
            Assert.Equal(schedule.Types.Sum(t => t.Piles), schedule.Piles.Count(p => p.IsCounted));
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
