using System;

namespace mbi.platform.drawing
{
    /// <summary>
    /// The sizes a label is drawn at. A painter leaves out a label outside them, and a click finds none there, so both read
    /// them here.
    /// </summary>
    public static class LabelSizes
    {
        /// <summary>
        /// The largest em, in device pixels, a label is drawn at; a label zoomed past it is left out, since GDI+ cannot
        /// make a font that large and no one reads a letter wider than the screen. This session's own value.
        /// </summary>
        public const double LargestEm = 2048;

        /// <summary>The smallest em, in device pixels, a label is drawn at; one zoomed out past it is left out. This session's own value.</summary>
        public const double SmallestEm = 1;

        /// <summary>
        /// The least em, in device-independent pixels, a label is drawn at: Fluent's smallest type ramp step, Caption 2, is
        /// 10 (#149 stage 5 item 13). A label zoomed out under it is left out, not drawn too small to read, and is not
        /// picked (<see cref="Drawn"/>).
        /// </summary>
        public const double LeastLabelDip = 10;

        /// <summary>
        /// Whether a label of <paramref name="emPixels"/> device pixels to the em is drawn at <paramref name="dpi"/>: from
        /// <see cref="LeastLabelDip"/> (and never under <see cref="SmallestEm"/>) up to <see cref="LargestEm"/>.
        /// </summary>
        public static bool Drawn(double emPixels, double dpi)
            => emPixels >= Math.Max(SmallestEm, LeastLabelDip * dpi / 96) && emPixels <= LargestEm;
    }
}
