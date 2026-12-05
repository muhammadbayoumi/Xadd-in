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
        /// the origin heading +E with curvature 0 and curvature rate π (facts-geometry 1.3). Past z = √2 that clothoid
        /// turns more than the core allows one element (a full circle), so it is typed as ceil(z²) clothoids in a row,
        /// each turning at most π, whose curvatures meet exactly: the same curve, through the same public API.
        /// </summary>
        public static void Fresnel(double z, out double c, out double s)
        {
            double a = Math.Abs(z);
            int pieces = Math.Max(1, (int)Math.Ceiling(a * a));
            var at = new double[pieces + 1];
            for (int j = 0; j <= pieces; j++) at[j] = a * j / pieces;
            var clothoids = new HorizontalElement[pieces];
            for (int j = 0; j < pieces; j++)
            {
                clothoids[j] = new HorizontalElement(ElementKind.Clothoid, at[j + 1] - at[j], Math.PI * at[j],
                                                     Math.PI * at[j + 1], SourceRef.None);
            }
            var axis = VectorModel.Alignment(0.0, 0.0, 0.0, 0.0, clothoids);
            AxisState end = VectorModel.Ok(axis.At(axis.EndStation), "the Fresnel clothoid's end");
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

        /// <summary>
        /// For comparison only (facts-geometry 4.3): the section turned rigidly about the secondary axis by the
        /// crossfall's angle there, instead of sheared. Phase 1 places by shear and the core has no rotation; the
        /// study's two rotation cases are computed here from the core's frame, reference level and road surface.
        /// </summary>
        public static void Rotated(PlacementFrame frame, double referenceElevation, RoadSurface surface,
                                   double dX, double dY, out double e, out double n, out double z)
        {
            double s = frame.Station;
            double d = frame.Axis.Offset;
            double up = VectorModel.Ok(surface.Rise(s, d + 1e-3), "rise beside the axis");
            double down = VectorModel.Ok(surface.Rise(s, d - 1e-3), "rise beside the axis");
            double angle = Math.Atan((up - down) / 2e-3);
            double h = dX * Math.Cos(angle) - dY * Math.Sin(angle);
            e = frame.Origin.E + h * Math.Cos(frame.Direction);
            n = frame.Origin.N + h * Math.Sin(frame.Direction);
            z = referenceElevation + dX * Math.Sin(angle) + dY * Math.Cos(angle);
        }

        /// <summary>
        /// The sample workbooks' θ: degrees counter-clockwise from +E toward the workbook's +dX side, in [0, 360). The
        /// core's direction points left; the second workbook's +dX points right.
        /// </summary>
        public static double WorkbookTheta(double direction, string workbookDxSide)
        {
            double radians = workbookDxSide == "left" ? direction : direction - Math.PI;
            double degrees = radians * (180.0 / Math.PI);
            double reduced = degrees % 360.0;
            return reduced < 0 ? reduced + 360.0 : reduced;
        }
    }
}
