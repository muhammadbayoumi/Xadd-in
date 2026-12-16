using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>The bar schedule of every pile type, and the issues found on the way.</summary>
    public sealed class PileSchedule
    {
        internal PileSchedule(IEnumerable<PileTypeSchedule> types, IEnumerable<SchedulePile> piles, IEnumerable<Issue> issues)
        {
            Types = new ReadOnlyCollection<PileTypeSchedule>(types.ToList());
            Piles = new ReadOnlyCollection<SchedulePile>(piles.ToList());
            Issues = new ReadOnlyCollection<Issue>(issues.ToList());
            double total = 0;
            foreach (PileTypeSchedule type in Types)
                total += type.KgTotal;
            KgTotal = total;
        }

        /// <summary>The pile types that could be scheduled, in table order, with their bars.</summary>
        public IReadOnlyList<PileTypeSchedule> Types { get; }

        /// <summary>The piles as read, in table order, for the coordinates table, each with the type it belongs to.</summary>
        public IReadOnlyList<SchedulePile> Piles { get; }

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

    /// <summary>One pile as read, for the shop drawing, and the pile type it belongs to.</summary>
    public sealed class SchedulePile
    {
        internal SchedulePile(PileRow row, string typeMark)
        {
            Row = row;
            TypeMark = typeMark;
        }

        /// <summary>The pile's row as read, with its coordinates and levels.</summary>
        public PileRow Row { get; }

        /// <summary>
        /// The mark of the pile type in <see cref="PileSchedule.Types"/> the pile names, as the types table writes it; null
        /// when its type does not exist (V-04), shares its mark with another type (V-03), or has a mark too long (V-05). Its
        /// own mark plays no part (P-01, P-02). Each pile of a scheduled type is one of its <see cref="PileTypeSchedule.Piles"/>.
        /// </summary>
        public string TypeMark { get; }
    }
}
