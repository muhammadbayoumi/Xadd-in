using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.stationx.core;
using StationX.Core.Tests.Support;
using Xunit;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    /// <summary>The profile's rules and edge cases (facts-geometry 2; V rules of SX 5.3; SX 8.6).</summary>
    public class ProfileTests
    {
        // A crest from +4 % to -2 % with a symmetric parabola of 160 m: from 1120 to 1280.
        private static readonly Pvi[] Crest =
        {
            Pvi(1000.0, 100.0), Pvi(1200.0, 108.0, VerticalCurve.Parabola(160.0)), Pvi(1500.0, 102.0),
        };

        private static Issue SingleIssue(Built<VerticalProfile> built, string rule, IssueSeverity severity)
        {
            Issue issue = Assert.Single(built.Issues, i => i.RuleId == rule);
            Assert.Equal(severity, issue.Severity);
            if (severity == IssueSeverity.Error)
            {
                Assert.False(built.IsAvailable);
                Assert.Equal(OutputKind.Profile, Assert.Single(issue.Blocks).Kind);
            }
            return issue;
        }

        [Fact]
        public void A_symmetric_parabola_meets_the_PVI_an_eighth_of_the_grade_change_times_its_length_away()
        {
            var profile = Profile(Crest);

            ProfilePoint start = profile.At(1120.0).Value;
            ProfilePoint atPvi = profile.At(1200.0).Value;
            ProfilePoint end = profile.At(1280.0).Value;

            Assert.Equal(104.8, start.Elevation, 9);
            Assert.Equal(0.04, start.GradeAhead, 12);
            Assert.Equal(108.0 - 0.06 * 160.0 / 8.0, atPvi.Elevation, 9);
            Assert.Equal(0.01, atPvi.GradeAhead, 12);
            Assert.Equal(108.0 - 0.02 * 80.0, end.Elevation, 9);
            Assert.Equal(-0.02, end.GradeAhead, 12);
        }

        [Fact]
        public void PVIs_in_any_order_give_the_same_profile()
        {
            var ordered = Profile(Crest);
            var shuffled = Profile(Crest[2], Crest[0], Crest[1]);

            Assert.Equal(ordered.Pvis.Select(p => p.Station), shuffled.Pvis.Select(p => p.Station));
            foreach (double s in new[] { 1000.0, 1100.0, 1150.0, 1200.0, 1333.0, 1500.0 })
            {
                Assert.Equal(ordered.At(s).Value.Elevation, shuffled.At(s).Value.Elevation);
                Assert.Equal(ordered.At(s).Value.GradeAhead, shuffled.At(s).Value.GradeAhead);
            }
        }

        [Fact]
        public void Two_PVIs_on_one_station_are_V01()
        {
            var built = BuildProfile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0), Pvi(1200.0, 109.0), Pvi(1500.0, 102.0));
            var withinTheSlack = BuildProfile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0), Pvi(1200.0 + 5e-10, 108.1),
                                              Pvi(1500.0, 102.0));

            Issue issue = SingleIssue(built, "V-01", IssueSeverity.Error);
            Assert.Equal(2, issue.Cells.Count);
            Assert.Equal(1200.0, double.Parse(issue.Data["station"], CultureInfo.InvariantCulture));
            SingleIssue(withinTheSlack, "V-01", IssueSeverity.Error);
        }

        [Fact]
        public void An_issue_points_at_the_cells_of_the_PVIs_it_is_about()
        {
            // The window selects these cells (design-stationx.md 1391), and V-03's fix is that PVI's curve length.
            Func<int, SourceRef> row = r => new SourceRef("StationX_Profile", r, null);
            var passes = VerticalProfile.Build(new[]
            {
                new Pvi(1000.0, 100.0, VerticalCurve.None, row(0)),
                new Pvi(1200.0, 108.0, VerticalCurve.Parabola(500.0), row(1)),
                new Pvi(1500.0, 102.0, VerticalCurve.None, row(2)),
            });
            var shared = VerticalProfile.Build(new[]
            {
                new Pvi(1000.0, 100.0, VerticalCurve.None, row(0)),
                new Pvi(1200.0, 108.0, VerticalCurve.None, row(1)),
                new Pvi(1200.0, 109.0, VerticalCurve.None, row(2)),
                new Pvi(1500.0, 102.0, VerticalCurve.None, row(3)),
            });

            Assert.Equal(new[] { row(1) }, passes.Issues.Single(i => i.RuleId == "V-03").Cells);
            Assert.Equal(new[] { row(1), row(2) }, shared.Issues.Single(i => i.RuleId == "V-01").Cells);
        }

        [Fact]
        public void A_curve_on_the_first_or_the_last_PVI_is_V02()
        {
            var first = BuildProfile(Pvi(1000.0, 100.0, VerticalCurve.Parabola(50.0)), Pvi(1200.0, 108.0), Pvi(1500.0, 102.0));
            var last = BuildProfile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0), Pvi(1500.0, 102.0, VerticalCurve.Circular(900.0)));

            Assert.Equal("first", SingleIssue(first, "V-02", IssueSeverity.Error).Data["position"]);
            Assert.Equal("last", SingleIssue(last, "V-02", IssueSeverity.Error).Data["position"]);
        }

        [Fact]
        public void A_curve_that_passes_a_neighbouring_PVI_is_V03_and_one_that_ends_on_it_is_allowed()
        {
            var passes = BuildProfile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0, VerticalCurve.Parabola(500.0)), Pvi(1500.0, 102.0));
            var endsOnIt = BuildProfile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0, VerticalCurve.Parabola(400.0)), Pvi(1500.0, 102.0));

            Issue issue = SingleIssue(passes, "V-03", IssueSeverity.Error);
            Assert.Equal(1000.0, double.Parse(issue.Data["passedStation"], CultureInfo.InvariantCulture));
            Assert.True(endsOnIt.IsAvailable);
            Assert.Equal(1000.0, endsOnIt.Value.Curves.Single().StartStation, 9);
        }

        [Fact]
        public void A_curve_that_passes_the_PVI_ahead_is_V03_too()
        {
            // 1025 to 1175 around the PVI at 1100 runs past the PVI at 1150 and stays clear of 1000 behind it.
            var built = BuildProfile(Pvi(1000.0, 100.0), Pvi(1100.0, 104.0, VerticalCurve.Parabola(150.0)),
                                     Pvi(1150.0, 103.0), Pvi(1400.0, 108.0));

            Issue issue = SingleIssue(built, "V-03", IssueSeverity.Error);
            Assert.Equal(1150.0, double.Parse(issue.Data["passedStation"], CultureInfo.InvariantCulture));
        }

        [Fact]
        public void Curves_typed_to_meet_a_PVI_or_each_other_are_allowed_whatever_their_doubles_say()
        {
            // Typed values whose sums land a rounding past the PVI or the other curve: the slack lets them meet.
            var backToBack = BuildProfile(Pvi(0.0, 100.0), Pvi(100.0, 104.0, VerticalCurve.Parabola(100.0)),
                                          Pvi(200.0, 100.0, VerticalCurve.Parabola(100.0)), Pvi(300.0, 104.0));
            // 2100.3 + 100.1 = 2200.4 and 2250.45 - 50.05 = 2200.3999999999996: overlapping by 4.5e-13 m.
            var overlapByARounding = BuildProfile(Pvi(2000.0, 100.0),
                Pvi(2100.3, 103.009, VerticalCurve.Parabola(200.2)),
                Pvi(2250.45, 100.006, VerticalCurve.Parabola(100.10)), Pvi(2400.0, 101.5015));
            // 1123.55 - 246.90 / 2 = 1000.0999999999999, 1.1e-13 m before the PVI behind, at 1000.1.
            var startsOnThePviBehind = BuildProfile(Pvi(1000.1, 100.0),
                Pvi(1123.55, 104.938, VerticalCurve.Parabola(246.90)), Pvi(1400.0, 100.0));
            // 2100.3 + 100.1 / 2 = 2150.3500000000004, 4.5e-13 m past the PVI ahead, at 2150.35.
            var endsOnThePviAhead = BuildProfile(Pvi(2000.0, 100.0), Pvi(2100.3, 104.0, VerticalCurve.Parabola(100.1)),
                                                 Pvi(2150.35, 103.0), Pvi(2400.0, 108.0));

            Assert.Empty(backToBack.Issues);
            foreach (var built in new[] { overlapByARounding, startsOnThePviBehind, endsOnThePviAhead })
            {
                Assert.True(built.IsAvailable, "refused: " + string.Join(", ", built.Issues.Select(i => i.RuleId)));
            }
        }

        [Fact]
        public void Overlapping_curves_are_V04()
        {
            var built = BuildProfile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0, VerticalCurve.Parabola(200.0)),
                                     Pvi(1400.0, 102.0, VerticalCurve.Parabola(240.0)), Pvi(1700.0, 110.0));

            Issue issue = SingleIssue(built, "V-04", IssueSeverity.Error);
            Assert.Equal(20.0, double.Parse(issue.Data["overlap"], CultureInfo.InvariantCulture), 9);
            Assert.Equal(2, issue.Cells.Count);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void Fewer_than_two_PVIs_are_V07(int count)
        {
            var built = VerticalProfile.Build(Crest.Take(count).ToList());

            SingleIssue(built, "V-07", IssueSeverity.Error);
        }

        public static IEnumerable<object[]> ImpossibleCurves()
        {
            yield return new object[] { VerticalCurve.Parabola(0.0), "length" };
            yield return new object[] { VerticalCurve.Parabola(-10.0), "length" };
            yield return new object[] { VerticalCurve.Unsymmetric(0.0, 50.0), "lengthBefore" };
            yield return new object[] { VerticalCurve.Unsymmetric(50.0, -1.0), "lengthAfter" };
            yield return new object[] { VerticalCurve.Circular(0.0), "radius" };
            yield return new object[] { VerticalCurve.Circular(-100.0), "radius" };
        }

        [Theory]
        [MemberData(nameof(ImpossibleCurves))]
        public void A_curve_length_or_radius_of_zero_or_less_is_C04(VerticalCurve curve, string field)
        {
            var built = BuildProfile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0, curve), Pvi(1500.0, 102.0));

            Issue issue = SingleIssue(built, "C-04", IssueSeverity.Error);
            Assert.Equal(field, issue.Data["field"]);
        }

        [Fact]
        public void An_interior_PVI_without_a_curve_is_an_angle_point_V08_Info_and_the_profile_computes()
        {
            var built = BuildProfile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0), Pvi(1500.0, 102.0));

            Assert.True(built.IsAvailable);
            Issue issue = SingleIssue(built, "V-08", IssueSeverity.Info);
            Assert.Empty(issue.Blocks);
            Assert.Equal(1200.0, double.Parse(issue.Data["station"], CultureInfo.InvariantCulture));
            Assert.Equal(-0.06, double.Parse(issue.Data["gradeChange"], CultureInfo.InvariantCulture), 15);
        }

        [Fact]
        public void PVIs_on_one_straight_grade_are_not_an_angle_point()
        {
            var built = BuildProfile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0), Pvi(1500.0, 120.0));

            Assert.Empty(built.Issues);
            Assert.False(built.Value.At(1200.0).Value.IsAnglePoint);
        }

        [Fact]
        public void V08s_limit_is_one_part_in_a_billion_of_the_grade()
        {
            // #100 item 4. 3.5 % typed through three PVIs gives grades of 0.03500000000000006 and 0.034999999999999934:
            // one straight grade. A change of 1e-8 on 4 % is an angle point.
            var oneGrade = BuildProfile(Pvi(1000.0, 100.0), Pvi(1100.1, 103.5035), Pvi(1300.4, 110.514));
            var aSmallBreak = BuildProfile(Pvi(0.0, 0.0), Pvi(1000.0, 40.0), Pvi(2000.0, 80.00001));

            Assert.Empty(oneGrade.Issues);
            Assert.False(oneGrade.Value.At(1100.1).Value.IsAnglePoint);
            Assert.Equal("V-08", Assert.Single(aSmallBreak.Issues).RuleId);
        }

        [Fact]
        public void At_an_angle_point_the_grade_has_two_values_and_the_elevation_one()
        {
            var profile = Profile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0), Pvi(1500.0, 102.0));

            ProfilePoint at = profile.At(1200.0).Value;
            ProfilePoint justBefore = profile.At(1200.0 - 0.5e-9).Value;
            ProfilePoint after = profile.At(1200.001).Value;

            Assert.True(at.IsAnglePoint);
            Assert.Equal(108.0, at.Elevation, 12);
            Assert.Equal(0.04, at.GradeBehind, 15);
            Assert.Equal(-0.02, at.GradeAhead, 15);
            Assert.True(justBefore.IsAnglePoint, "a rounding short of the angle point is at it (design 4.4.3)");
            Assert.Equal(-0.02, justBefore.GradeAhead, 15);
            Assert.False(after.IsAnglePoint);
            Assert.Equal(after.GradeBehind, after.GradeAhead);
        }

        [Fact]
        public void Past_a_curves_ends_by_any_amount_the_grade_line_answers()
        {
            // A curve holds from its start to its end exactly: the next station either way is on its grade line,
            // whose grade is exact.
            var profile = Profile(Crest);
            Func<double, long, double> step = (s, ulps) =>
                BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(s) + ulps);

            Assert.Equal(0.04, profile.At(step(1120.0, -1)).Value.GradeAhead);
            Assert.Equal(-0.02, profile.At(step(1280.0, 1)).Value.GradeAhead);
        }

        [Theory]
        [InlineData(1120.0)]
        [InlineData(1280.0)]
        public void At_a_curve_end_the_elevation_and_the_grade_are_continuous(double end)
        {
            var profile = Profile(Crest);

            ProfilePoint behind = profile.At(end - 1e-7).Value;
            ProfilePoint ahead = profile.At(end + 1e-7).Value;

            Assert.True(Math.Abs(ahead.Elevation - behind.Elevation) <= 2e-7 * 0.04 + 1e-12);
            Assert.True(Math.Abs(ahead.GradeAhead - behind.GradeAhead) <= 1e-9);
            Assert.Equal(profile.At(end).Value.GradeBehind, profile.At(end).Value.GradeAhead);
        }

        [Fact]
        public void A_station_within_the_slack_is_inside_and_beyond_it_is_outside()
        {
            var profile = Profile(Crest);

            Assert.True(profile.At(1000.0 - 0.5e-9).IsOk);
            Assert.True(profile.At(1500.0 + 0.5e-9).IsOk);
            var before = profile.At(1000.0 - 2e-9);
            Assert.Equal(EvaluationStatus.OutsideRange, before.Status);
            Assert.Equal(1000.0 - 2e-9, before.Requested);
            Assert.Equal(1000.0, before.RangeFrom);
            Assert.Equal(1500.0, before.RangeTo);
            Assert.Equal(EvaluationStatus.OutsideRange, profile.At(1500.0 + 2e-9).Status);
        }

        [Fact]
        public void The_circle_is_exact_and_never_the_parabola_of_the_same_K()
        {
            const double g = 0.05;
            const double r = 2000.0;
            var profile = Profile(Pvi(0.0, 0.0), Pvi(500.0, 500.0 * g, VerticalCurve.Circular(r)), Pvi(1000.0, 0.0));

            double apex = profile.At(500.0).Value.Elevation;

            // A crest tangent to +g and -g sits R(sqrt(1 + g^2) - 1) below the PVI; the parabola with the same K,
            // L = R |g2 - g1|, sits R g^2 / 2 below it: about R g^4 / 8 = 1.6 mm higher.
            double circle = 500.0 * g - r * (Math.Sqrt(1.0 + g * g) - 1.0);
            double parabola = 500.0 * g - r * g * g / 2.0;
            Assert.Equal(circle, apex, 9);
            Assert.True(Math.Abs(apex - parabola) > 1e-3, "the circle was computed as a parabola");
            Assert.Equal(0.0, profile.At(500.0).Value.GradeAhead, 12);
        }

        [Fact]
        public void The_unsymmetric_parabola_meets_the_PVI_with_INDOTs_offset_and_common_grade()
        {
            var profile = Profile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0, VerticalCurve.Unsymmetric(80.0, 120.0)),
                                  Pvi(1500.0, 102.0));

            ProfilePoint atPvi = profile.At(1200.0).Value;

            // INDOT Figure 44-3H: M = L1 L2 (g2 - g1) / (2 (L1 + L2)); gm = (g1 L1 + g2 L2) / (L1 + L2).
            Assert.Equal(108.0 + 80.0 * 120.0 * (-0.06) / (2.0 * 200.0), atPvi.Elevation, 9);
            Assert.Equal((0.04 * 80.0 - 0.02 * 120.0) / 200.0, atPvi.GradeAhead, 12);
            VerticalCurveInfo info = profile.Curves.Single();
            Assert.Equal(1120.0, info.StartStation, 9);
            Assert.Equal(1320.0, info.EndStation, 9);
        }

        [Fact]
        public void Curves_lists_each_curve_with_its_ends_and_a_circle_with_its_lengths()
        {
            var profile = Profile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0, VerticalCurve.Parabola(160.0)),
                                  Pvi(1500.0, 99.0, VerticalCurve.Unsymmetric(80.0, 120.0)),
                                  Pvi(1800.0, 105.0, VerticalCurve.Circular(6000.0)), Pvi(2100.0, 96.0));

            Assert.Equal(new[] { VerticalCurveKind.SymmetricParabola, VerticalCurveKind.UnsymmetricParabola, VerticalCurveKind.Circular },
                         profile.Curves.Select(c => c.Kind).ToArray());
            Assert.Equal(new[] { 1, 2, 3 }, profile.Curves.Select(c => c.PviIndex).ToArray());
            VerticalCurveInfo sym = profile.Curves[0];
            Assert.Equal(1120.0, sym.StartStation, 9);
            Assert.Equal(104.8, sym.StartElevation, 9);
            Assert.Equal(1280.0, sym.EndStation, 9);
            Assert.Equal(108.0 - 0.03 * 80.0, sym.EndElevation, 9);
            Assert.Null(sym.TangentLength);
            Assert.Null(sym.ArcLength);
            Assert.NotNull(profile.Curves[2].TangentLength);
            Assert.NotNull(profile.Curves[2].ArcLength);
            Assert.Same(profile.Pvis[3], profile.Curves[2].Pvi);
        }

        [Fact]
        public void The_profile_keeps_its_own_copy_of_the_PVIs()
        {
            var pvis = Crest.ToList();
            var profile = VerticalProfile.Build(pvis).Value;

            pvis.Add(Pvi(1800.0, 90.0));

            Assert.Equal(1500.0, profile.EndStation);
            Assert.Equal(3, profile.Pvis.Count);
        }

        [Fact]
        public void Programming_errors_throw()
        {
            Assert.Throws<ArgumentNullException>(() => VerticalProfile.Build(null));
            Assert.ThrowsAny<ArgumentException>(() => VerticalProfile.Build(new Pvi[] { null, Crest[0] }));
            Assert.Throws<ArgumentNullException>(() => new Pvi(0.0, 0.0, null, SourceRef.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => VerticalCurve.Parabola(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => VerticalCurve.Circular(double.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Pvi(double.NaN, 0.0, VerticalCurve.None, SourceRef.None));
        }
    }
}
