using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The setting-out table's piles and grid (#1176, the owner's answers at #1132 -7888654155): three choices of piles,
    /// the key plan's the default, on WGS 84 / UTM zone 38N.
    /// </summary>
    public sealed class SettingOutTests
    {
        /// <summary>P1's two piles and a P2 with one pile, B1, each pile with its coordinates (RuleTests' helper, #736).</summary>
        private static Input TwoTypes(KeyPlanPiles keyPlan, OnKeyPlan a1 = OnKeyPlan.No, OnKeyPlan a2 = OnKeyPlan.No,
                                      OnKeyPlan b1 = OnKeyPlan.No)
        {
            var input = new Input { Preferences = Input.With(keyPlan: keyPlan) };
            input.Types.Add(new PileTypeRow(1, "P2", 1000, 75, 12000, null));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20));
            input.Spiral.Add(new SpiralZoneRow(1, "P2", 0, 12000, 10, 150));
            input.Piles.Clear();
            input.Piles.Add(new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -14.575, a1));
            input.Piles.Add(new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.575, a2));
            input.Piles.Add(new PileRow(2, "B1", "P2", 1010.0, 2005.0, -2.5, -14.575, b1));
            return input;
        }

        private static string Marks(IReadOnlyList<SchedulePile> rows)
        {
            return rows == null ? null : string.Join(" ", rows.Select(p => p.Row.Mark));
        }

        private static string Rows(PileSchedule schedule, string type, SettingOutPiles piles)
        {
            return Marks(SettingOut.Rows(schedule, Expect.Type(schedule, type), piles));
        }

        [Fact]
        public void The_grid_is_WGS_84_UTM_zone_38N()
        {
            Assert.Equal("WGS 84 / UTM zone 38N", CoordinateGrids.Name(CoordinateGrid.Wgs84UtmZone38N));
            Assert.Equal(32638, CoordinateGrids.Epsg(CoordinateGrid.Wgs84UtmZone38N));
            Assert.Equal(CoordinateGrid.Wgs84UtmZone38N, default(CoordinateGrid));
        }

        [Fact]
        public void A_grid_outside_the_enum_is_refused()
        {
            Assert.Equal("grid", Assert.Throws<ArgumentOutOfRangeException>(() => CoordinateGrids.Name((CoordinateGrid)7)).ParamName);
            Assert.Equal("grid", Assert.Throws<ArgumentOutOfRangeException>(() => CoordinateGrids.Epsg((CoordinateGrid)7)).ParamName);
        }

        [Fact]
        public void The_default_is_the_key_plan_piles()
        {
            Assert.Equal(SettingOutPiles.KeyPlanPiles, default(SettingOutPiles));
            Assert.Equal(1, (int)SettingOutPiles.Project);
            Assert.Equal(2, (int)SettingOutPiles.Type);
        }

        [Theory]
        [InlineData(KeyPlanPiles.Type, "A1 A2")]
        [InlineData(KeyPlanPiles.Project, "A1 A2 B1")]
        [InlineData(KeyPlanPiles.ChosenPiles, "B1")]
        public void Key_plan_piles_follow_the_key_plan(KeyPlanPiles keyPlan, string expected)
        {
            PileSchedule schedule = TwoTypes(keyPlan, b1: OnKeyPlan.Yes).Build();
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");

            IReadOnlyList<SchedulePile> rows = SettingOut.Rows(schedule, p1, SettingOutPiles.KeyPlanPiles);

            Assert.Equal(expected, Marks(rows));
            Assert.Equal(schedule.KeyPlan(p1).Select(p => p.Pile), rows);
            Assert.IsType<ReadOnlyCollection<SchedulePile>>(rows);
        }

        [Fact]
        public void An_empty_key_plan_gives_no_rows_but_not_null()
        {
            // ChosenPiles with no pile chosen: the key plan is empty, not blocked.
            PileSchedule schedule = TwoTypes(KeyPlanPiles.ChosenPiles).Build();

            Assert.Equal("", Rows(schedule, "P1", SettingOutPiles.KeyPlanPiles));
            Assert.IsType<ReadOnlyCollection<SchedulePile>>(SettingOut.Rows(schedule, Expect.Type(schedule, "P1"), SettingOutPiles.Project));
        }

        [Fact]
        public void Project_lists_every_pile_with_coordinates()
        {
            Input input = TwoTypes(KeyPlanPiles.Type);
            PileSchedule schedule = input.Build();
            Assert.Equal("A1 A2 B1", Rows(schedule, "P1", SettingOutPiles.Project));

            input.Piles.Add(new PileRow(3, "B2", "P2", null, 2005.0, -2.5, -14.575));
            schedule = input.Build();
            Assert.Equal("A1 A2 B1", Rows(schedule, "P1", SettingOutPiles.Project));
            Assert.Equal("A1 A2 B1", Rows(schedule, "P2", SettingOutPiles.Project));
        }

        [Fact]
        public void Type_lists_the_sheets_own_piles()
        {
            Input input = TwoTypes(KeyPlanPiles.Project);
            input.Piles.Add(new PileRow(3, "B2", "P2", 1020.0, null, -2.5, -14.575));
            PileSchedule schedule = input.Build();

            Assert.Equal("A1 A2", Rows(schedule, "P1", SettingOutPiles.Type));
            Assert.Equal("B1", Rows(schedule, "P2", SettingOutPiles.Type));
        }

        [Fact]
        public void A_blocked_key_plan_gives_no_rows()
        {
            PileSchedule schedule = TwoTypes(KeyPlanPiles.ChosenPiles, b1: (OnKeyPlan)5).Build();

            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.ValueImpossible);
            Assert.Null(schedule.KeyPlan(Expect.Type(schedule, "P1")));
            Assert.Null(SettingOut.Rows(schedule, Expect.Type(schedule, "P1"), SettingOutPiles.KeyPlanPiles));
            Assert.Equal("A1 A2 B1", Rows(schedule, "P1", SettingOutPiles.Project));
        }

        [Fact]
        public void Null_and_out_of_range_inputs_are_refused()
        {
            PileSchedule schedule = TwoTypes(KeyPlanPiles.Type).Build();
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");

            Assert.Equal("schedule",
                         Assert.Throws<ArgumentNullException>(() => SettingOut.Rows(null, p1, SettingOutPiles.Project)).ParamName);
            Assert.Equal("type",
                         Assert.Throws<ArgumentNullException>(() => SettingOut.Rows(schedule, null, SettingOutPiles.Project)).ParamName);
            Assert.Equal("piles",
                         Assert.Throws<ArgumentOutOfRangeException>(() => SettingOut.Rows(schedule, p1, (SettingOutPiles)9)).ParamName);
        }
    }
}
