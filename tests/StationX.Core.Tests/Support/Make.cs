using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;

namespace StationX.Core.Tests.Support
{
    /// <summary>Short builders for hand-written cases, all in the math frame (positive to the left).</summary>
    internal static class Make
    {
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

        public static T Available<T>(Built<T> built) where T : class
        {
            Xunit.Assert.True(built.IsAvailable,
                "Expected the object to be built, but: " + string.Join("; ", built.Issues.Select(i => i.RuleId)));
            return built.Value;
        }
    }
}
