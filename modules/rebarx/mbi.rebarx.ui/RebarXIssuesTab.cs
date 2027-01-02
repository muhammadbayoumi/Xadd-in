using System;
using System.Collections.Generic;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.pages;
using mbi.window.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's Issues tab (#1438; #870 part 5): the side pane's list of the findings RebarX's checks hold
    /// (<see cref="RebarXContent.Findings"/>), the window's <see cref="FindingsList"/>, after the Drawing tab in the side pane
    /// the owner chose (#870 -7918982260), whose tabs are the shell's (IS-02, #1644). Its rows are content, held to concept
    /// v26's (v26.html:648 for the tab; 695-698 and 903-908 for the rows). The tab shows its name alone, as Claude's tabs do, and
    /// its item in the status line counts the Errors and Warnings (the owner's Q2 A, #1438 -7982205608). The item is in the status
    /// line, which opens it (#870 -7918982260, Q2). Choosing a row goes to the cell of the finding's first subject
    /// (<see cref="RebarXContent.GoTo"/>), and says so in the list where the cell cannot be reached. Made only where RebarX's
    /// tables are checked: a content with no findings has no tab and no item, as a control is never drawn without its
    /// capability.
    /// </summary>
    internal sealed class RebarXIssuesTab : IDisposable
    {
        internal const string TabId = RebarXTabs.IssuesId;
        internal const string TabTitle = RebarXTabs.IssuesTitle;

        private readonly IShellContext _context;
        private readonly IFindingsView _findings;
        private readonly RebarXIssues _issues;
        private readonly Func<EntityRef, TableGoTo> _goTo;
        private readonly Action _checkAgain;
        private readonly EditService _edits;
        private FindingsList _list;
        private bool _disposed;

        /// <param name="context">The window's context: its list, its pages, its redraw, its log.</param>
        /// <param name="findings">The findings the tab lists and counts.</param>
        /// <param name="goTo">Goes to the cell an entity names, and says what came of it.</param>
        /// <param name="checkAgain">Runs RebarX's checks again, the list's Check again.</param>
        /// <param name="cageHasNoType">Whether Cage has no zones to go to, as while Pile types holds no type.</param>
        /// <param name="edits">The service that reads the tables, whose first read the checks wait for; null: they were read.</param>
        /// <param name="notRead">The ids of the tables the checks ran without (#1805), asked at each count; null: none.</param>
        internal RebarXIssuesTab(IShellContext context, IFindingsView findings, Func<EntityRef, TableGoTo> goTo, Action checkAgain,
                                 Func<bool> cageHasNoType = null, EditService edits = null,
                                 Func<IReadOnlyList<string>> notRead = null)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _findings = findings ?? throw new ArgumentNullException(nameof(findings));
            _issues = new RebarXIssues(notRead, cageHasNoType);
            _goTo = goTo ?? throw new ArgumentNullException(nameof(goTo));
            _checkAgain = checkAgain;
            _edits = edits;
            if (Unread) _edits.ModelChanged += OnTablesRead;
            Tab = new SideTab(TabId, TabTitle);
            Item = new StatusItem(TabId, RebarXIssues.CheckingText, StatusTone.Neutral, opensTab: TabId);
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
            FindingsListOptions options = _issues.Options(_checkAgain, _context.Log, _edits == null ? (Func<bool>)null : () => !Unread);
            FindingsList list = _context.CreateFindingsList(_findings, RebarXIssues.Place, options);
            if (list != null)
            {
                list.Chosen += (sender, chosen) => GoTo(list, chosen.Finding);
                _list = list;
            }
            return list;
        }

        /// <summary>
        /// Opens the tab on the first finding that leaves a pile type with no drawings, for the Drawing tab's "Not drawn" line
        /// (#1439): an Error that stops them, or else the Warning on a size nothing takes the place of (#1839). Its
        /// row is current, in view and focused, as Supabase's home opens its advisor on the item pressed
        /// (AdvisorSection.tsx@86c813ec:78-81). Where the list holds none, such as before the checks answer, the tab opens as
        /// its button opens it.
        /// </summary>
        internal void ShowWhatStops(string mark)
        {
            _context.ShowTab(TabId);
            FindingsList list = _list;
            if (list == null || list.IsDisposed) return;
            foreach (Func<Finding, bool> which in RebarXIssues.WhatStops(mark))
            {
                if (list.MoveTo(which)) return;
            }
        }

        // Whether the tables were never read, so no check has started: at the open Excel refused every read (Version 0).
        private bool Unread => _edits != null && _edits.Current.Version == 0;

        // The tables were read at last, after reads Excel refused at the open: the item says the checks run, and the list
        // waits for them (#1438 round 4). Once: the tables are never unread again.
        private void OnTablesRead(object sender, ModelChange change)
        {
            if (_disposed || Unread) return;
            _edits.ModelChanged -= OnTablesRead;
            try
            {
                if (Count()) _context.Redraw();
                FindingsList list = _list;
                if (list != null && !list.IsDisposed) list.TablesWereRead();
            }
            catch (Exception ex)
            {
                _context.Log?.Error("The Issues tab could not say the tables were read.", ex);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _findings.Changed -= OnChanged;
            if (_edits != null) _edits.ModelChanged -= OnTablesRead;
        }

        // Raised on the window's dispatcher (IFindingsView.Changed). The window is drawn again only when the
        // status item's words or tone changed; a failure here is logged rather than lost, and never stops the other handlers.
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

        // Set the status item and tell the window whether its words or tone changed.
        private bool Count()
        {
            (string text, StatusTone tone) = _issues.Count(_findings.Current, !Unread);
            bool changed = !string.Equals(Item.Text, text, StringComparison.Ordinal) || Item.Tone != tone;
            Item.Text = text;
            Item.Tone = tone;
            return changed;
        }

        // Choosing a row goes to its finding's first subject; where it cannot, the list says why.
        private void GoTo(FindingsList list, Finding finding)
        {
            if (finding.Subjects.Count == 0) return;
            string words;
            try
            {
                words = _issues.WordsOf(_goTo(RebarXIssues.Destination(finding)), finding);
            }
            catch (Exception ex)
            {
                // Logged and said, never lost (#1438 round 2).
                _context.Log?.Error("The Issues tab could not go to a finding's place.", ex);
                words = RebarXIssues.GoToFailedText;
            }
            if (words != null) list.Say(words);
        }
    }
}
