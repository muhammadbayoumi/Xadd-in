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
    /// rows read "Total written" while an Error stands (#310 issuecomment-7651189388, answer 1).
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

        /// <summary>The mass by bar size: one row for each diameter of the bars written, smallest first.</summary>
        public ResultTable BySize { get; }

        /// <summary>
        /// The mass by pile type: one row for each type, written or left out, in the schedule's order, then each mark typed
        /// twice, in the order of <see cref="BbsSchedule.LeftOut"/>.
        /// </summary>
        public ResultTable ByType { get; }

        /// <summary>The by-size table's columns: Bar size, and Mass in kg.</summary>
        public static IReadOnlyList<ResultColumn> BySizeColumns { get; } = Array.AsReadOnly(new[]
        {
            new ResultColumn("Bar size", ResultColumnKind.Text),
            new ResultColumn("Mass", ResultColumnKind.Number, "0.0"),
        });

        /// <summary>
        /// The by-type table's columns: Member, No. of members, Mass of one and Mass, both in kg, and Not calculated, which
        /// holds the rule ids of a type left out.
        /// </summary>
        public static IReadOnlyList<ResultColumn> ByTypeColumns { get; } = Array.AsReadOnly(new[]
        {
            new ResultColumn("Member", ResultColumnKind.Text),
            new ResultColumn("No. of members", ResultColumnKind.Number, "0"),
            new ResultColumn("Mass of one", ResultColumnKind.Number, "0.0"),
            new ResultColumn("Mass", ResultColumnKind.Number, "0.0"),
            new ResultColumn("Not calculated", ResultColumnKind.Text),
        });

        /// <summary>
        /// Builds both tables from the schedule and the BBS written from it. A total row reads "Total written" when any issue
        /// is an Error, even one that blocks nothing, and "Total" otherwise; its mass is the sum of the column, 0 when no
        /// type is written.
        /// </summary>
        public static BbsMasses Of(PileSchedule schedule, BbsSchedule bbs)
        {
            if (schedule == null) throw new ArgumentNullException(nameof(schedule));
            if (bbs == null) throw new ArgumentNullException(nameof(bbs));

            string total = schedule.Issues.Any(i => i.Severity == IssueSeverity.Error) ? "Total written" : "Total";

            // One pass over the bars written; the sizes are few, so the sort is of a handful.
            var bySize = new SortedDictionary<double, double>();
            foreach (ScheduleBar bar in bbs.Written.SelectMany(t => t.Bars))
            {
                double kg;
                bySize.TryGetValue(bar.Bar, out kg);
                bySize[bar.Bar] = kg + bar.KgTotal;
            }
            var sizeRows = bySize.Select(s => (IReadOnlyList<CellValue>)new[] { CellValue.FromText(BbsSchedule.Size(s.Key)), CellValue.FromNumber(s.Value) })
                                 .ToList();
            var sizeTotal = new[] { CellValue.FromText(total), CellValue.FromNumber(bySize.Values.Sum()) };

            // One row per type in the schedule's order, then the marks typed twice: linear in the types.
            var leftOut = bbs.LeftOut.ToDictionary(l => l.Mark, PileMarks.Comparer);
            var typeRows = new List<IReadOnlyList<CellValue>>();
            double written = 0;
            foreach (PileTypeSchedule type in schedule.Types)
            {
                BbsLeftOut left;
                if (leftOut.TryGetValue(type.Mark, out left))
                {
                    typeRows.Add(LeftOutRow(left));
                    leftOut.Remove(type.Mark);
                    continue;
                }
                typeRows.Add(new[]
                {
                    CellValue.FromText(type.Mark), CellValue.FromNumber(type.Piles), CellValue.FromNumber(type.KgPerPile),
                    CellValue.FromNumber(type.KgTotal), CellValue.Empty,
                });
                written += type.KgTotal;
            }
            foreach (BbsLeftOut left in bbs.LeftOut)
            {
                if (leftOut.ContainsKey(left.Mark)) typeRows.Add(LeftOutRow(left));
            }
            var typeTotal = new[] { CellValue.FromText(total), CellValue.Empty, CellValue.Empty, CellValue.FromNumber(written), CellValue.Empty };

            return new BbsMasses(new ResultTable(BySizeName, BySizeColumns, sizeRows, sizeTotal),
                                 new ResultTable(ByTypeName, ByTypeColumns, typeRows, typeTotal));
        }

        private static IReadOnlyList<CellValue> LeftOutRow(BbsLeftOut left)
        {
            return new[]
            {
                CellValue.FromText(left.Mark), CellValue.Empty, CellValue.Empty, CellValue.Empty,
                CellValue.FromText(string.Join(", ", left.RuleIds)),
            };
        }
    }
}
