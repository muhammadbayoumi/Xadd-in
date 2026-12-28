using System;
using System.Collections.Generic;
using mbi.platform.modules;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>
    /// What a module gives its list of findings beyond the findings themselves: which rows go somewhere, the failed banner's
    /// words and those of the list's other states, and how its checks run again.
    /// </summary>
    public sealed class FindingsListOptions
    {
        /// <summary>The words that name no module, for a list made without options.</summary>
        internal static readonly FindingsListOptions Default = new FindingsListOptions(
            null,
            "The module's checks failed, so this lists only what reading the tables found.",
            "The module's checks failed. Reading the tables found nothing wrong.",
            null);

        /// <param name="canGoTo">Whether a finding's row goes somewhere when chosen; null: every row does.</param>
        /// <param name="checksFailedText">The failed banner's words while the tables' own findings are listed under it.</param>
        /// <param name="checksFailedNoneText">The failed banner's words while the tables' own checks found nothing.</param>
        /// <param name="checkAgain">Runs the module's checks again, the banner's Check again; null: the banner has no button.</param>
        /// <param name="log">Where a list that cannot show a set logs why; null: nowhere, though the list still says so.</param>
        /// <param name="tablesRead">Whether the module's tables were read, so its checks can run; null: they always are.</param>
        /// <param name="words">The words of the list's other states; null: words that name no module.</param>
        /// <param name="lastLines">The lines a row ends with, under where its finding is; null, or a null answer: none.</param>
        /// <param name="emptyText">The empty state's words for the set shown, asked at each set; null, or a null answer: <paramref name="words"/>' own.</param>
        public FindingsListOptions(Func<Finding, bool> canGoTo, string checksFailedText, string checksFailedNoneText, Action checkAgain,
                                   IModuleLog log = null, Func<bool> tablesRead = null, FindingsListWords words = null,
                                   Func<Finding, IReadOnlyList<string>> lastLines = null, Func<string> emptyText = null)
        {
            if (string.IsNullOrWhiteSpace(checksFailedText)) throw new ArgumentException("The failed banner needs its words.", nameof(checksFailedText));
            if (string.IsNullOrWhiteSpace(checksFailedNoneText)) throw new ArgumentException("The failed banner needs its words.", nameof(checksFailedNoneText));
            CanGoTo = canGoTo;
            ChecksFailedText = checksFailedText;
            ChecksFailedNoneText = checksFailedNoneText;
            CheckAgain = checkAgain;
            Log = log;
            TablesRead = tablesRead;
            Words = words ?? FindingsListWords.Default;
            LastLines = lastLines;
            EmptyText = emptyText;
        }

        /// <summary>
        /// The empty state's words for the set shown, such as which table the checks ran without (#1823); null, or a null answer:
        /// <see cref="FindingsListWords.Empty"/>.
        /// </summary>
        public Func<string> EmptyText { get; }

        /// <summary>
        /// The lines a row ends with, under where its finding is and in the title's colour, such as what happens if it stands
        /// (#1438 D8); null, or a null answer: none. It reads only what <c>FindingRows.Same</c> compares: a set that
        /// changes nothing there is not drawn again.
        /// </summary>
        public Func<Finding, IReadOnlyList<string>> LastLines { get; }

        /// <summary>The words of the list's other states: its empty state, its notes while it waits, and Check again.</summary>
        public FindingsListWords Words { get; }

        /// <summary>
        /// Whether the module's tables were read, so its checks can run; null: they always are. While it says they were not, the
        /// list says the checks wait for them, until <c>FindingsList.TablesWereRead</c> (#1438 round 4).
        /// </summary>
        public Func<bool> TablesRead { get; }

        /// <summary>Where a list that cannot show a set logs why; null: nowhere.</summary>
        public IModuleLog Log { get; }

        /// <summary>Whether a finding's row goes somewhere when chosen; null: every row does.</summary>
        public Func<Finding, bool> CanGoTo { get; }

        /// <summary>The failed banner's words while the tables' own findings are listed under it.</summary>
        public string ChecksFailedText { get; }

        /// <summary>The failed banner's words while the tables' own checks found nothing.</summary>
        public string ChecksFailedNoneText { get; }

        /// <summary>Runs the module's checks again; null: the banner has no button.</summary>
        public Action CheckAgain { get; }
    }

    /// <summary>
    /// The words a module's list says in its states. They are content (the coordinator's ruling 6, #1644 -7973764542), so the
    /// module gives them, and the window draws them in its shared parts: the empty state, the note while the list waits, and
    /// the failed banner's button (#1599's shell read, -7976526504, part 5). A note says what is happening, then what comes
    /// next, as the writing guide's words do (copywriting.mdx@86c813ec:64-73).
    /// </summary>
    public sealed class FindingsListWords
    {
        /// <summary>The words that name no module, for a list made without its module's.</summary>
        internal static readonly FindingsListWords Default = new FindingsListWords(
            "No issues.",
            "Check again",
            "The checks are running again.",
            "The checks are taking longer than 10 seconds. The list fills when they finish.",
            "The checks start once the tables are read. They're read again at your next change.");

        /// <param name="empty">The empty state's words, while the checks found nothing.</param>
        /// <param name="checkAgain">The failed banner's button, which runs the checks again.</param>
        /// <param name="checkingAgain">Why that button can't be pressed: the checks it started have not answered yet.</param>
        /// <param name="noAnswer">
        /// The note when the checks have not answered within ten seconds of the list's first showing with the tables read
        /// (<c>FindingsShown.AnswerWaitMs</c>, #1438 round 3). It names no failure and offers nothing to run again: the run goes
        /// on. Its × closes it, and the skeleton stays under it, as the list still waits (round 4).
        /// </param>
        /// <param name="unread">
        /// The empty state's words while the module's tables were never read, so no check has started: said at once, in place of
        /// <paramref name="noAnswer"/>, which only a run that started may say (round 4). They stand until the tables are read.
        /// </param>
        public FindingsListWords(string empty, string checkAgain, string checkingAgain, string noAnswer, string unread)
        {
            Empty = Need(empty, nameof(empty));
            CheckAgain = Need(checkAgain, nameof(checkAgain));
            CheckingAgain = Need(checkingAgain, nameof(checkingAgain));
            NoAnswer = Need(noAnswer, nameof(noAnswer));
            Unread = Need(unread, nameof(unread));
        }

        /// <summary>The empty state's words, while the checks found nothing.</summary>
        public string Empty { get; }

        /// <summary>The failed banner's button, which runs the checks again.</summary>
        public string CheckAgain { get; }

        /// <summary>Why Check again can't be pressed: the checks it started have not answered yet.</summary>
        public string CheckingAgain { get; }

        /// <summary>The note when the checks have not answered within the list's wait.</summary>
        public string NoAnswer { get; }

        /// <summary>The empty state's words while the module's tables were never read.</summary>
        public string Unread { get; }

        private static string Need(string words, string name)
        {
            if (string.IsNullOrWhiteSpace(words)) throw new ArgumentException("The list's state needs its words.", name);
            return words;
        }
    }
}
