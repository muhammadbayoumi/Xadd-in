using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;
using StationX.Core.Tests.Support;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// The geometry properties of design 4.8 (SX 8.5), each over 200 seeded cases. The fingerprint's invariances
    /// belong to the shell's tests and "fixes clear their issue" to the table reader's (piece SX-3).
    /// </summary>
    public class GeometryPropertyTests
    {
        // ---------------------------------------------------------------- generators and checks

        private static void Near(double expected, double actual, double tolerance, string what)
        {
            if (!(Math.Abs(expected - actual) <= tolerance))
                throw new Exception(what + ": expected " + expected.ToString("R") + ", got " + actual.ToString("R")
                                    + " (off by " + (actual - expected).ToString("R") + ", tolerance " + tolerance + ")");
        }

        // ---------------------------------------------------------------- the profile

        private sealed class RandomProfile
        {
            public readonly List<Pvi> Pvis = new List<Pvi>();
            public readonly List<double> CurveEnds = new List<double>();
            public double MaxGrade;
        }

        /// <summary>
        /// 2 to 8 PVIs from <paramref name="from"/> to at least <paramref name="to"/>, grades up to 8 %, every curve kind
        /// sized to stay on its own grade lines.
        /// </summary>
        private static RandomProfile Profile(SplitMix64 r, double from, double to)
        {
            var p = new RandomProfile();
            int n = r.Int(2, 8);
            var gaps = new double[n];
            var grades = new double[n];
            for (int i = 1; i < n; i++)
            {
                gaps[i] = r.Range(60.0, 300.0);
                grades[i] = r.Range(-0.08, 0.08);
            }
            double total = gaps.Sum();
            double stretch = from + total < to ? (to - from + 10.0) / total : 1.0;
            var s = new double[n];
            var z = new double[n];
            s[0] = from;
            z[0] = r.Range(50.0, 800.0);
            for (int i = 1; i < n; i++)
            {
                s[i] = s[i - 1] + stretch * gaps[i];
                z[i] = z[i - 1] + grades[i] * (s[i] - s[i - 1]);
            }
            var curves = Enumerable.Repeat(VerticalCurve.None, n).ToArray();
            double usedAfterPrevious = 0.0;
            for (int i = 1; i < n - 1; i++)
            {
                double before = s[i] - s[i - 1] - usedAfterPrevious;
                double after = 0.5 * (s[i + 1] - s[i]);
                double g1 = (z[i] - z[i - 1]) / (s[i] - s[i - 1]);
                double g2 = (z[i + 1] - z[i]) / (s[i + 1] - s[i]);
                usedAfterPrevious = 0.0;
                switch (r.Int(0, 3))
                {
                    case 1:
                    {
                        double half = r.Range(0.1, 1.0) * Math.Min(before, after);
                        curves[i] = VerticalCurve.Parabola(2.0 * half);
                        p.CurveEnds.Add(s[i] - half);
                        p.CurveEnds.Add(s[i] + half);
                        usedAfterPrevious = half;
                        break;
                    }
                    case 2:
                    {
                        double l1 = r.Range(0.1, 1.0) * before;
                        double l2 = r.Range(0.1, 1.0) * after;
                        curves[i] = VerticalCurve.Unsymmetric(l1, l2);
                        p.CurveEnds.Add(s[i] - l1);
                        p.CurveEnds.Add(s[i] + l2);
                        usedAfterPrevious = l2;
                        break;
                    }
                    case 3:
                    {
                        double a1 = Math.Atan(g1);
                        double a2 = Math.Atan(g2);
                        double tanHalf = Math.Tan(0.5 * Math.Abs(a2 - a1));
                        if (tanHalf < 1e-4) break;
                        double radius = r.Range(0.1, 1.0)
                                        * Math.Min(before / Math.Cos(a1), after / Math.Cos(a2)) / tanHalf;
                        double tangent = radius * tanHalf;
                        curves[i] = VerticalCurve.Circular(radius);
                        p.CurveEnds.Add(s[i] - tangent * Math.Cos(a1));
                        p.CurveEnds.Add(s[i] + tangent * Math.Cos(a2));
                        usedAfterPrevious = tangent * Math.Cos(a2);
                        break;
                    }
                }
            }
            for (int i = 0; i < n; i++)
            {
                p.Pvis.Add(new Pvi(s[i], z[i], curves[i], SourceRef.None));
                if (i > 0) p.MaxGrade = Math.Max(p.MaxGrade, Math.Abs((z[i] - z[i - 1]) / (s[i] - s[i - 1])));
            }
            return p;
        }

        [Fact]
        public void Elevation_is_continuous_everywhere_and_the_grade_except_at_angle_points()
        {
            Property.ForAll("profile continuity", 0x5A11_0007UL, r =>
            {
                double from = r.Range(0.0, 3000.0);
                var random = Profile(r, from, from);
                var profile = Make.Available(VerticalProfile.Build(random.Pvis));
                const double delta = 1e-6;

                foreach (double c in random.CurveEnds)
                {
                    ProfilePoint behind = profile.At(c - delta).Value;
                    ProfilePoint ahead = profile.At(c + delta).Value;
                    Near(behind.Elevation, ahead.Elevation, 2.0 * delta * random.MaxGrade + 1e-9, "elevation at curve end " + c);
                    Near(behind.GradeAhead, ahead.GradeAhead, 1e-6, "grade at curve end " + c);
                }
                for (int i = 1; i < random.Pvis.Count - 1; i++)
                {
                    Pvi pvi = random.Pvis[i];
                    ProfilePoint at = profile.At(pvi.Station).Value;
                    ProfilePoint behind = profile.At(pvi.Station - delta).Value;
                    ProfilePoint ahead = profile.At(pvi.Station + delta).Value;
                    Near(behind.Elevation, ahead.Elevation, 2.0 * delta * random.MaxGrade + 1e-9, "elevation at PVI " + i);
                    if (pvi.Curve.Kind == VerticalCurveKind.None)
                    {
                        Pvi prev = random.Pvis[i - 1];
                        Pvi next = random.Pvis[i + 1];
                        Near(pvi.Elevation, at.Elevation, 1e-9, "elevation at angle point " + i);
                        Near((pvi.Elevation - prev.Elevation) / (pvi.Station - prev.Station), at.GradeBehind, 1e-12, "grade behind");
                        Near((next.Elevation - pvi.Elevation) / (next.Station - pvi.Station), at.GradeAhead, 1e-12, "grade ahead");
                    }
                    else
                    {
                        Near(behind.GradeAhead, ahead.GradeAhead, 1e-6, "grade through the curve at PVI " + i);
                    }
                }
            });
        }
    }
}
