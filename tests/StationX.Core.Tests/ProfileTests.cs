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

            Issue issue = SingleIssue(built, "V-01", IssueSeverity.Error);
            Assert.Equal(2, issue.Cells.Count);
            Assert.Equal(1200.0, double.Parse(issue.Data["station"], CultureInfo.InvariantCulture));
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
        public void At_an_angle_point_the_grade_has_two_values_and_the_elevation_one()
        {
            var profile = Profile(Pvi(1000.0, 100.0), Pvi(1200.0, 108.0), Pvi(1500.0, 102.0));

            ProfilePoint at = profile.At(1200.0).Value;
            ProfilePoint after = profile.At(1200.001).Value;

            Assert.True(at.IsAnglePoint);
            Assert.Equal(108.0, at.Elevation, 12);
            Assert.Equal(0.04, at.GradeBehind, 15);
            Assert.Equal(-0.02, at.GradeAhead, 15);
            Assert.False(after.IsAnglePoint);
            Assert.Equal(after.GradeBehind, after.GradeAhead);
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
