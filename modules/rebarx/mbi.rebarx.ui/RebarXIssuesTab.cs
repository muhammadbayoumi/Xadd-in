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
using mbi.rebarx.core;
using mbi.rebarx.ui.results;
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
        internal const string TabId = "rebarx.issues";
        internal const string TabTitle = "Issues";

        /// <summary>
        /// The status item's words before the first run, when nothing has been checked yet: what is happening
        /// (copywriting.mdx@86c813ec:174-184), ending in concept v26's ellipsis ("Copy zones from…", v26.html:501), as
        /// ruling 6 gives the content v26's voice (#1644 -7973764542; #1438 round 8, from the UI lane's read).
        /// </summary>
        internal const string CheckingText = "Checking for issues…";

        /// <summary>
        /// The status item's words while the tables were never read, so no check has started: at the open Excel refused every
        /// read. What is happening, in the writing guide's form for a wait (copywriting.mdx@86c813ec:174-184); the list says why
        /// (<see cref="UnreadText"/>), and the item says <see cref="CheckingText"/> once the tables are read (#1438 round 4).
        /// </summary>
        internal const string WaitingText = "Waiting to read the tables…";

        /// <summary>The status item's words once checked, where nothing is an Error or a Warning (#1438 round 4).</summary>
        internal const string NoErrorsText = "No errors or warnings";

        /// <summary>
        /// The status item's words while RebarX's checks gave nothing (<see cref="FindingSet.ChecksFailed"/>): the counts would
        /// be the tables' own only, so the item says the issue checks failed, in the Error tone of Supabase's failed state
        /// (AdvisorPanelBody.tsx@86c813ec:73-83). "Issue" keeps it from reading as Calculate's failure.
        /// </summary>
        internal const string ChecksFailedText = "Issue checks failed";

        /// <summary>
        /// The list's banner while RebarX's checks gave nothing and what reading the tables found is listed under it: the
        /// tables' own checks, and each column's own check run as it is read, such as Bar sizes' V-01 (#1438 rounds 3 and 4).
        /// It lists no checks it could leave one out of, and claims nothing of what only RebarX's checks look at.
        /// </summary>
        internal const string ListFailedText = "RebarX's checks failed, so this lists only what reading the tables found.";

        /// <summary>The list's banner while RebarX's checks gave nothing and reading the tables found nothing.</summary>
        internal const string ListFailedNoneText = "RebarX's checks failed. Reading the tables found nothing wrong.";

        /// <summary>
        /// The list's empty state: concept v26's words (v26.html:698), its grey note (`.note`, :81), which the window's shared
        /// empty state draws muted (ruling 6 as corrected, #1644 -7977237095). They take the place of Supabase's heading, "No
        /// issues detected" (EmptyAdvisor.tsx@86c813ec:24), and keep their full stop, as the window's other empty words do.
        /// </summary>
        internal const string EmptyText = "No issues.";

        /// <summary>The failed banner's button, which runs RebarX's checks again.</summary>
        internal const string CheckAgainText = "Check again";

        /// <summary>Why Check again can't be pressed: the checks it started have not answered yet.</summary>
        internal const string CheckingAgainText = "The checks are running again.";

        /// <summary>
        /// The note when the checks have not answered within the list's wait, ten seconds of its first showing with the tables
        /// read: what is happening, then what comes next. It names no failure and offers nothing to run again (#1438 round 3).
        /// </summary>
        internal const string NoAnswerText = "The checks are taking longer than 10 seconds. The list fills when they finish.";

        /// <summary>
        /// The list's words while RebarX's tables were never read, so no check has started: at the open Excel refused every read, busy
        /// or with a cell being edited, and RebarX reads them at the next change Excel reports (#1438 round 4). It says what reads
        /// them again, as the writing guide's error words do (copywriting.mdx@86c813ec:64-73; round 5, review B optional 4). A
        /// table that couldn't be read says so under its headers on its page (RebarXContent.Unread).
        /// </summary>
        internal const string UnreadText = "The checks start once the tables are read. They're read again at your next change, and a table that couldn't be read says so on its page.";

        /// <summary>The list's words in its states, which are RebarX's content (ruling 6; #1599's shell read, -7976526504, part 5).</summary>
        internal static readonly FindingsListWords ListWords =
            new FindingsListWords(EmptyText, CheckAgainText, CheckingAgainText, NoAnswerText, UnreadText);

        private readonly IShellContext _context;
        private readonly IFindingsView _findings;
        private readonly Func<string, string> _pageOf;
        private readonly Func<string, string> _titleOf;
        private readonly Func<string, string> _captionOf;
        private readonly Func<EntityRef, TableGoTo> _goTo;
        private readonly Action _checkAgain;
        private readonly Func<bool> _cageHasNoType;
        private readonly EditService _edits;
        private readonly Func<IReadOnlyList<string>> _notRead;
        private FindingsList _list;
        private bool _disposed;

        /// <param name="context">The window's context: its list, its pages, its redraw, its log.</param>
        /// <param name="findings">The findings the tab lists and counts.</param>
        /// <param name="pageOf">The page that shows a table, by the table's id, or null for none.</param>
        /// <param name="titleOf">A page's title, by its id.</param>
        /// <param name="captionOf">A table's caption on its page, by the table's id, or null where its page holds only it.</param>
        /// <param name="goTo">Goes to the cell an entity names, and says what came of it.</param>
        /// <param name="checkAgain">Runs RebarX's checks again, the list's Check again.</param>
        /// <param name="cageHasNoType">Whether Cage has no zones to go to, as while Pile types holds no type.</param>
        /// <param name="edits">The service that reads the tables, whose first read the checks wait for; null: they were read.</param>
        /// <param name="notRead">The ids of the tables the checks ran without (#1805), asked at each count; null: none.</param>
        internal RebarXIssuesTab(IShellContext context, IFindingsView findings, Func<string, string> pageOf, Func<string, string> titleOf,
                                 Func<string, string> captionOf, Func<EntityRef, TableGoTo> goTo, Action checkAgain,
                                 Func<bool> cageHasNoType = null, EditService edits = null,
                                 Func<IReadOnlyList<string>> notRead = null)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _findings = findings ?? throw new ArgumentNullException(nameof(findings));
            _pageOf = pageOf ?? throw new ArgumentNullException(nameof(pageOf));
            _titleOf = titleOf ?? throw new ArgumentNullException(nameof(titleOf));
            _captionOf = captionOf ?? throw new ArgumentNullException(nameof(captionOf));
            _goTo = goTo ?? throw new ArgumentNullException(nameof(goTo));
            _checkAgain = checkAgain;
            _cageHasNoType = cageHasNoType ?? (() => false);
            _edits = edits;
            _notRead = notRead ?? (() => new string[0]);
            if (Unread) _edits.ModelChanged += OnTablesRead;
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
            var options = new FindingsListOptions(CanGoTo, ListFailedText, ListFailedNoneText, _checkAgain, _context.Log,
                                                  _edits == null ? (Func<bool>)null : () => !Unread, ListWords,
                                                  finding => new[] { IfItStands(finding) }, NothingFoundText);
            FindingsList list = _context.CreateFindingsList(_findings, Place, options);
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
            foreach (Func<Finding, string, bool> which in new Func<Finding, string, bool>[]
                     { RebarXFindings.StopsDrawingOf, RebarXFindings.IsOnASizeOf, RebarXFindings.IsOnTheCoverOf })
            {
                if (list.MoveTo(finding => which(finding, mark))) return;
            }
        }

        /// <summary>
        /// What the counts say: the Errors and the Warnings (#1438 Q3), each "N errors" as Supabase's linter tabs count
        /// (LintPageTabs.tsx@86c813ec:24-53), the two joined by " · ", a count of none left out: the window's one wording of a
        /// count (<see cref="Counts"/>, #1438 round 4). Empty where both are none.
        /// </summary>
        internal static string Words(int errors, int warnings) => Counts.ErrorsAndWarnings(errors, warnings);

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

        /// <summary>What a row says of an Error left as it is: concept v26's words (v26.html:663).</summary>
        internal const string StopsOutputsText = "Stops the outputs it feeds";

        /// <summary>What a row says of an Error of bars that run into each other (#1839): the session's words, as v26 has none.</summary>
        internal const string StopsDrawingsText = "Stops the type's drawings";

        /// <summary>What a row says of an Error on a value that no output is made from: the session's words, as v26 has none.</summary>
        internal const string StopsNothingText = "Stops no output";

        /// <summary>What a row says of a Warning left as it is: concept v26's words (v26.html:663).</summary>
        internal const string ReportedText = "Reported; the outputs are still made";

        /// <summary>What a row says of an Info: concept v26's words (v26.html:663).</summary>
        internal const string ForInformationText = "For information";

        /// <summary>
        /// What happens if a finding stands, the last line of its row: the owner's note 6 on concept v26 (v26.html:919; #1438 D8,
        /// ruled A in -7981943020), in v26's one phrase for each kind. A Warning's says every output is still made, so one of a
        /// rule that can leave something out, or replace a value, gives null: its own words say which (#1839). An Error of bars
        /// that run into each other stops the type's drawings. An Error says it stops nothing only where that is known: a value
        /// out of its range (V-01) that names no output it stops, such as Bar sizes' list. An Error of the tables' own checks says
        /// nothing, so null: it never names an output (TableFindings), and only sometimes stops one. A lap typed as text is read
        /// as blank and the schedule is made with the lap a blank gives (#1599's gate).
        /// </summary>
        internal static string IfItStands(Finding finding)
        {
            if (finding.Severity == Severity.Warning) return SayTheirOwn.Contains(finding.RuleId) ? null : ReportedText;
            if (finding.Severity == Severity.Info) return ForInformationText;
            if (finding.RuleId != null && TablesOwnRules.Contains(finding.RuleId)) return null;
            if (RebarXFindings.IsCollision(finding)) return StopsDrawingsText;
            return finding.Blocks.Count == 0 && string.Equals(finding.RuleId, PileRules.ValueImpossible, StringComparison.Ordinal)
                ? StopsNothingText
                : StopsOutputsText;
        }

        // The rules whose Warning can leave something out, or takes another value in place of the one typed.
        private static readonly HashSet<string> SayTheirOwn = new HashSet<string>(StringComparer.Ordinal)
        {
            PileRules.ValueImpossible, PileRules.TypeWithoutMark, PileRules.TypeMarkRepeated, PileRules.UnknownType,
            PileRules.ZonesDoNotCover, PileRules.NoZones, PileRules.NoRoom, PileRules.LapTooLong, PileRules.CageShorterThanDiameter,
            PileRules.BarsContinue, PileRules.EmptyRingZone, PileRules.TransverseAboveToe, PileRules.SpiralPitchRounded, PileRules.EmptySpiralZone,
        };

        /// <summary>
        /// A row's line of where its finding is: its rule where the title does not begin with it, then its first subject's
        /// page, the table where the page holds several, the row as a person reads its key, and the column; each part the
        /// finding does not name is left out.
        /// </summary>
        internal string Place(Finding finding)
        {
            var parts = new List<string>();
            string rule = RuleShown(finding);
            if (rule != null) parts.Add(rule);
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
                    // The grid's edit could not end: its value is refused (TableView.GoTo).
                    return "The value being typed in " + table + " isn't accepted. Correct it or press Esc, then choose the issue again.";
                case TableGoTo.Gone:
                    return (row ?? "The row") + " is no longer in " + table + ".";
                case TableGoTo.Hidden:
                    // Cage shows one type's zones at a time, and goes to a zone row by showing its type (RebarXContent.GoTo):
                    // a row it still hides has a type that is blank, or not one of Pile types'.
                    if (string.Equals(_pageOf(tableId ?? string.Empty), RebarXContent.CagePage, StringComparison.Ordinal))
                    {
                        string types = _titleOf(RebarXContent.PileTypesPage);
                        return (row ?? "The row") + " isn't shown: its type is blank or not in " + types
                               + ". Give it a type from " + types + ", then choose the issue again.";
                    }
                    return (row ?? "The row") + " isn't shown in " + table + ".";
                default:
                    // Cage shows its empty state in place of its zones while Pile types holds no type (RebarXContent.CageHasNoType):
                    // a zone row has no view to go to until a type is added (#1438 round 3).
                    if (_cageHasNoType() && string.Equals(_pageOf(tableId ?? string.Empty), RebarXContent.CagePage, StringComparison.Ordinal))
                        return _titleOf(RebarXContent.CagePage) + " shows its zones once " + _titleOf(RebarXContent.PileTypesPage)
                               + " holds a type. Add one, then choose the issue again.";
                    // The page opened but holds no view of the table, for a reason nothing here knows.
                    return "The list couldn't open " + table + " at the issue. Open its page from the sidebar.";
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

        // The status item's words and tone, from the set. Before the first run nothing has been checked, and the item says the
        // check is under way. Whether either changed.
        private bool Count()
        {
            string text;
            StatusTone tone;
            FindingSet set = _findings.Current;
            if (set.InputFingerprint == null)
            {
                // No check has started while the tables were never read (#1438 round 4).
                text = Unread ? WaitingText : CheckingText;
                tone = StatusTone.Neutral;
            }
            else
            {
                int errors = set.Count(Severity.Error), warnings = set.Count(Severity.Warning);
                if (set.ChecksFailed)
                {
                    text = ChecksFailedText;
                    tone = StatusTone.Error;
                }
                else if (errors == 0 && warnings == 0 && _notRead() is IReadOnlyList<string> notRead && notRead.Count > 0)
                {
                    // Nothing was found, but the checks ran without a table, which its own page says (#1805): the words name it, with
                    // no sign, as concept v26 gives a workbook with no RebarX tables its quiet dot (v26.html:406).
                    text = NotChecked(notRead);
                    tone = StatusTone.Neutral;
                }
                else
                {
                    string words = Words(errors, warnings);
                    text = words.Length > 0 ? words : NoErrorsText;
                    // Nothing found is good news, as concept v26's status dot says in its good colour (v26.html:362; IS-35, FR-X20).
                    // The owner gave every green mark a check sign (D11, #1438 -7982205608), which the window draws for this tone in
                    // the pack's green (#1683).
                    tone = errors > 0 ? StatusTone.Error : warnings > 0 ? StatusTone.Warning : StatusTone.Success;
                }
            }
            bool changed = !string.Equals(Item.Text, text, StringComparison.Ordinal) || Item.Tone != tone;
            Item.Text = text;
            Item.Tone = tone;
            return changed;
        }

        /// <summary>What the list says when going to a finding's place threw: what went wrong, then what to do.</summary>
        internal const string GoToFailedText = "The issue's place couldn't be opened. Open its page from the sidebar.";

        // Whether a row can go to its finding: its first subject names a table a page shows.
        private static bool CanGoTo(Finding finding) => finding.Subjects.Count > 0 && RebarXContent.CanGoTo(finding.Subjects[0]);

        // Choosing a row goes to its finding's first subject; where it cannot, the list says why.
        private void GoTo(FindingsList list, Finding finding)
        {
            if (finding.Subjects.Count == 0) return;
            string words;
            try
            {
                words = WordsOf(_goTo(finding.Subjects[0]), finding);
            }
            catch (Exception ex)
            {
                // Logged and said, never lost (#1438 round 2).
                _context.Log?.Error("The Issues tab could not go to a finding's place.", ex);
                words = GoToFailedText;
            }
            if (words != null) list.Say(words);
        }

        // The one table by its name, "Rings not checked", or how many there are.
        private string NotChecked(IReadOnlyList<string> tableIds) =>
            (tableIds.Count == 1 ? TableName(tableIds[0]) : tableIds.Count + " tables") + " not checked";

        // The list's words where nothing was found but the checks ran without a table (#1823): the status item's, then where to
        // look, as that page says why. Null where every table was read.
        private string NothingFoundText()
        {
            IReadOnlyList<string> tables = _notRead();
            if (tables == null || tables.Count == 0) return null;
            bool pagesSayWhy = tables.All(PageSaysWhy);
            if (tables.Count > 1) return "Not checked: " + string.Join(", ", tables.Select(TableName)) + "." + (pagesSayWhy ? " Each table's page says why." : string.Empty);
            return NotChecked(tables) + "." + (pagesSayWhy ? " The " + _titleOf(_pageOf(tables[0])) + " page says why." : string.Empty);
        }

        // A table no page shows has none to say it, and Cage shows its empty state in place of its tables while there is no type.
        private bool PageSaysWhy(string tableId)
        {
            string page = _pageOf(tableId);
            return page != null && !(_cageHasNoType() && string.Equals(page, RebarXContent.CagePage, StringComparison.Ordinal));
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
        // The ids of the tables' own checks (TableRuleIds) name nothing a person can look up, as "table.missing-key": a row
        // of theirs names no rule. Supabase's row line names the entity, never the lint's id (AdvisorPanel.utils.ts@86c813ec:
        // 133-139). Read from the class, so an id added there is left out here too.
        private static readonly HashSet<string> TablesOwnRules = new HashSet<string>(
            typeof(TableRuleIds).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()),
            StringComparer.Ordinal);

        /// <summary>
        /// The rule a row's place line names, or null: a module's rule where the title does not begin with it; never an id of
        /// the tables' own checks (<see cref="TableRuleIds"/>).
        /// </summary>
        internal static string RuleShown(Finding finding) =>
            string.IsNullOrEmpty(finding.RuleId) || StartsWithRule(finding) || TablesOwnRules.Contains(finding.RuleId) ? null : finding.RuleId;

        private static bool StartsWithRule(Finding finding) =>
            !string.IsNullOrEmpty(finding.RuleId) && finding.Title != null
            && finding.Title.StartsWith(finding.RuleId + " ", StringComparison.Ordinal);
    }
}
