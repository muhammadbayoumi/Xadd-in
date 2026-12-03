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
