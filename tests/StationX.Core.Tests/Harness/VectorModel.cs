using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;
using Newtonsoft.Json.Linq;

namespace StationX.Core.Tests.Harness
{
    /// <summary>
    /// Builds the core's objects from the vector files' inputs, which are in the math frame already
    /// (facts-geometry 1.1): curvature and offsets positive to the left, slopes outward from the crown.
    /// </summary>
    internal static class VectorModel
    {
        public static ElementKind KindOf(string name)
        {
            switch (name)
            {
                case "line":
                case "LINE":
                    return ElementKind.Straight;
                case "arc":
                case "CIRCULARARC":
                    return ElementKind.Arc;
                case "clothoid":
                case "CLOTHOID":
                    return ElementKind.Clothoid;
                default:
                    throw new ArgumentException("Unknown element kind " + name, nameof(name));
            }
        }

        public static Built<HorizontalAlignment> BuildAlignment(double e, double n, double heading, double station,
                                                               IEnumerable<HorizontalElement> elements)
        {
            var start = new AlignmentStart(station, new PlanPoint(e, n), heading, SourceRef.None);
            return HorizontalAlignment.Build(start, elements.ToList());
        }

        public static HorizontalAlignment Alignment(double e, double n, double heading, double station,
                                                    IEnumerable<HorizontalElement> elements)
        {
            return Require(BuildAlignment(e, n, heading, station, elements), "road axis");
        }

        /// <summary>Elements as the files write them: [kind, length, start curvature, end curvature].</summary>
        public static IEnumerable<HorizontalElement> Elements(JArray elements)
        {
            return elements.Select(el => new HorizontalElement(
                KindOf((string)el[0]), (double)el[1], (double)el[2], (double)el[3], SourceRef.None));
        }

        /// <summary>An axis spec: start_E/start_e, start_N/start_n, start_heading, start_station, elements.</summary>
        public static Built<HorizontalAlignment> BuildAlignment(JObject spec)
        {
            double e = (double)(spec["start_E"] ?? spec["start_e"]);
            double n = (double)(spec["start_N"] ?? spec["start_n"]);
            return BuildAlignment(e, n, (double)spec["start_heading"], (double)spec["start_station"],
                                  Elements((JArray)spec["elements"]));
        }

        public static HorizontalAlignment Alignment(JObject spec)
        {
            return Require(BuildAlignment(spec), "road axis");
        }

        /// <summary>PVIs as [station, elevation, curve]; curve = null | ["sym", L] | ["unsym", L1, L2] | ["circ", R].</summary>
        public static IReadOnlyList<Pvi> Pvis(JArray pvis)
        {
            return pvis.Select(p => new Pvi((double)p[0], (double)p[1], Curve(p[2]), SourceRef.None)).ToList();
        }

        public static VerticalCurve Curve(JToken curve)
        {
            if (curve == null || curve.Type == JTokenType.Null) return VerticalCurve.None;
            switch ((string)curve[0])
            {
                case "sym":
                    return VerticalCurve.Parabola((double)curve[1]);
                case "unsym":
                    return VerticalCurve.Unsymmetric((double)curve[1], (double)curve[2]);
                case "circ":
                    return VerticalCurve.Circular((double)curve[1]);
                default:
                    throw new ArgumentException("Unknown curve " + curve, nameof(curve));
            }
        }

        public static Built<VerticalProfile> BuildProfile(JArray pvis)
        {
            return VerticalProfile.Build(Pvis(pvis));
        }

        public static VerticalProfile Profile(JArray pvis)
        {
            return Require(BuildProfile(pvis), "profile");
        }

        /// <summary>Crossfall rows as [station, qL, qR, crown offset], with one surfacing for every row.</summary>
        public static Built<RoadSurface> BuildSurface(JArray rows, double surfacing)
        {
            var list = rows.Select(r => new SurfaceRow((double)r[0], (double)r[1], (double)r[2], (double)r[3],
                                                       surfacing, SourceRef.None)).ToList();
            return RoadSurface.Build(list);
        }

        public static RoadSurface Surface(JArray rows, double surfacing)
        {
            return Require(BuildSurface(rows, surfacing), "road surface");
        }

        /// <summary>Offset rows as [station, offset].</summary>
        public static SecondaryAxis Axis(string name, JArray rows)
        {
            var list = rows.Select(r => new OffsetRow((double)r[0], (double)r[1], SourceRef.None)).ToList();
            return Require(SecondaryAxis.Build(name, list), "secondary axis");
        }

        public static T Require<T>(Built<T> built, string what) where T : class
        {
            if (built.IsAvailable) return built.Value;
            throw new InvalidOperationException("The " + what + " was not built: "
                + string.Join("; ", built.Issues.Select(i => i.RuleId + " " + i.Severity)));
        }

        public static T Ok<T>(Evaluation<T> evaluation, string what)
        {
            if (evaluation.IsOk) return evaluation.Value;
            throw new InvalidOperationException(what + ": " + evaluation.Status + " (requested "
                + evaluation.Requested + ", range " + evaluation.RangeFrom + " to " + evaluation.RangeTo + ")");
        }
    }
}
