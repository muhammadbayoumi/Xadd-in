using System;

namespace mbi.platform.hosting
{
    /// <summary>
    /// Logical pixels to device pixels at a window's DPI (design 3.3 rule 3: pixels = round(dip x dpi / 96), recomputed
    /// on every <c>WM_DPICHANGED</c>). The shell keeps no process-wide factor (rule 7).
    /// </summary>
    public static class DpiScale
    {
        /// <summary>The DPI at 100 % display scale, at which a logical pixel is one device pixel.</summary>
        public const int Default = 96;

        /// <summary>
        /// The device pixels that <paramref name="logical"/> logical pixels take at <paramref name="dpi"/>, rounded half
        /// away from zero.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dpi"/> is zero or less.</exception>
        public static int ToPixels(int logical, int dpi)
        {
            if (dpi <= 0) throw new ArgumentOutOfRangeException(nameof(dpi), dpi, "A DPI is positive.");
            return (int)Math.Round(logical * (double)dpi / Default, MidpointRounding.AwayFromZero);
        }
    }
}
