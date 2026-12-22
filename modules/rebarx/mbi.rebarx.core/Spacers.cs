using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The spacers of a pile's cage, the wheels that hold its cover (#1132): how many a level of the cage takes, and
    /// where the levels stand along it. Both follow a published drilled-shaft contract's clause for rollers, one per
    /// foot of the shaft's diameter, at least 4, and at levels at most 8 ft apart, as the six-choices page cites it
    /// (docs/rebarx/pages/2026-12-20-1132-six-choices/build.py). The owner chose that rule, with the levels at most
    /// 2.4 m apart (#1132 -7888654155). A spacer's size is the cover, which the pile type holds.
    /// </summary>
    public static class Spacers
    {
        /// <summary>
        /// The millimetres of a foot: a level takes one spacer for each foot of the pile's diameter, as the contract's
        /// clause asks one roller for each foot of the shaft's diameter. The owner's choice (#1132 -7888654155).
        /// </summary>
        public const double MillimetresPerSpacer = 304.8;

        /// <summary>
        /// The fewest spacers a level takes, however small the pile: 4, as the same clause asks at least 4 rollers.
        /// The owner's choice (#1132 -7888654155).
        /// </summary>
        public const int DefaultFewestPerLevel = 4;

        /// <summary>
        /// The most that two levels of a cage stand apart, mm: 2.4 m, the owner's choice (#1132 -7888654155), which is
        /// within the clause's at most 8 ft (2438.4 mm).
        /// </summary>
        public const double DefaultLevelSpacing = 2400;

        /// <summary>
        /// The spacers on one level of a pile's cage: one for each <see cref="MillimetresPerSpacer"/> mm of the pile's
        /// diameter, a part of a foot counted as a whole one, and never fewer than <paramref name="fewest"/>. A diameter
        /// that is a whole number of feet to within rounding takes that number, not one more.
        /// </summary>
        /// <param name="pileDiameter">The pile's diameter, mm: finite and above 0.</param>
        /// <param name="fewest">The fewest spacers a level takes, whatever the diameter: 1 or more.</param>
        /// <returns>The count of spacers on one level.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="pileDiameter"/> is NaN, infinite or at most 0, or <paramref name="fewest"/> is below 1.
        /// </exception>
        public static int PerLevel(double pileDiameter, int fewest)
        {
            Size(pileDiameter, nameof(pileDiameter));
            if (fewest < 1)
                throw new ArgumentOutOfRangeException(nameof(fewest), fewest, "A level takes at least one spacer.");

            // The 1e-9 keeps a whole number of feet whole: in binary the division can round a hair above it.
            return Math.Max(fewest, (int)Math.Ceiling(pileDiameter / MillimetresPerSpacer - 1e-9));
        }

        /// <summary>
        /// Where the levels of spacers stand along a pile's cage, mm down from its top: 0, then a level at each multiple of
        /// <paramref name="spacing"/> that falls short of the cage's bottom, and the bottom itself last. A cage that is a
        /// whole number of spacings long ends on that level once, never twice.
        /// </summary>
        /// <param name="cageLength">The cage's length, mm: finite and above 0.</param>
        /// <param name="spacing">The most that two levels stand apart, mm: finite and above 0.</param>
        /// <returns>The levels in order, the top of the cage (0) first and its bottom last.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="cageLength"/> or <paramref name="spacing"/> is NaN, infinite or at most 0.
        /// </exception>
        public static IReadOnlyList<double> Levels(double cageLength, double spacing)
        {
            Size(cageLength, nameof(cageLength));
            Size(spacing, nameof(spacing));

            var levels = new List<double>();
            // Each level is i * spacing, never a running sum, so no rounding builds up along a long cage. The 1e-6 lets
            // the bottom stand for a level that falls on it.
            for (int i = 0; i * spacing < cageLength - 1e-6; i++)
            {
                levels.Add(i * spacing);
            }
            levels.Add(cageLength);
            return new ReadOnlyCollection<double>(levels);
        }

        /// <summary>
        /// All the spacers a pile's cage takes: <see cref="PerLevel"/> for each of its <see cref="Levels"/>.
        /// </summary>
        /// <param name="pileDiameter">The pile's diameter, mm: finite and above 0.</param>
        /// <param name="fewest">The fewest spacers a level takes, whatever the diameter: 1 or more.</param>
        /// <param name="cageLength">The cage's length, mm: finite and above 0.</param>
        /// <param name="spacing">The most that two levels stand apart, mm: finite and above 0.</param>
        /// <returns>The count of spacers on the pile.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// An input is refused, as <see cref="PerLevel"/> and <see cref="Levels"/> refuse it.
        /// </exception>
        public static int PerPile(double pileDiameter, int fewest, double cageLength, double spacing)
        {
            return PerLevel(pileDiameter, fewest) * Levels(cageLength, spacing).Count;
        }

        /// <summary>Refuses a size that is no size: NaN, infinite or at most 0.</summary>
        private static void Size(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
                throw new ArgumentOutOfRangeException(name, value, "A size is finite and above 0.");
        }
    }
}
