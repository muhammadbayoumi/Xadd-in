using System;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The levels around one pile's cut-off (#1132, the owner's answers at #1132 -7888654155): the working platform when it
    /// is given, the top of the concrete (the over-casting above the cut-off, trimmed off later), the cut-off, the cage's
    /// bottom and the toe, with the gap from the cage to the toe. Levels are in m and lengths in mm, as the piles table gives
    /// them. The cage's top is the cut-off.
    /// </summary>
    public sealed class PileLevels
    {
        /// <summary>
        /// The over-casting a new project starts with, mm: 1000, the owner's answer (#1132 -7888654155); the value is the
        /// session's own default.
        /// </summary>
        public const double DefaultOverCasting = 1000;

        private PileLevels(double? platform, double topOfConcrete, double cutOff, double toe, double cageBottom,
                           double gapBelowCage, double? boredDepth)
        {
            Platform = platform;
            TopOfConcrete = topOfConcrete;
            CutOff = cutOff;
            Toe = toe;
            CageBottom = cageBottom;
            GapBelowCage = gapBelowCage;
            BoredDepth = boredDepth;
        }

        /// <summary>The working platform's level, m, as given; null when it is not given.</summary>
        public double? Platform { get; }

        /// <summary>The top of the concrete, m: the cut-off plus the over-casting, which is trimmed off later.</summary>
        public double TopOfConcrete { get; }

        /// <summary>The cut-off level, m, as given: the cage's top.</summary>
        public double CutOff { get; }

        /// <summary>The toe level, m, as given.</summary>
        public double Toe { get; }

        /// <summary>The level of the cage's bottom, m: the cut-off less the cage's length.</summary>
        public double CageBottom { get; }

        /// <summary>
        /// The gap from the cage's bottom down to the toe, mm. It is negative when the cage runs past the toe, which P-05
        /// already reports; nothing new checks it.
        /// </summary>
        public double GapBelowCage { get; }

        /// <summary>The depth bored from the platform to the toe, m; null when no platform is given.</summary>
        public double? BoredDepth { get; }

        /// <summary>The levels of one pile. A toe above the cut-off is not refused here: P-05 reports it.</summary>
        /// <param name="cutOff">The cut-off level, m: finite.</param>
        /// <param name="toe">The toe level, m: finite.</param>
        /// <param name="cageLength">The cage's length, mm: finite and above 0.</param>
        /// <param name="overCasting">The concrete cast above the cut-off, mm: finite and 0 or more.</param>
        /// <param name="platform">The working platform's level, m: finite, or null when it is not given.</param>
        /// <returns>The pile's levels.</returns>
        /// <exception cref="ArgumentOutOfRangeException">An argument is outside its range; the exception names it.</exception>
        public static PileLevels Of(double cutOff, double toe, double cageLength, double overCasting, double? platform)
        {
            Finite(cutOff, nameof(cutOff));
            Finite(toe, nameof(toe));
            Finite(cageLength, nameof(cageLength));
            if (cageLength <= 0)
                throw new ArgumentOutOfRangeException(nameof(cageLength), cageLength, "A cage's length is above 0.");
            Finite(overCasting, nameof(overCasting));
            if (overCasting < 0)
                throw new ArgumentOutOfRangeException(nameof(overCasting), overCasting, "An over-casting is 0 or more.");
            if (platform.HasValue) Finite(platform.Value, nameof(platform));

            double cageBottom = cutOff - cageLength / 1000;
            return new PileLevels(platform, cutOff + overCasting / 1000, cutOff, toe, cageBottom, (cageBottom - toe) * 1000,
                                  platform - toe);
        }

        private static void Finite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, value, "A level or a length is finite.");
        }
    }
}
