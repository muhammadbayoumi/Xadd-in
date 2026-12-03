using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// The profile of the road axis: PVIs ordered by station, straight grades between them, and a curve around each
    /// interior PVI that carries one, lying on its own two grade lines (facts-geometry 2).
    /// </summary>
    public sealed class VerticalProfile
    {
        private readonly Pvi[] _pvis;
        private readonly double[] _grades;
        private readonly bool[] _anglePoint;
        private readonly CurveSegment[] _segments;

        private VerticalProfile(Pvi[] pvis, double[] grades, bool[] anglePoint, CurveSegment[] segments)
        {
            _pvis = pvis;
            _grades = grades;
            _anglePoint = anglePoint;
            _segments = segments;
            Pvis = new ReadOnlyCollection<Pvi>(pvis);
            Curves = new ReadOnlyCollection<VerticalCurveInfo>(segments.Select(c => c.Info).ToList());
            StartStation = pvis[0].Station;
            EndStation = pvis[pvis.Length - 1].Station;
        }

        /// <summary>
        /// Builds the profile from PVIs in any order. Errors: V-01 (shared station), V-02 (a curve on the first or
        /// last PVI), V-03 (a curve passes a neighbouring PVI), V-04 (curves overlap), V-07 (fewer than two PVIs),
        /// C-04 (a curve length or radius of 0 or less). Info: V-08 (an angle point). A missing curve value (V-05) and
        /// a value the curve does not use (V-06) are the table reader's: the core never sees a blank cell (#100 item 3).
        /// </summary>
        public static Built<VerticalProfile> Build(IReadOnlyList<Pvi> pvis)
        {
            Check.NotNull(pvis, nameof(pvis));
            var list = pvis.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) throw new ArgumentException("PVI " + i + " is null.", nameof(pvis));
            }

            var issues = new List<Issue>();
            var profile = new[] { new OutputKey(OutputKind.Profile, null) };
            if (list.Count < 2)
            {
                issues.Add(new Issue(Rules.TooFewPvis, IssueSeverity.Error, list.Select(p => p.Source), profile,
                    new[] { IssueText.Pair("count", list.Count) }));
                return new Built<VerticalProfile>(null, issues);
            }

            Pvi[] sorted = list.OrderBy(p => p.Station).ToArray();
            int n = sorted.Length;
            for (int i = 0; i + 1 < n; i++)
            {
                if (sorted[i + 1].Station - sorted[i].Station <= Precision.StationSlack)
                {
                    issues.Add(new Issue(Rules.PviSharedStation, IssueSeverity.Error,
                        new[] { sorted[i].Source, sorted[i + 1].Source }, profile,
                        new[] { IssueText.Pair("station", sorted[i].Station) }));
                }
            }
            foreach (var end in new[] { new { Pvi = sorted[0], Position = "first" }, new { Pvi = sorted[n - 1], Position = "last" } })
            {
                if (end.Pvi.Curve.Kind != VerticalCurveKind.None)
                {
                    issues.Add(new Issue(Rules.CurveAtFirstOrLastPvi, IssueSeverity.Error, new[] { end.Pvi.Source },
                        profile, new[] { IssueText.Pair("station", end.Pvi.Station), IssueText.Pair("position", end.Position) }));
                }
            }
            for (int i = 1; i + 1 < n; i++)
            {
                foreach (var bad in ImpossibleValues(sorted[i].Curve))
                {
                    issues.Add(new Issue(Rules.ValueImpossible, IssueSeverity.Error, new[] { sorted[i].Source }, profile,
                        new[]
                        {
                            IssueText.Pair("station", sorted[i].Station),
                            IssueText.Pair("field", bad.Key),
                            IssueText.Pair("value", bad.Value),
                        }));
                }
            }
            if (issues.Any(i => i.Severity == IssueSeverity.Error)) return new Built<VerticalProfile>(null, issues);

            var grades = new double[n - 1];
            for (int i = 0; i + 1 < n; i++)
                grades[i] = (sorted[i + 1].Elevation - sorted[i].Elevation) / (sorted[i + 1].Station - sorted[i].Station);

            var segments = new List<CurveSegment>();
            var anglePoint = new bool[n];
            for (int i = 1; i + 1 < n; i++)
            {
                Pvi pvi = sorted[i];
                if (pvi.Curve.Kind == VerticalCurveKind.None)
                {
                    double change = grades[i] - grades[i - 1];
                    if (GradesDiffer(grades[i - 1], grades[i]))
                    {
                        anglePoint[i] = true;
                        issues.Add(new Issue(Rules.AnglePoint, IssueSeverity.Info, new[] { pvi.Source }, null,
                            new[] { IssueText.Pair("station", pvi.Station), IssueText.Pair("gradeChange", change) }));
                    }
                    continue;
                }
                CurveSegment segment = CurveSegment.Create(i, pvi, grades[i - 1], grades[i]);
                foreach (Pvi passed in new[] { sorted[i - 1], sorted[i + 1] })
                {
                    bool passes = passed.Station < pvi.Station
                        ? segment.Start < passed.Station - Precision.StationSlack
                        : segment.End > passed.Station + Precision.StationSlack;
                    if (passes)
                    {
                        issues.Add(new Issue(Rules.CurvePassesPvi, IssueSeverity.Error, new[] { pvi.Source }, profile,
                            new[] { IssueText.Pair("station", pvi.Station), IssueText.Pair("passedStation", passed.Station) }));
                    }
                }
                segments.Add(segment);
            }
            for (int i = 0; i + 1 < segments.Count; i++)
            {
                double overlap = segments[i].End - segments[i + 1].Start;
                if (overlap > Precision.StationSlack)
                {
                    issues.Add(new Issue(Rules.CurvesOverlap, IssueSeverity.Error,
                        new[] { segments[i].Info.Pvi.Source, segments[i + 1].Info.Pvi.Source }, profile,
                        new[]
                        {
                            IssueText.Pair("station", segments[i].Info.Pvi.Station),
                            IssueText.Pair("otherStation", segments[i + 1].Info.Pvi.Station),
                            IssueText.Pair("overlap", overlap),
                        }));
                }
            }
            if (issues.Any(i => i.Severity == IssueSeverity.Error)) return new Built<VerticalProfile>(null, issues);
            return new Built<VerticalProfile>(new VerticalProfile(sorted, grades, anglePoint, segments.ToArray()), issues);
        }

        private static IEnumerable<KeyValuePair<string, double>> ImpossibleValues(VerticalCurve curve)
        {
            switch (curve.Kind)
            {
                case VerticalCurveKind.SymmetricParabola:
                    if (!(curve.Length > 0.0)) yield return new KeyValuePair<string, double>("length", curve.Length);
                    break;
                case VerticalCurveKind.UnsymmetricParabola:
                    if (!(curve.LengthBefore > 0.0)) yield return new KeyValuePair<string, double>("lengthBefore", curve.LengthBefore);
                    if (!(curve.LengthAfter > 0.0)) yield return new KeyValuePair<string, double>("lengthAfter", curve.LengthAfter);
                    break;
                case VerticalCurveKind.Circular:
                    if (!(curve.Radius > 0.0)) yield return new KeyValuePair<string, double>("radius", curve.Radius);
                    break;
            }
        }

        /// <summary>
        /// Two grades differ when they are further apart than the vectors' grade tolerance: relative 1e-9 with a floor
        /// of 1e-3 (facts-geometry 9.3). PVIs typed on one straight grade are not an angle point (#100 item 4).
        /// </summary>
        private static bool GradesDiffer(double a, double b)
        {
            return Math.Abs(a - b) > 1e-9 * Math.Max(Math.Max(Math.Abs(a), Math.Abs(b)), 1e-3);
        }

        /// <summary>The first PVI's station, metres.</summary>
        public double StartStation { get; }

        /// <summary>The last PVI's station, metres.</summary>
        public double EndStation { get; }

        /// <summary>The PVIs, ordered by station.</summary>
        public IReadOnlyList<Pvi> Pvis { get; }

        /// <summary>The vertical curves, ordered by station.</summary>
        public IReadOnlyList<VerticalCurveInfo> Curves { get; }

        /// <summary>
        /// Elevation and grades at a station; OutsideRange beyond the first and last PVI (with
        /// <see cref="Precision.StationSlack"/>). At an angle point the grade has two values and the elevation one.
        /// </summary>
        public Evaluation<ProfilePoint> At(double station)
        {
            Check.Finite(station, nameof(station));
            if (station < StartStation - Precision.StationSlack || station > EndStation + Precision.StationSlack)
                return Evaluation<ProfilePoint>.Outside(station, StartStation, EndStation);

            int i = SegmentAt(station);
            for (int k = i; k <= i + 1; k++)
            {
                if (_anglePoint[k] && Math.Abs(station - _pvis[k].Station) <= Precision.StationSlack)
                    return Evaluation<ProfilePoint>.Of(new ProfilePoint(_pvis[k].Elevation, _grades[k - 1], _grades[k], true));
            }
            // A curve holds from its start to its end exactly; past either, its grade line continues it.
            foreach (CurveSegment segment in _segments)
            {
                if (segment.Start <= station && station <= segment.End)
                {
                    double z;
                    double grade;
                    segment.Evaluate(station, out z, out grade);
                    return Evaluation<ProfilePoint>.Of(new ProfilePoint(z, grade, grade, false));
                }
            }
            double onGrade = _pvis[i].Elevation + _grades[i] * (station - _pvis[i].Station);
            return Evaluation<ProfilePoint>.Of(new ProfilePoint(onGrade, _grades[i], _grades[i], false));
        }

        /// <summary>The grade line a station lies on: the last whose start is at or before it, capped at the last.</summary>
        private int SegmentAt(double station)
        {
            int lo = 0;
            int hi = _grades.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_pvis[mid].Station <= station) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>One vertical curve between its two grade lines (facts-geometry 2.2).</summary>
        private abstract class CurveSegment
        {
            public double Start;
            public double End;
            public VerticalCurveInfo Info;

            public abstract void Evaluate(double station, out double z, out double grade);

            public static CurveSegment Create(int index, Pvi pvi, double g1, double g2)
            {
                CurveSegment segment;
                switch (pvi.Curve.Kind)
                {
                    case VerticalCurveKind.SymmetricParabola:
                        segment = new Parabolas(pvi, g1, g2, 0.5 * pvi.Curve.Length, 0.5 * pvi.Curve.Length);
                        break;
                    case VerticalCurveKind.UnsymmetricParabola:
                        segment = new Parabolas(pvi, g1, g2, pvi.Curve.LengthBefore, pvi.Curve.LengthAfter);
                        break;
                    case VerticalCurveKind.Circular:
                        segment = new Circle(pvi, g1, g2);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(pvi), pvi.Curve.Kind, "No curve to build.");
                }
                double zStart;
                double zEnd;
                double grade;
                segment.Evaluate(segment.Start, out zStart, out grade);
                segment.Evaluate(segment.End, out zEnd, out grade);
                var circle = segment as Circle;
                segment.Info = new VerticalCurveInfo(index, pvi, segment.Start, zStart, segment.End, zEnd,
                    circle == null ? (double?)null : circle.Tangent, circle == null ? (double?)null : circle.ArcLength);
                return segment;
            }
        }

        /// <summary>
        /// Two parabolas joined at the PVI station with a common grade gm = (g1 L1 + g2 L2) / (L1 + L2) (INDOT
        /// Figure 44-3H). With L1 = L2 = L/2 this is the symmetric parabola: gm is then the mean grade and both halves
        /// are one parabola, z = zPVC + g1 x + (g2 - g1) x² / (2L).
        /// </summary>
        private sealed class Parabolas : CurveSegment
        {
            private readonly double _pviStation;
            private readonly double _zStart;
            private readonly double _zEnd;
            private readonly double _g1;
            private readonly double _g2;
            private readonly double _rate1;
            private readonly double _rate2;
            private readonly bool _symmetric;

            public Parabolas(Pvi pvi, double g1, double g2, double before, double after)
            {
                _pviStation = pvi.Station;
                _g1 = g1;
                _g2 = g2;
                Start = pvi.Station - before;
                End = pvi.Station + after;
                _zStart = pvi.Elevation - g1 * before;
                _zEnd = pvi.Elevation + g2 * after;
                _symmetric = pvi.Curve.Kind == VerticalCurveKind.SymmetricParabola;
                if (_symmetric)
                {
                    _rate1 = (g2 - g1) / (before + after);
                }
                else
                {
                    double gm = (g1 * before + g2 * after) / (before + after);
                    _rate1 = (gm - g1) / before;
                    _rate2 = (g2 - gm) / after;
                }
            }

            public override void Evaluate(double station, out double z, out double grade)
            {
                if (_symmetric || station <= _pviStation)
                {
                    double x = station - Start;
                    z = _zStart + _g1 * x + 0.5 * _rate1 * x * x;
                    grade = _g1 + _rate1 * x;
                    return;
                }
                double y = End - station;
                z = _zEnd - _g2 * y + 0.5 * _rate2 * y * y;
                grade = _g2 - _rate2 * y;
            }
        }

        /// <summary>
        /// The exact circle of radius R tangent to both grade lines in the (s, z) plane (facts-geometry 2.2), never a
        /// parabola. Elevation by z = z_apex ± h² / (R + sqrt(R² - h²)), which has no cancellation.
        /// </summary>
        private sealed class Circle : CurveSegment
        {
            private readonly double _radius;
            private readonly double _centreStation;
            private readonly double _apex;
            private readonly bool _sag;

            public Circle(Pvi pvi, double g1, double g2)
            {
                _radius = pvi.Curve.Radius;
                double a1 = Math.Atan(g1);
                double a2 = Math.Atan(g2);
                double delta = a2 - a1;
                _sag = delta > 0.0;
                Tangent = _radius * Math.Tan(0.5 * Math.Abs(delta));
                ArcLength = _radius * Math.Abs(delta);
                Start = pvi.Station - Tangent * Math.Cos(a1);
                End = pvi.Station + Tangent * Math.Cos(a2);
                double zStart = pvi.Elevation - Tangent * Math.Sin(a1);
                double zCentre;
                if (_sag)
                {
                    _centreStation = Start - _radius * Math.Sin(a1);
                    zCentre = zStart + _radius * Math.Cos(a1);
                }
                else
                {
                    _centreStation = Start + _radius * Math.Sin(a1);
                    zCentre = zStart - _radius * Math.Cos(a1);
                }
                _apex = _sag ? zCentre - _radius : zCentre + _radius;
            }

            public double Tangent { get; }

            public double ArcLength { get; }

            public override void Evaluate(double station, out double z, out double grade)
            {
                double h = station - _centreStation;
                double root = Math.Sqrt(Math.Max(0.0, _radius * _radius - h * h));
                double drop = h * h / (_radius + root);
                if (_sag)
                {
                    z = _apex + drop;
                    grade = h / root;
                }
                else
                {
                    z = _apex - drop;
                    grade = -h / root;
                }
            }
        }
    }
}
