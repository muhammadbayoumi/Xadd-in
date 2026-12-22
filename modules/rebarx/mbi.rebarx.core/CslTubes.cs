using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The cross-hole sonic logging (CSL) tubes of a pile (#1132, the owner's answers at #1132 -7888654155): how many a
    /// pile gets, how long they are, and where they stand in its section. The count follows PDI's sample CSL specification,
    /// one tube per 300 mm of the pile's diameter, at least 4 and at most 8; a count the engineer types wins over it.
    /// </summary>
    public static class CslTubes
    {
        /// <summary>
        /// One tube for each 300 mm of the pile's diameter, mm: PDI's sample CSL specification, the owner's «A» (#1132).
        /// </summary>
        public const double MillimetresPerTube = 300;

        /// <summary>The fewest tubes the rule gives a pile: 4 (PDI's sample CSL specification, #1132).</summary>
        public const int Fewest = 4;

        /// <summary>The most tubes the rule gives a pile: 8 (PDI's sample CSL specification, #1132).</summary>
        public const int Most = 8;

        /// <summary>The tube's outside diameter a new project starts with, mm: 50, the owner's answer (#1132).</summary>
        public const double DefaultTubeDiameter = 50;

        /// <summary>How far the tubes run above the cut-off in a new project, mm: 1000, the owner's answer (#1132).</summary>
        public const double DefaultAboveCutOff = 1000;

        /// <summary>
        /// The number of tubes of one pile: the typed count when there is one, 0 meaning none; otherwise one per
        /// <see cref="MillimetresPerTube"/> mm of the diameter, a part counted as a whole one, between <see cref="Fewest"/>
        /// and <see cref="Most"/>.
        /// </summary>
        /// <param name="pileDiameter">The pile's diameter, mm: finite and above 0, also when a count is typed.</param>
        /// <param name="typed">The count the engineer typed, 0 or more; null when none is typed.</param>
        /// <returns>The number of tubes.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="pileDiameter"/> is NaN, infinite or at most 0, or <paramref name="typed"/> is below 0.
        /// </exception>
        public static int Count(double pileDiameter, int? typed)
        {
            Size(pileDiameter, nameof(pileDiameter));
            if (typed.HasValue)
            {
                if (typed.Value < 0)
                    throw new ArgumentOutOfRangeException(nameof(typed), typed.Value, "A typed count of tubes is 0 or more.");
                return typed.Value;
            }
            // The 1e-9 keeps a whole number of 300 mm steps whole when the division rounds a hair above it.
            double byRule = Math.Ceiling(pileDiameter / MillimetresPerTube - 1e-9);
            return (int)Math.Min(Most, Math.Max(Fewest, byRule));
        }

        /// <summary>
        /// A tube's length, mm: from the cage's bottom to <paramref name="aboveCutOff"/> above the cut-off, the cage's top.
        /// </summary>
        /// <param name="cageLength">The cage's length, mm: finite and above 0.</param>
        /// <param name="aboveCutOff">How far the tube runs above the cut-off, mm: finite and 0 or more.</param>
        /// <returns><paramref name="cageLength"/> plus <paramref name="aboveCutOff"/>.</returns>
        /// <exception cref="ArgumentOutOfRangeException">An argument is outside its range; the exception names it.</exception>
        public static double Length(double cageLength, double aboveCutOff)
        {
            Size(cageLength, nameof(cageLength));
            if (double.IsNaN(aboveCutOff) || double.IsInfinity(aboveCutOff) || aboveCutOff < 0)
                throw new ArgumentOutOfRangeException(nameof(aboveCutOff), aboveCutOff, "A run above the cut-off is finite and 0 or more.");
            return cageLength + aboveCutOff;
        }

        /// <summary>
        /// The radius of the tubes' centres, mm: each tube touches the inside of the longitudinal bars, so the radius is half
        /// the spiral's inside diameter, less a longitudinal bar, less half a tube.
        /// </summary>
        /// <param name="spiralInsideDiameter">The spiral's inside diameter, mm: finite and above 0.</param>
        /// <param name="longitudinalBar">The longitudinal bar's diameter, mm: finite and above 0.</param>
        /// <param name="tubeDiameter">The tube's outside diameter, mm: finite and above 0.</param>
        /// <returns>The radius, mm.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// An argument is NaN, infinite or at most 0 (the exception names it), or the tubes would not fit: the radius is at
        /// most half a tube (named <paramref name="tubeDiameter"/>).
        /// </exception>
        public static double Radius(double spiralInsideDiameter, double longitudinalBar, double tubeDiameter)
        {
            Size(spiralInsideDiameter, nameof(spiralInsideDiameter));
            Size(longitudinalBar, nameof(longitudinalBar));
            Size(tubeDiameter, nameof(tubeDiameter));
            double radius = spiralInsideDiameter / 2 - longitudinalBar - tubeDiameter / 2;
            if (radius <= tubeDiameter / 2)
                throw new ArgumentOutOfRangeException(nameof(tubeDiameter), tubeDiameter, "The tubes do not fit inside the bars.");
            return radius;
        }

        /// <summary>
        /// Each tube's angle, radians, counter-clockwise from the first longitudinal bar, which stands at 0: tube i stands at
        /// pi / <paramref name="longitudinalBars"/> + 2 pi i / <paramref name="count"/>, so the first is midway between the
        /// first two bars and the rest follow evenly.
        /// </summary>
        /// <param name="count">The number of tubes, 0 or more.</param>
        /// <param name="longitudinalBars">The number of longitudinal bars, 1 or more.</param>
        /// <returns>The angles in order; none when <paramref name="count"/> is 0.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="count"/> is below 0, or <paramref name="longitudinalBars"/> is below 1.
        /// </exception>
        public static IReadOnlyList<double> Angles(int count, int longitudinalBars)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count), count, "A count of tubes is 0 or more.");
            if (longitudinalBars < 1)
                throw new ArgumentOutOfRangeException(nameof(longitudinalBars), longitudinalBars, "A cage has 1 bar or more.");
            var angles = new List<double>(count);
            for (int i = 0; i < count; i++)
            {
                angles.Add(Math.PI / longitudinalBars + 2 * Math.PI * i / count);
            }
            return new ReadOnlyCollection<double>(angles);
        }

        private static void Size(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
                throw new ArgumentOutOfRangeException(name, value, "A size is finite and above 0.");
        }
    }
}
