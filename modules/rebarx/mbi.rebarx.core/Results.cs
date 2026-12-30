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

    /// <summary>The shape a bar is bent to; its code and letters are the project's reference's (<see cref="BarShapes"/>).</summary>
    public enum BarShape
    {
        /// <summary>Straight: shape code 00 in either edition of BS 8666, its length A.</summary>
        Straight = 0,

        /// <summary>A helix: shape code 77 in either edition of BS 8666, with A the outside diameter, B the pitch and C the turns.</summary>
        Helix = 1,

        /// <summary>A lapped ring: shape code 75 in either edition of BS 8666, with A the outside diameter and B the lap (#669).</summary>
        Ring = 2,
    }

    /// <summary>
    /// What each bar-shapes reference gives (#669, #1555): its name, each shape's code, the steel's letter and the ring's
    /// length. The values of BS 8666:2005 are read from the owner's copy of its tables (CADS's guide, which reproduces BSI's
    /// Tables 1 and 3; #669 issuecomment-7799884573, #231 issuecomment-7799884021), checked against BSI's text since
    /// (#1555 -7962372655); those of BS 8666:2020 from the owner's copy of it, its Tables 1 and 5 (#1555). The copies are
    /// BSI's copyright, so they are kept outside the repository.
    /// </summary>
    public static class BarShapes
    {
        /// <summary>The reference's name as a person writes it, such as "BS 8666:2020".</summary>
        /// <param name="reference">The project's reference.</param>
        public static string Name(BarShapeReference reference)
        {
            switch (reference)
            {
                case BarShapeReference.Bs8666Of2020:
                    return "BS 8666:2020";
                case BarShapeReference.Bs8666Of2005:
                    return "BS 8666:2005";
                default:
                    throw new ArgumentOutOfRangeException(nameof(reference), reference, "RebarX has no such bar-shapes reference.");
            }
        }

        /// <summary>
        /// A shape's code in the reference, the same in both editions (2005's Table 3, 2020's Table 5): 00 straight (L = A);
        /// 77 a helix (A the outside diameter, B the pitch, C the turns; for B &gt; A/5, L = C·√((π(A − d))² + B²), the
        /// model's exact helix); 75 a circle lapped (A the outside diameter, B the lap; its length is <see cref="RingLength"/>).
        /// </summary>
        /// <param name="reference">The project's reference.</param>
        /// <param name="shape">The bar's shape.</param>
        public static string Code(BarShapeReference reference, BarShape shape)
        {
            switch (reference)
            {
                case BarShapeReference.Bs8666Of2020:
                case BarShapeReference.Bs8666Of2005:
                    switch (shape)
                    {
                        case BarShape.Straight:
                            return "00";
                        case BarShape.Helix:
                            return "77";
                        case BarShape.Ring:
                            return "75";
                        default:
                            throw new ArgumentOutOfRangeException(nameof(shape), shape, "RebarX has no such bar shape.");
                    }
                default:
                    throw new ArgumentOutOfRangeException(nameof(reference), reference, "RebarX has no such bar-shapes reference.");
            }
        }

        /// <summary>
        /// The letter a bar size is written with, before its diameter: H in both editions' Table 1, the steel RebarX
        /// schedules (#669 issuecomment-7799899845), so a 25 mm bar reads H25. In 2005 H is grade B500A, B500B or B500C at
        /// every size; 2020 keeps that up to 12 mm and narrows H to B500B or B500C above it, which the sheet's notes say
        /// (<see cref="SheetNotes"/>, #1555).
        /// </summary>
        /// <param name="reference">The project's reference.</param>
        public static string SteelLetter(BarShapeReference reference)
        {
            switch (reference)
            {
                case BarShapeReference.Bs8666Of2020:
                case BarShapeReference.Bs8666Of2005:
                    return "H";
                default:
                    throw new ArgumentOutOfRangeException(nameof(reference), reference, "RebarX has no such bar-shapes reference.");
            }
        }

        /// <summary>
        /// A lapped ring's length, mm, before the length step rounds it up: shape 75, A the outside diameter and B the lap.
        /// BS 8666:2005 Table 3 gives π(A − d) + B; BS 8666:2020 Table 5 gives π(A − d) + B + 25, one of the updated length
        /// formulae its foreword lists (#1555 -7962372655; the owner's answers -7963549076 and -7963703376).
        /// </summary>
        /// <param name="reference">The project's reference.</param>
        /// <param name="centre">The ring's centre-line diameter, A − d, mm.</param>
        /// <param name="lap">The ring's lap, B, mm.</param>
        public static double RingLength(BarShapeReference reference, double centre, double lap)
        {
            switch (reference)
            {
                case BarShapeReference.Bs8666Of2020:
                    return Math.PI * centre + lap + 25;
                case BarShapeReference.Bs8666Of2005:
                    return Math.PI * centre + lap;
                default:
                    throw new ArgumentOutOfRangeException(nameof(reference), reference, "RebarX has no such bar-shapes reference.");
            }
        }

        /// <summary>
        /// A bar's type and size, BS 8666's "type and size": the steel's letter (<see cref="SteelLetter"/>) and the
        /// diameter in full, in the invariant culture, so a 25 mm bar reads H25 and a 15.875 mm one H15.875. The one writer
        /// of it for sheet 2's labels and its notes (#1457 gate).
        /// </summary>
        /// <param name="bar">The bar's diameter, mm.</param>
        /// <param name="reference">The project's reference, which gives the letter.</param>
        public static string TypeAndSize(double bar, BarShapeReference reference)
        {
            return SteelLetter(reference) + bar.ToString("g", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The step the reference rounds a bar's total length up to, mm: a multiple of 25 mm, BS 8666:2020 clause 7.2 and 2005
        /// clause 7.1. The schedule takes it while the project rounds as the code says (<see cref="PilePreferences.RoundAsCode"/>,
        /// #1556).
        /// </summary>
        /// <param name="reference">The project's reference.</param>
        public static int LengthStep(BarShapeReference reference)
        {
            switch (reference)
            {
                case BarShapeReference.Bs8666Of2020:
                case BarShapeReference.Bs8666Of2005:
                    return 25;
                default:
                    throw new ArgumentOutOfRangeException(nameof(reference), reference, "RebarX has no such bar-shapes reference.");
            }
        }

        /// <summary>
        /// The step the reference gives a bar's dimensions in, mm: multiples of 5 mm, BS 8666:2020 clause 7.2 and 2005 Figure 1's
        /// footnote. The schedule takes it while the project rounds as the code says (<see cref="PilePreferences.RoundAsCode"/>,
        /// #1556).
        /// </summary>
        /// <param name="reference">The project's reference.</param>
        public static int DimensionStep(BarShapeReference reference)
        {
            switch (reference)
            {
                case BarShapeReference.Bs8666Of2020:
                case BarShapeReference.Bs8666Of2005:
                    return 5;
                default:
                    throw new ArgumentOutOfRangeException(nameof(reference), reference, "RebarX has no such bar-shapes reference.");
            }
        }
    }

    /// <summary>The cutting rules of RebarX v0.1, alone so that each can be tested.</summary>
    public static class BarCutting
    {
        /// <summary>Two positions closer than this, in mm, are one; a length this close above a step is that step.</summary>
        public const double Tolerance = 1e-6;

        /// <summary>The density of the bars' steel, kg per cubic metre (the owner's exact formula, #1024).</summary>
        public const double SteelDensity = 7850.0;

        /// <summary>
        /// The mass of a bar, kg per metre: rho x pi x (d / 1000)^2 / 4, rho being <see cref="SteelDensity"/> (#1024, the owner's
        /// «المعادلة الدقيقة»). The owner's workbook took d^2 / 162 before.
        /// </summary>
        /// <param name="bar">The bar diameter, mm.</param>
        public static double KgPerMetre(double bar)
        {
            double metres = bar / 1000.0;
            return SteelDensity * Math.PI * metres * metres / 4.0;
        }

        /// <summary>A length rounded up to a multiple of <paramref name="step"/> mm; one within the tolerance above a multiple is that multiple.</summary>
        /// <param name="length">The length, mm.</param>
        /// <param name="step">The step, mm: 1 or more.</param>
        public static int RoundUp(double length, int step)
        {
            if (step < 1) throw new ArgumentOutOfRangeException(nameof(step), step, "A step is 1 mm or more.");
            return (int)Math.Ceiling((length - Tolerance) / step) * step;
        }

        /// <summary>
        /// A length rounded down to a multiple of <paramref name="step"/> mm; a length within <see cref="Tolerance"/> below a
        /// multiple is that multiple. Where a bundle's laps are staggered, each bar's first stock bar is so rounded (#1501);
        /// rounded as the code says, so is a ring's A, to 5 mm, so it stays inside the bars (#1556).
        /// </summary>
        /// <param name="length">The length, mm.</param>
        /// <param name="step">The step, mm: 1 or more.</param>
        public static int RoundDown(double length, int step)
        {
            if (step < 1) throw new ArgumentOutOfRangeException(nameof(step), step, "A step is 1 mm or more.");
            return (int)Math.Floor((length + Tolerance) / step) * step;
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

    /// <summary>
    /// One line of the bar schedule: one bar mark of one pile type. Where its bars stand is in <see cref="BarPlacement"/>, one for each
    /// run or zone they are made for (#1459).
    /// </summary>
    public sealed class ScheduleBar
    {
        internal ScheduleBar(string mark, string type, BarRole role, BarShape shape, BarShapeReference reference, double bar,
                             int length, int perPile, int piles, double? a, double? b, double? c)
        {
            Mark = mark;
            Type = type;
            Role = role;
            Shape = shape;
            ShapeReference = reference;
            ShapeCode = BarShapes.Code(reference, shape);
            Bar = bar;
            Length = length;
            PerPile = perPile;
            Piles = piles;
            Total = (long)perPile * piles;
            A = a;
            B = b;
            C = c;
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

        /// <summary>The standard the bar's shape code and steel letter are read from: the project's.</summary>
        public BarShapeReference ShapeReference { get; }

        /// <summary>The shape code in the project's reference (<see cref="BarShapes.Code"/>): in either edition of BS 8666, "00", "77" or "75".</summary>
        public string ShapeCode { get; }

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

        /// <summary>
        /// BS 8666 dimension A, mm: the length for shape 00, the outside diameter for 77 and for 75. Where the schedule rounds as
        /// the code says, it is on the reference's dimension step (<see cref="PilePreferences.DimensionStep"/>, #1556): a
        /// helix's up, so it still goes round the longitudinal bars, and a ring's down, so it stays inside them.
        /// </summary>
        public double? A { get; }

        /// <summary>
        /// BS 8666 dimension B, mm: the pitch for shape 77, the lap for 75; null for 00. Where the schedule rounds as the code
        /// says, it is on the dimension step: a pitch down, so the turns are never further apart than the zone says (but as
        /// given where that would take it to the bar or below), and a lap up, so it is never short (#1556).
        /// </summary>
        public double? B { get; }

        /// <summary>BS 8666 dimension C: the number of turns for shape 77, from its A and B; null otherwise.</summary>
        public double? C { get; }

        /// <summary>The mass per metre, kg.</summary>
        public double KgPerMetre { get; }

        /// <summary>The mass of one bar, kg.</summary>
        public double KgEach { get; }

        /// <summary>The mass of every bar of this mark in the project, kg.</summary>
        public double KgTotal { get; }
    }

    /// <summary>
    /// The bars of one mark that are made for one run or in one zone, and where they stand (#1459): a run's stock bars alike, a spiral
    /// zone's in one cage, whole or last, or a ring zone's inside one size of longitudinal bar. A reader of a zone's count or of a bar's
    /// depths reads them here, never on the <see cref="ScheduleBar"/>, whose count is the whole pile's.
    /// </summary>
    public sealed class BarPlacement
    {
        internal BarPlacement(ScheduleBar bar, int perPile, double from, double to, int? run, PileZoneRow zone, bool inCap)
        {
            Bar = bar;
            PerPile = perPile;
            From = from;
            To = to;
            Run = run;
            Table = zone?.Table;
            Row = zone?.Row;
            InCap = inCap;
        }

        /// <summary>Loose spiral or rings fixed above cut-off, separate from the cage.</summary>
        public bool InCap { get; }

        /// <summary>The line of the schedule these bars are counted in.</summary>
        public ScheduleBar Bar { get; }

        /// <summary>The bars' mark.</summary>
        public string Mark => Bar.Mark;

        /// <summary>Longitudinal, spiral or ring.</summary>
        public BarRole Role => Bar.Role;

        /// <summary>How many of the bars one pile takes here.</summary>
        public int PerPile { get; }

        /// <summary>Where the stretch the bars serve starts, mm down from the top of the cage; below 0 for a bar that goes up into the pile cap (#825).</summary>
        public double From { get; }

        /// <summary>Where the stretch the bars serve ends, mm down from the top of the cage.</summary>
        public double To { get; }

        /// <summary>The run longitudinal bars are cut for (<see cref="CageBar.Run"/>); null for the spiral and the rings.</summary>
        public int? Run { get; }

        /// <summary>The table of the zone that made spiral bars or rings (<see cref="CageZone.Table"/>); null for longitudinal bars.</summary>
        public string Table { get; }

        /// <summary>That zone's 0-based row in its table (<see cref="CageZone.Row"/>); null for longitudinal bars.</summary>
        public int? Row { get; }
    }

    /// <summary>One stock bar of a longitudinal bar line, where it stands in the cage.</summary>
    public sealed class CageBar
    {
        internal CageBar(string mark, double from, double to, double bar, int run, int place)
        {
            Mark = mark;
            From = from;
            To = to;
            Bar = bar;
            Run = run;
            Place = place;
        }

        /// <summary>The mark of the <see cref="ScheduleBar"/> it is counted in, such as "P1-02".</summary>
        public string Mark { get; }

        /// <summary>Where it starts, mm down from the top of the cage; below 0 where it goes up into the pile cap (#825).</summary>
        public double From { get; }

        /// <summary>Where it ends, mm down from the top of the cage.</summary>
        public double To { get; }

        /// <summary>The bar diameter, mm.</summary>
        public double Bar { get; }

        /// <summary>
        /// The run it is cut for, numbered from 1 in the pile type's mark order: the bar lines that start and end together
        /// at one size and are cut alike. A line can hold more than one, as where its size changes. The bars of a bundle
        /// start, end and are sized together but are cut apart, each its own run (#1501), and identical bars of two runs
        /// share one mark (#1459), so a reader that chains a run's bars keys on this, not on <see cref="Mark"/>, nor
        /// on <see cref="From"/>, <see cref="To"/> and <see cref="Bar"/> (#1582's review).
        /// </summary>
        public int Run { get; }

        /// <summary>
        /// Its place round the cage, numbered from 0 as the bar lines are: the bars of a bundle share one, the bundle's first
        /// bar on the first of their lines (#1501). It belongs to the run, since a line's place is its zone's.
        /// </summary>
        public int Place { get; }
    }

    /// <summary>One longitudinal bar line.</summary>
    public sealed class CageLine
    {
        internal CageLine(IEnumerable<CageBar> bars, IEnumerable<CageLineLap> laps)
        {
            Bars = new ReadOnlyCollection<CageBar>(bars.ToList());
            Laps = new ReadOnlyCollection<CageLineLap>(laps.ToList());
        }

        /// <summary>Its stock bars, top down.</summary>
        public IReadOnlyList<CageBar> Bars { get; }

        /// <summary>
        /// Its laps, in the order of <see cref="Bars"/>: where two of a run's bars overlap, and where two runs do (#1583).
        /// The bar lines of a run are cut alike, so they repeat its laps.
        /// </summary>
        public IReadOnlyList<CageLineLap> Laps { get; }
    }

    /// <summary>
    /// One lap of a longitudinal bar line (#1583): where a bar and the next bar of its run lie side by side, or where the line's
    /// run and its next run do.
    /// </summary>
    public sealed class CageLineLap
    {
        internal CageLineLap(CageBar above, CageBar below, double from, double to, double bar)
        {
            Above = above;
            Below = below;
            From = from;
            To = to;
            Bar = bar;
        }

        /// <summary>The bar above, one of the line's <see cref="CageLine.Bars"/>: between two runs, the upper run's last bar.</summary>
        public CageBar Above { get; }

        /// <summary>The next bar of the line: between two runs, the lower run's first bar, of another <see cref="CageBar.Run"/>.</summary>
        public CageBar Below { get; }

        /// <summary>
        /// Where the lap starts, mm down from the top of the cage: the lower bar's top. Between two runs it can be above
        /// <see cref="Above"/>'s own top, where the upper run's last bar starts inside the lap.
        /// </summary>
        public double From { get; }

        /// <summary>Where the lap ends, mm down from the top of the cage: the first of the two ends.</summary>
        public double To { get; }

        /// <summary>The lap's length, mm.</summary>
        public double Length => To - From;

        /// <summary>
        /// The bar diameter the lap is sized by, mm: its run's, or, where the bar size changes, the larger bar's
        /// (#1558). NaN where the overlap is no lap rule's length, so that no reader
        /// writes it as bar diameters: where a line stops and is added again beside itself; where the cage's end, or a zone
        /// shorter than the lap, cuts a lap short; or where a lap raised to the cut-off grows by the projection into the cap.
        /// </summary>
        public double Bar { get; }
    }

    /// <summary>One of the cages a pile is made in, lifted alone (#1222), with every main bar in it, mm down from the pile head.</summary>
    public sealed class PileCage
    {
        internal PileCage(double from, double to)
        {
            From = from;
            To = to;
        }

        /// <summary>Where its highest bar starts: above the pile head, a negative level, by the bars' projection in the first.</summary>
        public double From { get; }

        /// <summary>Where its bars end, its foot.</summary>
        public double To { get; }
    }

    /// <summary>A stretch of the cage where a bar line's bars overlap.</summary>
    public sealed class CageLap
    {
        private readonly double _tightestFrom, _tightestTo;

        internal CageLap(double from, double to, double tightestFrom, double tightestTo, bool detail)
        {
            From = from;
            To = to;
            _tightestFrom = tightestFrom;
            _tightestTo = tightestTo;
            if (detail) SectionAt = tightestTo > tightestFrom ? (tightestFrom + tightestTo) / 2 : (from + to) / 2;
        }

        /// <summary>True where a forced cut already shows the same bars as the requested detail.</summary>
        public bool ShowsTightestGap(double at) => _tightestFrom < at && at < _tightestTo;

        /// <summary>Depth of the tightest stretch to detail, mm below cut-off. Null for a lap without a detail.</summary>
        public double? SectionAt { get; }

        /// <summary>Where the lap starts, mm down from the top of the cage.</summary>
        public double From { get; }

        /// <summary>Where the lap ends, mm down from the top of the cage.</summary>
        public double To { get; }
    }

    /// <summary>One ring, where it stands in the cage.</summary>
    public sealed class CageRing
    {
        internal CageRing(BarPlacement placement, double at, double bar, double diameter)
        {
            Placement = placement;
            At = at;
            Bar = bar;
            Diameter = diameter;
        }

        /// <summary>The rings it is one of, those of its zone inside one size of longitudinal bar (#1459).</summary>
        public BarPlacement Placement { get; }

        /// <summary>The mark of the ring <see cref="ScheduleBar"/> it is counted in.</summary>
        public string Mark => Placement.Mark;

        /// <summary>Its level, mm down from the top of the cage.</summary>
        public double At { get; }

        /// <summary>Its diameter as a bar, mm.</summary>
        public double Bar { get; }

        /// <summary>
        /// Its centre-line diameter, mm: its bar's outside diameter (<see cref="ScheduleBar.A"/>), the spiral's inside diameter
        /// less twice the longitudinal bar it sits inside and down to 5 mm where the schedule rounds as the code says (#1556),
        /// less its own bar.
        /// </summary>
        public double Diameter { get; }
    }

    /// <summary>
    /// The extra turns that anchor a spiral at one of its ends, as <see cref="PilePreferences.SpiralEndTurns"/> sets them, and
    /// where they stand (#1841). They touch each other, so they are as deep as their number times the spiral's bar, from the
    /// spiral's end inward, and no deeper than the zone, or its part in the cage, that they are in. ACI 318M-25 25.7.3.4 gives the number and not the place: turns that touch are RebarX's own choice,
    /// and the steel does not depend on it, as each is counted as long as a turn of the zone.
    /// </summary>
    public sealed class SpiralExtraTurns
    {
        internal SpiralExtraTurns(double turns, double from, double to)
        {
            Turns = turns;
            From = from;
            To = to;
        }

        /// <summary>Number of turns at this end, including coincident allowances on a short spiral.</summary>
        public double Turns { get; }

        /// <summary>
        /// Where they start, mm down from the top of the cage: the spiral's first turn at the top, and the turns' own depth
        /// above the zone's end at the toe.
        /// </summary>
        public double From { get; }

        /// <summary>Where they end, mm down from the top of the cage, inside the zone.</summary>
        public double To { get; }
    }

    /// <summary>
    /// One spiral zone's run in one cage, in mm down from the head (#1936).
    /// Its bounds are the scheduled bars' own. A lap beyond a joint adds steel but does not move the joint.
    /// </summary>
    public sealed class SpiralStretch
    {
        internal SpiralStretch(double from, double to, double bar, double upper, double lower)
        {
            From = from;
            To = to;
            // Touching turns occupy their number of bar diameters, clipped to this stretch.
            if (upper > 0) UpperTurns = new SpiralExtraTurns(upper, from, Math.Min(to, from + upper * bar));
            if (lower > 0) LowerTurns = new SpiralExtraTurns(lower, Math.Max(from, to - lower * bar), to);
        }

        /// <summary>Start of the stretch, mm.</summary>
        public double From { get; }

        /// <summary>End of the stretch, mm.</summary>
        public double To { get; }

        /// <summary>Top or joint turns at the upper end, null where there are none.</summary>
        public SpiralExtraTurns UpperTurns { get; }

        /// <summary>Toe or joint turns at the lower end, null where there are none.</summary>
        public SpiralExtraTurns LowerTurns { get; }
    }

    /// <summary>
    /// One zone row of a pile type, with the results the core computes for it, so a zone table can show them beside the row
    /// (#1422; the owner's «All six», #1378). A value the core cannot compute is null, and so is every value of a bar type
    /// an Error stopped.
    /// </summary>
    public sealed class CageZone
    {
        internal CageZone(PileZoneRow zone, double? clearSpacing, double? turns, double? spiralLength, IEnumerable<BarPlacement> placements,
                          SpiralExtraTurns topTurns = null, SpiralExtraTurns toeTurns = null, double? spiralLap = null,
                          IEnumerable<SpiralStretch> spiralStretches = null, double? barCircle = null, double? steelArea = null)
        {
            SpiralStretches = spiralStretches == null ? (IReadOnlyList<SpiralStretch>)Array.Empty<SpiralStretch>() : Array.AsReadOnly(spiralStretches.ToArray());
            TopTurns = topTurns;
            ToeTurns = toeTurns;
            SpiralLap = spiralLap;
            SpiralLapInBars = spiralLap / zone.Bar;
            Table = zone.Table;
            Row = zone.Row;
            From = zone.From;
            To = zone.To;
            ClearSpacing = clearSpacing;
            BarCircle = barCircle;
            SteelArea = steelArea;
            Turns = turns;
            SpiralLength = spiralLength;
            Placements = placements == null ? null : new ReadOnlyCollection<BarPlacement>(placements.ToList());
            Marks = Placements == null ? null : new ReadOnlyCollection<string>(Placements.Select(p => p.Mark).Distinct()
                .OrderBy(mark => mark.Length).ThenBy(mark => mark, StringComparer.Ordinal).ToList());
        }

        /// <summary>
        /// The zone's table, as an issue names its cells: <see cref="PileTables.Longitudinal"/>,
        /// <see cref="PileTables.Spiral"/> or <see cref="PileTables.Rings"/>.
        /// </summary>
        public string Table { get; }

        /// <summary>The zone's 0-based row in its table, as an issue names its cells; -1 when built in code.</summary>
        public int Row { get; }

        /// <summary>Where the zone starts, mm down from the top of the cage.</summary>
        public double From { get; }

        /// <summary>Where the zone ends, mm down from the top of the cage.</summary>
        public double To { get; }

        /// <summary>
        /// A longitudinal zone's clear spacing, mm: the clear distance between neighbouring bars, along the chord, its bars on
        /// the circle of the spiral's inside diameter less their size. S-01 checks this value. Null with fewer than 2 bars, for
        /// a spiral or ring zone, and when the cage's section is unknown, the zone's values are refused or the longitudinal bars
        /// are stopped.
        /// </summary>
        public double? ClearSpacing { get; }

        /// <summary>
        /// Diameter of the circle through the longitudinal bar centres, mm. Null for spiral and ring zones,
        /// stopped longitudinal bars, an unknown spiral inside diameter or a cage without room.
        /// </summary>
        public double? BarCircle { get; }

        /// <summary>
        /// Cross-sectional area of the longitudinal bars as laid, mm², counting each bar in a bundle.
        /// Null for spiral and ring zones or when the longitudinal bars are stopped.
        /// </summary>
        public double? SteelArea { get; }

        /// <summary>
        /// A spiral zone's turns: its length over its pitch, the pitch its bars are bent to (<see cref="ScheduleBar.B"/>, on 5 mm
        /// where the schedule rounds as the code says, #1556), and in the top zone and the bottom zone the spiral's end turns as
        /// <see cref="PilePreferences.SpiralEndTurns"/> sets them, and the part of a turn it runs on by to lap the spiral of the
        /// zone above or below it (#1214). Null for a longitudinal or ring zone, and when the spiral
        /// bars are stopped.
        /// </summary>
        public double? Turns { get; }

        /// <summary>
        /// A spiral zone's spiral length, mm, before it is cut into bars: its <see cref="Turns"/> × the length of one turn of
        /// its helix (<see cref="BarCutting.HelixTurn"/>), as its bars' A and B give it. Null for a longitudinal or ring zone, and when the spiral bars are
        /// stopped.
        /// </summary>
        public double? SpiralLength { get; }

        /// <summary>One entry per cage this spiral crosses, top down. Empty for other bars and unwound zones.</summary>
        public IReadOnlyList<SpiralStretch> SpiralStretches { get; }

        /// <summary>
        /// The extra turns at the spiral's top end, on the zone that has that end: the first that makes a turn. Null on every
        /// other zone, where Settings asks for none, and when the spiral bars are stopped (#1841).
        /// </summary>
        public SpiralExtraTurns TopTurns { get; }

        /// <summary>The extra turns at the spiral's toe end, on the last zone, as <see cref="TopTurns"/> (#1841).</summary>
        public SpiralExtraTurns ToeTurns { get; }

        /// <summary>
        /// The lap where two pieces of a spiral zone's bar are joined, mm along the bar, as its bars are cut with it. Null for a
        /// zone made in one piece, for a zone that makes no turn, for a longitudinal or ring zone, and when the spiral bars are
        /// stopped (#1841).
        /// </summary>
        public double? SpiralLap { get; }

        /// <summary>
        /// <see cref="SpiralLap"/> in diameters of the zone's bar; null where it is. A blank lap raised to its least length gives
        /// more than Settings asks for: 50 for H6's 300 mm, which sheet 2's note writes as 48d, MIN. 300 mm.
        /// </summary>
        public double? SpiralLapInBars { get; }

        /// <summary>
        /// The bars the zone made, in placement order (#1532, #1459). A spiral zone's are, in each cage, its full stock bars, then its last
        /// bar. A ring zone's are its rings, one entry for each stretch of the zone that sits inside one size of the longitudinal bars.
        /// Their <see cref="BarPlacement.PerPile"/> summed counts what the zone made. A ring on the line between two zones is in the
        /// list of the zone that placed it, though it lies inside both. Empty where the zone made no bar, as a ring zone whose one
        /// ring is the zone above's. Null for a longitudinal zone, whose bars are cut from stock lengths across zones, and when the
        /// zone's bar type is stopped.
        /// </summary>
        public IReadOnlyList<BarPlacement> Placements { get; }

        /// <summary>Each mark of <see cref="Placements"/> once in mark order, empty and null as they are.</summary>
        public IReadOnlyList<string> Marks { get; }
    }

    /// <summary>One pile type's bars, or what stopped them.</summary>
    public sealed class PileTypeSchedule
    {
        internal PileTypeSchedule(PileTypeRow row, string mark, BarShapeReference shapeReference, int piles, double cover,
                                  double ringLapInBars, IEnumerable<ScheduleBar> bars, IEnumerable<BarPlacement> placements, IEnumerable<BarRole> blocked, double? spiralInsideDiameter,
                                  IEnumerable<CageLine> lines, IEnumerable<CageLap> laps, IEnumerable<PileCage> cages,
                                  IEnumerable<CageRing> rings, IEnumerable<LongitudinalZoneRow> longitudinalZones,
                                  IEnumerable<SpiralZoneRow> spiralZones, IEnumerable<RingZoneRow> ringZones,
                                  IEnumerable<CageZone> zones, PileTypeCap cap, double? cutOff, bool barsCollide, bool leftOut,
                                  CageLayout layout)
        {
            Layout = layout;
            Row = row;
            BarsCollide = barsCollide;
            DrawingStops = barsCollide || leftOut || !spiralInsideDiameter.HasValue;
            Cap = cap;
            CutOff = cutOff;
            Mark = mark;
            ShapeReference = shapeReference;
            Piles = piles;
            Cover = cover;
            RingLapInBars = ringLapInBars;
            Bars = new ReadOnlyCollection<ScheduleBar>(bars.ToList());
            Placements = new ReadOnlyCollection<BarPlacement>(placements.ToList());
            Blocked = new ReadOnlyCollection<BarRole>(blocked.Distinct().OrderBy(r => r).ToList());
            SpiralInsideDiameter = spiralInsideDiameter;
            Lines = new ReadOnlyCollection<CageLine>(lines.ToList());
            Laps = new ReadOnlyCollection<CageLap>(laps.ToList());
            Cages = new ReadOnlyCollection<PileCage>(cages.ToList());
            Rings = new ReadOnlyCollection<CageRing>(rings.ToList());
            LongitudinalZones = new ReadOnlyCollection<LongitudinalZoneRow>(longitudinalZones.ToList());
            SpiralZones = new ReadOnlyCollection<SpiralZoneRow>(spiralZones.ToList());
            RingZones = new ReadOnlyCollection<RingZoneRow>(ringZones.ToList());
            Zones = new ReadOnlyCollection<CageZone>(zones.ToList());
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

        /// <summary>The bar positions used for both the clear spacing check and the drawn sections.</summary>
        public CageLayout Layout { get; }

        /// <summary>The type's mark, trimmed.</summary>
        public string Mark { get; }

        /// <summary>
        /// The project's bar-shapes reference, which its drawings write the steel's letter from (<see cref="BarShapes.SteelLetter"/>).
        /// </summary>
        public BarShapeReference ShapeReference { get; }

        /// <summary>
        /// The ring zones whose rings are left out alone, having no room inside the main bars (F-01), from the top (#2975); none
        /// where every ring is left out with <see cref="Blocked"/>.
        /// </summary>
        public IReadOnlyList<RingZoneRow> RingZonesLeftOut { get; internal set; } = new RingZoneRow[0];

        /// <summary>Where the drawing writes a zone's length (#2520).</summary>
        public ZoneLengths ZoneLengths { get; internal set; }

        /// <summary>Ordinary section frequency on all drawing surfaces.</summary>
        public CageSections CageSections { get; internal set; }

        /// <summary>How the drawings write the type's levels where <see cref="CutOffs"/> differ (#1739).</summary>
        public VaryingLevels VaryingLevels { get; internal set; }

        /// <summary>The same type, its levels written another way: for a sheet that has no room for the way chosen (#1739).</summary>
        public PileTypeSchedule WithLevels(VaryingLevels way)
        {
            var other = (PileTypeSchedule)MemberwiseClone();
            other.VaryingLevels = way;
            return other;
        }

        /// <summary>
        /// The type's number of piles: its rows in the piles table, or, with none, the number typed; 0 when V-01 refused
        /// that number, and every bar type is stopped.
        /// </summary>
        public int Piles { get; }

        /// <summary>
        /// The cover to the spiral the type's bars were placed with, mm: the type's own, or the project's where the type gives
        /// none (<see cref="PilePreferences.Cover"/>); NaN when unknown. A cover V-01 refused stops every bar type. Sheet 2's
        /// notes print it (#1450).
        /// </summary>
        public double Cover { get; }

        /// <summary>
        /// The rings' lap as Settings asks for it, in bar diameters (<see cref="PilePreferences.LapInBars"/>): the typed lap, or
        /// the code's where it is blank, the same for every ring size. A ring's B meets it: B is this times the bar, rounded up
        /// to the dimension step where the schedule rounds as the code says (#1556), so B over the bar can be more. Sheet 2's
        /// ring detail writes it after B, «LAP 770 mm (48Ø)» (the owner's answer on #1556, 2026-12-23; written
        /// with d since #1560).
        /// </summary>
        public double RingLapInBars { get; }

        /// <summary>
        /// The bars, in mark order: longitudinal run by run (from the top, the longest first), then spiral zone by zone,
        /// then rings zone by zone. Identical cuts appear once, where first encountered.
        /// </summary>
        public IReadOnlyList<ScheduleBar> Bars { get; }

        /// <summary>
        /// Where the bars of <see cref="Bars"/> stand: for each run its longitudinal bars, then for each zone its spiral bars, then its
        /// rings, each top down even where a mark recurs (#1459).
        /// </summary>
        public IReadOnlyList<BarPlacement> Placements { get; }

        /// <summary>
        /// The bars run into each other: the main bars have no clear spacing between them somewhere, laps included (S-01), or the
        /// cage has no room in the pile (F-01). It is the one thing that stops the type's drawings; its bars stay in
        /// <see cref="Bars"/> where they could be worked out (the owner's rule, #1839).
        /// </summary>
        public bool BarsCollide { get; }

        /// <summary>
        /// Whether the type has no drawings: its bars run into each other (<see cref="BarsCollide"/>), an Error left a bar type
        /// out, or its cage's length or its section is not known. A bar type a Warning left out stops nothing: the drawings show the bars there are
        /// (#1839).
        /// </summary>
        public bool DrawingStops { get; }

        /// <summary>The bar types left out; their bars are not in <see cref="Bars"/>.</summary>
        public IReadOnlyList<BarRole> Blocked { get; }

        /// <summary>
        /// The spiral's inside diameter, mm: the pile's diameter less twice the cover and twice the largest spiral bar. The
        /// longitudinal bars sit inside it, each on the circle of this diameter less its size. Null when unknown, or when the
        /// cage does not fit inside the pile (F-01).
        /// </summary>
        public double? SpiralInsideDiameter { get; }

        /// <summary>
        /// Where each longitudinal bar stands: every bar line, each with its stock bars top down, as the bars are cut. First the
        /// bar lines that stop above the last zone, by their place among the lines, each ending where Settings' Bars past zone
        /// change says, at its zone's end by default (#1494, #1500), but never past the last zone's end; then the last zone's bar
        /// lines, in their order. Empty when the longitudinal bars are blocked.
        /// </summary>
        public IReadOnlyList<CageLine> Lines { get; }

        /// <summary>
        /// The laps S-01 checks: each stretch where a bar line's bars overlap, every line together, top down. Stretches
        /// that touch are one. Empty when the longitudinal bars are blocked.
        /// </summary>
        public IReadOnlyList<CageLap> Laps { get; }

        /// <summary>
        /// The cages the pile is made in, top down (#1222): one, or more where it is longer than the crane lifts. Two meet at the
        /// main bars' lap that ends at the upper one's <see cref="PileCage.To"/>. None where the main bars are left out.
        /// </summary>
        public IReadOnlyList<PileCage> Cages { get; }

        /// <summary>
        /// Where each ring stands: every ring, top down, with the mark it is counted in and the diameter it is cut to.
        /// Empty when the ring bars are blocked.
        /// </summary>
        public IReadOnlyList<CageRing> Rings { get; }

        /// <summary>
        /// The longitudinal zones as laid, including bars that continue through a short zone (#1618), sorted
        /// by start, end and row. The project retains the counts as entered.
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

        /// <summary>
        /// Every zone row of the type with its results (#1422): one for each row of <see cref="LongitudinalZones"/>, then of
        /// <see cref="SpiralZones"/>, then of <see cref="RingZones"/>, in their order.
        /// </summary>
        public IReadOnlyList<CageZone> Zones { get; }

        /// <summary>
        /// The pile cap the type's elevation draws (#788): the thickness most of its piles stand under, with the embedment in
        /// Settings. Null when none of its piles stands under a cap whose thickness V-01 accepts, or when V-01 refused the
        /// embedment.
        /// </summary>
        public PileTypeCap Cap { get; }

        /// <summary>
        /// The cut-off level all the type's piles share, m, with a cap or without one, so its drawings can write real levels
        /// (the owner's «Real levels», #788 issuecomment-7864135860; #1544). Null when a pile's cut-off is blank, refused
        /// (V-01) or differs from another's, or when the piles table has no row of the type.
        /// </summary>
        public double? CutOff { get; }

        /// <summary>
        /// The toes of the type's piles, m: the deepest, <see cref="PileRange.Least"/>, and the highest, <see cref="PileRange.Most"/>
        /// (#1523, the owner's «D المدى»). Null unless every pile of the type has a cut-off and a toe V-01 accepts, the toe not
        /// above the cut-off, or when the piles table has no row of the type. The piles need not share one cut-off.
        /// </summary>
        public PileRange Toe { get; internal set; }

        /// <summary>The cut-offs of the type's piles, m, the lowest and the highest (#1739). Null where one is blank or refused, or the type has no pile.</summary>
        public PileRange CutOffs { get; internal set; }

        /// <summary>
        /// Each pile's toe below its own cut-off, m, the least and the most (#1739): the cage's foot where it runs past the toe is
        /// not taken for it, as <see cref="BelowCage"/> does. Null where <see cref="Toe"/> is.
        /// </summary>
        public PileRange ToeDepths { get; internal set; }

        /// <summary>
        /// The shaft below the cage, mm, the least and the most of the type's piles: each pile's cut-off less its toe, less the
        /// cage's length; 0 where the cage runs past the toe, which P-05 reports. Null where <see cref="Toe"/> is, and when V-01
        /// refused the cage's length.
        /// </summary>
        public PileRange BelowCage { get; internal set; }

        /// <summary>
        /// The bottom cover the type takes, mm: its own, or Settings', which a blank makes
        /// <see cref="PilePreferences.DefaultBottomCover"/>. Null when V-01 refused it.
        /// </summary>
        public double? BottomCover { get; internal set; }

        /// <summary>The steel in one pile, kg, from the bars computed.</summary>
        public double KgPerPile { get; }

        /// <summary>The steel in every pile of the type, kg, from the bars computed.</summary>
        public double KgTotal { get; }

        /// <summary>True when this bar type's bars were left out, by an Error or a Warning (#1839).</summary>
        /// <param name="role">The bar type.</param>
        public bool IsBlocked(BarRole role)
        {
            return Blocked.Contains(role);
        }
    }

    /// <summary>The least and the most of a value over a type's piles, alike where they all have one (#1523).</summary>
    public sealed class PileRange
    {
        internal PileRange(double least, double most)
        {
            Least = least;
            Most = most;
        }

        /// <summary>The least value; for a level, the deepest.</summary>
        public double Least { get; }

        /// <summary>The most; for a level, the highest.</summary>
        public double Most { get; }
    }

    /// <summary>
    /// A pile type's cap, as its elevation draws it (#788, issuecomment-7836615841): measured from the pile's cut-off, the
    /// soffit is <see cref="Embedment"/> below it and the top <see cref="Thickness"/> above the soffit.
    /// </summary>
    public sealed class PileTypeCap
    {
        internal PileTypeCap(double thickness, double embedment)
        {
            Thickness = thickness;
            Embedment = embedment;
        }

        /// <summary>The cap's thickness, mm.</summary>
        public double Thickness { get; }

        /// <summary>How far the pile's head enters the cap, mm: Settings' embedment, 0 when it is blank.</summary>
        public double Embedment { get; }
    }
}
