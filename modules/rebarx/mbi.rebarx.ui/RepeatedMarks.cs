using System.Collections.Generic;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The pile type marks typed twice, which the core builds no type under (V-03): the one place the drawings (R2) and the
    /// BBS (R3) read them from, so both leave out the same types.
    /// </summary>
    internal static class RepeatedMarks
    {
        /// <summary>
        /// Each mark a V-03 issue blocks, once, compared as the core compares marks (<see cref="PileMarks.Comparer"/>), in
        /// the order of the issues. One pass over the issues.
        /// </summary>
        internal static IReadOnlyList<string> Of(PileSchedule schedule)
        {
            var seen = new HashSet<string>(PileMarks.Comparer);
            var marks = new List<string>();
            foreach (Issue issue in schedule.Issues)
            {
                if (issue.RuleId != PileRules.TypeMarkRepeated) continue;
                foreach (OutputKey key in issue.Blocks)
                {
                    if (key.Subject != null && seen.Add(key.Subject)) marks.Add(key.Subject);
                }
            }
            return marks;
        }
    }
}
