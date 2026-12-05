using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;

namespace StationX.Core.Tests.Support
{
    /// <summary>Short builders for hand-written cases, all in the math frame (positive to the left).</summary>
    internal static class Make
    {
        public const double StartStation = 1000.0;
        public const double StartE = 663000.0;
        public const double StartN = 2705000.0;
        public const double StartHeading = 0.4;

        public static HorizontalElement Straight(double length)
        {
            return new HorizontalElement(ElementKind.Straight, length, 0.0, 0.0, SourceRef.None);
        }

        public static HorizontalElement Arc(double length, double curvature)
        {
            return new HorizontalElement(ElementKind.Arc, length, curvature, curvature, SourceRef.None);
        }

        public static HorizontalElement Clothoid(double length, double startCurvature, double endCurvature)
        {
            return new HorizontalElement(ElementKind.Clothoid, length, startCurvature, endCurvature, SourceRef.None);
        }

        public static AlignmentStart Start(double station = StartStation, double e = StartE, double n = StartN,
                                           double heading = StartHeading)
        {
            return new AlignmentStart(station, new PlanPoint(e, n), heading, SourceRef.None);
        }

        public static Built<HorizontalAlignment> BuildRoad(params HorizontalElement[] elements)
        {
            return HorizontalAlignment.Build(Start(), elements);
        }

        public static HorizontalAlignment Road(params HorizontalElement[] elements)
        {
            return Available(BuildRoad(elements));
        }

        public static Pvi Pvi(double station, double elevation, VerticalCurve curve = null)
        {
            return new Pvi(station, elevation, curve ?? VerticalCurve.None, SourceRef.None);
        }

        public static Built<VerticalProfile> BuildProfile(params Pvi[] pvis)
        {
            return VerticalProfile.Build(pvis);
        }

        public static VerticalProfile Profile(params Pvi[] pvis)
        {
            return Available(BuildProfile(pvis));
        }

        public static SurfaceRow Row(double station, double leftSlope, double rightSlope, double crownOffset = 0.0,
                                     double surfacing = 0.0)
        {
            return new SurfaceRow(station, leftSlope, rightSlope, crownOffset, surfacing, SourceRef.None);
        }

        public static Built<RoadSurface> BuildSurface(params SurfaceRow[] rows)
        {
            return RoadSurface.Build(rows);
        }

        public static RoadSurface Surface(params SurfaceRow[] rows)
        {
            return Available(BuildSurface(rows));
        }

        public static Built<SecondaryAxis> BuildAxis(params (double station, double offset)[] rows)
        {
            return SecondaryAxis.Build("Bridge axis",
                rows.Select(r => new OffsetRow(r.station, r.offset, SourceRef.None)).ToList());
        }

        public static SecondaryAxis Axis(params (double station, double offset)[] rows)
        {
            return Available(BuildAxis(rows));
        }

        public static T Available<T>(Built<T> built) where T : class
        {
            Xunit.Assert.True(built.IsAvailable,
                "Expected the object to be built, but: " + string.Join("; ", built.Issues.Select(i => i.RuleId)));
            return built.Value;
        }

        public static IReadOnlyList<string> Rules(this IEnumerable<Issue> issues)
        {
            return issues.Select(i => i.RuleId).ToList();
        }
    }
}
