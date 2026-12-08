using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>The bar schedule of every pile type, and the issues found on the way.</summary>
    public sealed class PileSchedule
    {
        internal PileSchedule(IEnumerable<PileTypeSchedule> types, IReadOnlyList<PileRow> piles, IEnumerable<Issue> issues)
        {
            Types = new ReadOnlyCollection<PileTypeSchedule>(types.ToList());
            Piles = piles;
            Issues = new ReadOnlyCollection<Issue>(issues.ToList());
            double total = 0;
            foreach (PileTypeSchedule type in Types)
                total += type.KgTotal;
            KgTotal = total;
        }

        /// <summary>The pile types that could be scheduled, in table order, with their bars.</summary>
        public IReadOnlyList<PileTypeSchedule> Types { get; }

        /// <summary>The piles as read, for the coordinates table; the issues say which were not counted.</summary>
        public IReadOnlyList<PileRow> Piles { get; }

        /// <summary>Every issue, Errors, Warnings and Infos.</summary>
        public IReadOnlyList<Issue> Issues { get; }

        /// <summary>The steel in every pile, kg, from the bars computed.</summary>
        public double KgTotal { get; }

        /// <summary>
        /// True when no Error was found: every row was read, every check was made, and every bar of every pile type is
        /// in the schedule.
        /// </summary>
        public bool IsComplete
        {
            get { return Issues.All(i => i.Severity != IssueSeverity.Error); }
        }

        /// <summary>Builds the schedule. Data problems come back as <see cref="Issues"/>, never as exceptions.</summary>
        /// <param name="project">The tables as read.</param>
        public static PileSchedule Build(PileProject project)
        {
            if (project == null) throw new ArgumentNullException(nameof(project));
            return new PileScheduleBuilder(project).Build();
        }
    }
}
