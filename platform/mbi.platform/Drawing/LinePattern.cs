using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Each <see cref="LineKind"/>'s dash pattern, in device-independent pixels: dash, gap, dash, gap and so on. Decided
    /// here once, for the screen's renderer and the test pictures alike (#149; the #789 review), so no two of them can draw
    /// one kind two ways.
    /// </summary>
    public static class LinePattern
    {
        private static readonly IReadOnlyList<double> None = new ReadOnlyCollection<double>(new double[0]);
        private static readonly IReadOnlyList<double> Dash = new ReadOnlyCollection<double>(new double[] { 6, 4 });
        private static readonly IReadOnlyList<double> DashDot = new ReadOnlyCollection<double>(new double[] { 8, 3, 2, 3 });

        // ISO 128-2 type 05, one long dash and two short ones (#149 stage 5 round 2; the owner's stage-6 answer 3, -7834551849).
        private static readonly IReadOnlyList<double> Phantom = new ReadOnlyCollection<double>(new double[] { 12, 3, 3, 3, 3, 3 });

        /// <summary>The pattern <paramref name="kind"/> is drawn in, in DIP; empty for a continuous line.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
        public static IReadOnlyList<double> Dip(LineKind kind)
        {
            switch (kind)
            {
                case LineKind.Solid: return None;
                case LineKind.Dashed: return Dash;
                case LineKind.DashDot: return DashDot;
                case LineKind.Phantom: return Phantom;
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "No pattern for this line kind.");
            }
        }
    }
}
