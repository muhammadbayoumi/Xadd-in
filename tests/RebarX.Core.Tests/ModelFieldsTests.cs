using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// #1132's inputs held by the model (#1488): Settings' CSL tubes, spacers, over-casting, tolerances, concrete and steel
    /// text and three options; a type's CSL tube count and test pile; a pile's working platform. Each blank number takes
    /// its owner-given default (#1132 -7888654155); a typed one out of its range is refused (V-01, a Warning) and stops nothing, since
    /// nothing reads them yet. The project is <see cref="Input"/>'s.
    /// </summary>
    public class ModelFieldsTests
    {
        /// <summary>
        /// <see cref="Input"/>'s edition, BS 8666:2005 (#1555): the plain project <see cref="StopsNothing"/> compares with
        /// names it, so the preferences here name it too.
        /// </summary>
        private const BarShapeReference Shapes = BarShapeReference.Bs8666Of2005;

        /// <summary>Preferences with one of the Settings numbers typed, the rest as <see cref="Input"/>'s.</summary>
        private static PilePreferences Typed(string column, double value)
        {
            switch (column)
            {
                case PileTables.CslTubeDiameter:
                    return new PilePreferences(12000, 40, 60, 40, 100, cslTubeDiameter: value, barShapeReference: Shapes);
                case PileTables.CslAboveCutOff:
                    return new PilePreferences(12000, 40, 60, 40, 100, cslAboveCutOff: value, barShapeReference: Shapes);
                case PileTables.SpacerFewest:
                    return new PilePreferences(12000, 40, 60, 40, 100, spacerFewest: value, barShapeReference: Shapes);
                case PileTables.SpacerSpacing:
                    return new PilePreferences(12000, 40, 60, 40, 100, spacerSpacing: value, barShapeReference: Shapes);
                case PileTables.OverCasting:
                    return new PilePreferences(12000, 40, 60, 40, 100, overCasting: value, barShapeReference: Shapes);
                case PileTables.PositionTolerance:
                    return new PilePreferences(12000, 40, 60, 40, 100, positionTolerance: value, barShapeReference: Shapes);
                case PileTables.VerticalityTolerance:
                    return new PilePreferences(12000, 40, 60, 40, 100, verticalityTolerance: value, barShapeReference: Shapes);
                default: throw new ArgumentOutOfRangeException(nameof(column));
            }
        }

        private static PileSchedule Build(PilePreferences preferences)
        {
            return new Input { Preferences = preferences }.Build();
        }

        /// <summary>The one V-01, on its cell, with its range; every other issue and every bar as the project without it.</summary>
        private static Issue RefusedAlone(PileSchedule schedule, string table, int row, string column, double min, double max)
        {
            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Single(issue.Cells);
            Expect.Cell(issue.Cells[0], table, row, column);
            Assert.Equal(column, issue.Data["field"]);
            Assert.Equal(table != PileTables.Settings, issue.Data.Any(d => d.Key == "type"));     // a Settings value is no type's
            Assert.Equal(min, double.Parse(issue.Data["min"], CultureInfo.InvariantCulture));
            Assert.Equal(max, double.Parse(issue.Data["max"], CultureInfo.InvariantCulture));
            Assert.Empty(issue.Blocks);
            StopsNothing(schedule);
            return issue;
        }

        /// <summary>The schedule's bars and its other issues are the plain project's.</summary>
        private static void StopsNothing(PileSchedule schedule)
        {
            PileSchedule plain = new Input().Build();
            Assert.Equal(Issues(plain.Issues), Issues(schedule.Issues.Where(i => i.RuleId != PileRules.ValueImpossible)));
            Assert.Equal(Bars(plain), Bars(schedule));
        }

        private static string Issues(IEnumerable<Issue> issues)
        {
            return string.Join("; ", issues.Select(i => i.RuleId + " {" + string.Join(", ", i.Data.Select(d => d.Key + "=" + d.Value)) + "}"));
        }

        private static string Bars(PileSchedule schedule)
        {
            return string.Join("; ", schedule.Types.SelectMany(t => t.Bars)
                                             .Select(b => b.Mark + " " + b.Bar + " " + b.Length + " " + b.PerPile + " x" + b.Piles));
        }

        [Fact]
        public void Left_out_every_field_takes_its_default()
        {
            var p = new PilePreferences(12000, 40, 60, 40, 100);

            Assert.True(double.IsNaN(p.CslTubeDiameter));
            Assert.Equal(50, p.CslTubeDiameterOrDefault);
            Assert.Equal(1000, p.CslAboveCutOffOrDefault);
            Assert.Equal(4, p.SpacerFewestOrDefault);
            Assert.Equal(2400, p.SpacerSpacingOrDefault);
            Assert.Equal(1000, p.OverCastingOrDefault);
            Assert.Equal(75, p.PositionToleranceOrDefault);
            Assert.Equal(75, p.VerticalityToleranceOrDefault);
            Assert.Equal("", p.ConcreteGrade);
            Assert.Equal("", p.Slump);
            Assert.Equal("", p.ConcreteMethod);
            Assert.Equal("", p.ConcreteTests);
            Assert.Equal("", p.SteelGrade);
            Assert.Equal("B500B", PilePreferences.DefaultSteelGrade);
            Assert.Equal(TestPileTitle.TestPileType, p.TestPileTitle);
            Assert.Equal(SettingOutPiles.KeyPlanPiles, p.SettingOutPiles);
            Assert.Equal(CoordinateGrid.Wgs84UtmZone38N, p.CoordinateGrid);
            Expect.Only(Build(p));
        }

        [Fact]
        public void A_typed_value_is_held_as_typed()
        {
            var p = new PilePreferences(12000, 40, 60, 40, 100, cslTubeDiameter: 60, cslAboveCutOff: 500, spacerFewest: 6,
                                        spacerSpacing: 3000, overCasting: 800, positionTolerance: 50, verticalityTolerance: 100,
                                        concreteGrade: " C40 ", slump: "180 +/- 20", concreteMethod: "Tremie",
                                        concreteTests: "CSL", steelGrade: "B500B",
                                        testPileTitle: TestPileTitle.PileTypeTestPile, settingOutPiles: SettingOutPiles.Type);

            Assert.Equal(60, p.CslTubeDiameterOrDefault);
            Assert.Equal(500, p.CslAboveCutOffOrDefault);
            Assert.Equal(6, p.SpacerFewestOrDefault);
            Assert.Equal(3000, p.SpacerSpacingOrDefault);
            Assert.Equal(800, p.OverCastingOrDefault);
            Assert.Equal(50, p.PositionToleranceOrDefault);
            Assert.Equal(100, p.VerticalityToleranceOrDefault);
            Assert.Equal("C40", p.ConcreteGrade);
            Assert.Equal("180 +/- 20", p.Slump);
            Assert.Equal("Tremie", p.ConcreteMethod);
            Assert.Equal("CSL", p.ConcreteTests);
            Assert.Equal("B500B", p.SteelGrade);
            Assert.Equal(TestPileTitle.PileTypeTestPile, p.TestPileTitle);
            Assert.Equal(SettingOutPiles.Type, p.SettingOutPiles);
            Expect.Only(Build(p));
        }

        [Theory]
        [InlineData(PileTables.CslTubeDiameter, 10, 200)]
        [InlineData(PileTables.CslAboveCutOff, 0, 3000)]
        [InlineData(PileTables.SpacerFewest, 1, 12)]
        [InlineData(PileTables.SpacerSpacing, 500, 6000)]
        [InlineData(PileTables.OverCasting, 0, 3000)]
        [InlineData(PileTables.PositionTolerance, 0, 500)]
        [InlineData(PileTables.VerticalityTolerance, 10, 1000)]
        public void A_settings_number_is_held_to_its_range(string column, double min, double max)
        {
            Expect.Only(Build(Typed(column, min)));
            Expect.Only(Build(Typed(column, max)));
            Assert.True(double.IsNaN((double)typeof(PilePreferences).GetProperty(column).GetValue(Typed(column, double.NaN))));
            Expect.Only(Build(Typed(column, double.NaN)));

            RefusedAlone(Build(Typed(column, min - 1)), PileTables.Settings, 0, column, min, max);
            RefusedAlone(Build(Typed(column, max + 1)), PileTables.Settings, 0, column, min, max);
            RefusedAlone(Build(Typed(column, double.PositiveInfinity)), PileTables.Settings, 0, column, min, max);
        }

        [Fact]
        public void The_fewest_spacers_are_a_whole_number()
        {
            Issue issue = RefusedAlone(Build(Typed(PileTables.SpacerFewest, 2.5)), PileTables.Settings, 0,
                                       PileTables.SpacerFewest, 1, 12);
            Assert.Equal("true", issue.Data["whole"]);
        }

        [Fact]
        public void An_option_outside_its_choices_is_refused()
        {
            RefusedAlone(Build(new PilePreferences(12000, 40, 60, 40, 100, testPileTitle: (TestPileTitle)2,
                                                   barShapeReference: Shapes)),
                         PileTables.Settings, 0, PileTables.TestPileTitle, 0, 1);
            RefusedAlone(Build(new PilePreferences(12000, 40, 60, 40, 100, settingOutPiles: (SettingOutPiles)3,
                                                   barShapeReference: Shapes)),
                         PileTables.Settings, 0, PileTables.SettingOutPiles, 0, 2);
            RefusedAlone(Build(new PilePreferences(12000, 40, 60, 40, 100, coordinateGrid: (CoordinateGrid)1,
                                                   barShapeReference: Shapes)),
                         PileTables.Settings, 0, PileTables.CoordinateGrid, 0, 0);
        }

        [Fact]
        public void A_types_csl_tube_count_is_0_to_16_and_whole()
        {
            foreach (double ok in new[] { 0.0, 16.0 })
            {
                var input = new Input();
                input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, 2, cslTubes: ok, testPile: TestPile.Yes);
                Assert.Equal(ok, input.Types[0].CslTubes);
                Assert.Equal(TestPile.Yes, input.Types[0].TestPile);
                Expect.Only(input.Build());
            }
            foreach (double refused in new[] { -1.0, 17.0, 2.5 })
            {
                var input = new Input();
                input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, 2, cslTubes: refused);
                Issue issue = RefusedAlone(input.Build(), PileTables.Types, 0, PileTables.CslTubes, 0, 16);
                Assert.Equal("P1", issue.Data["type"]);
                Assert.Equal("true", issue.Data["whole"]);
            }
            Assert.Null(new PileTypeRow(0, "P1", 1000, 75, 12000, 2).CslTubes);
            Assert.Equal(TestPile.No, new PileTypeRow(0, "P1", 1000, 75, 12000, 2).TestPile);
        }

        /// <summary>
        /// A Test pile cell that is neither Yes nor No is refused on its cell, for its type, and stops nothing (#1132): the
        /// mistyped one never becomes No.
        /// </summary>
        [Fact]
        public void A_test_pile_that_is_neither_yes_nor_no_is_refused()
        {
            foreach (TestPile refused in new[] { (TestPile)2, (TestPile)(-1) })
            {
                var input = new Input();
                input.Types[0] = new PileTypeRow(1, "P1", 1000, 75, 12000, 2, testPile: refused);     // the table's second row
                Issue issue = RefusedAlone(input.Build(), PileTables.Types, 1, PileTables.TestPile, 0, 1);
                Assert.Equal("P1", issue.Data["type"]);
            }
        }

        /// <summary>The value the schedule hands on for each of the ten checked Settings columns, by the column's name.</summary>
        private static object Handed(PileSchedule schedule, string column)
        {
            return typeof(CheckedInputs).GetProperty(column).GetValue(schedule.Inputs);
        }

        private static string AllHanded(PileSchedule schedule)
        {
            return string.Join("; ", typeof(CheckedInputs).GetProperties().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal)
                .Select(n => n + "=" + Convert.ToString(Handed(schedule, n) ?? "refused", CultureInfo.InvariantCulture)));
        }

        [Fact]
        public void The_schedule_hands_on_a_blank_as_its_default_and_a_typed_value_as_typed()
        {
            Assert.Equal("CoordinateGrid=Wgs84UtmZone38N; CslAboveCutOff=1000; CslTubeDiameter=50; OverCasting=1000; "
                         + "PositionTolerance=75; SettingOutPiles=KeyPlanPiles; SpacerFewest=4; SpacerSpacing=2400; "
                         + "TestPileTitle=TestPileType; VaryingLevels=HighestToLowest; VerticalityTolerance=75; ZoneLengths=BesideTheLine", AllHanded(new Input().Build()));

            var typed = new PilePreferences(12000, 40, 60, 40, 100, cslTubeDiameter: 60, cslAboveCutOff: 500, spacerFewest: 6,
                                            spacerSpacing: 3000, overCasting: 800, positionTolerance: 50, verticalityTolerance: 100,
                                            testPileTitle: TestPileTitle.PileTypeTestPile, settingOutPiles: SettingOutPiles.Type,
                                            barShapeReference: Shapes, zoneLengths: ZoneLengths.InTheLine,
                                            varyingLevels: VaryingLevels.FromCutOff);
            Assert.Equal("CoordinateGrid=Wgs84UtmZone38N; CslAboveCutOff=500; CslTubeDiameter=60; OverCasting=800; "
                         + "PositionTolerance=50; SettingOutPiles=Type; SpacerFewest=6; SpacerSpacing=3000; "
                         + "TestPileTitle=PileTypeTestPile; VaryingLevels=FromCutOff; VerticalityTolerance=100; ZoneLengths=InTheLine", AllHanded(Build(typed)));
        }

        /// <summary>A refused value is handed on as none, neither as typed nor as its default, and the others stay.</summary>
        [Theory]
        [InlineData(PileTables.CslTubeDiameter, 201)]
        [InlineData(PileTables.CslAboveCutOff, 3001)]
        [InlineData(PileTables.SpacerFewest, 2.5)]
        [InlineData(PileTables.SpacerSpacing, 499)]
        [InlineData(PileTables.OverCasting, double.PositiveInfinity)]
        [InlineData(PileTables.PositionTolerance, -1)]
        [InlineData(PileTables.VerticalityTolerance, 9)]
        [InlineData(PileTables.TestPileTitle, 2)]
        [InlineData(PileTables.SettingOutPiles, 3)]
        [InlineData(PileTables.CoordinateGrid, 1)]
        [InlineData(PileTables.ZoneLengths, 2)]
        [InlineData(PileTables.VaryingLevels, 3)]
        public void The_schedule_hands_on_no_refused_value(string column, double refused)
        {
            PileSchedule schedule = Build(Refused(column, refused));

            Assert.Null(Handed(schedule, column));
            Assert.Equal(1, typeof(CheckedInputs).GetProperties().Count(p => p.GetValue(schedule.Inputs) == null));
        }

        /// <summary>Each type carries the way its zones' lengths are written (#2520): a refused one stops no drawing, which takes the default.</summary>
        [Theory]
        [InlineData(0, ZoneLengths.BesideTheLine)]
        [InlineData(1, ZoneLengths.InTheLine)]
        [InlineData(2, ZoneLengths.BesideTheLine)]
        public void A_type_carries_the_way_its_zone_lengths_are_written(int typed, ZoneLengths drawn)
        {
            PileSchedule schedule = Build(Refused(PileTables.ZoneLengths, typed));
            Assert.NotEmpty(schedule.Types);
            Assert.All(schedule.Types, type => Assert.Equal(drawn, type.ZoneLengths));
            if (typed == 2) RefusedAlone(schedule, PileTables.Settings, 0, PileTables.ZoneLengths, 0, 1);
        }

        /// <summary>The same for the way its levels are written where its piles' cut-offs differ (#1739).</summary>
        [Theory]
        [InlineData(0, VaryingLevels.HighestToLowest)]
        [InlineData(1, VaryingLevels.CutOffAndToe)]
        [InlineData(2, VaryingLevels.FromCutOff)]
        [InlineData(3, VaryingLevels.HighestToLowest)]
        public void A_type_carries_the_way_its_levels_are_written(int typed, VaryingLevels drawn)
        {
            PileSchedule schedule = Build(Refused(PileTables.VaryingLevels, typed));
            Assert.NotEmpty(schedule.Types);
            Assert.All(schedule.Types, type => Assert.Equal(drawn, type.VaryingLevels));
            if (typed == 3) RefusedAlone(schedule, PileTables.Settings, 0, PileTables.VaryingLevels, 0, 2);

            // Another way is another type: the schedule's own keeps the way typed.
            PileTypeSchedule own = schedule.Types[0], other = own.WithLevels(VaryingLevels.CutOffAndToe);
            Assert.Equal(VaryingLevels.CutOffAndToe, other.VaryingLevels);
            Assert.Equal(drawn, own.VaryingLevels);
            Assert.Same(own.Row, other.Row);
        }

        private static PilePreferences Refused(string column, double value)
        {
            switch (column)
            {
                case PileTables.TestPileTitle:
                    return new PilePreferences(12000, 40, 60, 40, 100, testPileTitle: (TestPileTitle)(int)value, barShapeReference: Shapes);
                case PileTables.SettingOutPiles:
                    return new PilePreferences(12000, 40, 60, 40, 100, settingOutPiles: (SettingOutPiles)(int)value, barShapeReference: Shapes);
                case PileTables.CoordinateGrid:
                    return new PilePreferences(12000, 40, 60, 40, 100, coordinateGrid: (CoordinateGrid)(int)value, barShapeReference: Shapes);
                case PileTables.VaryingLevels:
                    return new PilePreferences(12000, 40, 60, 40, 100, varyingLevels: (VaryingLevels)(int)value, barShapeReference: Shapes);
                case PileTables.ZoneLengths:
                    return new PilePreferences(12000, 40, 60, 40, 100, zoneLengths: (ZoneLengths)(int)value, barShapeReference: Shapes);
                default:
                    return Typed(column, value);
            }
        }

        /// <summary>V-01's two ranges the window reads too are the core's one copy of them (#1132).</summary>
        [Fact]
        public void The_ranges_the_window_reads_are_the_ones_v_01_holds()
        {
            Assert.Equal(10000, PileTables.MaxDiameter);
            Assert.Equal(16, PileTables.MaxCslTubes);
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", PileTables.MaxDiameter + 1, 75, 12000, 2, cslTubes: PileTables.MaxCslTubes + 1);
            Assert.Equal("Diameter 10000, CslTubes 16",
                         string.Join(", ", input.Build().Issues.Where(i => i.RuleId == PileRules.ValueImpossible)
                                                .Select(i => i.Data["field"] + " " + i.Data["max"])));
        }

        [Fact]
        public void A_piles_platform_takes_a_levels_range()
        {
            foreach (double ok in new[] { -1000.0, 10000.0 })
            {
                var input = new Input();
                input.Piles[1] = Platform(input.Piles[1], ok);
                Assert.Equal(ok, input.Piles[1].Platform);
                Expect.Only(input.Build());
            }
            foreach (double refused in new[] { -1000.5, 10000.5 })
            {
                var input = new Input();
                input.Piles[1] = Platform(input.Piles[1], refused);
                Issue issue = RefusedAlone(input.Build(), PileTables.Piles, 1, PileTables.Platform, -1000, 10000);
                Assert.Equal("P1", issue.Data["type"]);
            }
            Assert.Null(new Input().Piles[0].Platform);
        }

        private static PileRow Platform(PileRow pile, double level)
        {
            return new PileRow(pile.Row, pile.Mark, pile.Type, pile.X, pile.Y, pile.CutOff, pile.Toe, pile.OnKeyPlan, pile.Cap, level);
        }
    }
}
