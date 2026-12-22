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
    /// line, which opens it (#870 -7918982260, Q2). Choosing a row opens the page of the finding's first subject. Made only
    /// where RebarX's tables are checked: a content with no findings has no tab and no item, as a control is never drawn
    /// without its capability.
    /// </summary>
    internal sealed class RebarXIssuesTab : IDisposable
    {
        internal const string TabId = "rebarx.issues";
        internal const string TabTitle = "Issues";

        /// <summary>The status item's words before the first run, when nothing has been checked yet.</summary>
        internal const string CheckingText = "Checking for issues";

        /// <summary>
        /// The status item's words while RebarX's checks gave nothing (<see cref="FindingSet.ChecksFailed"/>): the counts would
        /// be the tables' own only, so the item says the checks failed, as the list's line does (#1438 Q4).
        /// </summary>
        internal const string ChecksFailedText = "Checks failed";

        private readonly IShellContext _context;
        private readonly IFindingsView _findings;
        private readonly Func<string, string> _pageOf;
        private readonly Func<string, string> _titleOf;
        private readonly Func<string, string> _captionOf;
        private bool _disposed;

        /// <param name="context">The window's context: its list, its pages, its redraw.</param>
        /// <param name="findings">The findings the tab lists and counts.</param>
        /// <param name="pageOf">The page that shows a table, by the table's id, or null for none.</param>
        /// <param name="titleOf">A page's title, by its id.</param>
        /// <param name="captionOf">A table's caption on its page, by the table's id, or null where its page holds only it.</param>
        internal RebarXIssuesTab(IShellContext context, IFindingsView findings, Func<string, string> pageOf, Func<string, string> titleOf,
                                 Func<string, string> captionOf)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _findings = findings ?? throw new ArgumentNullException(nameof(findings));
            _pageOf = pageOf ?? throw new ArgumentNullException(nameof(pageOf));
            _titleOf = titleOf ?? throw new ArgumentNullException(nameof(titleOf));
            _captionOf = captionOf ?? throw new ArgumentNullException(nameof(captionOf));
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
            FindingsList list = _context.CreateFindingsList(_findings, Place);
            if (list != null) list.Chosen += (sender, chosen) => GoTo(chosen.Finding);
            return list;
        }

        /// <summary>
        /// What the counts say: the Errors and the Warnings (#1438 Q3), each "N errors" as Supabase's linter tabs count
        /// (LintPageTabs.tsx@86c813ec:24-53), the two joined by " · ".
        /// </summary>
        internal static string Words(int errors, int warnings) => Plural(errors, "error") + " · " + Plural(warnings, "warning");

        /// <summary>
        /// A row's line of where its finding is: its rule, then its first subject's page, the table where the page holds
        /// several, the row as a person reads its key, and the column; each part the finding does not name is left out.
        /// </summary>
        internal string Place(Finding finding)
        {
            var parts = new List<string> { finding.RuleId };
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

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _findings.Changed -= OnChanged;
        }

        // Raised on the window's dispatcher (IFindingsView.Changed).
        private void OnChanged(object sender, FindingsChanged change)
        {
            if (_disposed) return;
            Count();
            _context.Redraw();
        }

        // The tab's count and the item's words and tone, from the set. Before the first run nothing has been checked: the
        // tab has no count and the item says the check is under way.
        private void Count()
        {
            FindingSet set = _findings.Current;
            if (set.InputFingerprint == null)
            {
                Tab.Count = null;
                Item.Text = CheckingText;
                Item.Tone = StatusTone.Neutral;
                return;
            }
            int errors = set.Count(Severity.Error), warnings = set.Count(Severity.Warning);
            Tab.Count = errors + warnings == 0 ? (int?)null : errors + warnings;
            if (MockLook.CountInfo)
            {
                // MOCK: Q3 B, Info counted, named as Supabase's linter names its (LintPageTabs.tsx@86c813ec:41).
                int info = set.Count(Severity.Info);
                Tab.Count = errors + warnings + info == 0 ? (int?)null : errors + warnings + info;
                Item.Text = Words(errors, warnings) + " · " + Plural(info, "suggestion");
                Item.Tone = errors > 0 ? StatusTone.Error : warnings > 0 ? StatusTone.Warning : info > 0 ? StatusTone.Info : StatusTone.Neutral;
                return;
            }
            if (set.ChecksFailed && !MockLook.NoFailedLine)
            {
                Item.Text = ChecksFailedText;
                Item.Tone = errors > 0 ? StatusTone.Error : StatusTone.Warning;
                return;
            }
            Item.Text = Words(errors, warnings);
            Item.Tone = errors > 0 ? StatusTone.Error : warnings > 0 ? StatusTone.Warning : StatusTone.Neutral;
        }

        // Choosing a row opens the page of its finding's first subject.
        private void GoTo(Finding finding)
        {
            string tableId, key, header;
            if (finding.Subjects.Count == 0 || !TableEntities.TryRead(finding.Subjects[0], out tableId, out key, out header)) return;
            string page = _pageOf(tableId);
            if (page != null) _context.ShowPage(page);
        }

        private static string Plural(int count, string word) =>
            count.ToString(CultureInfo.CurrentCulture) + " " + (count == 1 ? word : word + "s");
    }
}
