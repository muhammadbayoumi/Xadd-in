using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The scale of the drawing sheet's key plan (#736, settled by sources): the largest of the reductions ISO 5455:1979
    /// recommends, 1:1, 1:2 and 1:5 times a power of ten, at which the piles' outline fits the room the sheet gives it, as the
    /// drawn page took it (docs/rebarx/pages/2026-12-17-drawing-sheet-pile-key/build.py, ISO_5455). The series stops at
    /// 1:50000, as that page's does.
    /// </summary>
    public static class KeyPlanScale
    {
        /// <summary>The reductions, each the scale's denominator, largest scale first: 1, 2, 5, 10 … 50000.</summary>
        public static IReadOnlyList<int> Series { get; } = Build();

        /// <summary>The denominator of the largest scale that fits, or null when the outline fits at none of the series.</summary>
        /// <param name="groundWidth">The piles' outline east to west on the ground, mm.</param>
        /// <param name="groundHeight">The outline south to north on the ground, mm.</param>
        /// <param name="roomWidth">The room's width on the paper, mm.</param>
        /// <param name="roomHeight">The room's height on the paper, mm.</param>
        public static int? Largest(double groundWidth, double groundHeight, double roomWidth, double roomHeight)
        {
            Size(groundWidth, nameof(groundWidth), true);
            Size(groundHeight, nameof(groundHeight), true);
            Size(roomWidth, nameof(roomWidth), false);
            Size(roomHeight, nameof(roomHeight), false);
            foreach (int scale in Series)
            {
                if (groundWidth / scale <= roomWidth && groundHeight / scale <= roomHeight) return scale;
            }
            return null;
        }

        private static void Size(double value, string name, bool zeroAllowed)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0 || (!zeroAllowed && value == 0))
                throw new ArgumentOutOfRangeException(name, value, "A size is finite, and a room's is above 0.");
        }

        private static IReadOnlyList<int> Build()
        {
            var series = new List<int>();
            for (int power = 1; power <= 10000; power *= 10)
            {
                series.Add(power);
                series.Add(2 * power);
                series.Add(5 * power);
            }
            return new ReadOnlyCollection<int>(series);
        }
    }
}
