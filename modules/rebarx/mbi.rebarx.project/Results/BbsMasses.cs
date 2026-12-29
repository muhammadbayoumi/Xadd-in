using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The two mass tables of the BBS sheet (plan #310, part R3, task 3): the mass by bar size, which sums the bars written,
    /// and the mass by pile type, which keeps a row for each type left out, with empty masses, and gives the rule ids of what a
    /// type lacks. Both total rows read "Total written" while the schedule is partial (#310 issuecomment-7651189388, answer 1;
    /// <see cref="BbsSchedule.IsPartial"/>), and a table with no rows has
    /// no total row, as the page draws it (#581 issuecomment-7767008832).
    /// </summary>
    public sealed class BbsMasses
    {
        /// <summary>The by-size table's name.</summary>
        public const string BySizeName = "RebarX_MassBySize";

        /// <summary>The by-type table's name.</summary>
        public const string ByTypeName = "RebarX_MassByType";

        private BbsMasses(ResultTable bySize, ResultTable byType)
        {
            BySize = bySize;
            ByType = byType;
        }

        /// <summary>
        /// The mass by bar size: one row for each size of the bars written as the sheet prints it (<see cref="BbsSchedule.Size"/>),
        /// smallest first, so two diameters that print alike share one row.
        /// </summary>
        public ResultTable BySize { get; }

        /// <summary>
        /// The mass by pile type: one row for each type, written or left out, in the schedule's order.
        /// </summary>
        public ResultTable ByType { get; }

        /// <summary>The by-size table's columns, as the BBS page the owner answered heads them: Type and size, and Mass in kg.</summary>
        public static IReadOnlyList<ResultColumn> BySizeColumns { get; } = Array.AsReadOnly(new[]
        {
            new ResultColumn("Type and size", ResultColumnKind.Text),
            new ResultColumn("Mass", ResultColumnKind.Number, "#,##0.0"),
        });

        /// <summary>
        /// The by-type table's columns, as the BBS page the owner answered heads them: Member, No. of members, Mass per pile and
        /// Mass, both in kg; then Not calculated, which holds the rule ids of what a type's masses lack
        /// (<see cref="BbsSchedule.NotCalculated"/>), left out or written in part (#1839), and is there at every press, so
        /// the columns never change between presses.
        /// </summary>
        public static IReadOnlyList<ResultColumn> ByTypeColumns { get; } = Array.AsReadOnly(new[]
        {
            new ResultColumn("Member", ResultColumnKind.Text),
            new ResultColumn("No. of members", ResultColumnKind.Number, "#,##0"),
            new ResultColumn("Mass per pile", ResultColumnKind.Number, "#,##0.0"),
            new ResultColumn("Mass", ResultColumnKind.Number, "#,##0.0"),
            new ResultColumn("Not calculated", ResultColumnKind.Text),
        });

        /// <summary>
        /// Builds both tables from the BBS and the schedule it was written from (<see cref="BbsSchedule.Schedule"/>), so the
        /// two can never disagree. A total row reads "Total written" while anything was left out, by an Error or a Warning
        /// (<see cref="BbsSchedule.IsPartial"/>), and "Total" otherwise, as where a value was only replaced. Every mass is as printed
        /// (<see cref="BbsSchedule.Kg"/>): a row sums its bars' printed masses, and a total sums the rows as printed (#659), the by-type
        /// total 0 when no type is written. A type's Mass per pile is its Mass over its pile count, as printed, and empty for a type of
        /// no pile (<see cref="KgPerPile(PileTypeSchedule)"/>, #1449). A table with no rows has none: the by-size table when no bar is
        /// written, the by-type table when the schedule holds no type.
        /// </summary>
        public static BbsMasses Of(BbsSchedule bbs)
        {
            if (bbs == null) throw new ArgumentNullException(nameof(bbs));
            PileSchedule schedule = bbs.Schedule;

            string total = bbs.IsPartial ? "Total written" : "Total";

            var sizes = SizesOf(bbs.Written.SelectMany(t => t.Bars));
            // The bars of a type whose number of piles is not known have no mass for all its piles: an empty cell, never 0 (#1839).
            var unknown = new HashSet<string>(bbs.Written.Where(t => !t.PilesKnown()).SelectMany(t => t.Bars).Select(b => b.Mark), StringComparer.Ordinal);
            var sizeRows = sizes.Select(s => (IReadOnlyList<CellValue>)new[] { CellValue.FromText(s.Key),
                                    s.All(b => unknown.Contains(b.Mark)) ? CellValue.Empty : CellValue.FromNumber(PrintedKg(s)) })
                                .ToList();
            var sizeTotal = new[] { CellValue.FromText(total), CellValue.FromNumber(PrintedKg(sizes.SelectMany(s => s))) };

            // One row per type in the schedule's order: linear in the types.
            var leftOut = bbs.LeftOut.ToDictionary(l => l.Mark, PileMarks.Comparer);
            var typeRows = new List<IReadOnlyList<CellValue>>();
            double written = 0;
            foreach (PileTypeSchedule type in schedule.Types)
            {
                BbsLeftOut left;
                if (leftOut.TryGetValue(type.Mark, out left))
                {
                    // The page writes a left-out type's pile count; 0 is a count the core refused or found none for.
                    typeRows.Add(LeftOutRow(left, type.Piles > 0 ? CellValue.FromNumber(type.Piles) : CellValue.Empty));
                    continue;
                }
                // The type's Mass and Mass per pile, read where every place that shows them reads them (#1449).
                double? kg = TypeKg(type);
                double? perPile = KgPerPile(type);
                typeRows.Add(new[]
                {
                    CellValue.FromText(type.Mark), type.PilesKnown() ? CellValue.FromNumber(type.Piles) : CellValue.Empty,
                    perPile.HasValue ? CellValue.FromNumber(perPile.Value) : CellValue.Empty,
                    kg.HasValue ? CellValue.FromNumber(kg.Value) : CellValue.Empty, Ids(BbsSchedule.NotCalculated(schedule, type)),
                });
                written += kg ?? 0;
            }
            var typeTotal = new[] { CellValue.FromText(total), CellValue.Empty, CellValue.Empty, CellValue.FromNumber(BbsSchedule.Kg(written)), CellValue.Empty };

            // A table with no rows has no total row, as the page draws it (#581, the owner's answer).
            return new BbsMasses(new ResultTable(BySizeName, BySizeColumns, sizeRows, sizeRows.Count > 0 ? sizeTotal : null),
                                 new ResultTable(ByTypeName, ByTypeColumns, typeRows, typeRows.Count > 0 ? typeTotal : null));
        }

        /// <summary>
        /// A pile type's Mass as the sheet prints it: the sum of its bars' printed masses, so the type's row adds up from the
        /// schedule's Mass column (#659). Every place that shows a type's Mass reads it here: the by-type table, and the Pile
        /// types page and Cage's type line once they show it (#1378). Null, an empty cell, where the number of piles is not
        /// known (<see cref="PileScenes.PilesKnown"/>, #1839).
        /// </summary>
        /// <param name="type">A type of the schedule.</param>
        public static double? TypeKg(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return type.PilesKnown() ? PrintedKg(type.Bars) : (double?)null;
        }

        /// <summary>
        /// A pile type's Mass per pile as the sheet prints it: its Mass (<see cref="TypeKg"/>) over its pile count, rounded as
        /// every mass is (<see cref="BbsSchedule.Kg"/>), so one pile reads the Mass itself. Null, an empty cell, for a type of no
        /// pile, whose Mass is 0. This is the owner's answer A on #1449 (issuecomment-7957299383). Every place that shows a type's
        /// Mass per pile reads it here, as for <see cref="TypeKg"/>. Where the number of piles is not known it is the sum of the
        /// bars' masses in one pile, each as printed, as a type of one pile reads (#1839).
        /// </summary>
        /// <param name="type">A type of the schedule.</param>
        public static double? KgPerPile(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return type.PilesKnown() ? KgPerPile(TypeKg(type).Value, type.Piles)
                                     : BbsSchedule.Kg(type.Bars.Sum(b => BbsSchedule.Kg(b.KgEach * b.PerPile)));
        }

        /// <summary>A Mass over a pile count, rounded as every mass is; null for no pile (#1449).</summary>
        internal static double? KgPerPile(double kg, int piles) => piles > 0 ? BbsSchedule.Kg(kg / piles) : (double?)null;

        private static IReadOnlyList<CellValue> LeftOutRow(BbsLeftOut left, CellValue piles)
        {
            return new[]
            {
                CellValue.FromText(left.Mark), piles, CellValue.Empty, CellValue.Empty,
                Ids(left.RuleIds),
            };
        }

        private static CellValue Ids(IEnumerable<string> ruleIds)
        {
            string ids = string.Join(", ", ruleIds);
            return ids.Length == 0 ? CellValue.Empty : CellValue.FromText(ids);
        }

        /// <summary>
        /// The mass of one bar of a mark as the A1 sheet's bar schedule prints it, in kg to 0.01 (#1648; the owner's answer on
        /// #788, issuecomment-7969601119). It is the mark's mass over its total no., read as the core's mass of one bar, which
        /// is the same number and stands for a mark of no pile too, whose total no. is 0.
        /// </summary>
        /// <param name="bar">A bar of the schedule.</param>
        public static double BarKg(ScheduleBar bar)
        {
            if (bar == null) throw new ArgumentNullException(nameof(bar));
            return BarKg(bar.KgEach);
        }

        /// <summary>One bar's mass to 0.01 kg, half up through decimal as <see cref="BbsSchedule.Kg"/> rounds to 0.1.</summary>
        internal static double BarKg(double kg) => (double)Math.Round((decimal)kg, 2, MidpointRounding.AwayFromZero);

        /// <summary>
        /// The mass of a mark's bars in each pile, as the A1 sheet's bar schedule prints it, in kg to 0.1: #1449's rule taken
        /// per mark (#1648), from the mark's unrounded mass. Null, a dash, for a mark of no pile.
        /// </summary>
        /// <param name="bar">A bar of the schedule.</param>
        public static double? BarsKgPerPile(ScheduleBar bar)
        {
            if (bar == null) throw new ArgumentNullException(nameof(bar));
            return KgPerPile(bar.KgTotal, bar.Piles);
        }

        /// <summary>
        /// The A1 sheet's summary of one type (#1648): a figure for each bar size, smallest first, then the total. Each figure
        /// sums the rows as printed (#610 Q4, #659), so a checker who adds a column of the schedule gets it.
        /// </summary>
        /// <remarks>
        /// The per-pile total sums the printed <see cref="BarsKgPerPile"/> of the marks, so it can differ in the last tenths from
        /// the type's <see cref="KgPerPile(PileTypeSchedule)"/>, which divides the type's Mass.
        /// </remarks>
        /// <param name="type">A type of the schedule.</param>
        public static BbsTypeSummary SummaryOf(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return new BbsTypeSummary(SizesOf(type.Bars).Select(s => Figure(s.Key, s, type.Piles)).ToList(),
                                      Figure(null, type.Bars, type.Piles));
        }

        private static BbsSummaryMass Figure(string size, IEnumerable<ScheduleBar> bars, int piles) =>
            new BbsSummaryMass(size, piles > 0 ? BbsSchedule.Kg(bars.Sum(b => BarsKgPerPile(b).Value)) : (double?)null, PrintedKg(bars));

        /// <summary>The sum of the bars' printed masses, put back to the value printed so no float noise is left in it.</summary>
        private static double PrintedKg(IEnumerable<ScheduleBar> bars) => BbsSchedule.Kg(bars.Sum(b => BbsSchedule.Kg(b.KgTotal)));

        /// <summary>The bars by size as printed (<see cref="BbsSchedule.Size"/>), smallest first: two diameters that print alike are one.</summary>
        private static List<IGrouping<string, ScheduleBar>> SizesOf(IEnumerable<ScheduleBar> bars) =>
            bars.GroupBy(b => BbsSchedule.Size(b.Bar, b.ShapeReference), StringComparer.Ordinal).OrderBy(s => s.Min(b => b.Bar)).ToList();
    }

    /// <summary>One pile type's masses as the A1 sheet's summary prints them (<see cref="BbsMasses.SummaryOf"/>, #1648).</summary>
    public sealed class BbsTypeSummary
    {
        internal BbsTypeSummary(IList<BbsSummaryMass> sizes, BbsSummaryMass total)
        {
            Sizes = new ReadOnlyCollection<BbsSummaryMass>(sizes);
            Total = total;
        }

        /// <summary>The masses of each bar size, smallest first.</summary>
        public IReadOnlyList<BbsSummaryMass> Sizes { get; }

        /// <summary>The masses of every size together.</summary>
        public BbsSummaryMass Total { get; }
    }

    /// <summary>One column of the A1 sheet's summary: a bar size's masses, or the total's.</summary>
    public sealed class BbsSummaryMass
    {
        internal BbsSummaryMass(string size, double? kgPerPile, double kg)
        {
            Size = size;
            KgPerPile = kgPerPile;
            Kg = kg;
        }

        /// <summary>The size as printed, such as "H25"; null for the total.</summary>
        public string Size { get; }

        /// <summary>The mass in one pile, kg: the sum of the printed per-pile masses. Null, a dash, for a type of no pile.</summary>
        public double? KgPerPile { get; }

        /// <summary>The mass in all the type's piles, kg: the sum of the printed masses.</summary>
        public double Kg { get; }
    }
}
