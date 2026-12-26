using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace mbi.rebarx.core
{
    /// <summary>How RebarX read the concrete grade for development length and blank laps (#1800).</summary>
    public enum ConcreteReading
    {
        /// <summary>No grade: the laps are those of <see cref="LapGrades.DefaultConcrete"/>.</summary>
        Blank = 0,

        /// <summary>A pair, such as C25/30: its first number, the cylinder's strength.</summary>
        Cylinder = 1,

        /// <summary>One number, such as C40, read as a cube's strength: the lower reading.</summary>
        Cube = 2,

        /// <summary>No strength, or one over 100 MPa: the laps are those of <see cref="LapGrades.DefaultConcrete"/>.</summary>
        Unread = 3,
    }

    /// <summary>
    /// The project's steel and concrete for automatic projection and blank laps (#1527, #1800).
    /// Straight uncoated vertical deformed bars in normal-weight concrete use tension development length above cut-off.
    /// Only a Class B splice takes the 1.3 multiplier (ACI 318-25 Table 25.5.2.1).
    /// </summary>
    public sealed class LapGrades
    {
        /// <summary>The steel's yield strength, MPa, where the grade is blank or not known.</summary>
        public const double DefaultSteel = 420;

        /// <summary>The concrete's cylinder strength f'c, MPa, where the grade is blank or cannot be read.</summary>
        public const double DefaultConcrete = 30;

        /// <summary>The least f'c ACI 318-25 allows, MPa (Table 19.2.1.1): a lower one is used as read, with a warning.</summary>
        public const double LeastConcrete = 17;

        /// <summary>The highest strength read, MPa, RebarX's own check on typing: a C250 is in kg/cm², not in MPa.</summary>
        public const double MostConcrete = 100;

        /// <summary>
        /// A cube's strength times this is taken as the cylinder's: at or under each class of EN 206, Table 12, but C35/45,
        /// whose cube of 45 is read as 35 (<see cref="Concrete"/>). ACI gives no cube factor.
        /// </summary>
        public const double CylinderOfCube = 0.8;

        // √f'c is not taken over 8.3 MPa in a development or splice length: ACI 318-25 §25.4.1.4.
        private const double MostRoot = 8.3;

        // The splice's 1.3, and the development length's 2.1 under 20 mm and 1.7 from 20 mm: Tables 25.5.2.1 and 25.4.2.3.
        private const double ClassB = 1.3;
        private const double CastOver = 1.3;
        private const double SmallBar = 2.1;
        private const double LargeBar = 1.7;

        // The steel grades RebarX knows, without spaces or unit (SteelName), each with its yield strength. Table 25.4.2.5's grade factor is 1.0 up to 420, and
        // 1.15 for the next it names, 550. It names no 500, so 500 takes 550's (the coordinator's ruling, #1527 -7987823010).
        private static readonly Dictionary<string, double> Steels = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            { "420", 420 }, { "Grade420", 420 },
            { "B500A", 500 }, { "B500B", 500 }, { "B500C", 500 }, { "B500", 500 }, { "500", 500 }, { "Grade500", 500 },
        };

        // "B 500 B" and "500 MPa" are B500B and 500: the spaces and the unit are left out.
        private static string SteelName(string typed)
        {
            string name = string.Concat((typed ?? string.Empty).Split(null as char[], StringSplitOptions.RemoveEmptyEntries));
            return name.EndsWith("MPa", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 3) : name;
        }

        private static double GradeFactor(double steel) => steel > 420 ? 1.15 : 1.0;

        // C25/30, 25/30, C40 or 40, with or without its unit.
        private static readonly Regex Grade = new Regex(
            @"^C?\s*(?<first>[0-9]+(\.[0-9]+)?)\s*(/\s*(?<second>[0-9]+(\.[0-9]+)?))?\s*(MPa|N/mm2|N/mm²)?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Reads the project's two grades.</summary>
        /// <param name="steelGrade">The steel grade, as typed; null or blank when not given.</param>
        /// <param name="concreteGrade">The concrete's grade, as typed; null or blank when not given.</param>
        public LapGrades(string steelGrade, string concreteGrade)
        {
            string name = SteelName(steelGrade);
            double steel;
            SteelKnown = string.IsNullOrWhiteSpace(steelGrade) || Steels.ContainsKey(name);
            Steel = Steels.TryGetValue(name, out steel) ? steel : DefaultSteel;

            double concrete;
            ConcreteReading = Read((concreteGrade ?? string.Empty).Trim(), out concrete);
            Concrete = concrete;
        }

        /// <summary>The steel's yield strength the blank laps are worked out for, MPa.</summary>
        public double Steel { get; }

        /// <summary>False where a steel grade is given and RebarX has no laps for it.</summary>
        public bool SteelKnown { get; }

        /// <summary>The concrete's cylinder strength the blank laps are worked out for, MPa.</summary>
        public double Concrete { get; }

        /// <summary>How the Concrete grade was read.</summary>
        public ConcreteReading ConcreteReading { get; }

        /// <summary>
        /// A blank lap in bar diameters: ACI 318-25's Class B splice for the two grades, rounded up to a whole diameter, with
        /// √f'c no more than 8.3 MPa (§25.4.1.4).
        /// <list type="bullet">
        /// <item><description>A longitudinal bar takes it. With 420 steel and f'c 30 a bar from 20 mm keeps the owner's own
        /// 60, where the rule gives 58.6 (#1368).</description></item>
        /// <item><description>A spiral takes the longitudinal bars' or 48, whichever is longer: a wound bar is a tie, spliced
        /// as Class B (§13.4.4.1.1(e)), and 48 is a spiral's least (§25.7.3.6; the coordinator's ruling on #1800). With 420
        /// steel and f'c 30 a bar from 20 mm takes <see cref="PilePreferences.DefaultLapSpiralLarge"/>.</description></item>
        /// <item><description>A ring takes the spiral's of a bar under 20 mm at every size, not from the code (#1368).</description></item>
        /// </list>
        /// </summary>
        /// <param name="role">The bar type.</param>
        /// <param name="bar">The bar diameter, mm; not read for a ring.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="role"/> is not one of the enum's values.</exception>
        public double LapInBars(BarRole role, double bar)
        {
            switch (role)
            {
                case BarRole.Longitudinal:
                    return IsDefault && !(bar < PilePreferences.LargeBarFrom)
                        ? PilePreferences.DefaultLapLongitudinalLarge : ClassBLap(bar);
                case BarRole.Spiral:
                    return IsDefault && !(bar < PilePreferences.LargeBarFrom)
                        ? PilePreferences.DefaultLapSpiralLarge : Math.Max(PilePreferences.LeastLapSpiral, ClassBLap(bar));
                case BarRole.Ring:
                    return Math.Max(PilePreferences.LeastLapSpiral, ClassBLap(0));
                default:
                    throw new ArgumentOutOfRangeException(nameof(role), role, "RebarX has no such bar type.");
            }
        }

        // The grades of a project that gives none, whose laps are the owner's table (#1368).
        private bool IsDefault => Steel == DefaultSteel && Concrete == DefaultConcrete;

        private double ClassBLap(double bar)
        {
            double inBars = ClassB * DevelopmentInBars(bar, true);
            return Math.Ceiling(inBars - 1e-9);     // a whole number stays itself: 420 at f'c 25 is 52
        }

        /// <summary>
        /// The least Class B splice of a wound bar, mm (D-06): 1.3 (Table 25.5.2.1) times Eq. 25.4.2.4a's length, which the code
        /// lets a designer use in place of the short table a blank lap takes. It holds the 1.3 for a flat bar with over 300 mm of
        /// concrete cast below it (Table 25.4.2.5; #2136), and no credit for steel across the bar.
        /// </summary>
        /// <param name="bar">The bar, mm.</param>
        /// <param name="confined">
        /// The cover to its centre, mm. The equation also reads the spacing of the bars spliced beside each other (R25.5.2.1); the
        /// turns beside a wound bar's lap mostly run through, so the pitch is not that spacing and is left out: a check that only
        /// warns may miss a short lap, and never names a sound one.
        /// </param>
        internal double WoundSpliceMm(double bar, double confined)
        {
            double size = bar < PilePreferences.LargeBarFrom ? 0.8 : 1;
            double inBars = Steel * GradeFactor(Steel) * CastOver * size
                            / (1.1 * Math.Min(Math.Sqrt(Concrete), MostRoot) * Math.Min(2.5, confined / bar));
            return Math.Max(300, ClassB * inBars * bar);
        }

        // ACI 318-25 SI, Tables 25.4.2.3 and 25.4.2.5. Straight, uncoated vertical bars in normal-weight
        // concrete. No credit for transverse steel in the cap. Use the other-cases row when spacing or cover falls short.
        private double DevelopmentInBars(double bar, bool spaced)
        {
            bool small = bar < PilePreferences.LargeBarFrom;
            double divisor = spaced ? (small ? SmallBar : LargeBar) : (small ? 1.4 : 1.1);
            return Steel * GradeFactor(Steel) / (divisor * Math.Min(Math.Sqrt(Concrete), MostRoot));
        }

        // §25.4.2.1 and §25.6.1.5: apply the bundle increase to the individual development length.
        // Round up only the final length in mm. Stock cutting has its own rounding step.
        internal double DevelopmentMm(double bar, bool spaced, int bundle)
        {
            double individual = Math.Max(300, DevelopmentInBars(bar, spaced) * bar);
            return Math.Ceiling(individual * (bundle == 3 ? PilePreferences.BundleOfThreeLap : 1) - 1e-9);
        }

        private static ConcreteReading Read(string grade, out double cylinder)
        {
            cylinder = DefaultConcrete;
            if (grade.Length == 0) return ConcreteReading.Blank;
            Match match = Grade.Match(grade);
            if (!match.Success) return ConcreteReading.Unread;
            double first = Number(match.Groups["first"].Value), strength = first;
            bool pair = match.Groups["second"].Success;
            if (pair)
            {
                if (first >= Number(match.Groups["second"].Value)) return ConcreteReading.Unread;      // 30/25: the wrong way round
            }
            else strength = first == 45 ? 35 : first * CylinderOfCube;
            if (!(strength > 0) || strength > MostConcrete) return ConcreteReading.Unread;
            cylinder = strength;
            return pair ? ConcreteReading.Cylinder : ConcreteReading.Cube;
        }

        private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
