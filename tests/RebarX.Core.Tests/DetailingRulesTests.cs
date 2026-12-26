using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// D-01 to D-08 (#1522): the vectors hold each limit; here, what they cannot: the cells, that nothing is left out, and that
    /// an input V-01 refuses gives no second finding.
    /// </summary>
    public class DetailingRulesTests
    {
        private static PileProject Project(double cover = 100, double? own = null, int count = 12, double bar = 25, double tie = 12, double pitch = 150,
                                           double cage = 12000, double lap = double.NaN, SpiralEndTurns turns = SpiralEndTurns.OneAndAHalf,
                                           string steel = null, string concrete = null, params string[] marks)
        {
            if (marks.Length == 0) marks = new[] { "P1" };
            var settings = new PilePreferences(12000, 60, lap, 48, 100, cover: cover, spiralEndTurns: turns, steelGrade: steel, concreteGrade: concrete);
            return new PileProject(settings,
                marks.Select((m, i) => new PileTypeRow(i, m, 1500, own, cage, 1)).ToList(),
                marks.Select((m, i) => new LongitudinalZoneRow(i, m, 0, cage, count, bar)).ToList(),
                marks.Select((m, i) => new SpiralZoneRow(i, m, 0, cage, tie, pitch)).ToList(),
                new List<RingZoneRow>(), new List<PileRow>(), new List<PileCapRow>());
        }

        private static List<Issue> Detailing(PileProject project)
            => PileSchedule.Build(project).Issues.Where(i => i.RuleId.StartsWith("D-", StringComparison.Ordinal)).ToList();

        private static string[] CellsOf(Issue issue) => issue.Cells.Select(c => c.Table + "." + c.Row + "." + c.Column).ToArray();

        [Fact]
        public void A_sound_pile_has_no_detailing_finding() => Assert.Empty(Detailing(Project()));

        [Fact]
        public void Each_finding_names_the_reference_its_clause_and_the_cells_to_correct()
        {
            string types = PileTables.Types + ".0.", main = PileTables.Longitudinal + ".0.", spiral = PileTables.Spiral + ".0.", settings = PileTables.Settings + ".0.";
            var expected = new (PileProject Project, string Rule, string Clause, string[] Cells)[]
            {
                (Project(count: 3, bar: 40, tie: 16), "D-01", "13.4.4.1.1(a) and 10.7.3.1(b)", new[] { main + "Count" }),
                (Project(count: 8, bar: 20), "D-02", "13.4.4.1.1(b)", new[] { main + "Count", main + "Bar" }),
                (Project(cage: 4000), "D-03", "13.4.4.1.1(c)", new[] { types + "CageLength", main + "To" }),
                (Project(tie: 8), "D-04", "13.4.4.1.1(e)", new[] { spiral + "Bar" }),
                (Project(bar: 40), "D-04", "25.7.2.2", new[] { spiral + "Bar" }),
                (Project(turns: SpiralEndTurns.None), "D-05", "13.4.4.1.1(e)", new[] { types + "Type", settings + "SpiralEndTurns" }),
                (Project(lap: 30), "D-06", "13.4.4.1.1(e) and 25.5.2", new[] { settings + "LapSpiral", spiral + "Bar" }),
                (Project(cover: 60), "D-07", "Table 20.5.1.3.4", new[] { types + "Type", settings + "Cover" }),
                (Project(own: 60), "D-07", "Table 20.5.1.3.4", new[] { types + "Cover" }),
                (Project(count: 40, pitch: 401), "D-08", "13.4.4.1.1(f) and 25.7.2.1(b)", new[] { spiral + "Pitch" }),
            };
            foreach (var (project, rule, clause, cells) in expected)
            {
                List<Issue> found = Detailing(project);
                Issue issue = Assert.Single(found, i => i.RuleId == rule);
                Assert.Equal(("ACI 318-25", clause), (issue.Data["reference"], issue.Data["clause"]));
                Assert.Equal(cells, CellsOf(issue));
                Assert.All(found, i => Assert.Equal((IssueSeverity.Warning, 0), (i.Severity, i.Blocks.Count)));
            }
        }

        [Fact]
        public void Every_reference_Settings_offers_has_its_name_and_its_rules()
        {
            foreach (DetailingReference reference in Enum.GetValues(typeof(DetailingReference)))
            {
                var project = Project(count: 3, bar: 40);
                var settings = new PilePreferences(12000, 60, double.NaN, 48, 100, cover: 100, detailingReference: reference);
                Issue few = Assert.Single(Detailing(new PileProject(settings, project.Types, project.Longitudinal, project.Spiral, project.Rings, project.Piles, project.Caps)),
                                          i => i.RuleId == "D-01");
                Assert.Equal(DetailingReferences.Name(reference), few.Data["reference"]);
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => DetailingReferences.Name((DetailingReference)99));
        }

        [Fact]
        public void A_reference_that_is_none_takes_the_default_and_is_named()
        {
            var settings = new PilePreferences(12000, 60, 60, 48, 100, cover: 100, detailingReference: (DetailingReference)99);
            PileProject project = Project();
            PileSchedule schedule = PileSchedule.Build(new PileProject(settings, project.Types, project.Longitudinal, project.Spiral, project.Rings, project.Piles, project.Caps));
            Assert.Equal(DetailingReference.Aci318Of2025, schedule.Preferences.DetailingReference);
            Assert.Equal(PileTables.DetailingReference, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
        }

        [Fact]
        public void A_spiral_zone_that_ends_above_the_first_turn_is_not_judged()
        {
            PileProject project = Project();
            SpiralZoneRow[] spirals = { new SpiralZoneRow(0, "P1", 0, 70, 8, 150), new SpiralZoneRow(1, "P1", 70, 12000, 12, 150) };
            Assert.Empty(Detailing(new PileProject(project.Preferences, project.Types, project.Longitudinal, spirals, project.Rings, project.Piles, project.Caps)));
        }

        [Fact]
        public void Two_types_with_the_same_setting_have_a_finding_each()
            => Assert.Equal(new[] { "P1", "P2" }, Detailing(Project(turns: SpiralEndTurns.None, marks: new[] { "P1", "P2" })).Select(i => i.Data["type"]));

        [Fact]
        public void The_bars_are_made_all_the_same()
        {
            PileSchedule schedule = PileSchedule.Build(Project(count: 8, bar: 20, tie: 8, turns: SpiralEndTurns.None));
            Assert.True(schedule.IsComplete);
            Assert.False(schedule.Types[0].DrawingStops);
            Assert.Equal(8, schedule.Types[0].Bars.First(b => b.Role == BarRole.Longitudinal).PerPile);
        }

        [Fact]
        public void Bars_that_are_left_out_are_not_said_to_be_made()
        {
            // A cover of 750 leaves no room (F-01), so there are no bars; at 100 the same three warn.
            Assert.Contains("D-01", Detailing(Project(count: 3, bar: 40)).Select(i => i.RuleId));
            PileSchedule schedule = PileSchedule.Build(Project(cover: 500, own: 750, count: 3, bar: 40));
            Assert.Empty(schedule.Types[0].Bars);
            Assert.Empty(Detailing(Project(own: 750, count: 3, bar: 40)));
        }

        [Fact]
        public void An_input_V01_refuses_gives_no_detailing_finding()
        {
            Assert.Empty(Detailing(Project(count: 0)));
            Assert.Empty(Detailing(Project(bar: double.NaN)));
            Assert.Empty(Detailing(Project(tie: double.NaN, turns: SpiralEndTurns.None)));
            Assert.Empty(Detailing(Project(cage: double.NaN)));
        }

        [Fact]
        public void A_smaller_spiral_bar_has_the_cover_the_larger_one_leaves_it()
        {
            // Cover 75: the H50 is 100 to its centre and needs 58.9 diameters; the H40 is 75 + 50 - 20 = 105, and 47.1 is under the 48 typed.
            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, cover: 75),
                new[] { new PileTypeRow(0, "P1", 2000, null, 12000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 40, 40) },
                new[] { new SpiralZoneRow(0, "P1", 0, 6000, 40, 250), new SpiralZoneRow(1, "P1", 6000, 12000, 50, 250) },
                new RingZoneRow[0], new PileRow[0], new PileCapRow[0]);
            Assert.Equal(new[] { PileTables.Settings + ".0.LapSpiral", PileTables.Spiral + ".1.Bar" }, CellsOf(Assert.Single(Detailing(project), i => i.RuleId == "D-06")));
        }

        [Theory]
        // 1.3 x 1.3 x 0.8 x fy x grade factor / (1.1 x the root of f'c x 2.5): 420 x 1 in f'c 25 is 41.29 diameters; 500 x 1.15 in 25 is 56.54.
        [InlineData(null, "C25/30", 41.2, true)]
        [InlineData(null, "C25/30", 41.3, false)]
        [InlineData("B500B", "C25/30", 56.5, true)]
        [InlineData("B500B", "C25/30", 56.6, false)]
        // B500B in f'c 30 is 51.61 diameters, 619.3 mm of H12: 700 mm is accepted, and 619 is just short (#2136).
        [InlineData("B500B", "C30/37", 700.0 / 12, false)]
        [InlineData("B500B", "C30/37", 620.0 / 12, false)]
        [InlineData("B500B", "C30/37", 619.0 / 12, true)]
        [InlineData("B500B", "C25/30", double.NaN, false)]
        [InlineData("S700", "C25/30", 40, false)]
        [InlineData("B500B", "strong", 40, false)]
        public void A_typed_spiral_lap_is_held_to_the_project_s_steel_and_concrete(string steel, string concrete, double lap, bool warns)
            => Assert.Equal(warns ? new[] { "D-06" } : new string[0], Detailing(Project(lap: lap, steel: steel, concrete: concrete)).Select(i => i.RuleId));
    }
}
