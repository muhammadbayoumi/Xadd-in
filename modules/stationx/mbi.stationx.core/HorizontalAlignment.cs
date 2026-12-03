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

        /// <summary>A foot within this of either end counts: rounding may put g a hair on the wrong side, metres.</summary>
        private const double EndFootSlack = 1e-9;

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
        }

        /// <summary>
        /// Builds the road axis. Errors: H-02 (an arc without a curvature, an arc whose two curvatures differ, a
        /// clothoid whose two are equal), H-03 (a length of 0 or less), H-06 (no elements). Warnings: H-02 (a straight
        /// with a curvature, which is ignored), H-04 (a clothoid's curvature at a joint differs from its neighbour's).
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
                            misfit = "straight-with-radius";
                            severity = IssueSeverity.Warning;
                            k1[i] = 0.0;
                            k2[i] = 0.0;
                        }
                        break;
                    case ElementKind.Arc:
                        if (k1[i] == 0.0) misfit = "arc-without-radius";
                        else if (k2[i] != k1[i]) misfit = "arc-radii-differ";
                        break;
                    default:
                        if (k1[i] == k2[i]) misfit = "clothoid-radii-equal";
                        break;
                }
                if (misfit != null)
                {
                    misfits[i] = severity == IssueSeverity.Error;
                    issues.Add(new Issue(Rules.ElementFieldsDoNotFit, severity, new[] { el.Source },
                        severity == IssueSeverity.Error ? roadAxis : null,
                        new[] { IssueText.Pair("index", i), IssueText.Pair("reason", misfit) }));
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
        /// every nearest foot; the axis is scanned in steps, each fall is refined by Newton's method kept inside its
        /// bracket, and the nearest foot wins. OutsideRange when no foot lies on the axis (the point is before the
        /// start or after the end); Ambiguous when two feet are equally near, or the point sits at an arc's centre,
        /// where every station of the arc is a foot.
        /// </summary>
        public Evaluation<StationOffset> Locate(PlanPoint point)
        {
            Check.Finite(point.E, nameof(point));
            Check.Finite(point.N, nameof(point));
            double px = point.E - _originE;
            double py = point.N - _originN;

            var grid = new List<double> { StartStation };
            for (int i = 0; i < _kinds.Length; i++)
            {
                double kMax = Math.Max(Math.Abs(_k1[i]), Math.Abs(_k2[i]));
                int steps = Math.Max(1, Math.Max((int)Math.Ceiling(_lengths[i] / ScanLength),
                                                 (int)Math.Ceiling(kMax * _lengths[i] / ScanTurn)));
                for (int j = 1; j <= steps; j++)
                    grid.Add(_startStation[i] + _lengths[i] * j / steps);
            }
            grid[grid.Count - 1] = EndStation;

            var g = new double[grid.Count];
            for (int j = 0; j < grid.Count; j++)
            {
                double slope;
                g[j] = FootFunction(px, py, grid[j], out slope);
            }
            if (Math.Abs(g[0]) <= EndFootSlack) g[0] = 0.0;
            if (Math.Abs(g[g.Length - 1]) <= EndFootSlack) g[g.Length - 1] = 0.0;

            var feet = new List<KeyValuePair<double, double>>();
            for (int j = 0; j + 1 < grid.Count; j++)
            {
                if ((g[j] >= 0.0 && g[j + 1] < 0.0) || g[j] == 0.0)
                {
                    double s = Refine(px, py, grid[j], grid[j + 1], g[j]);
                    AddFoot(feet, s, OffsetOf(px, py, s));
                }
            }
            if (g[g.Length - 1] == 0.0) AddFoot(feet, EndStation, OffsetOf(px, py, EndStation));

            if (feet.Count == 0) return Evaluation<StationOffset>.Outside(double.NaN, StartStation, EndStation);
            var nearest = feet.OrderBy(f => Math.Abs(f.Value)).ToList();
            KeyValuePair<double, double> best = nearest[0];
            if (nearest.Count > 1 && Math.Abs(Math.Abs(nearest[1].Value) - Math.Abs(best.Value)) < EquallyNear)
                return Evaluation<StationOffset>.AmbiguousAt(double.NaN);
            if (AtTheCentreOfAnArc(px, py, Math.Abs(best.Value)))
                return Evaluation<StationOffset>.AmbiguousAt(double.NaN);
            return Evaluation<StationOffset>.Of(new StationOffset(best.Key, best.Value, IndexAt(best.Key)));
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

        /// <summary>True when the point sits at an arc's centre and that arc is as near as the nearest foot.</summary>
        private bool AtTheCentreOfAnArc(double px, double py, double nearest)
        {
            for (int i = 0; i < _kinds.Length; i++)
            {
                if (_kinds[i] != ElementKind.Arc) continue;
                double radius = 1.0 / _k1[i];
                double dx = px - (_startX[i] - radius * _startSin[i]);
                double dy = py - (_startY[i] + radius * _startCos[i]);
                if (Math.Sqrt(dx * dx + dy * dy) <= EquallyNear && Math.Abs(Math.Abs(radius) - nearest) <= EquallyNear)
                    return true;
            }
            return false;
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
