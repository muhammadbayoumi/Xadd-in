using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's Issues tab (#1438; #870 part 5): the side pane's list of the findings RebarX's checks hold
    /// (<see cref="RebarXContent.Findings"/>), the window's <see cref="FindingsList"/>, after the Drawing tab as concept v26
    /// puts it (v26.html 636-658). Its title carries the count of Errors and Warnings, and so does its item in the status
    /// line, which opens it (#870 -7918982260, Q2). Choosing a row goes to the cell of the finding's first subject
    /// (<see cref="RebarXContent.GoTo"/>), and says so in the list where the cell cannot be reached. Made only where RebarX's
    /// tables are checked: a content with no findings has no tab and no item, as a control is never drawn without its
    /// capability.
    /// </summary>
    internal sealed class RebarXIssuesTab : IDisposable
    {
        internal const string TabId = "rebarx.issues";
        internal const string TabTitle = "Issues";

        /// <summary>
        /// The status item's words before the first run, when nothing has been checked yet: what is happening, with the
        /// writing guide's dots (copywriting.mdx@86c813ec:179-185, "Creating table...").
        /// </summary>
        internal const string CheckingText = "Checking for issues...";

        /// <summary>
        /// The status item's words while RebarX's checks gave nothing (<see cref="FindingSet.ChecksFailed"/>): the counts would
        /// be the tables' own only, so the item says the issue checks failed, in the Error tone of Supabase's failed state
        /// (AdvisorPanelBody.tsx@86c813ec:73-83). "Issue" keeps it from reading as Calculate's failure.
        /// </summary>
        internal const string ChecksFailedText = "Issue checks failed";

        /// <summary>The list's banner while RebarX's checks gave nothing and the tables' own findings are listed under it.</summary>
        internal const string ListFailedText = "RebarX's checks didn't finish, so only the tables' own findings are listed.";

        /// <summary>The list's banner while RebarX's checks gave nothing and the tables' own checks found nothing.</summary>
        internal const string ListFailedNoneText = "RebarX's checks didn't finish. The tables' own checks found no issues.";

        private readonly IShellContext _context;
        private readonly IFindingsView _findings;
        private readonly Func<string, string> _pageOf;
        private readonly Func<string, string> _titleOf;
        private readonly Func<string, string> _captionOf;
        private readonly Func<EntityRef, TableGoTo> _goTo;
        private readonly Action _checkAgain;
        private bool _disposed;

        /// <param name="context">The window's context: its list, its pages, its redraw, its log.</param>
        /// <param name="findings">The findings the tab lists and counts.</param>
        /// <param name="pageOf">The page that shows a table, by the table's id, or null for none.</param>
        /// <param name="titleOf">A page's title, by its id.</param>
        /// <param name="captionOf">A table's caption on its page, by the table's id, or null where its page holds only it.</param>
        /// <param name="goTo">Goes to the cell an entity names, and says what came of it.</param>
        /// <param name="checkAgain">Runs RebarX's checks again, the list's Check again.</param>
        internal RebarXIssuesTab(IShellContext context, IFindingsView findings, Func<string, string> pageOf, Func<string, string> titleOf,
                                 Func<string, string> captionOf, Func<EntityRef, TableGoTo> goTo, Action checkAgain)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _findings = findings ?? throw new ArgumentNullException(nameof(findings));
            _pageOf = pageOf ?? throw new ArgumentNullException(nameof(pageOf));
            _titleOf = titleOf ?? throw new ArgumentNullException(nameof(titleOf));
            _captionOf = captionOf ?? throw new ArgumentNullException(nameof(captionOf));
            _goTo = goTo ?? throw new ArgumentNullException(nameof(goTo));
            _checkAgain = checkAgain;
            Tab = new SideTab(TabId, TabTitle);
            Item = new StatusItem(TabId, CheckingText, StatusTone.Neutral, opensTab: TabId);
            Count();
            _findings.Changed += OnChanged;
        }

        /// <summary>The tab, its count kept at each change of the findings.</summary>
        internal SideTab Tab { get; }

        /// <summary>The status line's item, which opens the tab: its words and tone kept at each change.</summary>
        internal StatusItem Item { get; }

        /// <summary>The tab's body: the window's list of the findings, or null where the context makes none.</summary>
        internal Control CreateBody()
        {
            var options = new FindingsListOptions(CanGoTo, ListFailedText, ListFailedNoneText, _checkAgain);
            FindingsList list = _context.CreateFindingsList(_findings, Place, options);
            if (list != null) list.Chosen += (sender, chosen) => GoTo(list, chosen.Finding);
            return list;
        }

        /// <summary>
        /// What the counts say: the Errors and the Warnings (#1438 Q3), each "N errors" as Supabase's linter tabs count
        /// (LintPageTabs.tsx@86c813ec:24-53), the two joined by " · ".
        /// </summary>
        internal static string Words(int errors, int warnings) => Plural(errors, "error") + " · " + Plural(warnings, "warning");

        /// <summary>
        /// A row's line of where its finding is: its rule where the title does not begin with it, then its first subject's
        /// page, the table where the page holds several, the row as a person reads its key, and the column; each part the
        /// finding does not name is left out.
        /// </summary>
        internal string Place(Finding finding)
        {
            var parts = new List<string>();
            if (!StartsWithRule(finding)) parts.Add(finding.RuleId);
            string tableId, key, header;
            if (finding.Subjects.Count > 0 && TableEntities.TryRead(finding.Subjects[0], out tableId, out key, out header))
            {
                string page = _pageOf(tableId);
                if (page != null) parts.Add(_titleOf(page));
                parts.Add(_captionOf(tableId));
                if (!string.IsNullOrWhiteSpace(key)) parts.Add(TableReading.DisplayKey(key));
                parts.Add(header);
            }
            return string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
        }

        /// <summary>
        /// What the list says when a row's press could not reach its cell, by what came of it, or null where it did: what went
        /// wrong, then what to do (copywriting.mdx@86c813ec:64-73).
        /// </summary>
        internal string WordsOf(TableGoTo result, Finding finding)
        {
            if (result == TableGoTo.Shown) return null;
            string tableId = null, key = null, header = null;
            if (finding.Subjects.Count > 0) TableEntities.TryRead(finding.Subjects[0], out tableId, out key, out header);
            string table = TableName(tableId);
            string row = string.IsNullOrWhiteSpace(key) ? null : "Row " + TableReading.DisplayKey(key);
            switch (result)
            {
                case TableGoTo.Reading:
                    return table + " is still being read. Choose the issue again once its rows show.";
                case TableGoTo.EditOpen:
                    return "The edit in " + table + " isn't finished. Finish it, then choose the issue again.";
                case TableGoTo.Gone:
                    return (row ?? header ?? "The cell") + " is no longer in " + table + ".";
                case TableGoTo.Hidden:
                    return (row ?? "The row") + " isn't shown in " + table + ".";
                default:
                    return "No page shows " + table + ".";
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _findings.Changed -= OnChanged;
        }

        // Raised on the window's dispatcher (IFindingsView.Changed). The window is drawn again only when the tab's count or
        // the item's words or tone changed; a failure here is logged rather than lost, and never stops the other handlers.
        private void OnChanged(object sender, FindingsChanged change)
        {
            if (_disposed) return;
            try
            {
                if (Count()) _context.Redraw();
            }
            catch (Exception ex)
            {
                _context.Log?.Error("The Issues tab could not count the findings or draw the window again.", ex);
            }
        }

        // The tab's count and the item's words and tone, from the set. Before the first run nothing has been checked: the
        // tab has no count and the item says the check is under way. Whether any of them changed.
        private bool Count()
        {
            int? count;
            string text;
            StatusTone tone;
            FindingSet set = _findings.Current;
            if (set.InputFingerprint == null)
            {
                count = null;
                text = CheckingText;
                tone = StatusTone.Neutral;
            }
            else
            {
                int errors = set.Count(Severity.Error), warnings = set.Count(Severity.Warning);
                count = errors + warnings == 0 ? (int?)null : errors + warnings;
                int info = set.Count(Severity.Info);
                if (MockLook.CountInfo && !set.ChecksFailed)
                {
                    // MOCK: Q3 B, Info counted too, by the rows' own word for its kind (FindingsList.WordOf).
                    count = errors + warnings + info == 0 ? (int?)null : errors + warnings + info;
                    text = Words(errors, warnings) + " · " + info.ToString(CultureInfo.CurrentCulture) + " info";
                    tone = errors > 0 ? StatusTone.Error : warnings > 0 ? StatusTone.Warning : info > 0 ? StatusTone.Info : StatusTone.Neutral;
                }
                else if (set.ChecksFailed && !MockLook.NoFailedLine)
                {
                    text = ChecksFailedText;
                    tone = StatusTone.Error;
                }
                else
                {
                    text = Words(errors, warnings);
                    tone = errors > 0 ? StatusTone.Error : warnings > 0 ? StatusTone.Warning : StatusTone.Neutral;
                }
            }
            // MOCK: Q2 C, the tab carries the count's words.
            if (MockLook.CountWords && set.InputFingerprint != null) MockLook.TabWords = Words(set.Count(Severity.Error), set.Count(Severity.Warning));
            bool changed = Tab.Count != count || !string.Equals(Item.Text, text, StringComparison.Ordinal) || Item.Tone != tone;
            Tab.Count = count;
            Item.Text = text;
            Item.Tone = tone;
            return changed;
        }

        // Whether a row can go to its finding: its first subject names a table a page shows.
        private static bool CanGoTo(Finding finding) => finding.Subjects.Count > 0 && RebarXContent.CanGoTo(finding.Subjects[0]);

        // Choosing a row goes to its finding's first subject; where it cannot, the list says why.
        private void GoTo(FindingsList list, Finding finding)
        {
            if (finding.Subjects.Count == 0) return;
            // MOCK: a state may stand a result in for the press's own, to draw the note it leaves.
            string words = WordsOf(MockLook.GoToResult.HasValue ? (TableGoTo)MockLook.GoToResult.Value : _goTo(finding.Subjects[0]), finding);
            if (words != null) list.Say(words);
        }

        // A table as the words name it: its caption on its page, else its page's title.
        private string TableName(string tableId)
        {
            if (tableId == null) return "the table";
            string caption = _captionOf(tableId);
            if (!string.IsNullOrWhiteSpace(caption)) return caption;
            string page = _pageOf(tableId);
            return page == null ? tableId : _titleOf(page);
        }

        // The core's raw words begin with the rule (BbsSummary.Item: "K-01 Error (...)"), which the place line then leaves out.
        private static bool StartsWithRule(Finding finding) =>
            !string.IsNullOrEmpty(finding.RuleId) && finding.Title != null
            && finding.Title.StartsWith(finding.RuleId + " ", StringComparison.Ordinal);

        private static string Plural(int count, string word) =>
            count.ToString(CultureInfo.CurrentCulture) + " " + (count == 1 ? word : word + "s");
    }
}
