using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui.results;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.rebarx.ui
{
    /// <summary>The words, destinations and status of RebarX's issues, shared by the windows (#2519).</summary>
    internal sealed class RebarXIssues
    {
        private readonly Func<IReadOnlyList<string>> _notRead;
        private readonly Func<bool> _cageHasNoType;

        private readonly Func<string, bool> _hasPage;

        internal RebarXIssues(Func<IReadOnlyList<string>> notRead = null, Func<bool> cageHasNoType = null,
                              Func<string, bool> hasPage = null)
        {
            _hasPage = hasPage ?? (_ => true);
            _notRead = notRead ?? (() => new string[0]);
            _cageHasNoType = cageHasNoType ?? (() => false);
        }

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

        /// <summary>What the list says when going to a finding's place threw: what went wrong, then what to do.</summary>
        internal const string GoToFailedText = "The issue's place couldn't be opened. Open its page from the sidebar.";

        internal FindingsListOptions Options(Action checkAgain, IModuleLog log, Func<bool> tablesRead = null) =>
            new FindingsListOptions(CanGoTo, ListFailedText, ListFailedNoneText, checkAgain, log, tablesRead, ListWords,
                                    finding => new[] { IfItStands(finding) }, NothingFoundText);

        // A "Not drawn" line looks for an error first, then a missing size, then the type's cover.
        internal static IEnumerable<Func<Finding, bool>> WhatStops(string mark)
        {
            yield return finding => RebarXFindings.StopsDrawingOf(finding, mark);
            yield return finding => RebarXFindings.IsOnASizeOf(finding, mark);
            yield return finding => RebarXFindings.IsOnTheCoverOf(finding, mark);
        }

        /// <summary>
        /// What the counts say: the Errors and the Warnings (#1438 Q3), each "N errors" as Supabase's linter tabs count
        /// (LintPageTabs.tsx@86c813ec:24-53), the two joined by " · ", a count of none left out: the window's one wording of a
        /// count (<see cref="Counts"/>, #1438 round 4). Empty where both are none.
        /// </summary>
        internal static string Words(int errors, int warnings) => Counts.ErrorsAndWarnings(errors, warnings);

        // The status item's words and tone, from the set. Before the first run nothing has been checked, and the item says the
        // check is under way.
        internal (string Text, StatusTone Tone) Count(FindingSet set, bool tablesRead)
        {
            string text;
            StatusTone tone;
            if (set.InputFingerprint == null)
            {
                // No check has started while the tables were never read (#1438 round 4).
                text = tablesRead ? CheckingText : WaitingText;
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
            return (text, tone);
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

        // Whether a row can go to its finding: its first subject names a table a page shows.
        private bool CanGoTo(Finding finding)
        {
            string tableId, key, header;
            return finding.Subjects.Count > 0 && TableEntities.TryRead(finding.Subjects[0], out tableId, out key, out header)
                   && RebarXSections.SectionOf(tableId) is string page && _hasPage(page);
        }

        // The topics are fixed for the build. A unit shares its setting's topic but has its own column.
        private static readonly Lazy<IReadOnlyList<RecordTopic>> Topics =
            new Lazy<IReadOnlyList<RecordTopic>>(RebarXSettingsTopics.Of);

        private static (RecordTopic Topic, string Column) Setting(string header)
        {
            string column = header == null ? null : RebarXTables.Settings.FindColumn(header)?.Header;
            if (column == null) return default;
            var topic = Topics.Value.FirstOrDefault(t => t.Choices?.Header == column ||
                t.Settings.Any(s => s.Row.Header == column || s.Row.UnitHeader == column));
            return topic == null ? default : (topic, column);
        }

        // A key finding can name just the row. The key need not be the first column.
        internal static EntityRef Destination(Finding finding)
        {
            var subject = finding.Subjects.FirstOrDefault();
            if ((finding.RuleId == TableRuleIds.DuplicateKey || finding.RuleId == TableRuleIds.MissingKey)
                && TableEntities.TryRead(subject, out var table, out var key, out var header) && key != null && header == null)
            {
                var column = RebarXTables.Find(table)?.KeyHeaders.FirstOrDefault();
                if (column != null) return TableEntities.Cell(table, key, column);
            }
            return subject;
        }

        internal static PagePlace SettingDestination(Finding finding)
        {
            if (!TableEntities.TryRead(finding.Subjects.FirstOrDefault(), out var table, out _, out var header)
                || table != RebarXTables.Settings.TableId) return null;
            var setting = Setting(header);
            return setting.Column == null ? PagePlace.Of(RebarXPages.SettingsPage)
                : PagePlace.Of(RebarXPages.SettingsPage, TableEntities.Column(table, setting.Column));
        }

        internal static string SettingAction(Finding finding)
        {
            var place = SettingDestination(finding);
            if (place == null) return null;
            return place.Entity.IsEmpty ? "Open Settings" : "Go to setting";
        }

        internal static string WarningNote(RebarXRead read)
        {
            int count = read?.TurnedOff ?? 0;
            if (count == 0) return null;
            return count == 1 ? "1 warning is turned off in Settings."
                : FormattableString.Invariant($"{count} warnings are turned off in Settings.");
        }

        /// <summary>
        /// A row's line of where its finding is: its rule where the title does not begin with it, then its first subject's
        /// page, the table where the page holds several, the row as a person reads its key, and the column; each part the
        /// finding does not name is left out.
        /// </summary>
        internal static string Place(Finding finding)
        {
            var parts = new List<string>();
            string rule = RuleShown(finding);
            if (rule != null) parts.Add(rule);
            string tableId, key, header;
            if (finding.Subjects.Count > 0 && TableEntities.TryRead(finding.Subjects[0], out tableId, out key, out header))
            {
                string page = RebarXSections.SectionOf(tableId);
                if (tableId == RebarXTables.Settings.TableId)
                {
                    var setting = Setting(header);
                    string title = RebarXPages.Of(RebarXPages.SettingsPage).Title;
                    if (setting.Topic == null) return title;
                    string place = title + " · " + setting.Topic.Title;
                    return setting.Topic.Choices == null ? place + " · " + setting.Column : place;
                }
                if (page != null) parts.Add(RebarXPages.Of(page)?.Title);
                parts.Add(RebarXPages.CaptionOf(tableId));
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
                    if (string.Equals(RebarXSections.SectionOf(tableId ?? string.Empty), RebarXPages.CagePage, StringComparison.Ordinal))
                    {
                        string types = RebarXPages.Of(RebarXPages.PileTypesPage).Title;
                        return (row ?? "The row") + " isn't shown: its type is blank or not in " + types
                               + ". Give it a type from " + types + ", then choose the issue again.";
                    }
                    return (row ?? "The row") + " isn't shown in " + table + ".";
                default:
                    // Cage shows its empty state in place of its zones while Pile types holds no type (CageZones.CageHasNoType):
                    // a zone row has no view to go to until a type is added (#1438 round 3).
                    if (_cageHasNoType() && string.Equals(RebarXSections.SectionOf(tableId ?? string.Empty), RebarXPages.CagePage, StringComparison.Ordinal))
                        return RebarXPages.Of(RebarXPages.CagePage).Title + " shows its zones once " + RebarXPages.Of(RebarXPages.PileTypesPage).Title
                               + " holds a type. Add one, then choose the issue again.";
                    // The page opened but holds no view of the table, for a reason nothing here knows.
                    return "The list couldn't open " + table + " at the issue. Open its page from the sidebar.";
            }
        }

        // The one table by its name, "Rings not checked", or how many there are.
        private static string NotChecked(IReadOnlyList<string> tableIds) =>
            (tableIds.Count == 1 ? TableName(tableIds[0]) : tableIds.Count + " tables") + " not checked";

        // The list's words where nothing was found but the checks ran without a table (#1823): the status item's, then where to
        // look, as that page says why. Null where every table was read.
        private string NothingFoundText()
        {
            IReadOnlyList<string> tables = _notRead();
            if (tables == null || tables.Count == 0) return null;
            bool pagesSayWhy = tables.All(PageSaysWhy);
            if (tables.Count > 1) return "Not checked: " + string.Join(", ", tables.Select(TableName)) + "." + (pagesSayWhy ? " Each table's page says why." : string.Empty);
            return NotChecked(tables) + "." + (pagesSayWhy ? " The " + RebarXPages.Of(RebarXSections.SectionOf(tables[0]))?.Title + " page says why." : string.Empty);
        }

        // A table no page shows has none to say it, and Cage shows its empty state in place of its tables while there is no type.
        private bool PageSaysWhy(string tableId)
        {
            string page = RebarXSections.SectionOf(tableId);
            return page != null && _hasPage(page) && !(_cageHasNoType() && string.Equals(page, RebarXPages.CagePage, StringComparison.Ordinal));
        }

        // A table as the words name it: its caption on its page, else its page's title.
        private static string TableName(string tableId)
        {
            if (tableId == null) return "the table";
            string caption = RebarXPages.CaptionOf(tableId);
            if (!string.IsNullOrWhiteSpace(caption)) return caption;
            string page = RebarXSections.SectionOf(tableId);
            return page == null ? tableId : RebarXPages.Of(page)?.Title;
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
