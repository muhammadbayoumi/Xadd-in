using System;

namespace mbi.stationx.core
{
    /// <summary>
    /// Where a station falls among rows ordered by station: the rule the road surface and the secondary axes share.
    /// Values are linear between rows and exact at a row, never extrapolated; a station within
    /// <see cref="Precision.StationSlack"/> of the first or last row belongs to the rows. A single row holds at every
    /// station (design 4.2.2, T3: "one row: a constant offset").
    /// </summary>
    internal sealed class StationRows
    {
        private readonly double[] _stations;

        /// <param name="sortedStations">At least one station, ascending, no two within the slack.</param>
        public StationRows(double[] sortedStations)
        {
            _stations = sortedStations;
        }

        public bool IsSingle
        {
            get { return _stations.Length == 1; }
        }

        /// <summary>The first row's station; negative infinity for a single row.</summary>
        public double Start
        {
            get { return IsSingle ? double.NegativeInfinity : _stations[0]; }
        }

        /// <summary>The last row's station; positive infinity for a single row.</summary>
        public double End
        {
            get { return IsSingle ? double.PositiveInfinity : _stations[_stations.Length - 1]; }
        }

        /// <summary>
        /// The pair of rows a station lies between, and how far along: <paramref name="index"/> is the row at or
        /// before it (so a station on an interior row takes the pair ahead) and <paramref name="t"/> runs from 0 at that
        /// row to 1 at the next. For a single row, index 0 and t 0. False beyond the rows.
        /// </summary>
        public bool TryLocate(double station, out int index, out double t)
        {
            index = 0;
            t = 0.0;
            if (IsSingle) return true;
            int last = _stations.Length - 1;
            if (station < _stations[0] - Precision.StationSlack || station > _stations[last] + Precision.StationSlack)
                return false;
            int lo = 0;
            int hi = last - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_stations[mid] <= station) lo = mid;
                else hi = mid - 1;
            }
            index = lo;
            t = (station - _stations[lo]) / (_stations[lo + 1] - _stations[lo]);
            return true;
        }

        /// <summary>a at t = 0, b at t = 1 (both exactly), linear between; held at the rows within the slack beyond.</summary>
        public static double Interpolate(double a, double b, double t)
        {
            if (t <= 0.0) return a;
            if (t >= 1.0) return b;
            return a + t * (b - a);
        }
    }
}
