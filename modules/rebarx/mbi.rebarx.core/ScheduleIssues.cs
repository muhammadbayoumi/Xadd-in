using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>One line of a bar schedule as it was printed (#1652). A line is known by its member and its bar mark.</summary>
    public sealed class ScheduleLine
    {
        /// <summary>A line. A null text is read as "".</summary>
        /// <param name="member">The pile type's mark.</param>
        /// <param name="barMark">The bar's mark.</param>
        /// <param name="cells">Its other cells as printed, in the form's order, without its mass and its Rev.</param>
        /// <param name="mass">Its mass as printed. It follows from the other cells, so it is kept and never compared.</param>
        /// <exception cref="ArgumentNullException"><paramref name="cells"/> is null.</exception>
        public ScheduleLine(string member, string barMark, IEnumerable<string> cells, string mass)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            Member = PileMarks.Normalize(member);
            BarMark = PileMarks.Normalize(barMark);
            Cells = new ReadOnlyCollection<string>(cells.Select(c => c ?? string.Empty).ToList());
            Mass = mass ?? string.Empty;
        }

        /// <summary>The pile type's mark.</summary>
        public string Member { get; }

        /// <summary>The bar's mark.</summary>
        public string BarMark { get; }

        /// <summary>Its other cells as printed, without its mass and its Rev.</summary>
        public IReadOnlyList<string> Cells { get; }

        /// <summary>Its mass as printed.</summary>
        public string Mass { get; }

        /// <summary>Whether the two print the same, the mass left out.</summary>
        internal bool PrintsAs(ScheduleLine other) => Cells.SequenceEqual(other.Cells, StringComparer.Ordinal);
    }

    /// <summary>One issue of the project's bar schedule: a Rev of the revisions table and every type's lines on that day (#1652).</summary>
    public sealed class ScheduleIssue
    {
        /// <summary>An issue.</summary>
        /// <param name="rev">Its Rev, such as 0, 1 or A.</param>
        /// <param name="lines">Its lines, all pile types together.</param>
        /// <exception cref="ArgumentException">There is no Rev, or no line.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="lines"/> is null.</exception>
        public ScheduleIssue(string rev, IEnumerable<ScheduleLine> lines)
        {
            if (string.IsNullOrWhiteSpace(rev)) throw new ArgumentException("An issue needs its Rev.", nameof(rev));
            if (lines == null) throw new ArgumentNullException(nameof(lines));
            Rev = rev.Trim();
            Lines = new ReadOnlyCollection<ScheduleLine>(lines.ToList());
            // An issue is kept as its lines, so one with none could not be read back.
            if (Lines.Count == 0) throw new ArgumentException("An issue needs a line.", nameof(lines));
        }

        /// <summary>Its Rev.</summary>
        public string Rev { get; }

        /// <summary>Its lines, all pile types together.</summary>
        public IReadOnlyList<ScheduleLine> Lines { get; }
    }

    /// <summary>
    /// The issues of the project's bar schedule that were kept, and the Rev each line takes from them (#1652; the owner's «A يحفظ كل
    /// إصدار», 2026-12-23). BS 8666:2020, 5.3, marks the lines a revision changed. A line it did not change keeps the Rev it was last
    /// changed at (IStructE, Standard Method of Detailing, 3rd ed., chapter 2).
    /// </summary>
    public sealed class ScheduleIssues
    {
        /// <summary>No issue yet: every line's Rev is blank.</summary>
        public static ScheduleIssues None { get; } = new ScheduleIssues(new ScheduleIssue[0]);

        /// <summary>The issues, the oldest first.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="issues"/> is null.</exception>
        /// <exception cref="ArgumentException">Two issues have one Rev.</exception>
        public ScheduleIssues(IEnumerable<ScheduleIssue> issues)
        {
            if (issues == null) throw new ArgumentNullException(nameof(issues));
            All = new ReadOnlyCollection<ScheduleIssue>(issues.ToList());
            if (All.Select(i => i.Rev).Distinct(Revs).Count() != All.Count) throw new ArgumentException("Two issues have one Rev.", nameof(issues));
        }

        // As the platform compares the key of the revisions table.
        private static StringComparer Revs => StringComparer.OrdinalIgnoreCase;

        /// <summary>The issues, the oldest first.</summary>
        public IReadOnlyList<ScheduleIssue> All { get; }

        /// <summary>Whether an issue with this Rev is kept.</summary>
        public bool Has(string rev) => All.Any(i => Revs.Equals(i.Rev, PileMarks.Normalize(rev)));

        /// <summary>These issues and one more, or the last one replaced where <paramref name="issue"/> has its Rev.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="issue"/> is null.</exception>
        /// <exception cref="ArgumentException">Its Rev is an earlier issue's, which later ones were compared with.</exception>
        public ScheduleIssues With(ScheduleIssue issue)
        {
            if (issue == null) throw new ArgumentNullException(nameof(issue));
            bool again = All.Count > 0 && Revs.Equals(All[All.Count - 1].Rev, issue.Rev);
            return new ScheduleIssues(All.Take(again ? All.Count - 1 : All.Count).Concat(new[] { issue }));
        }

        /// <summary>
        /// The Rev each of <paramref name="lines"/> prints, in their order; "" for a blank one. A line that prints as it did in the last
        /// issue keeps the Rev it had there. One that is new or changed takes <paramref name="newest"/>, unless that Rev is issued
        /// already: a changed line then keeps its old Rev, and a new one has none, as no Rev says when it changed.
        /// </summary>
        /// <param name="lines">Lines of the schedule as it is now: the whole project's, or one pile type's.</param>
        /// <param name="newest">The newest Rev of the revisions table; blank for none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="lines"/> is null.</exception>
        public IReadOnlyList<string> Marks(IReadOnlyList<ScheduleLine> lines, string newest)
        {
            if (lines == null) throw new ArgumentNullException(nameof(lines));
            string rev = PileMarks.Normalize(newest);
            Dictionary<string, Kept> last = Last();
            bool given = All.Count > 0 && rev.Length > 0 && !Has(rev);
            return lines.Select(line =>
            {
                Kept kept;
                bool was = last.TryGetValue(Key(line), out kept);
                return given && !(was && kept.Line.PrintsAs(line)) ? rev : was ? kept.Rev : string.Empty;
            }).ToList().AsReadOnly();
        }

        // The lines of the last issue, each with the Rev it had there: the issues taken in turn, each against the one before it.
        private Dictionary<string, Kept> Last()
        {
            Dictionary<string, Kept> before = null;
            foreach (ScheduleIssue issue in All)
            {
                var now = new Dictionary<string, Kept>(PileMarks.Comparer);
                foreach (ScheduleLine line in issue.Lines)
                {
                    Kept kept;
                    string rev = before == null ? string.Empty
                               : before.TryGetValue(Key(line), out kept) && kept.Line.PrintsAs(line) ? kept.Rev : issue.Rev;
                    now[Key(line)] = new Kept(line, rev);
                }
                before = now;
            }
            return before ?? new Dictionary<string, Kept>(PileMarks.Comparer);
        }

        // Neither mark ends or starts with the line feed between them, as both are trimmed.
        private static string Key(ScheduleLine line) => line.Member + "\n" + line.BarMark;

        private sealed class Kept
        {
            internal Kept(ScheduleLine line, string rev)
            {
                Line = line;
                Rev = rev;
            }

            internal ScheduleLine Line { get; }

            internal string Rev { get; }
        }
    }
}
