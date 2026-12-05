using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// The road surface: crossfall and surfacing by station (owner ruling R12), linear between rows, never extrapolated
    /// (X-03). A single row holds at every station, as a single offset row does for a secondary axis
    /// (#100 item 2).
    /// </summary>
    public sealed class RoadSurface
    {
        /// <summary>
        /// The steepest slope that raises no X-05, a fraction: 12 %, the catalogue's draft threshold (design 4.5). A
        /// slope typed in percent, or past it, is a Warning to check its sign and value; it blocks nothing.
        /// </summary>
        private const double SteepestSlope = 0.12;

        private readonly SurfaceRow[] _rows;
        private readonly StationRows _stations;

        private RoadSurface(SurfaceRow[] rows)
        {
            _rows = rows;
            _stations = new StationRows(rows.Select(r => r.Station).ToArray());
        }

        /// <summary>
        /// Builds the road surface from rows in any order. Errors: X-01 (two rows share a station), X-04 (surfacing
        /// below 0), X-06 (no rows). Warning: X-05 (a slope steeper than 12 %, one for each side of a row). Whether a
        /// row's slopes fit its shape (X-02) is the table reader's: the core receives the two slopes already.
        /// </summary>
        public static Built<RoadSurface> Build(IReadOnlyList<SurfaceRow> rows)
        {
            Check.NotNull(rows, nameof(rows));
            var list = rows.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) throw new ArgumentException("Row " + i + " is null.", nameof(rows));
            }

            var issues = new List<Issue>();
            var surface = new[] { new OutputKey(OutputKind.RoadSurface, null) };
            if (list.Count == 0)
            {
                issues.Add(new Issue(Rules.NoSurfaceRows, IssueSeverity.Error, null, surface, null));
                return new Built<RoadSurface>(null, issues);
            }

            SurfaceRow[] sorted = list.OrderBy(r => r.Station).ToArray();
            for (int i = 0; i + 1 < sorted.Length; i++)
            {
                if (sorted[i + 1].Station - sorted[i].Station <= Precision.StationSlack)
                {
                    issues.Add(new Issue(Rules.SurfaceSharedStation, IssueSeverity.Error,
                        new[] { sorted[i].Source, sorted[i + 1].Source }, surface,
                        new[] { IssueText.Pair("station", sorted[i].Station) }));
                }
            }
            foreach (SurfaceRow row in sorted.Where(r => r.Surfacing < 0.0))
            {
                issues.Add(new Issue(Rules.Surfacing, IssueSeverity.Error, new[] { row.Source }, surface,
                    new[] { IssueText.Pair("station", row.Station), IssueText.Pair("surfacing", row.Surfacing) }));
            }

            // The owner's answer of 2026-12-05 (#107): X-05 is the core's, as the catalogue gives it, not the reader's.
            foreach (SurfaceRow row in sorted)
            {
                foreach (var side in new[] { new { Name = "left", Slope = row.LeftSlope }, new { Name = "right", Slope = row.RightSlope } })
                {
                    if (!(Math.Abs(side.Slope) > SteepestSlope)) continue;
                    issues.Add(new Issue(Rules.SteepSlope, IssueSeverity.Warning, new[] { row.Source }, null,
                        new[]
                        {
                            IssueText.Pair("station", row.Station),
                            IssueText.Pair("side", side.Name),
                            IssueText.Pair("slope", side.Slope),
                        }));
                }
            }
            if (issues.Any(issue => issue.Severity == IssueSeverity.Error)) return new Built<RoadSurface>(null, issues);
            return new Built<RoadSurface>(new RoadSurface(sorted), issues);
        }

        /// <summary>The first row's station; negative infinity for a single row.</summary>
        public double StartStation
        {
            get { return _stations.Start; }
        }

        /// <summary>The last row's station; positive infinity for a single row.</summary>
        public double EndStation
        {
            get { return _stations.End; }
        }

        /// <summary>The values at a station; OutsideRange beyond the rows (with <see cref="Precision.StationSlack"/>).</summary>
        public Evaluation<SurfaceAt> At(double station)
        {
            Check.Finite(station, nameof(station));
            int i;
            double t;
            if (!_stations.TryLocate(station, out i, out t))
                return Evaluation<SurfaceAt>.Outside(station, StartStation, EndStation);
            SurfaceRow a = _rows[i];
            if (_stations.IsSingle)
                return Evaluation<SurfaceAt>.Of(new SurfaceAt(a.LeftSlope, a.RightSlope, a.CrownOffset, a.Surfacing));
            SurfaceRow b = _rows[i + 1];
            return Evaluation<SurfaceAt>.Of(new SurfaceAt(
                StationRows.Interpolate(a.LeftSlope, b.LeftSlope, t),
                StationRows.Interpolate(a.RightSlope, b.RightSlope, t),
                StationRows.Interpolate(a.CrownOffset, b.CrownOffset, t),
                StationRows.Interpolate(a.Surfacing, b.Surfacing, t)));
        }

        /// <summary>
        /// The surface's height above the road axis's elevation at a lateral offset (metres, positive to the left).
        /// </summary>
        public Evaluation<double> Rise(double station, double offset)
        {
            Check.Finite(offset, nameof(offset));
            Evaluation<SurfaceAt> at = At(station);
            if (!at.IsOk) return Evaluation<double>.FailedLike(at);
            return Evaluation<double>.Of(RiseOf(at.Value, offset));
        }

        /// <summary>
        /// The rise at offset v (facts-geometry 3.1). The profile gives the elevation on the road axis (v = 0), so the
        /// crown at offset c sits at z_c = qL c when c &lt;= 0 and at -qR c when c &gt; 0; from there each slope runs
        /// outward: z_c + qL (v - c) left of the crown, z_c + qR (c - v) right of it.
        /// </summary>
        internal static double RiseOf(SurfaceAt at, double offset)
        {
            double crown = at.CrownOffset;
            double zCrown = crown <= 0.0 ? at.LeftSlope * crown : -at.RightSlope * crown;
            return offset >= crown
                ? zCrown + at.LeftSlope * (offset - crown)
                : zCrown + at.RightSlope * (crown - offset);
        }
    }

    /// <summary>
    /// The structure's reference level at a secondary axis: the profile plus the rise to the axis, minus the
    /// surfacing (facts-geometry 4.2, 5). Stated once for the placer and the level comparison.
    /// </summary>
    internal static class StructureLevel
    {
        internal static Evaluation<double> At(VerticalProfile profile, RoadSurface surface, double station, double offset)
        {
            Evaluation<ProfilePoint> road = profile.At(station);
            if (!road.IsOk) return Evaluation<double>.FailedLike(road);
            Evaluation<SurfaceAt> at = surface.At(station);
            if (!at.IsOk) return Evaluation<double>.FailedLike(at);
            return Evaluation<double>.Of(road.Value.Elevation + RoadSurface.RiseOf(at.Value, offset) - at.Value.Surfacing);
        }
    }
}
