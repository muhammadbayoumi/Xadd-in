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

        /// <summary>
        /// 1 to <paramref name="maxCount"/> elements of every kind and every clothoid shape (out of and into a straight,
        /// egg-shaped, reverse), radii 150 to 3000 m, the absolute turn bounded by <paramref name="maxTurn"/>.
        /// </summary>
        private static List<HorizontalElement> Elements(SplitMix64 r, int maxCount, double maxTurn)
        {
            var list = new List<HorizontalElement>();
            int count = r.Int(1, maxCount);
            double turned = 0.0;
            for (int i = 0; i < count; i++)
            {
                var kind = (ElementKind)r.Int(0, 2);
                double k1 = 0.0;
                double k2 = 0.0;
                if (kind == ElementKind.Arc)
                {
                    k1 = k2 = r.Curvature(150.0, 3000.0);
                }
                else if (kind == ElementKind.Clothoid)
                {
                    switch (r.Int(0, 3))
                    {
                        case 0: k2 = r.Curvature(150.0, 3000.0); break;
                        case 1: k1 = r.Curvature(150.0, 3000.0); break;
                        case 2:
                            k1 = r.Curvature(150.0, 3000.0);
                            k2 = Math.Sign(k1) * Math.Abs(r.Curvature(150.0, 3000.0));
                            if (k2 == k1) k2 = 1.1 * k1;
                            break;
                        default:
                            k1 = r.Curvature(150.0, 3000.0);
                            k2 = -Math.Sign(k1) * Math.Abs(r.Curvature(150.0, 3000.0));
                            break;
                    }
                }
                double length = r.Range(20.0, 200.0);
                double bound = 0.5 * (Math.Abs(k1) + Math.Abs(k2)) * length;
                if (turned + bound > maxTurn)
                {
                    if (bound == 0.0) break;
                    length *= (maxTurn - turned) / bound;
                    if (length < 1.0) break;
                    bound = maxTurn - turned;
                }
                turned += bound;
                list.Add(new HorizontalElement(kind, length, k1, k2, SourceRef.None));
            }
            if (list.Count == 0) list.Add(Make.Straight(r.Range(20.0, 200.0)));
            return list;
        }

        private static HorizontalAlignment Road(SplitMix64 r, IEnumerable<HorizontalElement> elements,
                                                double e = double.NaN, double n = double.NaN, double heading = double.NaN)
        {
            var start = new AlignmentStart(r.Range(0.0, 5000.0),
                new PlanPoint(double.IsNaN(e) ? r.Range(-1e6, 1e6) : e, double.IsNaN(n) ? r.Range(1e6, 3e6) : n),
                double.IsNaN(heading) ? r.Range(-Math.PI, Math.PI) : heading, SourceRef.None);
            return Make.Available(HorizontalAlignment.Build(start, elements.ToList()));
        }

        private static double MaxCurvature(IEnumerable<HorizontalElement> elements)
        {
            return elements.Max(el => Math.Max(Math.Abs(el.StartCurvature), Math.Abs(el.EndCurvature)));
        }

        private static double Distance(PlanPoint a, PlanPoint b)
        {
            double de = a.E - b.E;
            double dn = a.N - b.N;
            return Math.Sqrt(de * de + dn * dn);
        }

        private static void Near(double expected, double actual, double tolerance, string what)
        {
            if (!(Math.Abs(expected - actual) <= tolerance))
                throw new Exception(what + ": expected " + expected.ToString("R") + ", got " + actual.ToString("R")
                                    + " (off by " + (actual - expected).ToString("R") + ", tolerance " + tolerance + ")");
        }

        // ---------------------------------------------------------------- the road axis

        [Fact]
        public void Forward_then_inverse_returns_the_station_and_offset()
        {
            Property.ForAll("forward then inverse", 0x5A11_0001UL, r =>
            {
                var elements = Elements(r, 12, Math.PI / 2.0);
                var road = Road(r, elements);
                double kmax = MaxCurvature(elements);
                double vmax = kmax == 0.0 ? 25.0 : Math.Min(25.0, 0.9 / kmax);
                double s = r.Range(road.StartStation, road.EndStation);
                double v = r.Range(-vmax, vmax);

                PlanPoint p = road.PointAt(s, v).Value;
                var found = road.Locate(p);

                if (!found.IsOk) throw new Exception("no foot for s=" + s + " v=" + v + ": " + found.Status);
                Near(s, found.Value.Station, 1e-6, "station");
                Near(v, found.Value.Offset, 1e-6, "offset");
            });
        }

        [Fact]
        public void Position_and_heading_are_continuous_at_every_element_end()
        {
            Property.ForAll("continuity", 0x5A11_0002UL, r =>
            {
                var elements = Elements(r, 12, 4.0 * Math.PI);
                var road = Road(r, elements);
                double kmax = MaxCurvature(elements);
                const double delta = 1e-7;
                foreach (AxisState end in road.ElementEnds.Skip(1).Take(road.ElementEnds.Count - 2))
                {
                    AxisState behind = road.At(end.Station - delta).Value;
                    AxisState ahead = road.At(end.Station + delta).Value;
                    Near(0.0, Distance(behind.Point, ahead.Point) - 2.0 * delta, 1e-8, "position step at " + end.Station);
                    Near(behind.Heading, ahead.Heading, 2.0 * delta * kmax + 1e-12, "heading step at " + end.Station);
                }
            });
        }

        [Fact]
        public void Heading_follows_the_integral_of_curvature_and_chords_converge_to_the_stations()
        {
            Property.ForAll("integral of curvature", 0x5A11_0003UL, r =>
            {
                var elements = Elements(r, 6, 2.0 * Math.PI);
                var road = Road(r, elements, e: 0.0, n: 0.0);
                double kmax = MaxCurvature(elements);

                double integral = elements.Sum(el => 0.5 * (el.StartCurvature + el.EndCurvature) * el.Length);
                double turn = road.At(road.EndStation).Value.Heading - road.ElementEnds[0].Heading;
                Near(integral, turn, 1e-12 * (1.0 + Math.Abs(integral)), "total turn");

                // Chords over 0.5 m steps: shorter than the arc by about kappa^2 h^3 / 24 each, never longer.
                const double h = 0.5;
                int steps = (int)Math.Ceiling((road.EndStation - road.StartStation) / h);
                double sum = 0.0;
                PlanPoint previous = road.At(road.StartStation).Value.Point;
                for (int i = 1; i <= steps; i++)
                {
                    double s = Math.Min(road.StartStation + i * h, road.EndStation);
                    PlanPoint next = road.At(s).Value.Point;
                    sum += Distance(previous, next);
                    previous = next;
                }
                double length = road.EndStation - road.StartStation;
                double shortfall = length - sum;
                if (shortfall < -1e-9 || shortfall > length * kmax * kmax * h * h / 24.0 + 1e-9)
                    throw new Exception("chords sum to " + sum + " over " + length + " m of stations");

                // The heading is the direction the axis moves in.
                double sMid = r.Range(road.StartStation + 0.01, road.EndStation - 0.01);
                PlanPoint a = road.At(sMid - 1e-3).Value.Point;
                PlanPoint b = road.At(sMid + 1e-3).Value.Point;
                double chordDirection = Math.Atan2(b.N - a.N, b.E - a.E);
                double heading = road.At(sMid).Value.Heading;
                double diff = Math.IEEERemainder(chordDirection - heading, 2.0 * Math.PI);
                Near(0.0, diff, 1e-6, "chord direction against the heading");
            });
        }

        [Fact]
        public void A_rigid_motion_of_the_start_moves_every_point_rigidly()
        {
            Property.ForAll("rigid motion", 0x5A11_0004UL, r =>
            {
                var elements = Elements(r, 12, 4.0 * Math.PI);
                double heading = r.Range(-Math.PI, Math.PI);
                double turnBy = r.Range(-Math.PI, Math.PI);
                double de = r.Range(-1e7, 1e7);
                double dn = r.Range(-1e7, 1e7);
                var here = Road(r, elements, e: 0.0, n: 0.0, heading: heading);
                var start = new AlignmentStart(here.StartStation, new PlanPoint(de, dn), heading + turnBy, SourceRef.None);
                var there = Make.Available(HorizontalAlignment.Build(start, elements));

                double s = r.Range(here.StartStation, here.EndStation);
                double v = r.Range(-30.0, 30.0);
                PlanPoint p = here.PointAt(s, v).Value;
                PlanPoint q = there.PointAt(s, v).Value;

                double c = Math.Cos(turnBy);
                double sn = Math.Sin(turnBy);
                Near(de + c * p.E - sn * p.N, q.E, 1e-6, "E");
                Near(dn + sn * p.E + c * p.N, q.N, 1e-6, "N");
                Near(here.At(s).Value.Heading + turnBy, there.At(s).Value.Heading, 1e-12, "heading");
            });
        }

        [Fact]
        public void Mirroring_every_curvature_mirrors_the_plan_about_the_start_tangent()
        {
            Property.ForAll("mirror", 0x5A11_0005UL, r =>
            {
                var elements = Elements(r, 12, 4.0 * Math.PI);
                var mirrored = elements.Select(el => new HorizontalElement(
                    el.Kind, el.Length, -el.StartCurvature, -el.EndCurvature, SourceRef.None)).ToList();
                double heading = r.Range(-Math.PI, Math.PI);
                var road = Road(r, elements, e: 0.0, n: 0.0, heading: heading);
                var start = new AlignmentStart(road.StartStation, new PlanPoint(0.0, 0.0), heading, SourceRef.None);
                var mirror = Make.Available(HorizontalAlignment.Build(start, mirrored));

                double s = r.Range(road.StartStation, road.EndStation);
                double v = r.Range(-30.0, 30.0);
                PlanPoint p = road.PointAt(s, v).Value;
                PlanPoint q = mirror.PointAt(s, -v).Value;

                // In the start tangent's frame: along equal, across opposite.
                double c = Math.Cos(heading);
                double sn = Math.Sin(heading);
                Near(c * p.E + sn * p.N, c * q.E + sn * q.N, 1e-9, "along");
                Near(-(-sn * p.E + c * p.N), -sn * q.E + c * q.N, 1e-9, "across");
                Near(-(road.At(s).Value.Heading - heading), mirror.At(s).Value.Heading - heading, 1e-12, "turn");
            });
        }

        [Fact]
        public void A_reverse_clothoid_typed_as_two_rows_meeting_at_an_infinite_radius_is_the_single_element()
        {
            Property.ForAll("reverse clothoid", 0x5A11_0006UL, r =>
            {
                double k1 = -Math.Abs(r.Curvature(150.0, 3000.0));
                double k2 = Math.Abs(r.Curvature(150.0, 3000.0));
                if (r.Coin())
                {
                    double t = k1;
                    k1 = -k2;
                    k2 = -t;
                }
                double length = r.Range(20.0, 300.0);
                double inflection = length * Math.Abs(k1) / (Math.Abs(k1) + Math.Abs(k2));
                var single = Road(r, new[] { Make.Clothoid(length, k1, k2) }, e: 0.0, n: 0.0, heading: 0.3);
                var start = new AlignmentStart(single.StartStation, new PlanPoint(0.0, 0.0), 0.3, SourceRef.None);
                var twoRows = Make.Available(HorizontalAlignment.Build(start,
                    new[] { Make.Clothoid(inflection, k1, 0.0), Make.Clothoid(length - inflection, 0.0, k2) }));

                double s = r.Range(single.StartStation, single.EndStation);
                AxisState a = single.At(s).Value;
                AxisState b = twoRows.At(s).Value;
                Near(0.0, Distance(a.Point, b.Point), 1e-9, "position");
                Near(a.Heading, b.Heading, 1e-12, "heading");
                Near(a.Curvature, b.Curvature, 1e-12, "curvature");
            });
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
