using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// The road axis: straights, arcs and clothoids chained tangentially from a start (owner rulings R8, R9). It
    /// carries the stations. Every computation runs relative to the start point, the local origin, and the origin is
    /// added back only when a value leaves (design 4.4.3).
    /// </summary>
    public sealed class HorizontalAlignment
    {
        /// <summary>The inverse scans the axis in steps of at most this length, metres (facts-geometry 1.6).</summary>
        private const double ScanLength = 10.0;

        /// <summary>... and of at most this change of heading, radians.</summary>
        private const double ScanTurn = 0.05;

        /// <summary>
        /// ... in at most this many steps of length per element, so an element longer than 10 km gets longer steps. Where
        /// |κ v| &lt; 1, g falls at most once in a step whatever its length, so no foot found there changes; the cap
        /// keeps the grid bounded when lengths are typed in millimetres (merge gate, re-review on #102).
        /// </summary>
        private const double MostLengthSteps = 1000.0;

        /// <summary>2^-52: the spacing of doubles relative to their size (not <c>double.Epsilon</c>, the least double).</summary>
        private const double RelativeRounding = 2.220446049250313e-16;

        /// <summary>
        /// The most one element may turn, radians, judged on its largest curvature times its length: one full circle,
        /// which for a clothoid out of a straight is the spiral angle of π that facts-geometry 1.3 allows. More is an
        /// impossible value (C-04): a radius typed in kilometres or as a curvature would curl the axis into hundreds of
        /// turns, and the clothoid's series pieces and the inverse's scan grow with the turn (merge gate, #102; #100).
        /// The vectors' relative tolerance, 1e-9, lets an exact full circle through its rounding.
        /// </summary>
        private const double MostTurn = 2.0 * Math.PI * (1.0 + 1e-9);

        /// <summary>Two feet closer than this along the axis are one foot found twice at a scan node, metres.</summary>
        private const double SameFoot = 1e-7;

        /// <summary>Two feet whose distances differ by less than this are equally near, metres.</summary>
        private const double EquallyNear = 1e-6;

        private readonly double _originE;
        private readonly double _originN;
        private readonly ElementKind[] _kinds;
        private readonly double[] _lengths;
        private readonly double[] _k1;
        private readonly double[] _k2;
        private readonly double[] _startStation;
        private readonly double[] _startX;
        private readonly double[] _startY;
        private readonly double[] _startHeading;
        private readonly double[] _startCos;
        private readonly double[] _startSin;

        // The inverse's scan nodes and the axis at each: fixed by the geometry, so computed once here. Computed per
        // call, they made 1,333 skewed points cost about 260 ms and 260 MB on 32-bit .NET Framework (merge gate, #102).
        private readonly double[] _scanStation;
        private readonly double[] _scanX;
        private readonly double[] _scanY;
        private readonly double[] _scanCos;
        private readonly double[] _scanSin;

        private HorizontalAlignment(AlignmentStart start, IReadOnlyList<HorizontalElement> elements, double[] k1,
                                    double[] k2)
        {
            int n = elements.Count;
            _originE = start.Point.E;
            _originN = start.Point.N;
            _kinds = new ElementKind[n];
            _lengths = new double[n];
            _k1 = k1;
            _k2 = k2;
            _startStation = new double[n];
            _startX = new double[n];
            _startY = new double[n];
            _startHeading = new double[n];
            _startCos = new double[n];
            _startSin = new double[n];
            var ends = new AxisState[n + 1];

            double s = start.Station;
            double x = 0.0;
            double y = 0.0;
            double heading = start.Heading;
            for (int i = 0; i < n; i++)
            {
                _kinds[i] = elements[i].Kind;
                _lengths[i] = elements[i].Length;
                _startStation[i] = s;
                _startX[i] = x;
                _startY[i] = y;
                _startHeading[i] = heading;
                _startCos[i] = Math.Cos(heading);
                _startSin[i] = Math.Sin(heading);
                ends[i] = new AxisState(s, World(x, y), heading, k1[i], i);

                double lx;
                double ly;
                double turn;
                double curvature;
                ElementGeometry.Local(_kinds[i], _lengths[i], k1[i], k2[i], _lengths[i],
                                      out lx, out ly, out turn, out curvature);
                x += lx * _startCos[i] - ly * _startSin[i];
                y += lx * _startSin[i] + ly * _startCos[i];
                heading += turn;
                s += _lengths[i];
            }
            ends[n] = new AxisState(s, World(x, y), heading, k2[n - 1], n - 1);
            StartStation = start.Station;
            EndStation = s;
            ElementEnds = new ReadOnlyCollection<AxisState>(ends);

            // Scan nodes every 10 m (at most 1,000 steps an element) and every 0.05 rad of turn within each element, the
            // last node on the end itself. The turn is bounded by C-04, so every element has at most 1,126 steps.
            var nodes = new List<double> { StartStation };
            for (int i = 0; i < n; i++)
            {
                double kMax = Math.Max(Math.Abs(k1[i]), Math.Abs(k2[i]));
                double lengthSteps = Math.Min(Math.Ceiling(_lengths[i] / ScanLength), MostLengthSteps);
                double turnSteps = Math.Ceiling(kMax * _lengths[i] / ScanTurn);
                int steps = (int)Math.Max(1.0, Math.Max(lengthSteps, turnSteps));
                for (int j = 1; j <= steps; j++)
                    nodes.Add(_startStation[i] + _lengths[i] * j / steps);
            }
            nodes[nodes.Count - 1] = EndStation;
            _scanStation = nodes.ToArray();
            _scanX = new double[_scanStation.Length];
            _scanY = new double[_scanStation.Length];
            _scanCos = new double[_scanStation.Length];
            _scanSin = new double[_scanStation.Length];
            for (int j = 0; j < _scanStation.Length; j++)
            {
                double nodeHeading;
                double nodeCurvature;
                Evaluate(_scanStation[j], out _scanX[j], out _scanY[j], out nodeHeading, out nodeCurvature);
                _scanCos[j] = Math.Cos(nodeHeading);
                _scanSin[j] = Math.Sin(nodeHeading);
            }
        }

        /// <summary>
        /// Builds the road axis. Errors: H-02 (an arc without a curvature, an arc whose two curvatures differ, a
        /// clothoid whose two are equal), H-03 (a length of 0 or less), H-06 (no elements), C-04 (an element whose
        /// largest curvature times its length passes a full circle). Warnings: H-02 (a straight with a curvature, which
        /// is ignored), H-04 (a clothoid's curvature at a joint differs from its neighbour's).
        /// </summary>
        public static Built<HorizontalAlignment> Build(AlignmentStart start, IReadOnlyList<HorizontalElement> elements)
        {
            Check.NotNull(start, nameof(start));
            Check.NotNull(elements, nameof(elements));
            var list = elements.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) throw new ArgumentException("Element " + i + " is null.", nameof(elements));
            }

            var issues = new List<Issue>();
            var roadAxis = new[] { new OutputKey(OutputKind.RoadAxis, null) };
            if (list.Count == 0)
            {
                issues.Add(new Issue(Rules.NoElements, IssueSeverity.Error, new[] { start.Source }, roadAxis, null));
                return new Built<HorizontalAlignment>(null, issues);
            }

            var k1 = new double[list.Count];
            var k2 = new double[list.Count];
            var misfits = new bool[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                HorizontalElement el = list[i];
                k1[i] = el.StartCurvature;
                k2[i] = el.EndCurvature;
                if (!(el.Length > 0.0))
                {
                    issues.Add(new Issue(Rules.ElementLength, IssueSeverity.Error, new[] { el.Source }, roadAxis,
                        new[] { IssueText.Pair("index", i), IssueText.Pair("length", el.Length) }));
                }

                string misfit = null;
                IssueSeverity severity = IssueSeverity.Error;
                switch (el.Kind)
                {
                    case ElementKind.Straight:
                        if (k1[i] != 0.0 || k2[i] != 0.0)
                        {
                            misfit = Misfits.StraightWithRadius;
                            severity = IssueSeverity.Warning;
                            k1[i] = 0.0;
                            k2[i] = 0.0;
                        }
                        break;
                    case ElementKind.Arc:
                        if (k1[i] == 0.0) misfit = Misfits.ArcWithoutRadius;
                        else if (k2[i] != k1[i]) misfit = Misfits.ArcRadiiDiffer;
                        break;
                    default:
                        if (k1[i] == k2[i]) misfit = Misfits.ClothoidRadiiEqual;
                        break;
                }
                if (misfit != null)
                {
                    misfits[i] = severity == IssueSeverity.Error;
                    issues.Add(new Issue(Rules.ElementFieldsDoNotFit, severity, new[] { el.Source },
                        severity == IssueSeverity.Error ? roadAxis : null,
                        new[] { IssueText.Pair("index", i), IssueText.Pair("reason", misfit) }));
                }

                double turn = Math.Max(Math.Abs(k1[i]), Math.Abs(k2[i])) * el.Length;
                if (turn > MostTurn)
                {
                    issues.Add(new Issue(Rules.ValueImpossible, IssueSeverity.Error, new[] { el.Source }, roadAxis,
                        new[] { IssueText.Pair("index", i), IssueText.Pair("field", "turn"), IssueText.Pair("value", turn) }));
                }
            }

            // A joint is judged only between elements whose fields fit their kind: an element in H-02 error has no
            // meaningful curvature, and its own fix changes the joint.
            for (int i = 0; i + 1 < list.Count; i++)
            {
                bool clothoidJoint = list[i].Kind == ElementKind.Clothoid || list[i + 1].Kind == ElementKind.Clothoid;
                if (clothoidJoint && !misfits[i] && !misfits[i + 1] && CurvaturesDiffer(k2[i], k1[i + 1]))
                {
                    issues.Add(new Issue(Rules.ClothoidJointRadius, IssueSeverity.Warning,
                        new[] { list[i].Source, list[i + 1].Source }, null,
                        new[]
                        {
                            IssueText.Pair("index", i + 1),
                            IssueText.Pair("endCurvature", k2[i]),
                            IssueText.Pair("startCurvature", k1[i + 1]),
                        }));
                }
            }

            if (issues.Any(issue => issue.Severity == IssueSeverity.Error))
                return new Built<HorizontalAlignment>(null, issues);
            return new Built<HorizontalAlignment>(new HorizontalAlignment(start, list, k1, k2), issues);
        }

        /// <summary>
        /// Two curvatures at a joint differ when they are further apart than the vectors' curvature tolerance:
        /// relative 1e-9 with a floor of 1e-6 1/m (facts-geometry 9.3). Equal typed radii pass exactly; a radius 1 mm
        /// off at R 300 m is reported (#100 item 4).
        /// </summary>
        private static bool CurvaturesDiffer(double a, double b)
        {
            return Math.Abs(a - b) > 1e-9 * Math.Max(Math.Max(Math.Abs(a), Math.Abs(b)), 1e-6);
        }

        /// <summary>The first station, metres.</summary>
        public double StartStation { get; }

        /// <summary>The last station, metres.</summary>
        public double EndStation { get; }

        /// <summary>The state at every element's start, and at the end: one more than the elements.</summary>
        public IReadOnlyList<AxisState> ElementEnds { get; }

        /// <summary>The axis at a station; OutsideRange beyond the ends (with <see cref="Precision.StationSlack"/>).</summary>
        public Evaluation<AxisState> At(double station)
        {
            Check.Finite(station, nameof(station));
            if (!Contains(station)) return Evaluation<AxisState>.Outside(station, StartStation, EndStation);
            double x;
            double y;
            double heading;
            double curvature;
            int index = Evaluate(station, out x, out y, out heading, out curvature);
            return Evaluation<AxisState>.Of(new AxisState(station, World(x, y), heading, curvature, index));
        }

        /// <summary>The point at a station and a lateral offset (metres, positive to the left).</summary>
        public Evaluation<PlanPoint> PointAt(double station, double offset)
        {
            Check.Finite(station, nameof(station));
            Check.Finite(offset, nameof(offset));
            if (!Contains(station)) return Evaluation<PlanPoint>.Outside(station, StartStation, EndStation);
            double x;
            double y;
            double heading;
            double curvature;
            Evaluate(station, out x, out y, out heading, out curvature);
            return Evaluation<PlanPoint>.Of(World(x - offset * Math.Sin(heading), y + offset * Math.Cos(heading)));
        }

        /// <summary>
        /// The inverse: a point's station and offset (facts-geometry 1.6). g(s) = (P - C(s)) · T(s) falls through 0 at
        /// every nearest foot and rises through 0 at every farthest point; the axis is scanned in steps, each fall is
        /// refined by Newton's method kept inside its bracket, and the nearest foot wins. OutsideRange when no foot
        /// lies on the axis (the point is before the start, after the end, or beyond a curve's centre with its foot
        /// past an end); Ambiguous when two feet are equally near, or the point sits at an arc's centre, where every
        /// station of the arc is a foot. The scan finds every foot of a point within |κ v| &lt; 1 of the axis, where g
        /// falls at most once per step; a point farther out, beside a clothoid's centres of curvature, can have a foot
        /// that two steps straddle unseen (#100).
        /// </summary>
        public Evaluation<StationOffset> Locate(PlanPoint point)
        {
            Check.Finite(point.E, nameof(point));
            Check.Finite(point.N, nameof(point));
            double px = point.E - _originE;
            double py = point.N - _originN;

            // g at each scan node, from the axis cached at the node: the same values FootFunction gives there.
            int last = _scanStation.Length - 1;
            var feet = new List<KeyValuePair<double, double>>();
            double gHere = ScanValue(px, py, 0);
            for (int j = 0; j < last; j++)
            {
                double gNext = ScanValue(px, py, j + 1);
                if (gHere >= 0.0 && gNext < 0.0)
                {
                    double s = Refine(px, py, _scanStation[j], _scanStation[j + 1], gHere);
                    AddFoot(feet, s, OffsetOf(px, py, s));
                }
                gHere = gNext;
            }
            // How well the point's own coordinates fix g: a world coordinate carries up to an ulp or so of rounding, a
            // few 1e-10 m at survey size, and a foot's station that divided by 1 - κv (merge gate, re-review on #102).
            double gRounding = 4.0 * RelativeRounding * Math.Max(1.0, Math.Max(Math.Abs(point.E), Math.Abs(point.N)));
            AddFootAtTheEnd(feet, px, py, StartStation, gRounding);
            AddFootAtTheEnd(feet, px, py, EndStation, gRounding);

            double centre = CentreRadius(px, py);
            if (feet.Count == 0)
            {
                return double.IsPositiveInfinity(centre)
                    ? Evaluation<StationOffset>.Outside(double.NaN, StartStation, EndStation)
                    : Evaluation<StationOffset>.AmbiguousAt(double.NaN);
            }
            var nearest = feet.OrderBy(f => Math.Abs(f.Value)).ToList();
            KeyValuePair<double, double> best = nearest[0];
            if (nearest.Count > 1 && Math.Abs(Math.Abs(nearest[1].Value) - Math.Abs(best.Value)) < EquallyNear)
                return Evaluation<StationOffset>.AmbiguousAt(double.NaN);
            if (centre - Math.Abs(best.Value) < EquallyNear)
                return Evaluation<StationOffset>.AmbiguousAt(double.NaN);
            return Evaluation<StationOffset>.Of(new StationOffset(best.Key, best.Value, IndexAt(best.Key)));
        }

        /// <summary>g = (P - C) · T at scan node <paramref name="j"/>, from the axis cached there.</summary>
        private double ScanValue(double px, double py, int j)
        {
            return (px - _scanX[j]) * _scanCos[j] + (py - _scanY[j]) * _scanSin[j];
        }

        /// <summary>
        /// Adds a foot at this end of the axis when g falls through 0 within <see cref="Precision.StationSlack"/> of
        /// it, on either side: the slack <see cref="At"/> allows there, judged on the station of the root, s - g / g',
        /// not on g. Where the point's own rounding (<paramref name="gRounding"/>, in g) blurs that station by more, it
        /// counts by that much: the inverse cannot tell those stations apart. A root the scan found there already
        /// stands for this one, and a root where g rises is a farthest point.
        /// </summary>
        private void AddFootAtTheEnd(List<KeyValuePair<double, double>> feet, double px, double py, double end,
                                     double gRounding)
        {
            double slope;
            double g = FootFunction(px, py, end, out slope);
            if (!(slope < 0.0)) return;
            double reach = Math.Max(Precision.StationSlack, gRounding / -slope);
            if (!(Math.Abs(g / slope) <= reach)) return;
            if (feet.Any(f => Math.Abs(f.Key - end) <= Math.Max(reach, SameFoot))) return;
            feet.Add(new KeyValuePair<double, double>(end, OffsetOf(px, py, end)));
        }

        private static void AddFoot(List<KeyValuePair<double, double>> feet, double station, double offset)
        {
            if (feet.Any(f => Math.Abs(f.Key - station) < SameFoot)) return;
            feet.Add(new KeyValuePair<double, double>(station, offset));
        }

        /// <summary>Newton's method on g, kept inside the bracket by bisection; it stops at |g| &lt; 1e-10 m.</summary>
        private double Refine(double px, double py, double lo, double hi, double gLo)
        {
            double s = gLo != 0.0 ? 0.5 * (lo + hi) : lo;
            for (int iteration = 0; iteration < 100; iteration++)
            {
                double slope;
                double gs = FootFunction(px, py, s, out slope);
                if (Math.Abs(gs) < Precision.InverseStop) break;
                if (gs > 0.0) lo = s;
                else hi = s;
                double next = slope != 0.0 ? s - gs / slope : 0.5 * (lo + hi);
                if (!(lo < next && next < hi)) next = 0.5 * (lo + hi);
                if (Math.Abs(next - s) < 1e-13)
                {
                    s = next;
                    break;
                }
                s = next;
            }
            return s;
        }

        /// <summary>g(s) = (P - C(s)) · T(s), and its slope g'(s) = -(1 - κ(s) v) with v the point's offset at s.</summary>
        private double FootFunction(double px, double py, double station, out double slope)
        {
            double x;
            double y;
            double heading;
            double curvature;
            Evaluate(station, out x, out y, out heading, out curvature);
            double cos = Math.Cos(heading);
            double sin = Math.Sin(heading);
            double v = -(px - x) * sin + (py - y) * cos;
            slope = -(1.0 - curvature * v);
            return (px - x) * cos + (py - y) * sin;
        }

        private double OffsetOf(double px, double py, double station)
        {
            double x;
            double y;
            double heading;
            double curvature;
            Evaluate(station, out x, out y, out heading, out curvature);
            return -(px - x) * Math.Sin(heading) + (py - y) * Math.Cos(heading);
        }

        /// <summary>
        /// The radius of the smallest arc whose centre the point sits at, or positive infinity: every station of that
        /// arc is a foot at that distance, and g is flat there, so the scan cannot be relied on to find one.
        /// </summary>
        private double CentreRadius(double px, double py)
        {
            double nearest = double.PositiveInfinity;
            for (int i = 0; i < _kinds.Length; i++)
            {
                if (_kinds[i] != ElementKind.Arc) continue;
                double radius = 1.0 / _k1[i];
                double dx = px - (_startX[i] - radius * _startSin[i]);
                double dy = py - (_startY[i] + radius * _startCos[i]);
                if (Math.Sqrt(dx * dx + dy * dy) <= EquallyNear) nearest = Math.Min(nearest, Math.Abs(radius));
            }
            return nearest;
        }

        private bool Contains(double station)
        {
            return station >= StartStation - Precision.StationSlack && station <= EndStation + Precision.StationSlack;
        }

        /// <summary>
        /// The element a station belongs to: the last whose start is at or before it, within the slack, so a boundary
        /// belongs to the element ahead and the end to the last element (design 4.4.3).
        /// </summary>
        private int IndexAt(double station)
        {
            int lo = 0;
            int hi = _startStation.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_startStation[mid] - Precision.StationSlack <= station) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>The axis at a station, in local coordinates; the station lies within the slack of the range.</summary>
        private int Evaluate(double station, out double x, out double y, out double heading, out double curvature)
        {
            int i = IndexAt(station);
            double t = Math.Min(Math.Max(station - _startStation[i], 0.0), _lengths[i]);
            double lx;
            double ly;
            double turn;
            ElementGeometry.Local(_kinds[i], _lengths[i], _k1[i], _k2[i], t, out lx, out ly, out turn, out curvature);
            x = _startX[i] + lx * _startCos[i] - ly * _startSin[i];
            y = _startY[i] + lx * _startSin[i] + ly * _startCos[i];
            heading = _startHeading[i] + turn;
            return i;
        }

        private PlanPoint World(double x, double y)
        {
            return new PlanPoint(_originE + x, _originN + y);
        }
    }
}
