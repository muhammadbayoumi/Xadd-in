using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// A secondary axis, such as the bridge axis: a line at an offset from the road axis, constant (one row) or linear
    /// between rows, measured by road stations (owner ruling R8; facts-geometry 1.5).
    /// </summary>
    public sealed class SecondaryAxis
    {
        private readonly OffsetRow[] _rows;
        private readonly StationRows _stations;

        private SecondaryAxis(string name, OffsetRow[] rows)
        {
            Name = name;
            _rows = rows;
            _stations = new StationRows(rows.Select(r => r.Station).ToArray());
        }

        /// <summary>
        /// Builds the offsets alone; they need no plan geometry, so levels can use them while the road axis is
        /// blocked. Errors: A-01 (no rows), A-03 (two rows share a station).
        /// </summary>
        public static Built<SecondaryAxis> Build(string name, IReadOnlyList<OffsetRow> rows)
        {
            Check.NotNull(name, nameof(name));
            Check.NotNull(rows, nameof(rows));
            var list = rows.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) throw new ArgumentException("Row " + i + " is null.", nameof(rows));
            }

            var issues = new List<Issue>();
            var offsets = new[] { new OutputKey(OutputKind.AxisOffsets, name) };
            if (list.Count == 0)
            {
                issues.Add(new Issue(Rules.NoAxis, IssueSeverity.Error, null, offsets,
                    new[] { IssueText.Pair("axis", name) }));
                return new Built<SecondaryAxis>(null, issues);
            }

            OffsetRow[] sorted = list.OrderBy(r => r.Station).ToArray();
            for (int i = 0; i + 1 < sorted.Length; i++)
            {
                if (sorted[i + 1].Station - sorted[i].Station <= Precision.StationSlack)
                {
                    issues.Add(new Issue(Rules.OffsetSharedStation, IssueSeverity.Error,
                        new[] { sorted[i].Source, sorted[i + 1].Source }, offsets,
                        new[] { IssueText.Pair("axis", name), IssueText.Pair("station", sorted[i].Station) }));
                }
            }
            if (issues.Count > 0) return new Built<SecondaryAxis>(null, issues);
            return new Built<SecondaryAxis>(new SecondaryAxis(name, sorted), issues);
        }

        /// <summary>The axis's name, as typed.</summary>
        public string Name { get; }

        /// <summary>The first row's station; negative infinity for a constant offset.</summary>
        public double StartStation
        {
            get { return _stations.Start; }
        }

        /// <summary>The last row's station; positive infinity for a constant offset.</summary>
        public double EndStation
        {
            get { return _stations.End; }
        }

        /// <summary>The offset at a road station; OutsideRange beyond a varying offset's rows (A-04).</summary>
        public Evaluation<double> OffsetAt(double station)
        {
            Check.Finite(station, nameof(station));
            double offset;
            double rate;
            if (!TryOffset(station, out offset, out rate))
                return Evaluation<double>.Outside(station, StartStation, EndStation);
            return Evaluation<double>.Of(offset);
        }

        /// <summary>
        /// The axis in plan at a road station. OutsideRange beyond the road axis or the offsets, and also where the
        /// offset reaches the centre of curvature, 1 - κd &lt;= 0 (A-05; then both range bounds are NaN).
        /// </summary>
        public Evaluation<SecondaryAxisState> At(HorizontalAlignment road, double station)
        {
            Check.NotNull(road, nameof(road));
            Check.Finite(station, nameof(station));
            double offset;
            double rate;
            if (!TryOffset(station, out offset, out rate))
                return Evaluation<SecondaryAxisState>.Outside(station, StartStation, EndStation);
            Evaluation<AxisState> onRoad = road.At(station);
            if (!onRoad.IsOk) return Evaluation<SecondaryAxisState>.FailedLike(onRoad);
            double stretch = 1.0 - onRoad.Value.Curvature * offset;
            if (stretch <= 0.0) return Evaluation<SecondaryAxisState>.Outside(station, double.NaN, double.NaN);
            PlanPoint point = road.PointAt(station, offset).Value;
            return Evaluation<SecondaryAxisState>.Of(new SecondaryAxisState(
                station, offset, rate, point, Math.Atan2(rate, stretch), onRoad.Value));
        }

        /// <summary>
        /// The offset and its rate d' at a station; a station on an interior row takes the rate ahead (#100 item 6).
        /// </summary>
        private bool TryOffset(double station, out double offset, out double rate)
        {
            int i;
            double t;
            offset = 0.0;
            rate = 0.0;
            if (!_stations.TryLocate(station, out i, out t)) return false;
            if (_stations.IsSingle)
            {
                offset = _rows[0].Offset;
                return true;
            }
            OffsetRow a = _rows[i];
            OffsetRow b = _rows[i + 1];
            offset = StationRows.Interpolate(a.Offset, b.Offset, t);
            rate = (b.Offset - a.Offset) / (b.Station - a.Station);
            return true;
        }
    }
}
