using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The two mass tables of the BBS sheet (plan #310, part R3, task 3): the mass by bar size, which sums the bars written,
    /// and the mass by pile type, which keeps a row for each type left out, with empty masses and its rule ids. Both total
    /// rows read "Total written" while an Error stands (#310 issuecomment-7651189388, answer 1), and a table with no rows has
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
        /// The mass by pile type: one row for each type, written or left out, in the schedule's order, then each mark typed
        /// twice, in the order of <see cref="BbsSchedule.LeftOut"/>.
        /// </summary>
        public ResultTable ByType { get; }

        /// <summary>The by-size table's columns, as the BBS page the owner answered heads them: Type and size, and Mass in kg.</summary>
        public static IReadOnlyList<ResultColumn> BySizeColumns { get; } = Array.AsReadOnly(new[]
        {
            new ResultColumn("Type and size", ResultColumnKind.Text),
            new ResultColumn("Mass", ResultColumnKind.Number, "0.0"),
        });

        /// <summary>
        /// The by-type table's columns, as the BBS page the owner answered heads them: Member, No. of members, Mass per pile and
        /// Mass, both in kg; then Not calculated, which holds the rule ids of a type left out and is there at every press, so
        /// the columns never change between presses.
        /// </summary>
        public static IReadOnlyList<ResultColumn> ByTypeColumns { get; } = Array.AsReadOnly(new[]
        {
            new ResultColumn("Member", ResultColumnKind.Text),
            new ResultColumn("No. of members", ResultColumnKind.Number, "0"),
            new ResultColumn("Mass per pile", ResultColumnKind.Number, "0.0"),
            new ResultColumn("Mass", ResultColumnKind.Number, "0.0"),
            new ResultColumn("Not calculated", ResultColumnKind.Text),
        });

        /// <summary>
        /// Builds both tables from the BBS and the schedule it was written from (<see cref="BbsSchedule.Schedule"/>), so the
        /// two can never disagree. A total row reads "Total written" while any Error stands (<see cref="BbsSchedule.HasError"/>),
        /// even one that blocks nothing or, for a BBS of an input, one of the platform's, and "Total" otherwise. Every mass is as printed
        /// (<see cref="BbsSchedule.Kg"/>): a row sums its bars' printed masses, and a total sums the rows as printed (#659), the by-type
        /// total 0 when no type is written. A type's Mass per pile is its Mass over its pile count, as printed, and empty for a type of
        /// no pile (<see cref="KgPerPile(PileTypeSchedule)"/>, #1449). A table with no rows has none: the by-size table when no bar is
        /// written, the by-type table when the schedule holds no type.
        /// </summary>
        public static BbsMasses Of(BbsSchedule bbs)
        {
            if (bbs == null) throw new ArgumentNullException(nameof(bbs));
            PileSchedule schedule = bbs.Schedule;

            string total = bbs.HasError ? "Total written" : "Total";

            // One pass over the bars written, keyed by the size as printed; the sizes are few, so the sort is of a handful.
            var bySize = new Dictionary<string, Size>(StringComparer.Ordinal);
            foreach (ScheduleBar bar in bbs.Written.SelectMany(t => t.Bars))
            {
                string text = BbsSchedule.Size(bar.Bar, bar.ShapeReference);
                Size size;
                if (!bySize.TryGetValue(text, out size)) bySize.Add(text, size = new Size(text, bar.Bar));
                size.Diameter = Math.Min(size.Diameter, bar.Bar);
                size.Kg += BbsSchedule.Kg(bar.KgTotal);
            }
            var sizeRows = bySize.Values.OrderBy(s => s.Diameter)
                                 .Select(s => (IReadOnlyList<CellValue>)new[] { CellValue.FromText(s.Text), CellValue.FromNumber(BbsSchedule.Kg(s.Kg)) })
                                 .ToList();
            var sizeTotal = new[] { CellValue.FromText(total), CellValue.FromNumber(BbsSchedule.Kg(bySize.Values.Sum(s => s.Kg))) };

            // One row per type in the schedule's order, then the marks typed twice: linear in the types.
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
                    leftOut.Remove(type.Mark);
                    continue;
                }
                // The type's Mass and Mass per pile, read where every place that shows them reads them (#1449).
                double kg = TypeKg(type);
                double? perPile = KgPerPile(type);
                typeRows.Add(new[]
                {
                    CellValue.FromText(type.Mark), CellValue.FromNumber(type.Piles),
                    perPile.HasValue ? CellValue.FromNumber(perPile.Value) : CellValue.Empty,
                    CellValue.FromNumber(kg), CellValue.Empty,
                });
                written += kg;
            }
            foreach (BbsLeftOut left in bbs.LeftOut)
            {
                if (leftOut.ContainsKey(left.Mark)) typeRows.Add(LeftOutRow(left, CellValue.Empty));
            }
            var typeTotal = new[] { CellValue.FromText(total), CellValue.Empty, CellValue.Empty, CellValue.FromNumber(BbsSchedule.Kg(written)), CellValue.Empty };

            // A table with no rows has no total row, as the page draws it (#581, the owner's answer).
            return new BbsMasses(new ResultTable(BySizeName, BySizeColumns, sizeRows, sizeRows.Count > 0 ? sizeTotal : null),
                                 new ResultTable(ByTypeName, ByTypeColumns, typeRows, typeRows.Count > 0 ? typeTotal : null));
        }

        /// <summary>
        /// A pile type's Mass as the sheet prints it: the sum of its bars' printed masses, so the type's row adds up from the
        /// schedule's Mass column (#659). Every place that shows a type's Mass reads it here: the by-type table, and the Pile
        /// types page and Cage's type line once they show it (#1378).
        /// </summary>
        /// <param name="type">A type of the schedule.</param>
        public static double TypeKg(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return BbsSchedule.Kg(type.Bars.Sum(b => BbsSchedule.Kg(b.KgTotal)));
        }

        /// <summary>
        /// A pile type's Mass per pile as the sheet prints it: its Mass (<see cref="TypeKg"/>) over its pile count, rounded as
        /// every mass is (<see cref="BbsSchedule.Kg"/>), so one pile reads the Mass itself. Null, an empty cell, for a type of no
        /// pile, whose Mass is 0. This is the owner's answer A on #1449 (issuecomment-7957299383). Every place that shows a type's
        /// Mass per pile reads it here, as for <see cref="TypeKg"/>.
        /// </summary>
        /// <param name="type">A type of the schedule.</param>
        public static double? KgPerPile(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return KgPerPile(TypeKg(type), type.Piles);
        }

        /// <summary>A Mass over a pile count, rounded as every mass is; null for no pile (#1449).</summary>
        internal static double? KgPerPile(double kg, int piles) => piles > 0 ? BbsSchedule.Kg(kg / piles) : (double?)null;

        private static IReadOnlyList<CellValue> LeftOutRow(BbsLeftOut left, CellValue piles)
        {
            return new[]
            {
                CellValue.FromText(left.Mark), piles, CellValue.Empty, CellValue.Empty,
                CellValue.FromText(string.Join(", ", left.RuleIds)),
            };
        }

        /// <summary>One size as the sheet prints it, its smallest diameter for the order, and the mass of its bars.</summary>
        private sealed class Size
        {
            internal Size(string text, double diameter)
            {
                Text = text;
                Diameter = diameter;
            }

            internal string Text { get; }

            internal double Diameter { get; set; }

            internal double Kg { get; set; }
        }
    }
}
