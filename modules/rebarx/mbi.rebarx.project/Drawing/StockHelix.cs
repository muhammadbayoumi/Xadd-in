using System;
using System.Collections.Generic;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The scheduled cut of a shape 77 and the shared arc of the next bar, projected in elevation.
    /// Lengths and coordinates are model mm. Depth increases downwards. The angular origin is at
    /// the centre of the splice, facing the reader, so both ends of a short lap are visible.
    /// </summary>
    internal sealed class StockHelix
    {
        private const double Turn = 2 * Math.PI;
        private readonly double _radius, _pitch, _middle, _length;

        internal StockHelix(ScheduleBar bar, double lap)
        {
            _radius = CentrelineDiameter(bar) / 2;
            _pitch = bar.B.Value;
            _length = bar.Length;
            _middle = lap > 0 ? _length - lap / 2 : _length / 2;
            PerTurn = Math.Sqrt(Math.Pow(Turn * _radius, 2) + _pitch * _pitch);
            Lap = lap;
            Offset = lap > 0 ? ContactOffset(bar.Bar) : 0;
        }

        internal static double CentrelineDiameter(ScheduleBar bar) => bar.A.Value - bar.Bar;
        internal double PerTurn { get; }
        internal double Lap { get; }
        internal double Offset { get; }
        internal double Rise => _length * _pitch / PerTurn;
        internal double LapRise => Lap * _pitch / PerTurn;
        internal double LapAngle => 360 * Lap / PerTurn;
        internal double LapMiddle => Rise + Offset - LapRise / 2;

        /// <summary>Where the first of two successive right tangencies lies. A short cut may not have two.</summary>
        internal double? PitchStart
        {
            get
            {
                double turns = (_middle / PerTurn + 0.25) % 1;
                if (turns + 1 > _length / PerTurn) return null;
                return (turns + Math.Floor((_length / PerTurn - turns - 1) / 2)) * _pitch;
            }
        }

        // Two equal helices are in contact when the shortest distance between their axes is one
        // bar diameter. At that closest pair, separated by angle t, the residual axial distance
        // is R² sin(t) / k, where k is the rise per radian. Solve on the increasing first quadrant.
        private double ContactOffset(double diameter)
        {
            double k = _pitch / Turn, low = 0, high = Math.PI / 2;
            for (int i = 0; i < 48; i++)
            {
                double t = (low + high) / 2;
                double chord = 2 * _radius * Math.Sin(t / 2), axial = _radius * _radius * Math.Sin(t) / k;
                if (chord * chord + axial * axial > diameter * diameter) high = t;
                else low = t;
            }
            return _radius * _radius * Math.Sin(high) / k + k * high;
        }

        /// <summary>
        /// Split only at true front/back tangencies. Keep fractional end turns and every return
        /// behind the cage on long laps. The chord error is at most 0.015 mm on paper.
        /// </summary>
        internal IEnumerable<(bool Front, Point2[] Points)> Segments(double from, double to, double shift, double ratio)
        {
            double start = (from - _middle) * Turn / PerTurn, end = (to - _middle) * Turn / PerTurn;
            double step = Math.Min(0.12, Math.Sqrt(8 * 0.015 * ratio / _radius));
            double next = (Math.Floor(start / Math.PI + 0.5) + 0.5) * Math.PI;
            while (start < end - 1e-12)
            {
                double stop = Math.Min(next, end);
                if (stop > start + 1e-12)
                {
                    int steps = (int)Math.Ceiling((stop - start) / step);
                    var points = new Point2[steps + 1];
                    for (int i = 0; i <= steps; i++)
                    {
                        double angle = start + (stop - start) * i / steps;
                        double along = _middle + angle * PerTurn / Turn;
                        points[i] = new Point2(_radius * Math.Sin(angle), along * _pitch / PerTurn + shift);
                    }
                    yield return (Math.Cos((start + stop) / 2) > 0, points);
                }
                start = stop;
                next += Math.PI;
            }
        }
    }
}
