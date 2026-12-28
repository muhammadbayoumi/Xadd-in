using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>
    /// A finding as the row of a list of findings shows it, for every window (#1438; #1969 task 3.8b): the finding, the line
    /// of where it is, whether the row goes there, and what the row says. Made by <see cref="FindingRows.Of"/>.
    /// </summary>
    public sealed class FindingRow
    {
        internal FindingRow(Finding finding, string place, bool goesTo, IReadOnlyList<string> lastLines)
        {
            Finding = finding;
            Place = place;
            GoesTo = goesTo;
            Lines = new[] { finding.Detail, place }.Where(t => !string.IsNullOrWhiteSpace(t)).ToArray();
            LastLines = (lastLines ?? new string[0]).Where(t => !string.IsNullOrWhiteSpace(t)).ToArray();
        }

        /// <summary>The finding the row shows.</summary>
        public Finding Finding { get; }

        /// <summary>The line of where the finding is; null where that is blank or was not given.</summary>
        public string Place { get; }

        /// <summary>Whether the row goes somewhere when chosen.</summary>
        public bool GoesTo { get; }

        /// <summary>
        /// The lines under the title: the finding's detail, then where it is; each left out where it is blank.
        /// </summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>
        /// The lines the row ends with, the module's own (<see cref="FindingsListOptions.LastLines"/>), such as what happens if
        /// the finding stands (#1438 D8); none where it gives none, and each blank one left out.
        /// </summary>
        public IReadOnlyList<string> LastLines { get; }

        /// <summary>
        /// The row's accessible name, which says its kind once: its kind, then its title; the title alone where it already
        /// says its kind as a word (<see cref="FindingRows.NameOf"/>).
        /// </summary>
        public string Name => FindingRows.NameOf(Finding);

        /// <summary>Every line under the title as a screen reader hears it: the last lines begin a sentence of their own.</summary>
        public string Spoken
        {
            get
            {
                string under = string.Join(" ", Lines), last = string.Join(". ", LastLines);
                if (under.Length == 0 || last.Length == 0) return under + last;
                return (under.EndsWith(".", StringComparison.Ordinal) ? under : under + ".") + " " + last;
            }
        }
    }

    /// <summary>
    /// The rules of a list of findings, for every window (#1438; #1969 task 3.8b): which finding comes first, what its row
    /// says, and whether a run changed anything a list shows. The window's list and the web window read the same ones.
    /// </summary>
    public static class FindingRows
    {
        /// <summary>
        /// The rows of a set, in the list's order (<see cref="Ordered"/>): each with its place, whether it goes somewhere and
        /// its last lines, as the options give them.
        /// </summary>
        /// <param name="set">The findings of one run.</param>
        /// <param name="place">Gives a finding's line of where it is; null, or a blank answer: none.</param>
        /// <param name="options">What the module gives its list; null: the ones that name no module.</param>
        /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
        public static IReadOnlyList<FindingRow> Of(FindingSet set, Func<Finding, string> place, FindingsListOptions options)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            options = options ?? FindingsListOptions.Default;
            var rows = new List<FindingRow>(set.Findings.Count);
            foreach (Finding finding in Ordered(set))
            {
                // A blank place is none.
                string where = place?.Invoke(finding);
                // CanGoTo null: every row goes somewhere.
                bool goesTo = options.CanGoTo == null || options.CanGoTo(finding);
                rows.Add(new FindingRow(finding, string.IsNullOrWhiteSpace(where) ? null : where, goesTo, options.LastLines?.Invoke(finding)));
            }
            return rows;
        }

        /// <summary>
        /// The findings alone, in the list's order: Errors first, then Warnings, then Info, each kind by its title in the
        /// current culture, as Supabase sorts (sortAdvisorItems, AdvisorPanel.utils.ts@86c813ec:91-101, whose step by
        /// date a finding has nothing for).
        /// </summary>
        /// <param name="set">The findings of one run.</param>
        /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
        public static IReadOnlyList<Finding> Ordered(FindingSet set)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            return set.Findings.OrderBy(f => Rank(f.Severity)).ThenBy(f => f.Title ?? string.Empty, StringComparer.CurrentCulture).ToList();
        }

        // Errors, then Warnings, then Info; each kind by its title, as Supabase sorts (localeCompare: the current culture).
        private static int Rank(Severity severity) =>
            severity == Severity.Error ? 0 : severity == Severity.Warning ? 1 : severity == Severity.Info ? 2 : 3;

        /// <summary>The kind's word: Error, Warning or Info.</summary>
        public static string KindOf(Severity severity) =>
            severity == Severity.Error ? "Error" : severity == Severity.Warning ? "Warning" : "Info";

        /// <summary>
        /// A finding's name, as a row's accessible name: its kind (<see cref="KindOf"/>), then its title, as the sign is seen
        /// before the words; the title alone where it already says its kind as a word, as the checks' own titles do
        /// ("Z-02 Error (type P4, role longitudinal)"), so a screen reader does not say it twice (#1438 round 1).
        /// </summary>
        /// <param name="finding">The finding.</param>
        /// <exception cref="ArgumentNullException"><paramref name="finding"/> is null.</exception>
        public static string NameOf(Finding finding)
        {
            if (finding == null) throw new ArgumentNullException(nameof(finding));
            string kind = KindOf(finding.Severity), title = finding.Title ?? string.Empty;
            return title.Split(' ', '(', ')', ',', ':', ';', '.').Contains(kind, StringComparer.Ordinal) ? title : kind + ": " + title;
        }

        /// <summary>
        /// Whether a run changed nothing a list shows: no finding came or went, each kept one has its kind, words and first
        /// subject still, and the set is checked, or failed, as before.
        /// </summary>
        /// <param name="change">How the run's set differs from the one before it; null: not the same.</param>
        public static bool Same(FindingsChanged change)
        {
            if (change == null || change.Added.Count > 0 || change.Removed.Count > 0) return false;
            if ((change.Previous.InputFingerprint == null) != (change.Current.InputFingerprint == null)) return false;
            if (change.Previous.ChecksFailed != change.Current.ChecksFailed) return false;
            return change.Kept.All(k => k.Previous.Severity == k.Current.Severity
                                        && string.Equals(k.Previous.Title, k.Current.Title, StringComparison.Ordinal)
                                        && string.Equals(k.Previous.Detail, k.Current.Detail, StringComparison.Ordinal)
                                        // What it blocks: a module may word a row's last lines by it (FindingsListOptions.LastLines).
                                        && k.Previous.Blocks.SequenceEqual(k.Current.Blocks, StringComparer.Ordinal)
                                        && FirstSubject(k.Previous).Equals(FirstSubject(k.Current)));
        }

        private static EntityRef FirstSubject(Finding finding) => finding.Subjects.Count > 0 ? finding.Subjects[0] : default(EntityRef);
    }
}
