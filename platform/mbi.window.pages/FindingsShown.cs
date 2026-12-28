using System;
using System.Collections.Generic;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>
    /// What a list of findings shows for a set, for every window (#1969 task 3.8b; #1438): its rows (<see cref="FindingRows"/>)
    /// and the words of each of its other states. It is worked out with no control and no clock: a window keeps its own
    /// wait (<see cref="AnswerWaitMs"/>), its skeleton (<see cref="CheckingName"/>) and its notes.
    /// </summary>
    public sealed class FindingsShown
    {
        /// <summary>
        /// How long a list waits for the checks' first answer before it says they are taking long: the session's own value,
        /// from the 10 seconds Nielsen gives as the limit for keeping a user's attention on a wait, past which a wait needs
        /// feedback ("Response Times: The 3 Important Limits", 1993). The list goes on waiting, and the set that comes later
        /// replaces the note (#1438 round 3).
        /// </summary>
        public const int AnswerWaitMs = 10000;

        /// <summary>
        /// The skeleton's name while a check runs: the status item's words without their dots (RebarXIssuesTab's CheckingText).
        /// While the tables were never read no check runs and nothing loads, so the list shows no skeleton at all, only its
        /// words (#1438 round 6, review A should 2; #1599's shell read, -7976526504, part 2c).
        /// </summary>
        public const string CheckingName = "Checking for issues";

        private static readonly FindingRow[] None = new FindingRow[0];

        internal FindingsShown(IReadOnlyList<FindingRow> rows, bool isUnread, bool isChecking, string failed, string empty)
        {
            Rows = rows;
            IsUnread = isUnread;
            IsChecking = isChecking;
            Failed = failed;
            Empty = empty;
        }

        /// <summary>The rows, in the list's order; none while no check has ended.</summary>
        public IReadOnlyList<FindingRow> Rows { get; }

        /// <summary>
        /// Whether no check has ended and the module's tables were never read (<see cref="FindingsListOptions.TablesRead"/>): no
        /// check runs until they are, and the list says so at once (#1438 round 4).
        /// </summary>
        public bool IsUnread { get; }

        /// <summary>Whether no check has ended and the tables are read: the checks are under way, and the list waits for them.</summary>
        public bool IsChecking { get; }

        /// <summary>
        /// The failed banner's words while the module's checks gave nothing (<see cref="FindingSet.ChecksFailed"/>):
        /// <see cref="FindingsListOptions.ChecksFailedText"/> where there are rows,
        /// <see cref="FindingsListOptions.ChecksFailedNoneText"/> where there are none; null where the checks did not fail.
        /// </summary>
        public string Failed { get; }

        /// <summary>
        /// The words of the list's empty state, or null where it shows none: <see cref="FindingsListWords.Unread"/> while
        /// unread; where a check ended well with no row, what <see cref="FindingsListOptions.EmptyText"/> gives for the set,
        /// else <see cref="FindingsListWords.Empty"/> (#1823).
        /// </summary>
        public string Empty { get; }

        /// <summary>
        /// What a list of findings shows for a set: the rows once a check has ended, and the words of the state the list is in.
        /// </summary>
        /// <param name="set">The findings, as the window reads them now.</param>
        /// <param name="place">Gives a finding's line of where it is; null, or a blank answer: none.</param>
        /// <param name="options">What the module gives its list; null: the ones that name no module.</param>
        /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
        public static FindingsShown Of(FindingSet set, Func<Finding, string> place, FindingsListOptions options)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            options = options ?? FindingsListOptions.Default;
            if (set.InputFingerprint == null)
            {
                // The tables were never read: no check has started, and the list says so at once (#1438 round 4). Else the
                // checks are under way, and nothing is listed until they end.
                bool unread = options.TablesRead != null && !options.TablesRead();
                return unread ? new FindingsShown(None, true, false, null, options.Words.Unread)
                              : new FindingsShown(None, false, true, null, null);
            }

            IReadOnlyList<FindingRow> rows = FindingRows.Of(set, place, options);
            // The checks failed: the banner over the tables' own findings, where the set holds any, else over none.
            if (set.ChecksFailed)
                return new FindingsShown(rows, false, false, rows.Count > 0 ? options.ChecksFailedText : options.ChecksFailedNoneText, null);
            if (rows.Count > 0) return new FindingsShown(rows, false, false, null, null);
            // Nothing was found: the module's own words for this set, such as which table the checks ran without (#1823), else
            // the ones its list always has.
            string words = options.EmptyText?.Invoke();
            return new FindingsShown(rows, false, false, null, string.IsNullOrWhiteSpace(words) ? options.Words.Empty : words);
        }
    }
}
