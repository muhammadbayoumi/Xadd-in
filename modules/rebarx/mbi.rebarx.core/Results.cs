using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>The three bar types of a pile cage.</summary>
    public enum BarRole
    {
        /// <summary>The longitudinal bars.</summary>
        Longitudinal = 0,

        /// <summary>The spiral.</summary>
        Spiral = 1,

        /// <summary>The stiffener rings.</summary>
        Ring = 2,
    }

    /// <summary>The shape a bar is bent to.</summary>
    public enum BarShape
    {
        /// <summary>Straight: BS 8666 shape code 00, its length A.</summary>
        Straight = 0,

        /// <summary>A helix: BS 8666 shape code 77, with A the outside diameter, B the pitch and C the turns.</summary>
        Helix = 1,

        /// <summary>
        /// A lapped ring. Its BS 8666 code is set when the owner's copy of the standard is read (#231); until then it
        /// has none.
        /// </summary>
        Ring = 2,
    }

    /// <summary>The cutting rules of RebarX v0.1, alone so that each can be tested.</summary>
    public static class BarCutting
    {
        /// <summary>Two positions closer than this, in mm, are one; a length this close above a step is that step.</summary>
        public const double Tolerance = 1e-6;

        /// <summary>The mass of a bar, kg per metre: d² / 162, the owner's workbook rule.</summary>
        /// <param name="bar">The bar diameter, mm.</param>
        public static double KgPerMetre(double bar)
        {
            return bar * bar / 162.0;
        }

        /// <summary>The step a rounding rounds cut lengths up to, mm: 25 or 1.</summary>
        /// <param name="rounding">The project's rounding.</param>
        public static int Step(CutLengthRounding rounding)
        {
            switch (rounding)
            {
                case CutLengthRounding.TwentyFiveMm:
                    return 25;
                case CutLengthRounding.OneMm:
                    return 1;
                default:
                    throw new ArgumentOutOfRangeException(nameof(rounding), rounding, "RebarX has no such rounding.");
            }
        }

        /// <summary>A length rounded up to a multiple of <paramref name="step"/> mm.</summary>
        /// <param name="length">The length, mm.</param>
        /// <param name="step">The step, mm: 1 or more.</param>
        public static int RoundUp(double length, int step)
        {
            if (step < 1) throw new ArgumentOutOfRangeException(nameof(step), step, "A step is 1 mm or more.");
            return (int)Math.Ceiling((length - Tolerance) / step) * step;
        }

        /// <summary>
        /// Cuts a run from stock bars lapped by <paramref name="lap"/>: a run no longer than a stock bar is one bar;
        /// a longer one takes as few bars as cover it, every bar but the last a full stock bar, and the last no longer
        /// than <paramref name="stock"/> at the whole mm. The count is cut at the whole mm, and the last bar's length is then
        /// rounded up to <paramref name="step"/>: the step changes no count (#670). Rounded up, the last bar can exceed a
        /// stock that is not a multiple of the step; #697 refuses such a stock (the owner's answer, 2026-12-18).
        /// </summary>
        /// <param name="run">The run's length, mm.</param>
        /// <param name="stock">The stock bar's length, mm.</param>
        /// <param name="lap">The lap, mm; less than half <paramref name="stock"/>.</param>
        /// <param name="step">The step the last bar's length is rounded up to, mm: 1 or more.</param>
        public static BarRun Cut(double run, double stock, double lap, int step)
        {
            if (step < 1) throw new ArgumentOutOfRangeException(nameof(step), step, "A step is 1 mm or more.");
            if (run <= stock + Tolerance)
                return new BarRun(1, RoundUp(run, step));
            int bars = (int)Math.Ceiling((run - lap - Tolerance) / (stock - lap));
            double last = run - (bars - 1) * (stock - lap);
            if (RoundUp(last, 1) > RoundUp(stock, 1))
            {
                // The division lost an excess of a few picometres that the subtraction kept: one bar more.
                bars++;
                last = run - (bars - 1) * (stock - lap);
            }
            return new BarRun(bars, RoundUp(last, step));
        }

        /// <summary>
        /// The diameter of a spiral's centre line, mm: its inside diameter plus one bar, the circle the core winds a helix
        /// on (<see cref="HelixTurn"/>). A drawing reads it from here, so the helix it draws is the one the core cut.
        /// </summary>
        /// <param name="insideDiameter">The spiral's inside diameter, mm (<see cref="PileTypeSchedule.SpiralInsideDiameter"/>).</param>
        /// <param name="bar">The spiral bar's diameter, mm.</param>
        public static double HelixCentreDiameter(double insideDiameter, double bar)
        {
            return insideDiameter + bar;
        }

        /// <summary>The length of one turn of a helix: √((π dc)² + pitch²), exact whatever the pitch.</summary>
        /// <param name="centreDiameter">The diameter of the bar's centre line, mm.</param>
        /// <param name="pitch">The pitch, mm.</param>
        public static double HelixTurn(double centreDiameter, double pitch)
        {
            double around = Math.PI * centreDiameter;
            return Math.Sqrt(around * around + pitch * pitch);
        }
    }

    /// <summary>How a run is cut: <see cref="Bars"/> bars, every one but the last a full stock bar.</summary>
    public readonly struct BarRun
    {
        /// <summary>Creates a cut.</summary>
        /// <param name="bars">The number of bars, at least 1.</param>
        /// <param name="lastLength">The last bar's cut length, mm.</param>
        public BarRun(int bars, int lastLength)
        {
            Bars = bars;
            LastLength = lastLength;
        }

        /// <summary>The number of bars, at least 1.</summary>
        public int Bars { get; }

        /// <summary>The number of full stock bars: all but the last.</summary>
        public int FullBars
        {
            get { return Bars - 1; }
        }

        /// <summary>The last bar's cut length, mm.</summary>
        public int LastLength { get; }
    }

    /// <summary>One line of the bar schedule: one bar mark of one pile type.</summary>
    public sealed class ScheduleBar
    {
        internal ScheduleBar(string mark, string type, BarRole role, BarShape shape, double bar, int length,
                             int perPile, int piles, double? a, double? b, double? c, double from, double to)
        {
            Mark = mark;
            Type = type;
            Role = role;
            Shape = shape;
            Bar = bar;
            Length = length;
            PerPile = perPile;
            Piles = piles;
            Total = (long)perPile * piles;
            A = a;
            B = b;
            C = c;
            From = from;
            To = to;
            KgPerMetre = BarCutting.KgPerMetre(bar);
            KgEach = length / 1000.0 * KgPerMetre;
            KgTotal = KgEach * Total;
        }

        /// <summary>The bar mark: the type's mark and a two-digit number, such as "P1-04".</summary>
        public string Mark { get; }

        /// <summary>The pile type's mark.</summary>
        public string Type { get; }

        /// <summary>Longitudinal, spiral or ring.</summary>
        public BarRole Role { get; }

        /// <summary>The bar's shape.</summary>
        public BarShape Shape { get; }

        /// <summary>The BS 8666 shape code, "00" or "77"; null for a ring until its code is set.</summary>
        public string ShapeCode
        {
            get
            {
                if (Shape == BarShape.Straight) return "00";
                if (Shape == BarShape.Helix) return "77";
                return null;
            }
        }

        /// <summary>The bar diameter, mm.</summary>
        public double Bar { get; }

        /// <summary>The cut length, mm, rounded up to the project's step (<see cref="PilePreferences.CutLengthStep"/>).</summary>
        public int Length { get; }

        /// <summary>How many of this bar one pile takes.</summary>
        public int PerPile { get; }

        /// <summary>The pile type's number of piles: its rows in the piles table, or, with none, the number typed.</summary>
        public int Piles { get; }

        /// <summary>How many of this bar the project takes: <see cref="PerPile"/> × <see cref="Piles"/>.</summary>
        public long Total { get; }

        /// <summary>BS 8666 dimension A, mm: the length for shape 00, the outside diameter for 77; null for a ring.</summary>
        public double? A { get; }

        /// <summary>BS 8666 dimension B, mm: the pitch for shape 77; null otherwise.</summary>
        public double? B { get; }

        /// <summary>BS 8666 dimension C: the number of turns for shape 77; null otherwise.</summary>
        public double? C { get; }

        /// <summary>Where the stretch the bar serves starts, mm down from the top of the cage.</summary>
        public double From { get; }

        /// <summary>Where the stretch the bar serves ends, mm down from the top of the cage.</summary>
        public double To { get; }

        /// <summary>The mass per metre, kg.</summary>
        public double KgPerMetre { get; }

        /// <summary>The mass of one bar, kg.</summary>
        public double KgEach { get; }

        /// <summary>The mass of every bar of this mark in the project, kg.</summary>
        public double KgTotal { get; }
    }

    /// <summary>One stock bar of a longitudinal bar line, where it stands in the cage.</summary>
    public sealed class CageBar
    {
        internal CageBar(string mark, double from, double to, double bar)
        {
            Mark = mark;
            From = from;
            To = to;
            Bar = bar;
        }

        /// <summary>The mark of the <see cref="ScheduleBar"/> it is counted in, such as "P1-02".</summary>
        public string Mark { get; }

        /// <summary>Where it starts, mm down from the top of the cage.</summary>
        public double From { get; }

        /// <summary>Where it ends, mm down from the top of the cage.</summary>
        public double To { get; }

        /// <summary>The bar diameter, mm.</summary>
        public double Bar { get; }
    }

    /// <summary>One longitudinal bar line.</summary>
    public sealed class CageLine
    {
        internal CageLine(IEnumerable<CageBar> bars)
        {
            Bars = new ReadOnlyCollection<CageBar>(bars.ToList());
        }

        /// <summary>Its stock bars, top down.</summary>
        public IReadOnlyList<CageBar> Bars { get; }
    }

    /// <summary>A stretch of the cage where a bar line's bars overlap.</summary>
    public sealed class CageLap
    {
        internal CageLap(double from, double to)
        {
            From = from;
            To = to;
        }

        /// <summary>Where the lap starts, mm down from the top of the cage.</summary>
        public double From { get; }

        /// <summary>Where the lap ends, mm down from the top of the cage.</summary>
        public double To { get; }
    }

    /// <summary>One ring, where it stands in the cage.</summary>
    public sealed class CageRing
    {
        internal CageRing(string mark, double at, double bar, double diameter)
        {
            Mark = mark;
            At = at;
            Bar = bar;
            Diameter = diameter;
        }

        /// <summary>The mark of the ring <see cref="ScheduleBar"/> it is counted in.</summary>
        public string Mark { get; }

        /// <summary>Its level, mm down from the top of the cage.</summary>
        public double At { get; }

        /// <summary>Its diameter as a bar, mm.</summary>
        public double Bar { get; }

        /// <summary>
        /// Its centre-line diameter, mm: the spiral's inside diameter, less twice the longitudinal bar it sits inside,
        /// less its own bar.
        /// </summary>
        public double Diameter { get; }
    }

    /// <summary>One pile type's bars, or what stopped them.</summary>
    public sealed class PileTypeSchedule
    {
        internal PileTypeSchedule(PileTypeRow row, string mark, int piles, IEnumerable<ScheduleBar> bars,
                                  IEnumerable<BarRole> blocked, double? spiralInsideDiameter,
                                  IEnumerable<CageLine> lines, IEnumerable<CageLap> laps,
                                  IEnumerable<CageRing> rings, IEnumerable<LongitudinalZoneRow> longitudinalZones,
                                  IEnumerable<SpiralZoneRow> spiralZones, IEnumerable<RingZoneRow> ringZones)
        {
            Row = row;
            Mark = mark;
            Piles = piles;
            Bars = new ReadOnlyCollection<ScheduleBar>(bars.ToList());
            Blocked = new ReadOnlyCollection<BarRole>(blocked.Distinct().OrderBy(r => r).ToList());
            SpiralInsideDiameter = spiralInsideDiameter;
            Lines = new ReadOnlyCollection<CageLine>(lines.ToList());
            Laps = new ReadOnlyCollection<CageLap>(laps.ToList());
            Rings = new ReadOnlyCollection<CageRing>(rings.ToList());
            LongitudinalZones = new ReadOnlyCollection<LongitudinalZoneRow>(longitudinalZones.ToList());
            SpiralZones = new ReadOnlyCollection<SpiralZoneRow>(spiralZones.ToList());
            RingZones = new ReadOnlyCollection<RingZoneRow>(ringZones.ToList());
            double perPile = 0, total = 0;
            foreach (ScheduleBar bar in Bars)
            {
                perPile += bar.KgEach * bar.PerPile;
                total += bar.KgTotal;
            }
            KgPerPile = perPile;
            KgTotal = total;
        }

        /// <summary>The type's row as read.</summary>
        public PileTypeRow Row { get; }

        /// <summary>The type's mark, trimmed.</summary>
        public string Mark { get; }

        /// <summary>
        /// The type's number of piles: its rows in the piles table, or, with none, the number typed; 0 when V-01 refused
        /// that number, and every bar type is stopped.
        /// </summary>
        public int Piles { get; }

        /// <summary>
        /// The bars, in mark order: longitudinal run by run (from the top, the longest first), then spiral zone by zone,
        /// then rings zone by zone, a mark for each longitudinal bar size they sit inside.
        /// </summary>
        public IReadOnlyList<ScheduleBar> Bars { get; }

        /// <summary>The bar types an Error stopped; their bars are not in <see cref="Bars"/>.</summary>
        public IReadOnlyList<BarRole> Blocked { get; }

        /// <summary>
        /// The spiral's inside diameter, mm: the pile's diameter less twice the cover and twice the largest spiral bar. The
        /// longitudinal bars sit inside it, each on the circle of this diameter less its size. Null when unknown, or when the
        /// cage does not fit inside the pile (F-01).
        /// </summary>
        public double? SpiralInsideDiameter { get; }

        /// <summary>
        /// Where each longitudinal bar stands: every bar line, each with its stock bars top down, as the bars are cut. First the
        /// bar lines that stop above the last zone, by their place among the lines, each running one lap past where it stops but
        /// never past the cage bottom; then the last zone's bar lines, in their order. Empty when the longitudinal bars are
        /// blocked.
        /// </summary>
        public IReadOnlyList<CageLine> Lines { get; }

        /// <summary>
        /// The laps S-01 checks: each stretch where a bar line's bars overlap, every line together, top down. Stretches
        /// that touch are one. Empty when the longitudinal bars are blocked.
        /// </summary>
        public IReadOnlyList<CageLap> Laps { get; }

        /// <summary>
        /// Where each ring stands: every ring, top down, with the mark it is counted in and the diameter it is cut to.
        /// Empty when the ring bars are blocked.
        /// </summary>
        public IReadOnlyList<CageRing> Rings { get; }

        /// <summary>
        /// The type's longitudinal zones: every row the core gave to this type, sorted by where it starts, then by
        /// where it ends, then by row.
        /// </summary>
        public IReadOnlyList<LongitudinalZoneRow> LongitudinalZones { get; }

        /// <summary>
        /// The type's spiral zones: every row the core gave to this type, sorted by where it starts, then by where it
        /// ends, then by row.
        /// </summary>
        public IReadOnlyList<SpiralZoneRow> SpiralZones { get; }

        /// <summary>
        /// The type's ring zones: every row the core gave to this type, sorted by where it starts, then by where it
        /// ends, then by row.
        /// </summary>
        public IReadOnlyList<RingZoneRow> RingZones { get; }

        /// <summary>The steel in one pile, kg, from the bars computed.</summary>
        public double KgPerPile { get; }

        /// <summary>The steel in every pile of the type, kg, from the bars computed.</summary>
        public double KgTotal { get; }

        /// <summary>True when the Errors left this bar type's bars uncomputed.</summary>
        /// <param name="role">The bar type.</param>
        public bool IsBlocked(BarRole role)
        {
            return Blocked.Contains(role);
        }
    }
}
