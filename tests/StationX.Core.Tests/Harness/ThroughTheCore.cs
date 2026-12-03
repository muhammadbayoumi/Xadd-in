using System;
using mbi.stationx.core;

namespace StationX.Core.Tests.Harness
{
    /// <summary>
    /// Quantities the vector files print that are not the core's own outputs, each derived here from the core's
    /// public results by its textbook definition. The substance (the clothoid, the frame, the surface) is always
    /// the core's.
    /// </summary>
    internal static class ThroughTheCore
    {
        /// <summary>
        /// C(z) and S(z) (DLMF 7.2.7, 7.2.8): C + iS = ∫0^z exp(iπw²/2) dw is the end point of a clothoid started at
        /// the origin heading +E with curvature 0 and curvature rate π (facts-geometry 1.3).
        /// </summary>
        public static void Fresnel(double z, out double c, out double s)
        {
            double a = Math.Abs(z);
            var clothoid = new HorizontalElement(ElementKind.Clothoid, a, 0.0, Math.PI * a, SourceRef.None);
            var axis = VectorModel.Alignment(0.0, 0.0, 0.0, 0.0, new[] { clothoid });
            AxisState end = VectorModel.Ok(axis.At(a), "the Fresnel clothoid's end");
            double sign = z < 0 ? -1.0 : 1.0;
            c = sign * end.Point.E;
            s = sign * end.Point.N;
        }

        /// <summary>The standard quantities of a clothoid from a straight to radius R over L (facts-geometry 1.2).</summary>
        public sealed class ClothoidQuantities
        {
            public double A;
            public double Tau;
            public double X;
            public double Y;
            public double P;
            public double K;
            public double TLong;
            public double TShort;
            public double Chord;
        }

        /// <summary>
        /// X, Y and τ are the core's end point and heading of a left clothoid from curvature 0 to 1/R, started at the
        /// origin heading +E (its own tangent frame); the rest follow by definition: p = Y - R(1 - cos τ),
        /// k = X - R sin τ, long tangent X - Y / tan τ, short tangent Y / sin τ, A = sqrt(R L).
        /// </summary>
        public static ClothoidQuantities Standard(double length, double radius)
        {
            var clothoid = new HorizontalElement(ElementKind.Clothoid, length, 0.0, 1.0 / radius, SourceRef.None);
            var axis = VectorModel.Alignment(0.0, 0.0, 0.0, 0.0, new[] { clothoid });
            AxisState end = VectorModel.Ok(axis.At(length), "the clothoid's end");
            double x = end.Point.E;
            double y = end.Point.N;
            double tau = end.Heading;
            return new ClothoidQuantities
            {
                A = Math.Sqrt(radius * length),
                Tau = tau,
                X = x,
                Y = y,
                P = y - radius * (1.0 - Math.Cos(tau)),
                K = x - radius * Math.Sin(tau),
                TLong = x - y / Math.Tan(tau),
                TShort = y / Math.Sin(tau),
                Chord = Math.Sqrt(x * x + y * y),
            };
        }
    }
}
