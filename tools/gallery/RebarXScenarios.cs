using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.core;
using mbiXaddin.PlatformBridge;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>
    /// RebarX's window, R4 step 1 (#310): the shipped WindowView mounted as ShellHost mounts it, holding RebarX's own content
    /// (<see cref="RebarXContent"/>), which reads the gallery's sample tables and makes each page's tables through the
    /// window. Each page of the tree in Clay light and Clay dark (Cage's three zone tables under their headings), the first
    /// open of a workbook without RebarX's tables, and a page whose table the workbook does not hold. A page other than
    /// the first is opened by selecting its row, which the tree takes as a pick (PageTree.OnAfterSelect). The "data" states
    /// are the window as the user has it in Excel (#1357 part 2): RebarX given the host's store over the tables in memory,
    /// so its pages take data (each table's Add, the «*» row, the ×), and given the add-in's hashing, so the Drawing tab
    /// draws the tables read; each page with the samples, Pile types and Cage in a workbook just given its tables, and the
    /// Drawing tab open, on its drawings and on Sheet 2. Bar schedule (#1097) shows the schedule Calculate writes for the
    /// samples, read-only in the "data" states too, and says so where the workbook holds none, as before the first Calculate.
    /// </summary>
    public static class RebarXScenarios
    {
        public const string Surface = "RebarX";

        private static readonly ScenarioSize[] Sizes = { ScenarioSize.Logical(1100, 640) };

        // The workbook the data states' store holds the tables of.
        private static readonly mbi.platform.modules.WorkbookRef Workbook = new mbi.platform.modules.WorkbookRef("gallery-1", "Piles.xlsx");

        private static readonly string[] Pages =
        {
            RebarXContent.PileTypesPage, RebarXContent.CagePage, RebarXContent.PilesPage, RebarXContent.PileCapsPage, RebarXContent.SchedulePage,
            RebarXContent.SettingsPage,
        };

        // The moment of the samples' Calculate: fixed, so the schedule's pictures are the same from run to run (#1097).
        private static readonly DateTimeOffset Calculated = new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);

        // Settings as its record (#1022) at the window's smallest size too, where the sections are narrowest. Project specs,
        // the last section, is pictured scrolled into view (settings-end): a window tall enough to show it whole is taller
        // than the capture desktop, and 1000 and 900 both came out blank (#1054's gate).
        private static readonly ScenarioSize[] SettingsSizes =
        {
            ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(WindowSizes.SidebarHiddenUpTo, 480),
        };

        // The box beside the code (#1556) at the window's default size and its smallest (WindowSizes), where its row is still
        // in the picture (#1556's design review, 3).
        private static readonly ScenarioSize[] BoxSizes =
        {
            ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight),
        };

        public static IEnumerable<Scenario> All()
        {
            foreach (var pack in new[] { ("clay-light", PackRegistry.ClayLight), ("clay-dark", PackRegistry.ClayDark) })
            {
                WindowTheme theme = WindowTheme.From(pack.Item2);
                foreach (string page in Pages)
                    yield return Make(pack.Item1 + "-" + page, () => Open(theme, Samples(all: true)), page);
                foreach (string page in Pages)
                    yield return Make(pack.Item1 + "-data-" + page, () => OpenTakingData(theme, newWorkbook: false), page);
                foreach (string page in new[] { RebarXContent.PileTypesPage, RebarXContent.CagePage })
                    yield return Make(pack.Item1 + "-data-new-" + page, () => OpenTakingData(theme, newWorkbook: true), page);
                yield return Make(pack.Item1 + "-data-drawing", () => OpenTakingData(theme, newWorkbook: false), RebarXContent.PileTypesPage, after: OpenDrawing);
                yield return Make(pack.Item1 + "-data-sheet-2", () => OpenTakingData(theme, newWorkbook: false), RebarXContent.PileTypesPage, after: ShowSheet);
                // The box beside the code (#1556), as the host shows it: ticked, cleared, blank (ticked by its fallback), a
                // value that is neither (Windows' mixed box, the row says why), the workbook read-only (Windows' disabled
                // box), and the box current with the keyboard's focus.
                yield return Make(pack.Item1 + "-data-settings-box-ticked", () => OpenTakingData(theme, newWorkbook: false), RebarXContent.SettingsPage, BoxSizes);
                yield return Make(pack.Item1 + "-data-settings-box-cleared", () => OpenTakingData(theme, newWorkbook: false, box: CellValue.FromBoolean(false)), RebarXContent.SettingsPage, BoxSizes);
                yield return Make(pack.Item1 + "-data-settings-box-blank", () => OpenTakingData(theme, newWorkbook: false, box: CellValue.Empty), RebarXContent.SettingsPage, BoxSizes);
                yield return Make(pack.Item1 + "-data-settings-box-wrong", () => OpenTakingData(theme, newWorkbook: false, box: CellValue.FromText("Yes")), RebarXContent.SettingsPage, BoxSizes);
                yield return Make(pack.Item1 + "-data-settings-box-readonly", () => OpenTakingData(theme, newWorkbook: false), RebarXContent.SettingsPage, BoxSizes, after: ReadOnlyBox);
                yield return Make(pack.Item1 + "-data-settings-box-focused", () => OpenTakingData(theme, newWorkbook: false), RebarXContent.SettingsPage, BoxSizes, after: FocusBox);
                yield return Make(pack.Item1 + "-settings-sizes", () => Open(theme, Samples(all: true)), RebarXContent.SettingsPage, SettingsSizes);
                yield return Make(pack.Item1 + "-settings-missing", () => Open(theme, Samples(all: true, settings: false)), RebarXContent.SettingsPage);
                // #1022's review: the states with no picture yet. Every option blank, each in italics as the choice RebarX
                // takes; a choice no option lists and a blank stock length, each coloured and listed above the sections;
                // and the read in progress, the values as the skeleton.
                yield return Make(pack.Item1 + "-settings-blank-options", () => Open(theme, Samples(all: true, settingsRows: SettingsWith(blankOptions: true))), RebarXContent.SettingsPage);
                yield return Make(pack.Item1 + "-settings-problems", () => Open(theme, Samples(all: true, settingsRows: SettingsWith(blankOptions: false))), RebarXContent.SettingsPage);
                yield return Make(pack.Item1 + "-settings-loading", () => Open(theme, Samples(all: true)), RebarXContent.SettingsPage, after: Loading);
                yield return Make(pack.Item1 + "-settings-end", () => Open(theme, Samples(all: true)), RebarXContent.SettingsPage, after: ToEnd);
                yield return Make(pack.Item1 + "-no-element", () => Open(theme, Samples(all: false, none: true)), null);
                yield return Make(pack.Item1 + "-pile-caps-missing", () => Open(theme, Samples(all: false)), RebarXContent.PileCapsPage);
                // Bar schedule before the first Calculate: the workbook holds no RebarX_BBS (#1097).
                yield return Make(pack.Item1 + "-schedule-missing", () => Open(theme, Samples(all: true, bbs: false)), RebarXContent.SchedulePage);
                // The owner's finding (#1027): the RebarX row selected by the keyboard, with focus cues shown, over the open
                // Start page; it takes the window's focus ring, never Windows' highlight.
                yield return new Scenario(Surface, pack.Item1 + "-rebarx-row-focused", Sizes, ShowMode.Modeless,
                    () => Open(theme, Samples(all: false, none: true)), form => form.Visible, Markers, form => FocusRow(form, RebarXContent.GroupId));
                // The Issues tab (#1438): the samples' findings, RebarX's checks run as the host runs them; before their first
                // run; and when they fail, so only the tables' own findings are shown.
                foreach (Scenario issues in Issues(pack.Item1, theme)) yield return issues;
            }
            // MOCK ONLY (#1438 stage 4, never merges): the Issues tab's own states in Mint and the contrast theme.
            foreach (var other in new[]
                     {
                         ("mint-light", WindowTheme.From(PackRegistry.SupabaseLight)), ("mint-dark", WindowTheme.From(PackRegistry.SupabaseDark)),
                         ("contrast", WindowTheme.Contrast()),
                     })
                foreach (Scenario issues in Issues(other.Item1, other.Item2).Where(s => (!s.State.Contains("-q") || s.State.EndsWith("-q2c") || s.State.EndsWith("-q2d") || s.State.EndsWith("-q6b"))
                                                                                       && !s.State.Contains("marked")))
                    yield return issues;
        }

        // The Issues tab's states at the window's working size and at its smallest (#1438). Each is settled once the
        // checks' run it waits for has been shown: the list holds its rows, and the tab and the status line their counts.
        private static IEnumerable<Scenario> Issues(string pack, WindowTheme theme)
        {
            ScenarioSize[] sizes = { ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight) };
            yield return new Scenario(Surface, pack + "-issues", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-empty", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, stock: 20000), Checks.Run), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-long", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, runsEndInOneZone: true), Checks.Run), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-checking", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Never), form => form.Visible, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-failed", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Fail), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-failed-none", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, stock: 20000), Checks.Fail), Checked, Markers, OpenIssues);
            // MOCK ONLY (#1438 stage 5 round 2, never merges): a press and what it leaves, the limit, the longest count.
            yield return new Scenario(Surface, pack + "-issues-press", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run), AfterChecked(PressFirst), Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-press-expanded", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run), AfterChecked(PressFirst), Markers, form => { OpenIssues(form); Expand(form); });
            yield return new Scenario(Surface, pack + "-issues-gone", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.GoToResult = (int)TableGoTo.Gone), AfterChecked(PressFirst), Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-many", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 300), Checks.Run), Settled(Checked), Measured, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-counts", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 24, typesWithoutZones: 12), Checks.Run), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-today-failed", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Fail, () => MockLook.NoFailedLine = true), Checked, Markers, OpenIssues);
            // MOCK ONLY (#1438 stage 5 round 2's asks, never merges): the tables' own problems under failed checks, in every look.
            yield return new Scenario(Surface, pack + "-issues-failed-values", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: true, blankMarks: 2), Checks.Fail), Checked, Markers, OpenIssues);
            // MOCK ONLY (#1438 round 4, A optional 7): a row under the pointer, as the grid draws its hot row, in every pack.
            yield return new Scenario(Surface, pack + "-issues-hover", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run), AfterChecked(form => Hover(form, "P-05")), Markers, OpenIssues);
            if (pack == "clay-light")
            {
                // What a press says when it can't go, the longest at the smallest size (RebarXIssuesTab.WordsOf).
                yield return new Scenario(Surface, pack + "-issues-note-edit", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.GoToResult = (int)TableGoTo.EditOpen), AfterChecked(PressFirst), Markers, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-note-hidden", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: false, runsEndInOneZone: true), Checks.Run, () => MockLook.GoToResult = (int)TableGoTo.Hidden),
                    AfterChecked(form => PressWhere(form, OnCage)), Markers, OpenIssues);
                // The same words from a real edit: a type its zones use deleted from Pile types, so they get V-04 and Cage
                // can't show them; and every type deleted, so Cage shows Pile types in place of its zones (round 4, B optional 7).
                yield return new Scenario(Surface, pack + "-issues-note-hidden-real", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run),
                    Then(AfterChange(form => { }, DeleteTypes("P3")), form => PressWhere(form, f => OnCage(f) && f.RuleId == "V-04")), Markers, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-cage-note", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run),
                    Then(AfterChange(form => { }, DeleteTypes()), form => PressWhere(form, OnCage)), Markers, OpenIssues);
                // A row with a blank key: the press goes to the first such row (TableView.GoTo).
                yield return new Scenario(Surface, pack + "-issues-press-keyless", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: true, blankMarks: 2), Checks.Run), AfterChecked(form => PressWhere(form, Keyless)), Markers, OpenIssues);
                // The checks never answer: the list's wait ends (FindingsList.AnswerWaitMs, drawn sooner).
                yield return new Scenario(Surface, pack + "-issues-no-answer", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Never, () => MockLook.AnswerWaitMs = 400), NoAnswer, Markers, OpenIssues);
                // The note's ×, from the keyboard: Space on it closes the note, and the focus goes on (round 4, A M1 and B M1).
                yield return new Scenario(Surface, pack + "-issues-keys-no-answer-x", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Never, () => MockLook.AnswerWaitMs = 400),
                    Walk(NoAnswer, FocusClose, Key("Space", Keys.Space), Key("Tab", Keys.Tab)), Markers, OpenIssues);
                // Excel refused every read at the open: no check has started (round 4, B S1).
                yield return new Scenario(Surface, pack + "-issues-never-read", sizes, ShowMode.Modeless,
                    () => OpenNeverRead(theme, IssueTables()), form => form.Visible && Descendants(form).OfType<FindingsList>().Any(l => l.WaitsForTables),
                    Markers, OpenIssues);
                // Over a thousand: the tab's four-digit count, and the fill's time in MBI_MOCK_LOG.
                yield return new Scenario(Surface, pack + "-issues-thousand", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 1000), Checks.Run), Settled(Checked), Measured, OpenIssues);
                // The cost with the tab open: an edit's whole run, the list's fill inside it, in MBI_MOCK_LOG (round 3, B S4).
                yield return new Scenario(Surface, pack + "-issues-many-edit", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 300), Checks.Run), Settled(AfterChange(form => { }, FixShortPile)), Measured, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-thousand-edit", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 1000), Checks.Run), Settled(AfterChange(form => { }, FixShortPile)), Measured, OpenIssues);
                // The rows measured again at a new width: the pane widened by its Expand (round 4, B S2).
                // Round 6 (B should 2): a set that takes a thousand rows away with the tab open, one that brings them back, and a
                // DPI change at a thousand rows: each fill's time, its way in and the measuring after, in MBI_MOCK_LOG.
                yield return new Scenario(Surface, pack + "-issues-thousand-cut", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 1000), Checks.Run), Settled(AfterChange(form => { }, P1Cage(9000))), Measured, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-thousand-grow", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, WithP1Cage(CheckedTables(issues: true, shortPiles: 1000), 9000), Checks.Run), Settled(AfterChange(form => { }, P1Cage(18000))), Measured, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-thousand-dpi", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 1000), Checks.Run), Settled(AfterChecked(Dpi144)), Measured, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-thousand-wide", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 1000), Checks.Run), Settled(AfterChecked(Expand)), Measured, OpenIssues);
                // Q5 B's fill over a thousand: the grid sizes each row itself (round 4, B optional 6).
                yield return new Scenario(Surface, pack + "-issues-thousand-native", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 1000), Checks.Run, () => MockLook.Native = true), Settled(Checked), Measured, OpenIssues);
                // The keys, as a person presses them: each posted to the focused control, the focus logged after each, the
                // cues shown first as a key press shows them (round 3, B S10). A picture where a key moves the focus.
                yield return new Scenario(Surface, pack + "-issues-keys", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run),
                    Walk(form => FocusIssue(form, "P-05"), Key("Down", Keys.Down), Key("Up", Keys.Up), Key("End", Keys.End), Key("Home", Keys.Home),
                         Key("a letter", Keys.P), Key("Tab", Keys.Tab), Key("Shift+Tab", Keys.Tab, shift: true)),
                    WindowMarker, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-keys-shift-tab", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run), Walk(form => FocusIssue(form, "P-05"), Key("Shift+Tab", Keys.Tab, shift: true)),
                    Markers, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-keys-enter", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run), Walk(form => FocusIssue(form, "P-05"), Key("Enter", Keys.Enter)), Markers, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-keys-space", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run), Walk(form => FocusIssue(form, "P-05"), Key("Space", Keys.Space)), Markers, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-keys-check-again", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Fail), Walk(FocusCheckAgain, Key("Space", Keys.Space)), Markers, OpenIssues);
                // A live tick: a row focused, then the tables fixed in Excel; the count goes 3 -> 1, and 2 -> 0.
                yield return new Scenario(Surface, pack + "-issues-tick", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run), AfterChecked(form => FocusIssue(form, "P-05")), Markers, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-tick-fixed", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run), AfterChange(form => FocusIssue(form, "P-05"), FixShortPile), Markers, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-tick-none", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, CheckedTables(issues: true, zonelessType: false, stock: 20000), Checks.Run), AfterChange(form => FocusIssue(form, "P-05"), FixShortPile),
                    Markers, OpenIssues);
                // The status line with Drawing's "Saved <file>." beside the Issues item (round 2, B11).
                yield return new Scenario(Surface, pack + "-issues-saved", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run), AfterChecked(ShowSaved), Markers, OpenIssues);
            }
            // MOCK ONLY (#1438's options, never merges).
            yield return new Scenario(Surface, pack + "-issues-q1b", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.Truncate = true), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-q1b-detail", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, runsEndInOneZone: true), Checks.Run, () => MockLook.Truncate = MockLook.Detail = true),
                Checked, Markers, OpenIssues);
            // Q1 C logs its table's width once settled (round 9).
            yield return new Scenario(Surface, pack + "-issues-q1c", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.TableRows = true),
                AfterChecked(form => Descendants(form).OfType<FindingsList>().First().MockLogTable()), Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-q1c-wide", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.TableRows = true),
                AfterChecked(form => Descendants(form).OfType<FindingsList>().First().MockLogTable()), Markers, form => { OpenIssues(form); Expand(form); });
            // Q2, round 9's order: A no count, B the sign (the list itself), C Fluent's InfoBadge, D Supabase's words.
            yield return new Scenario(Surface, pack + "-issues-q2a", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.NoCount = true), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-q2c", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.Pill = true), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-q2d", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.CountWords = true), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-q4b", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.PlainTitles = true), Checked, Markers, OpenIssues);
            // D8 B: the kind's phrase in the sign's tooltip, open on the first row (round 8; the owner's note 6, IS-15/-20;
            // named by what it shows, round 9).
            yield return new Scenario(Surface, pack + "-issues-d8-tip", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run),
                AfterChecked(form => Descendants(form).OfType<FindingsList>().First().MockShowSignTip()), Markers, OpenIssues);
            // D8 A in Q1 A's rows: concept v26's phrase on every row (round 8; the owner's note 6, IS-15/-20; round 9).
            yield return new Scenario(Surface, pack + "-issues-d8-line", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.EffectLine = true), Checked, Markers, OpenIssues);
            // D8 A at an Error that stops no output: the project's minimum clear spacing typed out of its range, a V-01 on
            // Settings that blocks nothing (Issues.cs:122-125, PileScheduleBuilder.cs:129-130), so the line says "Stops no
            // output" (round 9: the phrase drawn where it shows, review A optional 2).
            yield return new Scenario(Surface, pack + "-issues-d8-none", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: true, minClearSpacing: 1500), Checks.Run, () => MockLook.EffectLine = true),
                Checked, Markers, OpenIssues);
            // D9 A in Q1 A's rows: D8 A's line, then the rule's source as v26 writes it (round 8, review B should 5).
            yield return new Scenario(Surface, pack + "-issues-d9-source", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.EffectLine = MockLook.SourceLine = true), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-q3b", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.CountInfo = true), Checked, Markers, OpenIssues);
            // Q3 B's longest status: two-digit counts with Info (round 2, A10).
            yield return new Scenario(Surface, pack + "-issues-q3b-counts", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: true, shortPiles: 24, typesWithoutZones: 12), Checks.Run, () => MockLook.CountInfo = true),
                Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-native", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.Native = true), Checked, Markers, OpenIssues);
            // Q5 B's kept selection with the list's focus on its row, the marks by Ink's test (round 3, A S7), and the focus cues
            // shown, as a key press shows them: the grid's own focus rectangle (round 4, A S1).
            yield return new Scenario(Surface, pack + "-issues-native-focused", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.Native = true),
                AfterChecked(form => { FocusIssue(form, "Z-02"); ShowCues(form); }), WindowMarker, OpenIssues);
            // Q6 B: Windows' progress bar while the checks run (round 4, A M2).
            yield return new Scenario(Surface, pack + "-issues-q6b", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Never, () => MockLook.Marquee = true), form => form.Visible, Markers, OpenIssues);
            // Q6 C, round 9: the Advisor panel's three bars, the list's own loading look until round 8.
            yield return new Scenario(Surface, pack + "-issues-q6c", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Never, () => MockLook.AdvisorBars = true), form => form.Visible, Markers, OpenIssues);
            // D11, round 9: the status line's mark at none, Fluent's success colour (A), v26's green (B), Clay's info sign (C).
            yield return new Scenario(Surface, pack + "-issues-d11a", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, stock: 20000), Checks.Run, () => MockLook.SuccessMark = 1), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-d11b", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, stock: 20000), Checks.Run, () => MockLook.SuccessMark = 2), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-d11c", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, stock: 20000), Checks.Run, () => MockLook.SuccessMark = 3), Checked, Markers, OpenIssues);
            // Q3 C: errors alone mark the tab; the counts are logged, so the page can say which state holds warnings only (round 3).
            yield return new Scenario(Surface, pack + "-issues-q3c", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.ErrorsOnly = true), Checked, Counted, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-q3c-fixed", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run, () => MockLook.ErrorsOnly = true), AfterChange(form => { }, FixShortPile), Counted, OpenIssues);
            // D3 A with Warnings alone: the status's Warning sign, amber, and "2 warnings", where v26's dot is red for any
            // finding (v26.html:362; IS-35, the UI lane's v26 delta #1599 -7978295356; round 9).
            yield return new Scenario(Surface, pack + "-issues-warnings", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: true, zonelessType: false, stock: 20000), Checks.Run), Checked, Counted, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-q3c-stock", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: true, zonelessType: false, stock: 20000), Checks.Run, () => MockLook.ErrorsOnly = true),
                Checked, Counted, OpenIssues);
            // The focused row's ring in the contrast theme, before and after a fix (round 3, A M2).
            if (pack == "contrast")
            {
                yield return new Scenario(Surface, pack + "-issues-tick", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run), AfterChecked(form => FocusIssue(form, "P-05")), Markers, OpenIssues);
                yield return new Scenario(Surface, pack + "-issues-tick-fixed", sizes, ShowMode.Modeless,
                    () => OpenChecked(theme, IssueTables(), Checks.Run), AfterChange(form => FocusIssue(form, "P-05"), FixShortPile), Markers, OpenIssues);
            }
            // MOCK ONLY (#1438 stage 4): the reference sheet's numbered markers, in Clay light.
            if (pack != "clay-light") yield break;
            yield return new Scenario(Surface, pack + "-issues-marked", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run), Checked, IssueMarkers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-empty-marked", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, stock: 20000), Checks.Run), Checked, IssueMarkers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-checking-marked", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Never), form => form.Visible, IssueMarkers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-failed-marked", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Fail), Checked, IssueMarkers, OpenIssues);
        }

        // MOCK ONLY (#1438 stage 4): the tab with its count, the status item, and the list's parts.
        private static IEnumerable<Marker> IssueMarkers(Form form)
        {
            foreach (Control part in Descendants(form))
            {
                if (part is ToolStrip strip && strip.Visible)
                {
                    foreach (ToolStripItem item in strip.Items)
                    {
                        if (!item.Visible || item.Bounds.Width == 0) continue;
                        if (item.Text == "Issues")
                            yield return new Marker(item.GetType().Name == "TabButton" ? "The Issues tab, its count drawn as the sidebar's sign"
                                : "The pane's header: the open tab's name", strip, () => item.Bounds);
                        if (item.Tag is StatusItem status && status.Id == "rebarx.issues")
                            yield return new Marker("The status item: " + item.Text, strip, () => item.Bounds);
                    }
                }
                if (part is FindingsList list)
                    foreach (var p in list.MockParts()) yield return new Marker(p.Item1, p.Item2, p.Item3);
            }
        }

        // MOCK ONLY (#1438 round 2): settled once the checks have run and the press has been answered; the press is made
        // on the first poll that finds the checks done, and the state settles on the next, after its redraw.
        private static Func<Form, bool> AfterChecked(Action<Form> press)
        {
            var pressed = new ConditionalWeakTable<Form, object>();
            return form =>
            {
                if (!Checked(form)) return false;
                object mark;
                if (pressed.TryGetValue(form, out mark)) return true;
                pressed.Add(form, new object());
                press(form);
                return false;
            };
        }

        // MOCK ONLY: presses the list's first row that goes to a cell, as a person would.
        private static void PressFirst(Form form)
        {
            FindingsList list = Descendants(form).OfType<FindingsList>().FirstOrDefault();
            Finding first = list?.Shown.FirstOrDefault(f => list.GoesTo(f.Key));
            if (first == null) throw new InvalidOperationException("The list has no row that goes to a cell.");
            list.Choose(first.Key);
        }

        // MOCK ONLY: presses the list's first row that goes to a cell and matches, as a person would.
        private static void PressWhere(Form form, Func<Finding, bool> match)
        {
            FindingsList list = Descendants(form).OfType<FindingsList>().FirstOrDefault();
            Finding first = list?.Shown.FirstOrDefault(f => list.GoesTo(f.Key) && match(f));
            if (first == null) throw new InvalidOperationException("The list has no such row that goes to a cell.");
            // MOCK ONLY: the press is timed in all, its page's opening and the cell's selection included (round 6, review B
            // should 1); RebarXContent.GoTo logs its parts.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            list.Choose(first.Key);
            MockLook.Log("the press on " + first.RuleId + " took " + clock.Elapsed.TotalMilliseconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                         + " ms in all");
        }

        private static bool OnCage(Finding finding)
        {
            string tableId, key, header;
            return finding.Subjects.Count > 0 && mbi.platform.TableEntities.TryRead(finding.Subjects[0], out tableId, out key, out header)
                   && (tableId == RebarXTables.LongitudinalZones.TableId || tableId == RebarXTables.SpiralZones.TableId);
        }

        private static bool Keyless(Finding finding)
        {
            string tableId, key, header;
            return finding.Subjects.Count > 0 && mbi.platform.TableEntities.TryRead(finding.Subjects[0], out tableId, out key, out header) && key == string.Empty;
        }

        // MOCK ONLY: the list's row of that rule chosen with the keyboard's focus on it, as Tab and the arrows leave it.
        private static void FocusIssue(Form form, string ruleId)
        {
            FindingsList list = Descendants(form).OfType<FindingsList>().First();
            int index = list.Shown.ToList().FindIndex(f => f.RuleId == ruleId);
            if (index < 0) throw new InvalidOperationException("The list has no " + ruleId + " row.");
            DataGridView grid = Descendants(list).OfType<DataGridView>().First();
            DataGridViewColumn column = grid.Columns.Cast<DataGridViewColumn>().First(c => c.Visible);
            grid.CurrentCell = grid.Rows[index].Cells[column.Index];
            grid.Focus();
            LogFocus(form, "before the change");
        }

        // MOCK ONLY: the list's first row that matches, focused as Tab and the arrows leave it.
        private static void FocusWhere(Form form, Func<FindingsList, Finding, bool> match)
        {
            FindingsList list = Descendants(form).OfType<FindingsList>().First();
            int index = list.Shown.ToList().FindIndex(f => match(list, f));
            if (index < 0) throw new InvalidOperationException("The list has no such row.");
            DataGridView grid = Descendants(list).OfType<DataGridView>().First();
            DataGridViewColumn column = grid.Columns.Cast<DataGridViewColumn>().First(c => c.Visible);
            grid.CurrentCell = grid.Rows[index].Cells[column.Index];
            grid.Focus();
        }

        // MOCK ONLY: the failed banner's Check again, focused as Tab leaves it.
        private static void FocusCheckAgain(Form form)
        {
            FindingsList list = Descendants(form).OfType<FindingsList>().First();
            Button again = Descendants(list).OfType<Button>().FirstOrDefault(b => b.Visible && b.Enabled);
            if (again == null) throw new InvalidOperationException("The list has no button to press.");
            again.Focus();
        }

        private static Tuple<string, Keys, bool> Key(string name, Keys key, bool shift = false) => Tuple.Create(name, key, shift);

        // MOCK ONLY: a walk of keys. The cues are shown first (WM_CHANGEUISTATE to the form, as a key press shows them); then
        // each key is posted to the focused control as Windows posts a press, so the message loop routes it as it would a
        // person's, with Shift held in the thread's key state for that key alone; the focus is logged after each.
        private static Func<Form, bool> Walk(Action<Form> start, params Tuple<string, Keys, bool>[] keys) => Walk(Checked, start, keys);

        // The walk starts once `ready` holds; a key may change what `ready` tests, as Space on the note's × does.
        private static Func<Form, bool> Walk(Func<Form, bool> ready, Action<Form> start, params Tuple<string, Keys, bool>[] keys)
        {
            var at = new ConditionalWeakTable<Form, StrongBox<int>>();
            return form =>
            {
                StrongBox<int> step;
                if (!at.TryGetValue(form, out step))
                {
                    if (!ready(form)) return false;
                    step = new StrongBox<int>(0);
                    at.Add(form, step);
                    start(form);
                    SendMessage(form.Handle, 0x0127, (IntPtr)((1 << 16) | 2), IntPtr.Zero);
                    LogFocus(form, "before the keys");
                    Post(form, keys[0]);
                    return false;
                }
                ReleaseShift();
                LogFocus(form, "after " + keys[step.Value].Item1);
                step.Value++;
                if (step.Value >= keys.Length) return true;
                Post(form, keys[step.Value]);
                return false;
            };
        }

        private static void Post(Form form, Tuple<string, Keys, bool> key)
        {
            Control focused = Descendants(form).FirstOrDefault(c => c.Focused) ?? form;
            if (key.Item3)
            {
                var state = new byte[256];
                GetKeyboardState(state);
                state[(int)Keys.ShiftKey] = 0x80;
                SetKeyboardState(state);
            }
            PostMessage(focused.Handle, 0x0100, (IntPtr)(int)key.Item2, (IntPtr)1);
            PostMessage(focused.Handle, 0x0101, (IntPtr)(int)key.Item2, (IntPtr)unchecked((int)0xC0000001));
        }

        private static void ReleaseShift()
        {
            var state = new byte[256];
            GetKeyboardState(state);
            if ((state[(int)Keys.ShiftKey] & 0x80) == 0) return;
            state[(int)Keys.ShiftKey] = 0;
            SetKeyboardState(state);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetKeyboardState(byte[] state);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetKeyboardState(byte[] state);

        // MOCK ONLY: the set's counts by kind and the tab's count, written where MBI_MOCK_LOG names, then the usual markers.
        private static IEnumerable<Marker> Counted(Form form)
        {
            string log = Environment.GetEnvironmentVariable("MBI_MOCK_LOG");
            RebarXContent content;
            if (!string.IsNullOrEmpty(log) && Contents.TryGetValue(form, out content))
            {
                FindingSet set = content.Findings.Current;
                // The tab's button is the platform's own (TabButton, internal): its sign is read as a test reads it.
                const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                ToolStripItem tab = Descendants(form).OfType<ToolStrip>().SelectMany(s => s.Items.Cast<ToolStripItem>())
                    .FirstOrDefault(b => b.Name == RebarXIssuesTab.TabId && b.GetType().GetProperty("Sign", Any) != null);
                object sign = tab?.GetType().GetProperty("Sign", Any).GetValue(tab);
                System.IO.File.AppendAllText(log, form.Text + ": errors " + set.Count(Severity.Error) + ", warnings " + set.Count(Severity.Warning)
                                                  + ", info " + set.Count(Severity.Info) + "; the tab's sign: " + (sign as string ?? "none")
                                                  + "; its name: " + (tab?.AccessibleName ?? "?") + "\r\n");
            }
            return Markers(form);
        }

        // MOCK ONLY: where the keyboard's focus is, as text: Windows hides focus cues until a key is pressed, which a
        // capture never does, so the ring is not drawn (#1438 round 3).
        private static void LogFocus(Form form, string when)
        {
            string log = Environment.GetEnvironmentVariable("MBI_MOCK_LOG");
            if (string.IsNullOrEmpty(log)) return;
            FindingsList list = Descendants(form).OfType<FindingsList>().FirstOrDefault();
            DataGridView grid = list == null ? null : Descendants(list).OfType<DataGridView>().FirstOrDefault();
            Control focused = Descendants(form).FirstOrDefault(c => c.Focused);
            string row = grid?.CurrentCell == null || list == null ? "none" : grid.CurrentCell.RowIndex + " (" + list.Shown[grid.CurrentCell.RowIndex].RuleId + ")";
            System.IO.File.AppendAllText(log, form.Text + ", " + when + ": focus on " + (focused == null ? "nothing" : focused.GetType().Name + " '" + focused.Name + "'")
                                              + "; the list holds it: " + (list?.ContainsFocus ?? false) + "; the grid's current row: " + row
                                              + "; rows: " + (list?.Shown.Count ?? 0) + "\r\n");
        }

        // MOCK ONLY: once checked, does `before`, then changes the tables as an edit in Excel would and reads them again (the
        // gallery's store does not watch, so the reload stands in for live follow); settled once the next run is shown.
        private static Func<Form, bool> AfterChange(Action<Form> before, Action<InMemoryTableStore> change)
        {
            var started = new ConditionalWeakTable<Form, string>();
            return form =>
            {
                if (!Checked(form)) return false;
                RebarXContent content;
                Contents.TryGetValue(form, out content);
                string was;
                if (!started.TryGetValue(form, out was))
                {
                    before(form);
                    started.Add(form, content.Findings.Current.InputFingerprint);
                    InMemoryTableStore tables;
                    Stores.TryGetValue(form, out tables);
                    // MOCK ONLY (#1438 round 6): the edit and the edit service's reload are timed, as they run on the window's
                    // thread between two of the list's ticks.
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    change(tables);
                    double changed = clock.Elapsed.TotalMilliseconds;
                    var edits = (EditService)typeof(RebarXContent).GetField("_edits", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(content);
                    edits.Reload();
                    MockLook.Log(form.Text + ": the edit took " + changed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                                 + " ms in the store, and the edit service's reload " + (clock.Elapsed.TotalMilliseconds - changed).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                                 + " ms, in one task on the window's thread");
                    return false;
                }
                if (string.Equals(content.Findings.Current.InputFingerprint, was, StringComparison.Ordinal)) return false;
                LogFocus(form, "after the change");
                return true;
            };
        }

        // Pile A-03 given the toe of B-01, so its type's cage fits and its type's piles are one length again (no P-05, no P-07).
        // MOCK ONLY (#1438 round 6, B should 2): P1's cage length, so its thousand short piles fit it (9,000 mm) or not (18,000).
        private static Action<InMemoryTableStore> P1Cage(double mm) => tables =>
            tables.SetCell(RebarXTables.PileTypes.TableId, TableSheetLayout.HeaderRow + 1, RebarXTables.PileTypes.Columns[3].Header, CellValue.FromNumber(mm));

        private static InMemoryTableStore WithP1Cage(InMemoryTableStore tables, double mm)
        {
            P1Cage(mm)(tables);
            return tables;
        }

        // MOCK ONLY (#1438 round 6, B should 2): the list's DPI changed to 144, as a move to a 150 % screen changes it: its fonts
        // and every height go, and it is filled again.
        private static void Dpi144(Form form)
        {
            const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            foreach (FindingsList list in Descendants(form).OfType<FindingsList>())
                typeof(FindingsList).GetMethod("ApplyDpi", Own).Invoke(list, new object[] { 144 });
        }

        // MOCK ONLY (#1438 round 6): the result, once every issue list in the form stands at its rows' heights at its width:
        // the measuring runs a slice a tick of the grid's timer. The table and native looks size their own rows.
        private static Func<Form, bool> Settled(Func<Form, bool> result) => form => result(form) && ListsSettled(form);

        private static bool ListsSettled(Form form)
        {
            if (MockLook.TableRows || MockLook.Native) return true;
            const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            foreach (FindingsList list in Descendants(form).OfType<FindingsList>())
            {
                object grid = typeof(FindingsList).GetProperty("Grid", Own).GetValue(list);
                if (!(bool)grid.GetType().GetProperty("Settled", Own).GetValue(grid)) return false;
            }
            return true;
        }

        private static void FixShortPile(InMemoryTableStore tables) =>
            tables.SetCell(RebarXTables.Piles.TableId, TableSheetLayout.HeaderRow + 3, RebarXTables.Piles.Columns[5].Header, CellValue.FromNumber(-16.60));

        // MOCK ONLY: Drawing's "Saved <file>." as a save leaves it, with the file name its Save dialog offers for P1.
        private static void ShowSaved(Form form)
        {
            RebarXContent content;
            Contents.TryGetValue(form, out content);
            const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            object drawing = typeof(RebarXContent).GetField("_drawing", Own).GetValue(content);
            string file = (string)drawing.GetType().GetMethod("FileBaseName", Own).Invoke(drawing, new object[] { "P1" }) + ".pdf";
            drawing.GetType().GetMethod("ShowSaved", Own).Invoke(drawing, new object[] { file });
        }

        // MOCK ONLY: the pane widened, as its Expand button widens it.
        private static void Expand(Form form) =>
            typeof(WindowView).GetMethod("ToggleExpand", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke((WindowView)form.Tag, null);

        // MOCK ONLY: the long list's fill time, written where MBI_MOCK_LOG names, then the usual markers.
        private static IEnumerable<Marker> Measured(Form form)
        {
            string log = Environment.GetEnvironmentVariable("MBI_MOCK_LOG");
            if (!string.IsNullOrEmpty(log))
                System.IO.File.AppendAllText(log, form.Text + ": the list's last fill drew " + MockLook.LastFillRows + " rows in "
                                                  + MockLook.LastFillMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms (it "
                                                  + MockLook.LastFillPath + "); stage 1 took "
                                                  + MockLook.LastStageOneMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms; the whole Finish "
                                                  + MockLook.LastFinishMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms ("
                                                  + MockLook.LastFinishParts + "); posted measures: "
                                                  + (MockLook.Measured.Count == 0 ? "none" : string.Join("; ", MockLook.Measured)) + "\r\n");
            return Markers(form);
        }

        // MOCK ONLY: the checks never answered, and the list's wait is over.
        private static bool NoAnswer(Form form) => form.Visible && Descendants(form).OfType<FindingsList>().Any(l => l.ShowsNoAnswer);

        // MOCK ONLY: the × of the list's note, focused as Tab leaves it (BannerClose is the platform's own).
        private static void FocusClose(Form form)
        {
            FindingsList list = Descendants(form).OfType<FindingsList>().First();
            Control close = Descendants(list).FirstOrDefault(c => c.GetType().Name == "BannerClose" && c.Visible);
            if (close == null) throw new InvalidOperationException("The list's note has no ×.");
            close.Focus();
        }

        // MOCK ONLY: the focus cues shown, as a key press shows them (WM_CHANGEUISTATE, UIS_CLEAR, UISF_HIDEFOCUS).
        private static void ShowCues(Form form) => SendMessage(form.Handle, 0x0127, (IntPtr)((1 << 16) | 2), IntPtr.Zero);

        // MOCK ONLY: the list's row of that rule drawn as the grid draws the row under the pointer (its hot row), no pointer
        // moved: a capture has none.
        private static void Hover(Form form, string ruleId)
        {
            FindingsList list = Descendants(form).OfType<FindingsList>().First();
            int index = list.Shown.ToList().FindIndex(f => f.RuleId == ruleId);
            if (index < 0) throw new InvalidOperationException("The list has no " + ruleId + " row.");
            DataGridView grid = Descendants(list).OfType<DataGridView>().First();
            grid.GetType().GetField("_hot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(grid, index);
            grid.Invalidate();
        }

        // MOCK ONLY: once `first` holds, presses as `press` does; settled on the poll after the press.
        private static Func<Form, bool> Then(Func<Form, bool> first, Action<Form> press)
        {
            var pressed = new ConditionalWeakTable<Form, object>();
            return form =>
            {
                object mark;
                if (pressed.TryGetValue(form, out mark)) return true;
                if (!first(form)) return false;
                pressed.Add(form, new object());
                press(form);
                return false;
            };
        }

        // MOCK ONLY: Pile types' rows of these types deleted, or every row where none is named, as a person deletes them.
        private static Action<InMemoryTableStore> DeleteTypes(params string[] types) => tables =>
        {
            TableSchema schema = RebarXTables.PileTypes;
            RowRef[] rows = tables.Read(schema).Snapshot.Rows.Where(r => types.Length == 0 || types.Contains(r.Key))
                                  .Select(r => new RowRef(r.Key, r.SheetRow)).ToArray();
            if (rows.Length == 0) throw new InvalidOperationException("Pile types has no such row.");
            WriteResult done = tables.DeleteRows(schema, rows);
            if (done.Outcome != WriteOutcome.Written) throw new InvalidOperationException("Pile types' rows were not deleted: " + done.Detail);
        };

        // MOCK ONLY: RebarX opened while Excel refuses every read, as it does while a cell is being edited: the tables are
        // never read, so no check starts (round 4, B S1).
        private static Form OpenNeverRead(WindowTheme theme, InMemoryTableStore tables)
        {
            MockLook.Reset();
            RebarXContent made = null;
            // Every read is refused, the content's own included, so its pages show what the product shows then: each table
            // could not be read, and no page has a count (#1438 round 5, review B optional 4).
            var refusing = new Refusing(tables);
            Form form = Open(theme, view => made = new RebarXContent(new Context(view, Checks.Run), refusing, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                                     workbook: Workbook, store: new Store(refusing)));
            Contents.Add(form, made);
            Stores.Add(form, tables);
            return form;
        }

        // MOCK ONLY: a workbook's tables, every read of which Excel refuses.
        private sealed class Refusing : ITableStore
        {
            private readonly ITableStore _tables;

            public Refusing(ITableStore tables)
            {
                _tables = tables;
            }

            public ReadResult Read(TableSchema schema) => ReadResult.Fail(WriteOutcome.Busy, "Excel is busy.");

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes) => _tables.Write(schema, writes);

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) =>
                _tables.InsertRows(schema, position, rows);

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _tables.DeleteRows(schema, rows);
        }

        private static void OpenIssues(Form form)
        {
            Pick(form, RebarXContent.PileTypesPage);
            ((WindowView)form.Tag).OpenTab(RebarXIssuesTab.TabId);
            // MOCK ONLY: the bars hold still at full colour in every picture, as the window's gallery holds the page's
            // skeleton (WindowScenarios), so no picture catches a frame of the pulse (round 6, review A optional 3).
            foreach (FindingsList list in Descendants(form).OfType<FindingsList>()) list.MockHoldPulse();
        }

        // Settled once the checks have published a run, which the tab and the status line then show (the content redraws).
        private static bool Checked(Form form)
        {
            RebarXContent content;
            return form.Visible && Contents.TryGetValue(form, out content) && content.Findings?.Current.InputFingerprint != null;
        }

        private static Scenario Make(string state, Func<Form> open, string page, ScenarioSize[] sizes = null, Action<Form> after = null) =>
            new Scenario(Surface, state, sizes ?? Sizes, ShowMode.Modeless, open, form => form.Visible, Markers, page == null ? (Action<Form>)null : form =>
            {
                Pick(form, page);
                after?.Invoke(form);
            });

        // The page's table starts a read and waits for it, as the window does while Excel answers.
        private static void Loading(Form form) => Descendants(form).OfType<TableView>().Single().BeginLoading();

        // The Drawing tab open beside the page, as Calculate opens it (#1287): a page that opens with the tab names the tab
        // the pane shows, and leaves the pane closed. The view is the window's (Open keeps it in the window's Tag).
        private static void OpenDrawing(Form form) => ((WindowView)form.Tag).OpenTab(RebarXDrawingTab.TabId);

        // The Drawing tab on Sheet 2 (#1315), as a click on its view picker chooses it (#1357 fault e: the sheet opened
        // zoomed in on its top-left in Excel).
        private static void ShowSheet(Form form)
        {
            OpenDrawing(form);
            RadioButton sheet = Descendants(form).OfType<RadioButton>().SingleOrDefault(r => r.Text == RebarXDrawingTab.SheetView)
                                ?? throw new InvalidOperationException("The Drawing tab shows no '" + RebarXDrawingTab.SheetView + "' view to choose.");
            sheet.Checked = true;
        }

        // The box beside the code (#1556), in its section's grid.
        private static DataGridViewCell BoxCell(Form form)
        {
            string header = RebarXTables.HeaderOf(PileTables.Settings, PileTables.RoundAsCode);
            return Descendants(form).OfType<DataGridView>()
                                    .Where(g => g.Columns.Contains("Column"))
                                    .SelectMany(g => g.Rows.Cast<DataGridViewRow>())
                                    .Where(r => (r.Cells["Column"].Value as string) == header)
                                    .Select(r => r.Cells["Value"]).Single();
        }

        // The box current and selected, as a click leaves it. The record's posted unselect runs first, as it does long before
        // anyone presses a key; a capture that does not reach the state fails (#1556's design review, 1). The capture desktop
        // gives no window the keyboard's focus (the form is never active there), so the picture has the selection a click
        // draws and not the focus rectangle Windows adds for the keyboard.
        private static void FocusBox(Form form)
        {
            Application.DoEvents();
            DataGridViewCell box = BoxCell(form);
            DataGridView grid = box.DataGridView;
            grid.Focus();
            grid.CurrentCell = box;
            Application.DoEvents();
            if (grid.CurrentCell != box || !box.Selected)
                throw new InvalidOperationException("The box beside the code is not current and selected.");
        }

        // The workbook read-only (#1556's design review, 5): Settings' table takes no press, and the box shows it. The table is
        // bound again to what it holds, as a read that finds the workbook read-only binds it (TableEdits.Refused). The editor
        // and the table held are the platform's own, reached by name: a rename fails the capture, not the picture.
        private static void ReadOnlyBox(Form form)
        {
            Application.DoEvents();
            TableView view = Descendants(form).OfType<TableView>().Single();
            object editor = typeof(TableView).GetProperty("Editor", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(view)
                            ?? throw new InvalidOperationException("The Settings page's table has no editor to make read-only.");
            editor.GetType().GetMethod("SetReadOnly").Invoke(editor, new object[] { "The workbook is read-only." });
            var held = typeof(TableView).GetField("_snapshot", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(view) as TableSnapshot
                       ?? throw new InvalidOperationException("The Settings page's table holds no table to bind again.");
            view.Bind(held);
            if (!BoxCell(form).ReadOnly) throw new InvalidOperationException("The box beside the code still takes a press.");
        }

        // The record scrolled to its end, so its last section, Project specs, is in the picture: the record is the one
        // scrolling panel inside the page's table view.
        private static void ToEnd(Form form)
        {
            TableView view = Descendants(form).OfType<TableView>().Single();
            ScrollableControl record = Descendants(view).OfType<ScrollableControl>().Single(c => c.AutoScroll);
            record.AutoScrollPosition = new System.Drawing.Point(0, record.DisplayRectangle.Height);
        }

        /// <summary>
        /// Settings' sample row with every option blank, or with a choice Ring distribution does not list and a blank stock
        /// length, a required value.
        /// </summary>
        private static IReadOnlyList<CellValue[]> SettingsWith(bool blankOptions)
        {
            CellValue[] row = TableEditorSamples.SettingsRows()[0].ToArray();
            IReadOnlyList<ColumnSpec> columns = RebarXTables.Settings.Columns;
            for (int i = 0; i < columns.Count; i++)
            {
                if (blankOptions && columns[i].Type == ColumnType.Choice) row[i] = CellValue.Empty;
                if (!blankOptions && columns[i].Header == RebarXTables.HeaderOf(PileTables.Settings, PileTables.RingDistribution)) row[i] = CellValue.FromText("Diagonal");
                if (!blankOptions && columns[i].Header == RebarXTables.HeaderOf(PileTables.Settings, PileTables.StockLength)) row[i] = CellValue.Empty;
            }
            return new[] { row };
        }

        // Selects the page's row in the tree, as UI Automation's Select would: the tree opens the page.
        private static void Pick(Form form, string pageId)
        {
            TreeView tree = Descendants(form).OfType<TreeView>().First();
            TreeNode[] found = tree.Nodes.Find(pageId, true);
            if (found.Length != 1) throw new InvalidOperationException("RebarX's tree has no page '" + pageId + "'.");
            // At the narrow sizes the sidebar is hidden, and a tree with no handle selects without opening the page.
            IntPtr made = tree.Handle;
            tree.SelectedNode = found[0];
        }

        // Selects a row and gives the tree the focus with its cues shown, as the keyboard leaves it (WM_UPDATEUISTATE,
        // UIS_CLEAR of UISF_HIDEFOCUS).
        private static void FocusRow(Form form, string id)
        {
            TreeView tree = Descendants(form).OfType<TreeView>().First();
            tree.Focus();
            tree.SelectedNode = tree.Nodes.Find(id, true).Single();
            SendMessage(tree.Handle, 0x0128, (IntPtr)((1 << 16) | 2), IntPtr.Zero);
            tree.Invalidate();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        /// <summary>
        /// The seven tables read from the gallery's samples, and the schedule Calculate writes for them; without
        /// <paramref name="all"/> Pile caps is missing, and with <paramref name="none"/> every table is; without
        /// <paramref name="settings"/> Settings is; <paramref name="settingsRows"/> in place of Settings' sample row; without
        /// <paramref name="bbs"/> the schedule is, as before the first Calculate.
        /// </summary>
        private static Reader Samples(bool all, bool none = false, bool settings = true, IReadOnlyList<CellValue[]> settingsRows = null,
                                      bool bbs = true)
        {
            var reader = new Reader();
            if (none) return reader;
            if (settings) reader.Add(RebarXTables.Settings, settingsRows ?? SampleRows(RebarXTables.Settings));
            foreach (TableSchema schema in new[] { RebarXTables.PileTypes, RebarXTables.LongitudinalZones, RebarXTables.SpiralZones, RebarXTables.RingZones, RebarXTables.Piles })
                reader.Add(schema, SampleRows(schema));
            if (all) reader.Add(RebarXTables.PileCaps, SampleRows(RebarXTables.PileCaps));
            if (bbs) reader.Add(BbsTable.Schema, SampleRows(BbsTable.Schema));
            return reader;
        }

        /// <summary>A table's sample rows: Settings' one row, and three pile types with their zones, piles and caps.</summary>
        private static IReadOnlyList<CellValue[]> SampleRows(TableSchema schema)
        {
            if (schema == RebarXTables.Settings) return TableEditorSamples.SettingsRows();
            if (schema == RebarXTables.PileTypes) return TableEditorSamples.PileTypesRows();
            if (schema == RebarXTables.LongitudinalZones) return TableEditorSamples.LongitudinalRows();
            // Type, No., Length, Bar, Pitch.
            if (schema == RebarXTables.SpiralZones)
                return new[] { Row("P1", 1, 3000, 12, 100), Row("P1", 2, 15000, 12, 150), Row("P2", 1, 14000, 10, 150), Row("P3", 1, 10000, 10, 200) };
            // Type, No., Length, Bar, Spacing.
            if (schema == RebarXTables.RingZones) return new[] { Row("P1", 1, 18000, 20, 2000), Row("P2", 1, 14000, 16, 2000) };
            if (schema == RebarXTables.Piles) return TableEditorSamples.PilesRows();
            // Cap, Thickness.
            if (schema == RebarXTables.PileCaps) return new[] { Row("PC1", 1500), Row("PC2", 1200) };
            if (schema == BbsTable.Schema) return ScheduleRows();
            return new CellValue[0][];
        }

        /// <summary>
        /// RebarX_BBS's rows as Calculate writes them for the samples (#1097): the schedule's table of the set
        /// <see cref="RebarXBbs.Of"/> makes from the seven sample tables, at <see cref="Calculated"/>.
        /// </summary>
        private static IReadOnlyList<CellValue[]> ScheduleRows()
        {
            IEnumerable<TableSnapshot> tables = RebarXTables.BbsTables.Select(t => TableEditorSamples.Read(t, SampleRows(t)));
            PileInput input = PileInput.Read(new WorkbookSnapshot(tables, 1, TableEditorSamples.Hasher.Instance));
            ResultSheetSet set = RebarXBbs.Of(BbsSchedule.Of(input), Calculated, Workbook.DisplayName);
            ResultTable table = set.Sheets.SelectMany(s => s.Blocks).Select(b => b.Table).Single(t => t != null && t.Name == BbsSchedule.TableName);
            return table.Rows.Select(row => row.ToArray()).ToArray();
        }

        /// <summary>
        /// Every one of RebarX's tables in memory, as the host holds them in Excel: with the samples' rows and the schedule
        /// Calculate writes for them, or with <paramref name="newWorkbook"/> as Choose element › Pile leaves a workbook, each
        /// input table empty, Settings in its starting row, and no schedule, as Calculate has not run in it.
        /// </summary>
        private static InMemoryTableStore Tables(bool newWorkbook, CellValue? box = null)
        {
            var tables = new InMemoryTableStore(TableEditorSamples.Hasher.Instance);
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            foreach (TableSchema schema in RebarXTables.All)
            {
                IReadOnlyList<CellValue[]> rows = !newWorkbook ? SampleRows(schema)
                    : schema == RebarXTables.Settings ? new[] { schema.Columns.Select(c => start[c.Header]).ToArray() }
                    : new CellValue[0][];
                // The Settings row's box as the state gives it (#1556).
                if (box.HasValue && schema == RebarXTables.Settings)
                {
                    int at = schema.Columns.ToList().FindIndex(c => c.Header == RebarXTables.HeaderOf(PileTables.Settings, PileTables.RoundAsCode));
                    rows = rows.Select(r => { CellValue[] copy = r.ToArray(); copy[at] = box.Value; return copy; }).ToList();
                }
                tables.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            }
            if (!newWorkbook)
            {
                TableSchema bbs = BbsTable.Schema;
                tables.Add(bbs.TableId, bbs.DefaultName, TableSheetLayout.HeaderRow, bbs.Columns.Select(c => c.Header).ToArray(), SampleRows(bbs));
            }
            return tables;
        }

        private static CellValue[] Row(params object[] cells) =>
            cells.Select(c => c is string text ? CellValue.FromText(text) : CellValue.FromNumber(Convert.ToDouble(c))).ToArray();

        private static Form Open(WindowTheme theme, Reader reader) => Open(theme, view => new RebarXContent(new Context(view), reader));

        // RebarX as the host makes it in Excel: reading and writing the tables in memory, and drawing what it reads.
        private static Form OpenTakingData(WindowTheme theme, bool newWorkbook, CellValue? box = null)
        {
            InMemoryTableStore tables = Tables(newWorkbook, box);
            return Open(theme, view => new RebarXContent(new Context(view), tables, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                         workbook: Workbook, store: new Store(tables)));
        }

        // RebarX as the host makes it in Excel with its checks (#870): the window's dispatcher, a log and a scheduler, the
        // host's (ValidationScheduler) or one whose checks never end or fail.
        private static Form OpenChecked(WindowTheme theme, InMemoryTableStore tables, Checks checks, Action look = null)
        {
            MockLook.Reset();
            look?.Invoke();
            RebarXContent made = null;
            Form form = Open(theme, view => made = new RebarXContent(new Context(view, checks), tables, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                                     workbook: Workbook, store: new Store(tables)));
            Contents.Add(form, made);
            Stores.Add(form, tables);
            return form;
        }

        private static InMemoryTableStore IssueTables() => CheckedTables(issues: true);

        /// <summary>
        /// The samples with every pile long enough for its type's cage and bottom cover, so RebarX's checks find nothing
        /// (P-05 holds cage + bottom cover against cut-off − toe); with <paramref name="issues"/>, one of each kind besides:
        /// pile A-03 cut short (P-05 and, as P2's piles then differ in length, P-07: two Warnings), and a type P4 with no
        /// zones (Z-02, an Error) and a typed pile count of 0 (P-03, an Info).
        /// </summary>
        /// <param name="stock">A stock length in place of the samples', so long that no run laps (no K-04 to K-06).</param>
        /// <param name="runsEndInOneZone">
        /// P1's zones as #1447's test of two runs that end in one zone (IssueWordsTests), the lower bars running up at the size
        /// change: the longest words a finding has.
        /// </param>
        private static InMemoryTableStore CheckedTables(bool issues, double? stock = null, bool runsEndInOneZone = false,
                                                        int shortPiles = 0, int typesWithoutZones = 0, int blankMarks = 0, bool zonelessType = true,
                                                        double? minClearSpacing = null)
        {
            var piles = new List<CellValue[]>
            {
                PileRow("A-01", "P1", 512340.20, 2731118.45, -2.50, -20.60),
                PileRow("A-02", "P1", 512343.80, 2731118.45, -2.50, -20.60),
                PileRow("A-03", "P2", 512347.40, 2731118.45, -2.50, issues ? -14.50 : -16.60),
                PileRow("B-01", "P2", 512340.20, 2731122.05, -2.50, -16.60),
                PileRow("B-02", "P3", 512343.80, 2731122.05, -3.00, -25.00),
            };
            // MOCK ONLY (#1438 round 2): more short piles (a P-05 Warning each) and more types with no zones (a Z-02 Error each).
            for (int i = 1; i <= shortPiles; i++)
                piles.Add(PileRow("C-" + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture), "P1",
                                  512350.0 + 3.6 * (i % 20), 2731130.0 + 3.6 * (i / 20), -2.50, -12.00));
            // MOCK ONLY (#1438 round 2): piles with no mark, each a problem of the table's own (a blank key) besides RebarX's P-02.
            for (int i = 0; i < blankMarks; i++)
                piles.Add(PileRow("", "P1", 512355.0 + 3.6 * i, 2731140.0, -2.50, -20.60));
            List<CellValue[]> types = SampleRows(RebarXTables.PileTypes).ToList();
            if (issues && zonelessType)
                types.Add(new[] { CellValue.FromText("P4"), CellValue.FromNumber(800), CellValue.Empty, CellValue.FromNumber(12000), CellValue.FromNumber(0), CellValue.Empty });
            for (int i = 1; i < typesWithoutZones; i++)
                types.Add(new[] { CellValue.FromText("Q" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)), CellValue.FromNumber(800), CellValue.Empty,
                                  CellValue.FromNumber(12000), CellValue.Empty, CellValue.Empty });
            IReadOnlyList<CellValue[]> zones = SampleRows(RebarXTables.LongitudinalZones);
            CellValue[] settings = SampleRows(RebarXTables.Settings).Single().ToArray();
            if (stock.HasValue) settings[SettingsColumn("Stock length")] = CellValue.FromNumber(stock.Value);
            // MOCK ONLY (#1438 round 9): the minimum clear spacing typed out of its range (0 to 1,000 mm), for D8 A's "Stops no output".
            if (minClearSpacing.HasValue)
                settings[SettingsColumn(RebarXTables.Words(PileTables.MinClearSpacing))] = CellValue.FromNumber(minClearSpacing.Value);
            if (runsEndInOneZone)
            {
                zones = new[] { Row("P1", 1, 3000, 20, 25), Row("P1", 2, 12500, 20, 20), Row("P1", 3, 2500, 10, 16) }
                    .Concat(zones.Where(z => z[0].Text != "P1")).ToList();
                settings[SettingsColumn(RebarXTables.Words(PileTables.SizeChangeLapPosition))] = CellValue.FromText(RebarXTables.Words(nameof(SizeChangeLapPosition.LowerBarsRunUp)));
            }
            var tables = new InMemoryTableStore(TableEditorSamples.Hasher.Instance);
            foreach (TableSchema schema in RebarXTables.All.Concat(new[] { BbsTable.Schema }))
                tables.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(),
                           schema == RebarXTables.PileTypes ? types : schema == RebarXTables.Piles ? piles
                           : schema == RebarXTables.LongitudinalZones ? zones : schema == RebarXTables.Settings ? new[] { settings }
                           : SampleRows(schema));
            return tables;
        }

        // Settings' column of that header; one the schema does not hold stops the state, named in capture.json.
        private static int SettingsColumn(string header)
        {
            int at = RebarXTables.Settings.Columns.ToList().FindIndex(c => c.Header == header);
            if (at < 0) throw new InvalidOperationException("Settings has no column '" + header + "'.");
            return at;
        }

        // A pile's row: mark, type, easting, northing, cut-off and toe, the rest blank (TableEditorSamples' own form).
        private static CellValue[] PileRow(string mark, string type, double easting, double northing, double cutOff, double toe)
        {
            var row = new List<CellValue> { CellValue.FromText(mark), CellValue.FromText(type), CellValue.FromNumber(easting), CellValue.FromNumber(northing),
                                            CellValue.FromNumber(cutOff), CellValue.FromNumber(toe) };
            while (row.Count < RebarXTables.Piles.Columns.Count) row.Add(CellValue.Empty);
            return row.ToArray();
        }

        // The content each checked state opened, for its settle (Checked).
        private static readonly ConditionalWeakTable<Form, RebarXContent> Contents = new ConditionalWeakTable<Form, RebarXContent>();
        private static readonly ConditionalWeakTable<Form, InMemoryTableStore> Stores = new ConditionalWeakTable<Form, InMemoryTableStore>();

        /// <summary>How a checked state's checks run: as the host runs them, never to their end, or failing.</summary>
        private enum Checks
        {
            Run,
            Never,
            Fail,
        }

        private static Form Open(WindowTheme theme, Func<WindowView, RebarXContent> make)
        {
            var owner = new Form { ShowInTaskbar = false };
            ShellWindow window = null;
            WindowView view = null;
            RebarXContent content = null;
            try
            {
                using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
                {
                    window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
                    IntPtr unused = window.Handle;
                    view = new WindowView(window, theme, NativeWindowFrameApi.Instance, NativeControlThemeApi.Instance);
                    content = make(view);
                    ShellViews.Mount(window, view, content.Content, content, Info);
                    window.Tag = view;
                }
                WindowView shown = view;
                RebarXContent held = content;
                window.Disposed += (s, e) =>
                {
                    shown.Dispose();
                    held.Dispose();
                    owner.Dispose();
                };
                return window;
            }
            catch
            {
                view?.Dispose();
                content?.Dispose();
                window?.Dispose();
                owner.Dispose();
                throw;
            }
        }

        // Q5's two states: the window's marker alone, so none lies on the pane's edge, where the focus marks are measured
        // (round 6, review A optional 1).
        private static IEnumerable<Marker> WindowMarker(Form form)
        {
            yield return new Marker("The window", form);
        }

        private static IEnumerable<Marker> Markers(Form form)
        {
            yield return new Marker("The window", form);
            foreach (Control part in Descendants(form))
            {
                if (part is TableView table)
                {
                    yield return new Marker("TableView", table);
                    foreach (Control child in table.Controls)
                    {
                        if (child is Label caption && caption.Visible) yield return new Marker("Caption " + caption.Text, caption);
                        if (table.ShowsEmpty && child.GetType().Name == "EmptyState") yield return new Marker("EmptyState under the headers", child);
                    }
                }
            }
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        /// <summary>
        /// The window's side of RebarX's content: its tables are the view's, as ShellContext makes them. A checked context
        /// (#1438) gives what the host's does for RebarX's checks: the window's dispatcher, a log, a scheduler, the view's
        /// list of findings, its tabs and pages, and a redraw of the view.
        /// </summary>
        private sealed class Context : IShellContext, IShellTabs, IShellPages, IShellFindings, IShellValidation
        {
            private readonly WindowView _view;
            private readonly Checks? _checks;

            public Context(WindowView view, Checks? checks = null)
            {
                _view = view;
                _checks = checks;
                if (checks != null)
                {
                    Dispatcher = new UiDispatcher();
                    Log = new GalleryLog();
                    Scheduler = new GalleryScheduler(checks.Value);
                }
            }

            public IWorkbookInfo Workbook => null;

            public IShellDispatcher Dispatcher { get; }

            public mbi.platform.IDialogs Dialogs => null;

            public mbi.platform.modules.IModuleLog Log { get; }

            public IValidationScheduler Scheduler { get; }

            // Only a checked context redraws: the other states' pictures stay as they were drawn before it.
            public void Redraw()
            {
                if (_checks != null) _view.Redraw(Info);
            }

            public void ShowTab(string tabId) => _view.OpenTab(tabId);

            public void ShowPage(string pageId) => _view.ShowPage(pageId);

            public FindingsList CreateFindingsList(IFindingsView findings, Func<Finding, string> place, FindingsListOptions options)
                => _view.CreateFindingsList(findings, place, options);

            public TableView CreateTable(TableSchema schema) => _view.CreateTable(schema);

            // The canvas is the view's, as ShellContext makes it: the theme's palette and the window's DPI, kept for later
            // changes of either (#1375's gate: a bare canvas drew Clay dark on Clay light's paper, at 96 DPI). Named in
            // full: a using of mbi.platform.drawing would make the file's Label (the control's) ambiguous with the scene's.
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => _view.CreateCanvas(caption);
        }

        // What the window shows of the workbook and the account, at the open and at each redraw.
        private static readonly ShellViewInfo Info = new ShellViewInfo("RebarX", null, "Piles.xlsx", WindowScenarios.FixtureAccount);

        /// <summary>
        /// The window's dispatcher: a post runs on the window's thread, after what is queued there. It posts through a control
        /// of its own, made on that thread with its handle, as the content's first run may post before the view is mounted.
        /// </summary>
        private sealed class UiDispatcher : IShellDispatcher
        {
            private readonly Control _marshal = new Control();

            public UiDispatcher()
            {
                IntPtr made = _marshal.Handle;
            }

            public bool IsUiThread => !_marshal.InvokeRequired;

            // MOCK ONLY (#1438 round 6): a posted action of 100 ms or more is logged with its method, so the waits between
            // the issue list's ticks can be named.
            public void Post(Action action) => _marshal.BeginInvoke(new Action(() =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                action();
                if (clock.ElapsedMilliseconds >= 100)
                    MockLook.Log("a posted action took " + clock.Elapsed.TotalMilliseconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                                 + " ms: " + action.Method.DeclaringType?.FullName + "." + action.Method.Name);
            }));
        }

        /// <summary>The module's log: kept in memory, as the gallery has no log file.</summary>
        private sealed class GalleryLog : mbi.platform.modules.IModuleLog
        {
            public readonly List<string> Lines = new List<string>();

            public void Info(string message) => Lines.Add("Info: " + message);

            public void Warning(string message) => Lines.Add("Warning: " + message);

            public void Error(string message, Exception exception) => Lines.Add("Error: " + message + " " + exception?.Message);
        }

        /// <summary>
        /// A validation scheduler as the host's (ValidationScheduler): a WinForms timer for the debounce, the thread pool for
        /// the module's checks, never inline. <see cref="Checks.Never"/> never ends the checks, and <see cref="Checks.Fail"/>
        /// fails them.
        /// </summary>
        private sealed class GalleryScheduler : IValidationScheduler
        {
            private readonly Checks _checks;

            public GalleryScheduler(Checks checks)
            {
                _checks = checks;
            }

            public IDisposable After(TimeSpan delay, Action action)
            {
                var timer = new Timer { Interval = Math.Max(1, (int)Math.Ceiling(delay.TotalMilliseconds)) };
                timer.Tick += (s, e) =>
                {
                    timer.Dispose();
                    action();
                };
                timer.Start();
                return timer;
            }

            public Task<T> Background<T>(Func<Task<T>> work)
            {
                if (_checks == Checks.Never) return new TaskCompletionSource<T>().Task;
                if (_checks == Checks.Fail) return Task.Run(new Func<T>(() => throw new InvalidOperationException("The gallery fails RebarX's checks.")));
                return Task.Run(work);
            }
        }

        /// <summary>
        /// The host's store over the tables in memory: what the window writes stays there, and as no one else edits them it
        /// never signals a change.
        /// </summary>
        private sealed class Store : mbi.platform.modules.IWorkbookTableStore
        {
            private readonly ITableStore _tables;

            public Store(ITableStore tables)
            {
                _tables = tables;
            }

            public ITableStore StoreFor(mbi.platform.modules.WorkbookRef workbook) => _tables;

            public IDisposable WatchChanges(mbi.platform.modules.WorkbookRef workbook, IReadOnlyList<TableSchema> schemas, Action<string> changed) => new Unwatched();

            private sealed class Unwatched : IDisposable
            {
                public void Dispose()
                {
                }
            }
        }

        /// <summary>
        /// The host's result sheets, as Excel gives them (ModuleBridge), so Calculate shows as it does there: active while
        /// the tables read are usable (#1375's gate). The gallery has no workbook to write in; a press touches no sheet.
        /// </summary>
        private sealed class Sheets : mbi.platform.modules.IResultSheets
        {
            public mbi.platform.modules.ResultSheetsWrite Write(mbi.platform.modules.WorkbookRef workbook, ResultSheetSet set,
                                                                string inputFingerprint, ResultSheetAgreements agreed) =>
                mbi.platform.modules.ResultSheetsWrite.Written(new mbi.platform.modules.WrittenResultSheet[0]);
        }

        /// <summary>The sample tables by id; a table not added is missing from the workbook.</summary>
        private sealed class Reader : ITableReader
        {
            private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);

            public void Add(TableSchema schema, IEnumerable<IReadOnlyList<CellValue>> rows) => _tables[schema.TableId] = TableEditorSamples.Read(schema, rows);

            public ReadResult Read(TableSchema schema)
            {
                TableSnapshot found;
                return _tables.TryGetValue(schema.TableId, out found) ? ReadResult.Of(found) : ReadResult.Fail(WriteOutcome.Missing, null);
            }
        }
    }
}
