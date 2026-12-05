using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.stationx.core;
using Xunit;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    /// <summary>Crossfall and surfacing (owner ruling R12; facts-geometry 3; X rules of SX 5.3; SX 8.6).</summary>
    public class RoadSurfaceTests
    {
        [Fact]
        public void One_slope_is_a_plane_through_the_road_axis()
        {
            // Rising to the left at 2.5 %: qL = +0.025, qR = -0.025 (facts-geometry 3.1).
            var surface = Surface(Row(1000.0, 0.025, -0.025), Row(1100.0, 0.025, -0.025));

            Assert.Equal(0.25, surface.Rise(1050.0, 10.0).Value, 12);
            Assert.Equal(-0.25, surface.Rise(1050.0, -10.0).Value, 12);
            Assert.Equal(0.0, surface.Rise(1050.0, 0.0).Value, 12);
        }

        [Fact]
        public void Two_slopes_fall_away_from_a_crown_on_either_side_of_the_axis()
        {
            // A normal crown of -2 % each side, the crown 1.5 m left of the axis, then 2 m right of it.
            var left = Surface(Row(0.0, -0.02, -0.02, 1.5), Row(100.0, -0.02, -0.02, 1.5));
            var right = Surface(Row(0.0, -0.02, -0.02, -2.0), Row(100.0, -0.02, -0.02, -2.0));

            // The axis is on the crown's right side, 1.5 m down the right slope: the crown is 0.03 m above it.
            Assert.Equal(0.03, left.Rise(50.0, 1.5).Value, 12);
            Assert.Equal(0.03 - 0.02 * 4.0, left.Rise(50.0, 5.5).Value, 12);
            Assert.Equal(0.03 - 0.02 * 6.0, left.Rise(50.0, -4.5).Value, 12);
            Assert.Equal(0.0, left.Rise(50.0, 0.0).Value, 12);
            // The crown 2 m right of the axis: the axis is 2 m down the left slope.
            Assert.Equal(0.04, right.Rise(50.0, -2.0).Value, 12);
            Assert.Equal(0.0, right.Rise(50.0, 0.0).Value, 12);
            Assert.Equal(0.04 - 0.02 * 3.0, right.Rise(50.0, -5.0).Value, 12);
        }

        [Fact]
        public void Values_are_linear_between_rows_and_exact_at_a_row()
        {
            var surface = Surface(Row(1000.0, 0.02, -0.02, 0.0, 0.05), Row(1100.0, -0.04, 0.04, 0.0, 0.09));

            SurfaceAt mid = surface.At(1025.0).Value;
            SurfaceAt atRow = surface.At(1100.0).Value;

            Assert.Equal(0.005, mid.LeftSlope, 15);
            Assert.Equal(-0.005, mid.RightSlope, 15);
            Assert.Equal(0.06, mid.Surfacing, 15);
            Assert.Equal(-0.04, atRow.LeftSlope);
            Assert.Equal(0.04, atRow.RightSlope);
            Assert.Equal(0.09, atRow.Surfacing);
        }

        [Fact]
        public void A_one_slope_row_beside_a_two_slope_row_interpolates_as_two_slopes()
        {
            var surface = Surface(Row(0.0, 0.03, -0.03, 0.0), Row(100.0, -0.02, -0.02, 2.0));

            SurfaceAt half = surface.At(50.0).Value;

            Assert.Equal(0.005, half.LeftSlope, 15);
            Assert.Equal(-0.025, half.RightSlope, 15);
            Assert.Equal(1.0, half.CrownOffset, 15);
            // The crown is 1 m left of the axis: the axis sits on its right side.
            Assert.Equal(0.025, surface.Rise(50.0, 1.0).Value, 15);
            Assert.Equal(0.025 + 0.005 * 3.0, surface.Rise(50.0, 4.0).Value, 15);
        }

        [Fact]
        public void A_station_beyond_the_rows_is_outside_and_within_the_slack_is_inside()
        {
            var surface = Surface(Row(1000.0, 0.02, -0.02), Row(1100.0, 0.02, -0.02));

            Assert.True(surface.At(1000.0 - 0.5e-9).IsOk);
            Assert.True(surface.At(1100.0 + 0.5e-9).IsOk);
            var after = surface.At(1100.0 + 2e-9);
            Assert.Equal(EvaluationStatus.OutsideRange, after.Status);
            Assert.Equal(1000.0, after.RangeFrom);
            Assert.Equal(1100.0, after.RangeTo);
            Assert.Equal(EvaluationStatus.OutsideRange, surface.Rise(999.0, 1.0).Status);
        }

        [Fact]
        public void A_single_row_holds_at_every_station()
        {
            var surface = Surface(Row(1100.0, 0.025, -0.025, 0.0, 0.06));

            Assert.Equal(0.025, surface.At(-5000.0).Value.LeftSlope);
            Assert.Equal(0.06, surface.At(9000.0).Value.Surfacing);
            Assert.True(double.IsNegativeInfinity(surface.StartStation));
            Assert.True(double.IsPositiveInfinity(surface.EndStation));
        }

        [Fact]
        public void Rows_in_any_order_give_the_same_surface()
        {
            var rows = new[] { Row(1000.0, 0.02, -0.02), Row(1100.0, -0.03, 0.03), Row(1300.0, 0.01, -0.01, 0.0, 0.1) };
            var ordered = Surface(rows);
            var shuffled = Surface(rows[2], rows[0], rows[1]);

            foreach (double s in new[] { 1000.0, 1050.0, 1200.0, 1300.0 })
            {
                Assert.Equal(ordered.Rise(s, 3.5).Value, shuffled.Rise(s, 3.5).Value);
            }
        }

        [Fact]
        public void Two_rows_on_one_station_are_X01()
        {
            var built = BuildSurface(Row(1000.0, 0.02, -0.02), Row(1000.0, 0.03, -0.03), Row(1100.0, 0.02, -0.02));

            Assert.False(built.IsAvailable);
            Issue issue = Assert.Single(built.Issues);
            Assert.Equal("X-01", issue.RuleId);
            Assert.Equal(IssueSeverity.Error, issue.Severity);
            Assert.Equal(OutputKind.RoadSurface, Assert.Single(issue.Blocks).Kind);
            Assert.Equal(2, issue.Cells.Count);
        }

        [Fact]
        public void A_negative_surfacing_is_X04_and_zero_is_allowed()
        {
            var negative = BuildSurface(Row(1000.0, 0.02, -0.02, 0.0, -0.01), Row(1100.0, 0.02, -0.02));
            var zero = BuildSurface(Row(1000.0, 0.02, -0.02, 0.0, 0.0), Row(1100.0, 0.02, -0.02));

            Assert.False(negative.IsAvailable);
            Assert.Equal(new[] { "X-04" }, negative.Issues.Rules());
            Assert.True(zero.IsAvailable);
            Assert.Empty(zero.Issues);
        }

        [Fact]
        public void A_slope_steeper_than_12_percent_is_an_X05_Warning_for_its_side_and_blocks_nothing()
        {
            // The owner's answer of 2026-12-05 (#107): the core raises X-05 (design 4.5, draft threshold 12 %). Each
            // side is judged by its size, as a slope typed in percent or with its sign turned would be; exactly 12 % is
            // not steeper.
            var cell = new SourceRef("StationX_Crossfall", 3, null);
            var built = RoadSurface.Build(new[]
            {
                new SurfaceRow(1000.0, 0.15, -0.025, 0.0, 0.06, cell),
                Row(1100.0, 0.025, -0.13),
                Row(1200.0, 0.12, -0.12),
            });
            var withAnError = BuildSurface(Row(1000.0, 0.15, -0.025, 0.0, -0.01), Row(1100.0, 0.02, -0.02));

            Assert.True(built.IsAvailable);
            Assert.Equal(new[] { "X-05", "X-05" }, built.Issues.Rules());
            Issue left = built.Issues[0];
            Assert.Equal(IssueSeverity.Warning, left.Severity);
            Assert.Empty(left.Blocks);
            Assert.Equal(cell, Assert.Single(left.Cells));
            Assert.Equal(1000.0, double.Parse(left.Data["station"], CultureInfo.InvariantCulture));
            Assert.Equal("left", left.Data["side"]);
            Assert.Equal(0.15, double.Parse(left.Data["slope"], CultureInfo.InvariantCulture));
            Issue right = built.Issues[1];
            Assert.Equal(1100.0, double.Parse(right.Data["station"], CultureInfo.InvariantCulture));
            Assert.Equal("right", right.Data["side"]);
            Assert.Equal(-0.13, double.Parse(right.Data["slope"], CultureInfo.InvariantCulture));
            Assert.Equal(new[] { "X-04", "X-05" }, withAnError.Issues.Rules());
            Assert.False(withAnError.IsAvailable);
        }

        [Fact]
        public void A_surface_with_no_rows_is_X06()
        {
            var built = RoadSurface.Build(new SurfaceRow[0]);

            Assert.False(built.IsAvailable);
            Issue issue = Assert.Single(built.Issues);
            Assert.Equal("X-06", issue.RuleId);
            Assert.Equal(OutputKind.RoadSurface, Assert.Single(issue.Blocks).Kind);
        }

        [Fact]
        public void Programming_errors_throw()
        {
            Assert.Throws<ArgumentNullException>(() => RoadSurface.Build(null));
            Assert.ThrowsAny<ArgumentException>(() => RoadSurface.Build(new SurfaceRow[] { null }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Row(double.NaN, 0.0, 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Row(0.0, double.NaN, 0.0));
        }

        [Fact]
        public void The_surface_keeps_its_own_copy_of_the_rows()
        {
            var rows = new List<SurfaceRow> { Row(1000.0, 0.02, -0.02), Row(1100.0, 0.02, -0.02) };
            var surface = RoadSurface.Build(rows).Value;

            rows.Add(Row(1200.0, 0.02, -0.02));

            Assert.Equal(1100.0, surface.EndStation);
        }
    }
}
