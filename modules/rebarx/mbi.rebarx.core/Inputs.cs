using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The names of the tables and columns the piles calculation reads, as issues cite them. The workbook's tables
    /// and their headers come with the window.
    /// </summary>
    public static class PileTables
    {
        /// <summary>The project's numbers: stock length, the three laps, the minimum clear spacing (one row).</summary>
        public const string Settings = "Settings";

        /// <summary>One row per pile type.</summary>
        public const string Types = "PileTypes";

        /// <summary>The longitudinal zones of every pile type.</summary>
        public const string Longitudinal = "LongitudinalZones";

        /// <summary>The spiral zones of every pile type.</summary>
        public const string Spiral = "SpiralZones";

        /// <summary>The ring zones of every pile type.</summary>
        public const string Rings = "RingZones";

        /// <summary>One row per pile: mark, type, coordinates and levels.</summary>
        public const string Piles = "Piles";

        /// <summary>Column: the length of a stock bar, mm.</summary>
        public const string StockLength = "StockLength";

        /// <summary>Column: the lap of the longitudinal bars, in bar diameters.</summary>
        public const string LapLongitudinal = "LapLongitudinal";

        /// <summary>Column: the lap of the spiral bars, in bar diameters.</summary>
        public const string LapSpiral = "LapSpiral";

        /// <summary>Column: the lap that closes a ring, in bar diameters.</summary>
        public const string LapRing = "LapRing";

        /// <summary>Column: the minimum clear spacing of the longitudinal bars, mm.</summary>
        public const string MinClearSpacing = "MinClearSpacing";

        /// <summary>Column: a pile type's mark, in the types, zone and pile tables.</summary>
        public const string Type = "Type";

        /// <summary>Column: the pile's diameter, mm.</summary>
        public const string Diameter = "Diameter";

        /// <summary>Column: the clear cover to the spiral, mm.</summary>
        public const string Cover = "Cover";

        /// <summary>Column: the cage's length, mm.</summary>
        public const string CageLength = "CageLength";

        /// <summary>Column: where a zone starts, mm down from the top of the cage.</summary>
        public const string From = "From";

        /// <summary>Column: where a zone ends, mm down from the top of the cage.</summary>
        public const string To = "To";

        /// <summary>Column: the number of longitudinal bars in a zone.</summary>
        public const string Count = "Count";

        /// <summary>Column: a zone's bar diameter, mm.</summary>
        public const string Bar = "Bar";

        /// <summary>Column: a spiral zone's pitch, mm.</summary>
        public const string Pitch = "Pitch";

        /// <summary>Column: a ring zone's spacing, mm.</summary>
        public const string Spacing = "Spacing";

        /// <summary>Column: a pile's mark.</summary>
        public const string Pile = "Pile";
    }

    /// <summary>The project's numbers for the piles calculation (#231: the least information, grown later).</summary>
    public sealed class PileSettings
    {
        /// <summary>The usual stock bar, mm.</summary>
        public const double DefaultStockLength = 12000;

        /// <summary>The usual minimum clear spacing of longitudinal bars, mm (MNL-66's drilled pier detail).</summary>
        public const double DefaultMinClearSpacing = 100;

        /// <summary>Creates the project's numbers.</summary>
        /// <param name="stockLength">The length of a stock bar, mm.</param>
        /// <param name="lapLongitudinal">The lap of the longitudinal bars, in bar diameters.</param>
        /// <param name="lapSpiral">The lap of the spiral bars, in bar diameters.</param>
        /// <param name="lapRing">The lap that closes a ring, in bar diameters; a welded ring takes its weld length.</param>
        /// <param name="minClearSpacing">The minimum clear spacing of the longitudinal bars, mm.</param>
        public PileSettings(double stockLength, double lapLongitudinal, double lapSpiral, double lapRing,
                            double minClearSpacing)
        {
            StockLength = stockLength;
            LapLongitudinal = lapLongitudinal;
            LapSpiral = lapSpiral;
            LapRing = lapRing;
            MinClearSpacing = minClearSpacing;
        }

        /// <summary>The length of a stock bar, mm.</summary>
        public double StockLength { get; }

        /// <summary>The lap of the longitudinal bars, in bar diameters.</summary>
        public double LapLongitudinal { get; }

        /// <summary>The lap of the spiral bars, in bar diameters.</summary>
        public double LapSpiral { get; }

        /// <summary>The lap that closes a ring, in bar diameters.</summary>
        public double LapRing { get; }

        /// <summary>The minimum clear spacing of the longitudinal bars, mm.</summary>
        public double MinClearSpacing { get; }
    }

    /// <summary>One pile type: the pile and its cage.</summary>
    public sealed class PileTypeRow
    {
        /// <summary>Creates a pile type.</summary>
        /// <param name="row">The 0-based row in the types table; -1 when built in code.</param>
        /// <param name="mark">The type's mark, such as "P1"; it starts every bar mark of the type.</param>
        /// <param name="diameter">The pile's diameter, mm.</param>
        /// <param name="cover">The clear cover to the spiral, mm.</param>
        /// <param name="cageLength">The cage's length, mm.</param>
        public PileTypeRow(int row, string mark, double diameter, double cover, double cageLength)
        {
            Row = row;
            Mark = mark;
            Diameter = diameter;
            Cover = cover;
            CageLength = cageLength;
        }

        /// <summary>The 0-based row in the types table; -1 when built in code.</summary>
        public int Row { get; }

        /// <summary>The type's mark, as typed.</summary>
        public string Mark { get; }

        /// <summary>The pile's diameter, mm.</summary>
        public double Diameter { get; }

        /// <summary>The clear cover to the spiral, mm.</summary>
        public double Cover { get; }

        /// <summary>The cage's length, mm.</summary>
        public double CageLength { get; }
    }

    /// <summary>A stretch of one pile type's cage where one bar type keeps the same arrangement.</summary>
    public abstract class PileZoneRow
    {
        internal PileZoneRow(int row, string type, double from, double to, double bar)
        {
            Row = row;
            Type = type;
            From = from;
            To = to;
            Bar = bar;
        }

        /// <summary>The 0-based row in the zone's table; -1 when built in code.</summary>
        public int Row { get; }

        /// <summary>The pile type's mark, as typed.</summary>
        public string Type { get; }

        /// <summary>Where the zone starts, mm down from the top of the cage.</summary>
        public double From { get; }

        /// <summary>Where the zone ends, mm down from the top of the cage.</summary>
        public double To { get; }

        /// <summary>The bar diameter, mm.</summary>
        public double Bar { get; }

        internal abstract BarRole Role { get; }

        internal abstract string Table { get; }
    }

    /// <summary>A longitudinal zone: how many bars of which size.</summary>
    public sealed class LongitudinalZoneRow : PileZoneRow
    {
        /// <summary>Creates a longitudinal zone.</summary>
        /// <param name="row">The 0-based row in the longitudinal zones table; -1 when built in code.</param>
        /// <param name="type">The pile type's mark.</param>
        /// <param name="from">Where the zone starts, mm down from the top of the cage.</param>
        /// <param name="to">Where the zone ends, mm down from the top of the cage.</param>
        /// <param name="count">The number of bars, a whole number.</param>
        /// <param name="bar">The bar diameter, mm.</param>
        public LongitudinalZoneRow(int row, string type, double from, double to, double count, double bar)
            : base(row, type, from, to, bar)
        {
            Count = count;
        }

        /// <summary>The number of bars, as read; a whole number when valid.</summary>
        public double Count { get; }

        internal override BarRole Role
        {
            get { return BarRole.Longitudinal; }
        }

        internal override string Table
        {
            get { return PileTables.Longitudinal; }
        }
    }

    /// <summary>A spiral zone: the bar and the pitch. Each zone is its own run of bars (#231).</summary>
    public sealed class SpiralZoneRow : PileZoneRow
    {
        /// <summary>Creates a spiral zone.</summary>
        /// <param name="row">The 0-based row in the spiral zones table; -1 when built in code.</param>
        /// <param name="type">The pile type's mark.</param>
        /// <param name="from">Where the zone starts, mm down from the top of the cage.</param>
        /// <param name="to">Where the zone ends, mm down from the top of the cage.</param>
        /// <param name="bar">The bar diameter, mm.</param>
        /// <param name="pitch">The pitch, mm: the advance of one turn.</param>
        public SpiralZoneRow(int row, string type, double from, double to, double bar, double pitch)
            : base(row, type, from, to, bar)
        {
            Pitch = pitch;
        }

        /// <summary>The pitch, mm.</summary>
        public double Pitch { get; }

        internal override BarRole Role
        {
            get { return BarRole.Spiral; }
        }

        internal override string Table
        {
            get { return PileTables.Spiral; }
        }
    }

    /// <summary>A ring zone: the bar and the spacing of the stiffener rings.</summary>
    public sealed class RingZoneRow : PileZoneRow
    {
        /// <summary>Creates a ring zone.</summary>
        /// <param name="row">The 0-based row in the ring zones table; -1 when built in code.</param>
        /// <param name="type">The pile type's mark.</param>
        /// <param name="from">Where the zone starts, mm down from the top of the cage.</param>
        /// <param name="to">Where the zone ends, mm down from the top of the cage.</param>
        /// <param name="bar">The bar diameter, mm.</param>
        /// <param name="spacing">The spacing of the rings, mm.</param>
        public RingZoneRow(int row, string type, double from, double to, double bar, double spacing)
            : base(row, type, from, to, bar)
        {
            Spacing = spacing;
        }

        /// <summary>The spacing of the rings, mm.</summary>
        public double Spacing { get; }

        internal override BarRole Role
        {
            get { return BarRole.Ring; }
        }

        internal override string Table
        {
            get { return PileTables.Rings; }
        }
    }

    /// <summary>
    /// One pile. Its type sets how many piles each type has; its coordinates and levels pass through to the result
    /// sheet unread (#231).
    /// </summary>
    public sealed class PileRow
    {
        /// <summary>Creates a pile.</summary>
        /// <param name="row">The 0-based row in the piles table; -1 when built in code.</param>
        /// <param name="mark">The pile's mark.</param>
        /// <param name="type">The pile type's mark.</param>
        /// <param name="x">The easting, m; null when not given.</param>
        /// <param name="y">The northing, m; null when not given.</param>
        /// <param name="cutOff">The cut-off level, m; null when not given.</param>
        /// <param name="toe">The toe level, m; null when not given.</param>
        public PileRow(int row, string mark, string type, double? x, double? y, double? cutOff, double? toe)
        {
            Row = row;
            Mark = mark;
            Type = type;
            X = x;
            Y = y;
            CutOff = cutOff;
            Toe = toe;
        }

        /// <summary>The 0-based row in the piles table; -1 when built in code.</summary>
        public int Row { get; }

        /// <summary>The pile's mark, as typed.</summary>
        public string Mark { get; }

        /// <summary>The pile type's mark, as typed.</summary>
        public string Type { get; }

        /// <summary>The easting, m; null when not given.</summary>
        public double? X { get; }

        /// <summary>The northing, m; null when not given.</summary>
        public double? Y { get; }

        /// <summary>The cut-off level, m; null when not given.</summary>
        public double? CutOff { get; }

        /// <summary>The toe level, m; null when not given.</summary>
        public double? Toe { get; }
    }

    /// <summary>
    /// Everything the piles calculation reads, as the tables give it. A number it reads that is blank or unreadable is
    /// passed as NaN, which V-01 reports; 0 is a value, not a blank. The piles' coordinates and levels, which it does not
    /// read, are null when not given.
    /// </summary>
    public sealed class PileProject
    {
        /// <summary>Creates the input; a null list is an empty table.</summary>
        /// <param name="settings">The project's numbers.</param>
        /// <param name="types">The pile types.</param>
        /// <param name="longitudinal">The longitudinal zones.</param>
        /// <param name="spiral">The spiral zones.</param>
        /// <param name="rings">The ring zones.</param>
        /// <param name="piles">The piles.</param>
        public PileProject(PileSettings settings, IEnumerable<PileTypeRow> types,
                           IEnumerable<LongitudinalZoneRow> longitudinal, IEnumerable<SpiralZoneRow> spiral,
                           IEnumerable<RingZoneRow> rings, IEnumerable<PileRow> piles)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            Settings = settings;
            Types = Copy(types);
            Longitudinal = Copy(longitudinal);
            Spiral = Copy(spiral);
            Rings = Copy(rings);
            Piles = Copy(piles);
        }

        /// <summary>The project's numbers.</summary>
        public PileSettings Settings { get; }

        /// <summary>The pile types, in table order.</summary>
        public IReadOnlyList<PileTypeRow> Types { get; }

        /// <summary>The longitudinal zones, in table order.</summary>
        public IReadOnlyList<LongitudinalZoneRow> Longitudinal { get; }

        /// <summary>The spiral zones, in table order.</summary>
        public IReadOnlyList<SpiralZoneRow> Spiral { get; }

        /// <summary>The ring zones, in table order.</summary>
        public IReadOnlyList<RingZoneRow> Rings { get; }

        /// <summary>The piles, in table order.</summary>
        public IReadOnlyList<PileRow> Piles { get; }

        private static IReadOnlyList<T> Copy<T>(IEnumerable<T> rows) where T : class
        {
            var list = (rows ?? Enumerable.Empty<T>()).ToList();
            if (list.Any(r => r == null)) throw new ArgumentException("A table holds a null row.", nameof(rows));
            return new ReadOnlyCollection<T>(list);
        }
    }
}
