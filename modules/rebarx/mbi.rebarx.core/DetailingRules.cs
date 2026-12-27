using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The code a pile's cage is checked against (#1522): one for a project, chosen in Settings. A value joins only with its rules,
    /// since Settings offers every value here.
    /// </summary>
    public enum DetailingReference
    {
        /// <summary>ACI 318-25: the default, the owner's «D ACI 318».</summary>
        Aci318Of2025 = 0,
    }

    /// <summary>What a <see cref="DetailingReference"/> is called, in Settings and in the findings.</summary>
    public static class DetailingReferences
    {
        /// <summary>A reference's name, such as "ACI 318-25".</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reference"/> is not one of the enum's values.</exception>
        public static string Name(DetailingReference reference)
            => reference == DetailingReference.Aci318Of2025 ? DetailingRules.Reference
                : throw new ArgumentOutOfRangeException(nameof(reference), reference, "RebarX has no such detailing reference.");
    }

    /// <summary>
    /// The limits a bored pile's cage is checked against, D-01 to D-08, and the clause each comes from (#1522). The one
    /// reference is ACI 318-25, the owner's «D ACI 318». Its wound bar is read as continuously wound ties, which
    /// §13.4.4.1.1(e) allows (the coordinator's ruling, #1522 -7986150341); a bar counted as a spiral (§25.7.3) has other
    /// limits. The clause binds seismic design categories A and B, and where the pile takes uplift or enough bending
    /// (§13.4.4.1); RebarX knows neither, so it checks every pile and the words give the condition.
    /// </summary>
    internal static class DetailingRules
    {
        internal const string Reference = "ACI 318-25";

        internal const double FewestBars = 4;
        internal const double LeastSteel = 0.0025;          // of the pile's gross area
        internal const double TopLength = 3000;             // mm, or TopDiameters, the larger
        internal const double TopDiameters = 3;
        internal const double SmallestTie = 10;             // mm
        internal const double SmallestTieRoundLarge = 13;   // mm, round main bars from LargeMainBar, or bundled ones
        internal const double LargeMainBar = 36;            // mm
        internal const double CentreBarUpTo = 600;          // mm of pile: §13.4.4.1.2 lets a lightly loaded one have a single bar
        internal const double EndTurns = 1;
        internal const double LeastCover = 75;              // mm, concrete cast against the ground
        internal const double PitchFromSteel = 0.01;        // of the gross area: over it, the pitch has a limit
        internal const double PitchMainBars = 16;
        internal const double PitchTieBars = 48;

        internal const string FewestBarsClause = "13.4.4.1.1(a) and 10.7.3.1(b)";
        internal const string LeastSteelClause = "13.4.4.1.1(b)";
        internal const string TopLengthClause = "13.4.4.1.1(c)";
        internal const string TieSizeClause = "13.4.4.1.1(e)";
        internal const string TieSizeRoundLargeClause = "25.7.2.2";
        internal const string EndTurnsClause = "13.4.4.1.1(e)";
        internal const string TieLapClause = "13.4.4.1.1(e) and 25.5.2";
        internal const string CoverClause = "Table 20.5.1.3.4";
        internal const string PitchClause = "13.4.4.1.1(f) and 25.7.2.1(b)";

        /// <summary>A zone's main steel, as a share of the pile's gross area.</summary>
        internal static double Steel(LongitudinalZoneRow zone, double diameter)
            => zone.Count * zone.Bar * zone.Bar / (diameter * diameter);

        /// <summary>The least wound bar round a zone's main bars, mm.</summary>
        internal static double TieSize(LongitudinalZoneRow zone)
            => zone.Bar >= LargeMainBar || zone.BarsPerBundle >= 2 ? SmallestTieRoundLarge : SmallestTie;

        /// <summary>The widest pitch of a wound bar where the main bars are needed in compression, mm.</summary>
        internal static double Pitch(LongitudinalZoneRow main, SpiralZoneRow spiral, double diameter)
            => Math.Min(Math.Min(PitchMainBars * main.Bar, PitchTieBars * spiral.Bar), diameter);
    }

    internal sealed partial class PileScheduleBuilder
    {
        /// <summary>
        /// D-01 to D-08 on one type, each a Warning raised once, for its worst place. They change no bar and leave nothing out.
        /// A rule runs where its own inputs are valid and its bars are made; an input that is not has its V-01. One fault gives
        /// one finding, so a cage V-06 or a lap K-03 already names is not named again.
        /// </summary>
        private void CheckDetailing(TypeState type)
        {
            if (!type.SectionOk) return;
            double diameter = type.Row.Diameter;
            SourceRef mark = Cell(PileTables.Types, type.Row.Row, PileTables.Type);

            bool refused = type.Row.Cover.HasValue && type.TakesProjectCover;
            if (!refused && type.Cover < DetailingRules.LeastCover - Tol)
                Detailing(PileRules.DetailingCover, type, type.TakesProjectCover ? Cells(mark, type.CoverCell) : Cells(type.CoverCell),
                          DetailingRules.CoverClause, type.Cover, DetailingRules.LeastCover,
                          IssueText.Pair("own", type.TakesProjectCover ? "false" : "true"));

            List<LongitudinalZoneRow> main = Checked(type, BarRole.Longitudinal).Cast<LongitudinalZoneRow>().ToList();
            // A zone that ends above the first turn has none, and Z-02 speaks where no zone has.
            List<SpiralZoneRow> spirals = Checked(type, BarRole.Spiral).Cast<SpiralZoneRow>()
                .Where(z => z.To > PilePreferences.FirstTransverseBelowHead + Tol).ToList();

            if (spirals.Count > 0)
            {
                if (_preferences.SpiralExtraTurns < DetailingRules.EndTurns - Tol)
                    Detailing(PileRules.DetailingEndTurns, type, Cells(mark, Cell(PileTables.Settings, 0, PileTables.SpiralEndTurns)),
                              DetailingRules.EndTurnsClause, _preferences.SpiralExtraTurns, DetailingRules.EndTurns);
                spirals.RemoveAll(z => !MadeBarRange.Contains(z.Bar));      // V-01 names the size
                CheckTieLap(type, spirals);
            }
            if (main.Count == 0 || !type.CageOk) return;

            double top = Math.Max(DetailingRules.TopLength, DetailingRules.TopDiameters * diameter), whole = WholePile(type);
            bool shorter = whole < top;
            if (shorter) top = whole;
            double cage = type.Row.CageLength, end = main.Max(z => z.To);
            // Zones that stop above a long enough cage's end are Z-01's.
            if (cage < top - Tol && end < top - Tol && cage >= diameter - Tol)
                Detailing(PileRules.DetailingTopLength, type,
                          Cells(Cell(PileTables.Types, type.Row.Row, PileTables.CageLength)).Concat(main.Where(z => z.To >= end - Tol)
                              .Select(z => Cell(z.Table, z.Row, PileTables.To))),
                          DetailingRules.TopLengthClause, end, top, IssueText.Pair("whole", shorter ? "true" : "false"));

            List<LongitudinalZoneRow> upper = main.Where(z => z.From < top - Tol).ToList();
            if (upper.Count == 0) return;           // the levels give the pile no length, which P-05 names
            LongitudinalZoneRow few = upper.OrderBy(z => z.Count).First();
            if (few.Count < DetailingRules.FewestBars)
                Detailing(PileRules.DetailingBarCount, type, Cells(Cell(few.Table, few.Row, PileTables.Count)),
                          DetailingRules.FewestBarsClause, few.Count, DetailingRules.FewestBars,
                          Between(few.From, few.To).Append(IssueText.Pair("small", diameter <= DetailingRules.CentreBarUpTo + Tol ? "true" : "false")).ToArray());
            if (main.Any(z => !MadeBarRange.Contains(z.Bar))) return;
            LongitudinalZoneRow thin = upper.OrderBy(z => DetailingRules.Steel(z, diameter)).First();
            double least = DetailingRules.Steel(thin, diameter);
            if (least < DetailingRules.LeastSteel - 1e-9)
                Detailing(PileRules.DetailingLeastSteel, type,
                          Cells(Cell(thin.Table, thin.Row, PileTables.Count), Cell(thin.Table, thin.Row, PileTables.Bar)),
                          DetailingRules.LeastSteelClause, least, DetailingRules.LeastSteel, Between(thin.From, thin.To));

            // Where one spiral zone runs beside one main zone.
            var beside = (from s in spirals
                          from m in main
                          let start = Math.Max(s.From, m.From)
                          let stop = Math.Min(s.To, m.To)
                          where stop - start > Tol
                          select new { Spiral = s, Main = m, From = start, To = stop }).ToList();
            var small = beside.Where(b => b.From < top - Tol && b.Spiral.Bar < DetailingRules.TieSize(b.Main) - Tol)
                .OrderBy(b => b.Spiral.Bar / DetailingRules.TieSize(b.Main)).FirstOrDefault();
            if (small != null)
            {
                double size = DetailingRules.TieSize(small.Main);
                bool large = size > DetailingRules.SmallestTie;
                Detailing(PileRules.DetailingTieSize, type, Cells(Cell(small.Spiral.Table, small.Spiral.Row, PileTables.Bar)),
                          large ? DetailingRules.TieSizeRoundLargeClause : DetailingRules.TieSizeClause, small.Spiral.Bar, size,
                          Between(small.From, small.To).Append(IssueText.Pair("large", large ? "true" : "false")).ToArray());
            }
            var wide = beside.Where(b => DetailingRules.Steel(b.Main, diameter) > DetailingRules.PitchFromSteel + 1e-9
                                         && b.Spiral.Pitch > DetailingRules.Pitch(b.Main, b.Spiral, diameter) + Tol)
                .OrderByDescending(b => b.Spiral.Pitch / DetailingRules.Pitch(b.Main, b.Spiral, diameter)).FirstOrDefault();
            if (wide != null)
                Detailing(PileRules.DetailingPitch, type, Cells(Cell(wide.Spiral.Table, wide.Spiral.Row, PileTables.Pitch)),
                          DetailingRules.PitchClause, wide.Spiral.Pitch, DetailingRules.Pitch(wide.Main, wide.Spiral, diameter),
                          Between(wide.From, wide.To).Append(IssueText.Pair("steel", DetailingRules.Steel(wide.Main, diameter))).ToArray());
        }

        /// <summary>
        /// D-06: a typed spiral lap shorter than the least Class B splice for the project's steel and concrete and
        /// this pile's cover. The limit is never over the lap a blank gives, so a blank never warns and leaving it blank always answers. No lap is judged by a grade RebarX cannot read, which K-07 or K-08 names while a lap is blank.
        /// </summary>
        private void CheckTieLap(TypeState type, List<SpiralZoneRow> spirals)
        {
            LapGrades grades = _preferences.LapGrades;
            if (spirals.Count == 0 || !grades.SteelKnown || grades.ConcreteReading == ConcreteReading.Unread) return;
            if (spirals.Any(z => LapLength(BarRole.Spiral, z.Bar) < MinLap - Tol)) return;      // K-03's
            // The cover is over the largest spiral bar; a smaller one goes round the same main bars, deeper by the difference.
            double largest = type.Zones(BarRole.Spiral).Max(z => z.Bar);
            Func<SpiralZoneRow, double> least = z => Math.Min(grades.WoundSpliceMm(z.Bar, type.Cover + largest - z.Bar / 2),
                                                              grades.LapInBars(BarRole.Spiral, z.Bar) * z.Bar);
            List<SpiralZoneRow> under = spirals.Where(z => LapLength(BarRole.Spiral, z.Bar) < least(z) - Tol).ToList();
            if (under.Count == 0) return;
            SpiralZoneRow worst = under.OrderBy(z => Math.Round(LapLength(BarRole.Spiral, z.Bar) / least(z), 9)).ThenBy(z => z.Bar).First();
            double bar = worst.Bar;
            Detailing(PileRules.DetailingTieLap, type,
                      Cells(Cell(PileTables.Settings, 0, PileTables.LapSpiral)).Concat(under.Select(z => Cell(z.Table, z.Row, PileTables.Bar))),
                      DetailingRules.TieLapClause, LapLength(BarRole.Spiral, bar), least(worst), IssueText.Pair("bar", bar),
                      IssueText.Pair("steelMpa", grades.Steel), IssueText.Pair("concreteMpa", grades.Concrete));
        }

        /// <summary>A role's zones, top down, with the main bars laid (Z-04); none where one of them is not valid, or where the role's bars are left out.</summary>
        private static IEnumerable<PileZoneRow> Checked(TypeState type, BarRole role)
        {
            if (type.Blocked.Contains(role) || type.Zones(role).Any(type.InvalidZones.Contains)) return Enumerable.Empty<PileZoneRow>();
            List<PileZoneRow> zones = role == BarRole.Longitudinal && type.Laid != null ? type.Laid : type.Zones(role);
            return zones.OrderBy(z => z.From).ThenBy(z => z.To);
        }

        /// <summary>The main bars' length in the longest of the type's piles, mm; no limit where a pile has no levels.</summary>
        private static double WholePile(TypeState type)
        {
            if (type.Shafts.Count == 0 || type.Shafts.Any(s => !s.HasValue) || !type.BottomCoverOk) return double.PositiveInfinity;
            return type.Shafts.Max(s => (s.Value.CutOff - s.Value.Toe) * 1000) - type.BottomCover;
        }

        private static KeyValuePair<string, string>[] Between(double from, double to)
            => new[] { IssueText.Pair("from", from), IssueText.Pair("to", to) };

        private void Detailing(string rule, TypeState type, IEnumerable<SourceRef> cells, string clause, double value, double limit,
                               params KeyValuePair<string, string>[] more)
            => Add(rule, IssueSeverity.Warning, cells, null,
                   new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("reference", DetailingReferences.Name(_preferences.DetailingReference)), IssueText.Pair("clause", clause),
                           IssueText.Pair("value", value), IssueText.Pair("limit", limit) }.Concat(more));
    }
}
