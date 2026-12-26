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
            // The narrowest page beside the tree (#1504): its numbers are whole.
            ScenarioSize.Logical(WindowSizes.SidebarHiddenUpTo + 1, 480),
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
                foreach (Scenario first in FirstPile(pack.Item1, theme)) yield return first;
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
                yield return Make(pack.Item1 + "-settings-long-text", () => Open(theme, Samples(all: true, settingsRows: SettingsLong())), RebarXContent.SettingsPage, after: ToEnd);
                // A new project's row: its blank laps' Sources name B500B's lap; then #1132's rows of Design and code.
                yield return Make(pack.Item1 + "-settings-new-project", () => Open(theme, Samples(all: true, settingsRows: SettingsNew())), RebarXContent.SettingsPage);
                yield return Make(pack.Item1 + "-settings-grades", () => Open(theme, Samples(all: true, settingsRows: SettingsNew())), RebarXContent.SettingsPage, after: ToGrades);
                // Detailing and fabrication from Stock length down: #1222's longest cage lifted.
                yield return Make(pack.Item1 + "-settings-cages", () => Open(theme, Samples(all: true, settingsRows: SettingsNew())), RebarXContent.SettingsPage, after: ToCages);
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
                yield return NoSheet2(pack.Item1, theme);
                yield return ListsTooLong(pack.Item1, theme);
            }
            // Nothing found, with the status line's green sign in Mint's own green (#1683).
            yield return NoIssues("mint-light", WindowTheme.From(PackRegistry.SupabaseLight));
            yield return NoIssues("mint-dark", WindowTheme.From(PackRegistry.SupabaseDark));
            yield return RingsMissing("mint-dark", WindowTheme.From(PackRegistry.SupabaseDark));
            yield return NoSheet2("mint-light", WindowTheme.From(PackRegistry.SupabaseLight));
            yield return NoSheet2("mint-dark", WindowTheme.From(PackRegistry.SupabaseDark));
            yield return ListsTooLong("mint-light", WindowTheme.From(PackRegistry.SupabaseLight));
            yield return ListsTooLong("mint-dark", WindowTheme.From(PackRegistry.SupabaseDark));
            foreach (Scenario scenario in TypeRowStates()) yield return scenario;
        }

        // ---- Cage's row of pile types (#1299 part c, stage 4) ----

        // The window's usual size and its smallest (WindowSizes), where the row has the least room.
        private static readonly ScenarioSize[] RowSizes =
        {
            ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight),
        };

        /// <summary>A pile type's mark longer than a choice's cap, made for this state.</summary>
        private const string LongMark = "P4-NORTH-ABUTMENT-TEMPORARY";

        /// <summary>
        /// Cage's row in each state, in Clay light and dark: three types; twelve; forty, which pass
        /// the row's two lines and scroll, with the first chosen as the open chooses it, and with the last chosen and kept in
        /// view after Recognize again; a type the drawings leave out for an error (P3 typed twice), chosen and not chosen;
        /// nothing drawn at all, as Pile caps could not be read; the chosen choice focused; a mark cut at the cap with its
        /// tooltip open; one type; P2 still chosen after Recognize again; Pile types not in the workbook,
        /// and refused, where Cage draws no row and its page's Warning says why (ruling 6); Pile types not in the workbook with
        /// the undo notice beside the Warning, after the window's first write; Pile types holding no type, where Cage's body is
        /// the table itself; a chosen type with no zones, whose tables name it; a chosen type of no pile, its count typed 0,
        /// whose mass per pile the line shows as the dash (#1378 study row 4); and the window at its smallest with the Drawing
        /// pane open, the page at its least, the line as it is and with Pile caps refused; and, at the usual size, a choice under the pointer and
        /// pressed. Three types in Mint light and dark, and in a contrast theme (simulated, as TableEditorScenarios does: this
        /// machine's SystemColors), where the choices are one group with one edge.
        /// </summary>
        private static IEnumerable<Scenario> TypeRowStates()
        {
            IReadOnlyList<CellValue[]> three = TableEditorSamples.PileTypesRows();
            IReadOnlyList<CellValue[]> repeated = three.Concat(new[] { three[2] }).ToList();
            foreach (var pack in new[] { ("clay-light", WindowTheme.From(PackRegistry.ClayLight)), ("clay-dark", WindowTheme.From(PackRegistry.ClayDark)) })
            {
                string name = pack.Item1 + "-row";
                yield return RowState(name + "-three-types", pack.Item2, three, null);
                if (pack.Item1 == "clay-light")
                    yield return RowState(name + "-parts", pack.Item2, three, null, PartMarkers, new[] { RowSizes[0] });
                yield return RowState(name + "-twelve-types", pack.Item2, ManyTypes(12), null);
                yield return RowState(name + "-forty-types", pack.Item2, ManyTypes(40), null);
                yield return RowState(name + "-forty-types-last-chosen", pack.Item2, ManyTypes(40), form =>
                {
                    Choose(form, "P40");
                    RecognizeAgain(form);
                });
                yield return RowState(name + "-error", pack.Item2, repeated, form => Choose(form, "P3"));
                yield return RowState(name + "-error-not-chosen", pack.Item2, repeated, null);
                yield return RowState(name + "-nothing-drawn", pack.Item2, three, null, refused: RebarXTables.PileCaps);
                yield return RowState(name + "-focused", pack.Item2, three, FocusChosen);
                yield return RowState(name + "-long-mark", pack.Item2, three.Concat(new[] { Marked(three[0], LongMark) }).ToList(), form => ShowTip(form, LongMark));
                yield return RowState(name + "-one-type", pack.Item2, three.Take(1).ToList(), null);
                yield return RowState(name + "-kept-after-recognize-again", pack.Item2, three, form =>
                {
                    Choose(form, "P2");
                    RecognizeAgain(form);
                });
                yield return RowState(name + "-hover", pack.Item2, three, form => ShowHot(form, "P2", false), sizes: new[] { RowSizes[0] });
                yield return RowState(name + "-pressed", pack.Item2, three, form => ShowHot(form, "P2", true), sizes: new[] { RowSizes[0] });
                yield return RowState(name + "-types-not-read", pack.Item2, null, null);
                // Refused, as Excel refuses a table while a cell in it is being edited: the Warning says so, and Recognize again
                // reads it again (#992).
                yield return RowState(name + "-types-refused", pack.Item2, three, null, refused: RebarXTables.PileTypes);
                yield return RowState(name + "-types-not-read-and-undo-notice", pack.Item2, null, TypeLength, undoNotice: true);
                yield return RowState(name + "-types-not-read-and-undo-notice-scrolled", pack.Item2, null,
                                      form => { TypeLength(form); ScrollBannersToEnd(form); }, sizes: new[] { RowSizes[1] }, undoNotice: true);
                // No type: Cage's own page, whose one button goes to Pile types (#1885).
                yield return RowState(name + "-no-types", pack.Item2, new CellValue[0][], null);
                // The page at its least, 320 DIP (WindowSizes.PageFloor): the window at its smallest with the Drawing pane open,
                // as Calculate opens it, where the line takes more lines and a refused table's reason wraps by its words (#1299
                // stage 5 round 8, reviewer 2's O3).
                yield return RowState(name + "-drawing-open", pack.Item2, three, OpenDrawing, sizes: new[] { RowSizes[1] });
                yield return RowState(name + "-drawing-open-nothing-drawn", pack.Item2, three, OpenDrawing, sizes: new[] { RowSizes[1] },
                                      refused: RebarXTables.PileCaps);
                yield return RowState(name + "-filtered-to-nothing", pack.Item2, three.Concat(new[] { Marked(three[0], "P4") }).ToList(),
                                      form => Choose(form, "P4"), noZones: new[] { "P4" });
                yield return RowState(name + "-no-piles", pack.Item2, new[] { three[0], Counted(three[1], 0), three[2] },
                                      form => Choose(form, "P2"), noPiles: new[] { "P2" });
                // P2 types 4 piles while Piles names it twice, so P-06 warns on its count. The line keeps the typed 4, upright,
                // and its mass per pile is what Calculate prints for the 2 counted (#1377 Q1 A, -7954919905; #1299 stage 5
                // round 5, reviewer 2's should fix 1).
                yield return RowState(name + "-typed-count-differs", pack.Item2, new[] { three[0], Counted(three[1], 4), three[2] },
                                      form => Choose(form, "P2"));
            }
            foreach (var pack in new[] { ("mint-light", WindowTheme.From(PackRegistry.SupabaseLight)), ("mint-dark", WindowTheme.From(PackRegistry.SupabaseDark)) })
                yield return RowState(pack.Item1 + "-row-three-types", pack.Item2, three, null);
            yield return RowState("contrast-row-three-types", WindowTheme.Contrast(), three, null);
        }

        // A state of the row: RebarX as the host makes it, with Pile types holding typeRows (null: not in the workbook), the
        // types in noZones with no zones, those in noPiles with no pile, and the table refused not read, on Cage,
        // then the step. With undoNotice, the window's first write in the workbook shows the undo notice.
        private static Scenario RowState(string state, WindowTheme theme, IReadOnlyList<CellValue[]> typeRows, Action<Form> step,
                                         Func<Form, IEnumerable<Marker>> markers = null, ScenarioSize[] sizes = null,
                                         IReadOnlyCollection<string> noZones = null, TableSchema refused = null,
                                         IReadOnlyCollection<string> noPiles = null, bool undoNotice = false) =>
            new Scenario(Surface, state, sizes ?? RowSizes, ShowMode.Modeless, () => OpenTakingData(theme, Tables(typeRows, noZones, noPiles), refused, undoNotice), form => form.Visible, markers ?? RowMarkers, form =>
            {
                Pick(form, RebarXContent.CagePage);
                step?.Invoke(form);
            });

        // The choices of Cage's row, in the row's order.
        private static IReadOnlyList<RadioButton> Choices(Form form) => TypeRowOf(form).Buttons;

        private static ChoiceRow TypeRowOf(Form form) =>
            Descendants(form).OfType<ChoiceRow>().SingleOrDefault() ?? throw new InvalidOperationException("Cage shows no row of pile types.");

        // Chooses a type as a press on its choice does: the choice checks itself, and the row tells Cage.
        private static void Choose(Form form, string mark)
        {
            ChoiceRow row = TypeRowOf(form);
            int index = row.Items.Select(i => i.Text).ToList().IndexOf(mark);
            if (index < 0) throw new InvalidOperationException("Cage's row has no choice '" + mark + "'.");
            Choices(form)[index].Checked = true;
        }

        // The window's first write, as the tests type one (RebarXEditingTests.Type): a length typed into Cage's Longitudinal
        // zones, first row, and committed as Enter commits it. The gallery's context draws nothing again by itself
        // (Context.Redraw), so the window shows another page and then Cage again, which draws the banners Cage's page holds.
        private static void TypeLength(Form form)
        {
            TableEditor grid = Descendants(form).OfType<TableEditor>().Single(g => g.Schema.TableId == PileTables.Longitudinal);
            IntPtr made = grid.Handle;
            grid.CurrentCell = grid.Rows[0].Cells[RebarXTables.HeaderOf(PileTables.Longitudinal, RebarXTables.Length)];
            if (!grid.BeginEdit(true)) throw new InvalidOperationException("Cage's Longitudinal zones would not open the editor.");
            grid.EditingControl.Text = "11000";
            grid.NotifyCurrentCellDirty(true);
            if (!grid.EndEdit()) throw new InvalidOperationException("Cage's Longitudinal zones would not take the length.");
            Pick(form, RebarXContent.PileTypesPage);
            Pick(form, RebarXContent.CagePage);
        }

        // The banner area scrolled to its end, as the mouse wheel scrolls it, once the window is shown: a panel in a window not
        // yet shown has no scroll range. The area takes at most half of the page and scrolls past it (PageArea's BannerStack,
        // round 2's R2-M1), so at the window's smallest the undo notice's Got it is under its fold until then.
        private static void ScrollBannersToEnd(Form form) => form.Shown += (sender, e) =>
        {
            Control last = Descendants(form).Last(c => c.GetType().Name == "BannerBar");
            if (!(last.Parent is ScrollableControl area) || !area.AutoScroll)
                throw new InvalidOperationException("Cage's banners do not scroll at this size.");
            area.AutoScrollPosition = new System.Drawing.Point(0, area.DisplayRectangle.Height);
            if (area.AutoScrollPosition.Y >= 0) throw new InvalidOperationException("Cage's banners did not scroll.");
        };

        // Cage's page's Recognize again, pressed as the window presses a page's action.
        private static void RecognizeAgain(Form form)
        {
            RebarXContent content;
            if (!Contents.TryGetValue(form, out content)) throw new InvalidOperationException("The window holds no RebarX content.");
            PageAction action = content.Content.Page(RebarXContent.CagePage).OtherActions.Single(a => a.Id == RebarXContent.RecognizeAgainAction);
            if (!new ButtonSlot(ButtonScope.Fixed, action.Id, null, action.Action).Press())
                throw new InvalidOperationException("Recognize again did not run.");
        }

        // The chosen choice focused with its cues shown, as Tab leaves it (WM_UPDATEUISTATE, as FocusRow), once the window is
        // shown: a control in a window not yet shown takes no focus.
        private static void FocusChosen(Form form) => form.Shown += (sender, e) =>
        {
            RadioButton chosen = Choices(form).Single(c => c.Checked);
            chosen.Focus();
            SendMessage(chosen.Handle, 0x0128, (IntPtr)((1 << 16) | 2), IntPtr.Zero);
            chosen.Invalidate();
        };

        // The mark's choice drawn as under the pointer, or pressed, once the window is shown: the hidden desktop has no pointer
        // to rest there (ChoiceRow.ShowHot).
        private static void ShowHot(Form form, string mark, bool pressed) => form.Shown += (sender, e) =>
        {
            ChoiceRow row = TypeRowOf(form);
            row.ShowHot(row.Items.Select(i => i.Text).ToList().IndexOf(mark), pressed);
        };

        // The row's own tooltip on the mark's choice, as a pointer resting there opens it, under the choice, once the window
        // is shown.
        private static void ShowTip(Form form, string mark) => form.Shown += (sender, e) =>
        {
            ChoiceRow row = TypeRowOf(form);
            row.ShowTip(row.Items.Select(i => i.Text).ToList().IndexOf(mark));
        };

        // Pile types' rows for P1 to Pn, each sized as P1's, P2's and P3's samples in turn.
        private static IReadOnlyList<CellValue[]> ManyTypes(int count)
        {
            IReadOnlyList<CellValue[]> samples = TableEditorSamples.PileTypesRows();
            return Enumerable.Range(1, count).Select(i => Marked(samples[(i - 1) % samples.Count], "P" + i)).ToList();
        }

        // A Pile types row with another mark in Type.
        private static CellValue[] Marked(CellValue[] row, string mark)
        {
            CellValue[] copy = row.ToArray();
            copy[0] = CellValue.FromText(mark);
            return copy;
        }

        // A Pile types row with its Pile count typed, the fifth column (RebarXTables.PileTypes).
        private static CellValue[] Counted(CellValue[] row, int count)
        {
            CellValue[] copy = row.ToArray();
            copy[4] = CellValue.FromNumber(count);
            return copy;
        }

        // The window and the row as a whole: an outline round each choice would hide the row's own edges. The parts states mark each part instead (PartMarkers). Each banner on the page, by its words, as
        // PageArea names its bar.
        private static IEnumerable<Marker> RowMarkers(Form form)
        {
            yield return new Marker("The window", form);
            ChoiceRow row = Descendants(form).OfType<ChoiceRow>().SingleOrDefault();
            if (row != null)
                yield return new Marker("ChoiceRow «" + row.Label + "»: its label, its choices and the chosen type's line", row);
            foreach (Control bar in Descendants(form).Where(c => c.GetType().Name == "BannerBar"))
                yield return new Marker("PageBanner «" + bar.AccessibleName + "»", bar);
        }

        // Each part of the row, for the marker sheet: the label, each choice, and the line.
        private static IEnumerable<Marker> PartMarkers(Form form)
        {
            ChoiceRow row = TypeRowOf(form);
            yield return new Marker("The label «" + row.Label + "»", row, () => row.LabelBounds);
            IReadOnlyList<RadioButton> choices = Choices(form);
            for (int i = 0; i < choices.Count; i++)
            {
                ChoiceRowItem item = row.Items[i];
                yield return new Marker("Choice " + item.Text + (choices[i].Checked ? ", chosen" : "") + (item.Error != null ? ", with the error glyph: " + item.Error : ""), choices[i]);
            }
            yield return new Marker("The chosen type's line «" + string.Concat(row.Line.Select((r, i) => (i == 0 ? "" : " \u00b7 ") + r)) + "»", row, () => row.LineBounds);
        }

        // The Issues tab's states at the window's working size and at its smallest (#1438). Each is settled once the
        // checks' run it waits for has been shown: the list holds its rows, and the tab and the status line their counts.
        private static IEnumerable<Scenario> Issues(string pack, WindowTheme theme)
        {
            ScenarioSize[] sizes = IssueSizes;
            yield return new Scenario(Surface, pack + "-issues", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run), Checked, Markers, OpenIssues);
            yield return NoIssues(pack, theme);
            // The Drawing tab with a type left out (#1439): P4's line is a link to its issue.
            yield return new Scenario(Surface, pack + "-not-drawn", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Run), Checked, Markers, form =>
                {
                    Pick(form, RebarXContent.PileTypesPage);
                    OpenDrawing(form);
                });
            yield return RingsMissing(pack, theme);
            yield return new Scenario(Surface, pack + "-issues-long", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, runsEndInOneZone: true), Checks.Run), Checked, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-checking", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Never), form => form.Visible, Markers, OpenIssues);
            yield return new Scenario(Surface, pack + "-issues-failed", sizes, ShowMode.Modeless,
                () => OpenChecked(theme, IssueTables(), Checks.Fail), Checked, Markers, OpenIssues);
        }

        // The first pile of an empty workbook (#1885): Cage with no pile type; Pile types with the first type just typed, its
        // banner leading on under the undo notice the first edit brings; and Cage on that type, the cursor in its first zone.
        private static IEnumerable<Scenario> FirstPile(string pack, WindowTheme theme)
        {
            string[] steps = { "cage", "type", "zones" };
            for (int i = 0; i < steps.Length; i++)
            {
                int last = i;
                yield return new Scenario(Surface, pack + "-first-pile-" + steps[i], IssueSizes, ShowMode.Modeless,
                    () => OpenChecked(theme, Tables(newWorkbook: true), Checks.Run, undoNotice: true), Checked, Markers, form =>
                    {
                        Pick(form, RebarXContent.CagePage);
                        if (last == 0) return;
                        // The buttons are pressed and the cells typed in once the window is shown.
                        form.Shown += (sender, e) => TypeFirstType(form, last == 2);
                    });
            }
            // The first type with its Cage length still blank (#1916): the cursor on it, with nothing red; and the row left
            // so, which is then one Error, on the Issues tab too.
            foreach (bool left in new[] { false, true })
            {
                yield return new Scenario(Surface, pack + "-first-pile-" + (left ? "left" : "typing"), IssueSizes, ShowMode.Modeless,
                    () => OpenChecked(theme, Tables(newWorkbook: true), Checks.Run, undoNotice: true), form => Found(form, left ? Severity.Error : Severity.Info),
                    Markers, form =>
                    {
                        OpenIssues(form);
                        Pick(form, RebarXContent.CagePage);
                        form.Shown += (sender, e) => TypeFirstType(form, false, whole: false, stay: !left);
                    });
            }
        }

        // The checks have run on what was typed: they found the blank cell, as an error or as information.
        private static bool Found(Form form, Severity severity) =>
            Checked(form) && Contents.TryGetValue(form, out RebarXContent content) && content.Findings.Current.Findings.Any(f => f.RuleId == TableRuleIds.MissingValue && f.Severity == severity);

        private static void TypeFirstType(Form form, bool goOn, bool whole = true, bool stay = false)
        {
            Descendants(form).OfType<Button>().Single(b => b.Visible && b.Text == RebarXWords.Of(PileTables.Types).Add).PerformClick();
            TableEditor types = Descendants(form).OfType<TableEditor>().Single(g => g.Visible && g.Schema.TableId == PileTables.Types);
            foreach ((string column, string value) in new[] { (PileTables.Type, "P1"), (PileTables.Diameter, "1200"), (PileTables.Cover, "75"), (PileTables.CageLength, "18000") }
                                                      .Take(whole ? 4 : 3))
            {
                types.CurrentCell = types.Rows[0].Cells[RebarXTables.HeaderOf(PileTables.Types, column)];
                if (!types.BeginEdit(true)) throw new InvalidOperationException("Pile types would not open the editor.");
                types.EditingControl.Text = value;
                types.NotifyCurrentCellDirty(true);
                if (!types.EndEdit()) throw new InvalidOperationException("Pile types would not take " + column + ".");
            }
            if (stay)
            {
                types.CurrentCell = types.Rows[0].Cells[RebarXTables.HeaderOf(PileTables.Types, PileTables.CageLength)];
                return;
            }
            // The first edit now uses the only «*» row. Let the table post its replacement before leaving
            // the typed row, just as the message loop does between typing and moving to the next row.
            Application.DoEvents();
            var table = (TableView)types.Parent;
            table.GoToNewRowLine();
            if (!table.CursorOnNewRowLine) throw new InvalidOperationException("Pile types did not move to the next row.");
            if (!goOn) return;
            // The content follows the new type from its message queue first, as it has when a user presses.
            Application.DoEvents();
            Descendants(form).OfType<Button>().Single(b => b.Name == RebarXWords.CageNextActionId).PerformClick();
        }

        private static ScenarioSize[] IssueSizes =>
            new[] { ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight) };

        private static Scenario NoIssues(string pack, WindowTheme theme) =>
            new Scenario(Surface, pack + "-issues-empty", IssueSizes, ShowMode.Modeless,
                () => OpenChecked(theme, CheckedTables(issues: false, stock: 20000), Checks.Run), Checked, Markers, OpenIssues);

        // Nothing found, in a workbook without the Rings table (#1805): the status line names it, with no sign.
        private static Scenario RingsMissing(string pack, WindowTheme theme) =>
            new Scenario(Surface, pack + "-issues-rings-missing", IssueSizes, ShowMode.Modeless, () =>
            {
                InMemoryTableStore tables = CheckedTables(issues: false, stock: 20000);
                tables.Remove(RebarXTables.RingZones.TableId);
                return OpenChecked(theme, tables, Checks.Run);
            }, Checked, Markers, OpenIssues);

        private static void OpenIssues(Form form)
        {
            Pick(form, RebarXContent.PileTypesPage);
            ((WindowView)form.Tag).OpenTab(RebarXIssuesTab.TabId);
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

        // Sheet 2 of a type that has none (#1748): P1 at 700 mm across, whose ring detail passes its box (#1608). The view says
        // so and why, at the window's working size and at its smallest.
        private static Scenario NoSheet2(string pack, WindowTheme theme) =>
            Make(pack + "-no-sheet-2", () =>
            {
                List<CellValue[]> types = TableEditorSamples.PileTypesRows().Select(r => r.ToArray()).ToList();
                types[0][1] = CellValue.FromNumber(700);
                return OpenTakingData(theme, Tables(types));
            }, RebarXContent.PileTypesPage, BoxSizes, after: ShowSheet);

        // Sheet 2 stopped by 100 references and 100 lines of project notes (#1776 item 1): its longest sentence, which names both.
        private static Scenario ListsTooLong(string pack, WindowTheme theme) =>
            Make(pack + "-lists-too-long", () =>
            {
                InMemoryTableStore tables = Tables(newWorkbook: false);
                TableSchema references = RebarXTables.References;
                tables.Remove(references.TableId);
                tables.Add(references.TableId, references.DefaultName, TableSheetLayout.HeaderRow, references.Columns.Select(c => c.Header).ToArray(),
                           Enumerable.Range(1, 100).Select(i => Row("GENERAL ARRANGEMENT", "GA-" + i)).ToList());
                tables.SetCell(RebarXTables.Settings.TableId, TableSheetLayout.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.Notes),
                               CellValue.FromText(string.Join("\n", Enumerable.Range(1, 100).Select(i => "Note " + i))));
                return OpenTakingData(theme, tables);
            }, RebarXContent.PileTypesPage, BoxSizes, after: ShowSheet);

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

        // Settings' row as creation writes it.
        private static IReadOnlyList<CellValue[]> SettingsNew()
        {
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            return new[] { RebarXTables.Settings.Columns.Select(c => start[c.Header]).ToArray() };
        }

        // Concrete grade is the first of #1132's rows.
        private static void ToGrades(Form form) => ToRow(form, "Design and code", PileTables.ConcreteGrade);

        private static void ToCages(Form form) => ToRow(form, "Detailing and fabrication", PileTables.StockLength);

        // Scrolls Settings' record until the column's row is its top row.
        private static void ToRow(Form form, string section, string column)
        {
            TableView view = Descendants(form).OfType<TableView>().Single();
            ScrollableControl record = Descendants(view).OfType<ScrollableControl>().Single(c => c.AutoScroll);
            DataGridView grid = Descendants(view).OfType<DataGridView>().Single(g => g.AccessibleName == section);
            string header = RebarXTables.HeaderOf(PileTables.Settings, column);
            int row = grid.Rows.Cast<DataGridViewRow>().Single(r => (string)r.Cells["Column"].Value == header).Index;
            // Summed, as Windows gives no rectangle for a row out of sight.
            int above = grid.ColumnHeadersHeight + grid.Rows.Cast<DataGridViewRow>().Take(row).Sum(r => r.Height);
            int top = record.PointToClient(grid.PointToScreen(new System.Drawing.Point(0, above))).Y;
            record.AutoScrollPosition = new System.Drawing.Point(0, top - record.AutoScrollPosition.Y);
        }

        // Settings with a long project title and notes on three lines (#1504): both wrap, and no column moves.
        private static IReadOnlyList<CellValue[]> SettingsLong()
        {
            CellValue[] row = TableEditorSamples.SettingsRows()[0].ToArray();
            row[SettingsColumn(RebarXTables.Words(RebarXTables.ProjectName))] = CellValue.FromText(
                "Replacement of the harbour access viaduct, approach spans 1 to 14 and the two abutments, with the piled foundations of the ramp beside them");
            row[SettingsColumn(RebarXTables.Words(RebarXTables.Notes))] = CellValue.FromText(
                "Concrete is placed by tremie.\nThe cage is lifted at its stiffening rings only, never at a spiral.\nCheck the cut-off level before trimming.");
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
        // Mock-up only: P9 beside P2, with P2's rows, and P2's piles naming P9, as Excel leaves them after a rename.
        private static bool MockRenamed;

        private static IReadOnlyList<CellValue[]> Renamed(TableSchema schema, IReadOnlyList<CellValue[]> rows)
        {
            CellValue p9 = CellValue.FromText("P9");
            if (schema == RebarXTables.PileTypes || schema == RebarXTables.LongitudinalZones || schema == RebarXTables.SpiralZones || schema == RebarXTables.RingZones)
                return rows.Concat(rows.Where(r => r[0].Text == "P2").Select(r => { CellValue[] copy = r.ToArray(); copy[0] = p9; return copy; })).ToList();
            return schema != RebarXTables.Piles ? rows
                : rows.Select(r => { if (r[1].Text != "P2") return r; CellValue[] copy = r.ToArray(); copy[1] = p9; return copy; }).ToList();
        }

        private static InMemoryTableStore Tables(bool newWorkbook, CellValue? box = null)
        {
            var tables = new InMemoryTableStore(TableEditorSamples.Hasher.Instance);
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            foreach (TableSchema schema in RebarXTables.All)
            {
                IReadOnlyList<CellValue[]> rows = !newWorkbook ? SampleRows(schema)
                    : schema == RebarXTables.Settings ? new[] { schema.Columns.Select(c => start[c.Header]).ToArray() }
                    : new CellValue[0][];
                if (MockRenamed) rows = Renamed(schema, rows);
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

        /// <summary>
        /// Every one of RebarX's tables with the samples' rows, Pile types holding <paramref name="typeRows"/>, or missing from
        /// the workbook where that is null. Each type in it has zones: the first type the samples' P1's, the second P2's, the
        /// third P3's, the fourth P1's again, and so on; and piles the same way, as the samples type no Pile count: a type with
        /// no pile and no count typed has no count, an Error (V-01) that stops every bar of it. A type the samples hold keeps
        /// their piles; any other takes copies of its sample's piles, marked with its own mark first, and set 10 m further
        /// east for each type before it, so that no two piles stand in one place. A type in <paramref name="noZones"/> has
        /// piles and no zones, as one just added; a type in <paramref name="noPiles"/> has no pile, and its row types its
        /// count (Counted): a count of 0 is an Info alone (P-03).
        /// </summary>
        private static InMemoryTableStore Tables(IReadOnlyList<CellValue[]> typeRows, IReadOnlyCollection<string> noZones = null,
                                                 IReadOnlyCollection<string> noPiles = null)
        {
            var tables = new InMemoryTableStore(TableEditorSamples.Hasher.Instance);
            List<string> marks = typeRows?.Select(r => r[0].Text).Distinct().ToList();
            foreach (TableSchema schema in RebarXTables.All)
            {
                IReadOnlyList<CellValue[]> rows = SampleRows(schema);
                if (schema == RebarXTables.PileTypes)
                {
                    if (typeRows == null) continue;
                    rows = typeRows;
                }
                else if (marks != null && (schema == RebarXTables.LongitudinalZones || schema == RebarXTables.SpiralZones || schema == RebarXTables.RingZones))
                    rows = marks.SelectMany((mark, k) => noZones != null && noZones.Contains(mark) ? Enumerable.Empty<CellValue[]>()
                                                         : SampleRows(schema).Where(r => r[0].Text == "P" + (k % 3 + 1)).Select(r => Marked(r, mark))).ToList();
                else if (marks != null && schema == RebarXTables.Piles)
                    rows = marks.SelectMany((mark, k) => noPiles != null && noPiles.Contains(mark) ? Enumerable.Empty<CellValue[]>()
                                                         : SampleRows(schema).Where(r => r[1].Text == "P" + (k % 3 + 1)).Select(r => PileOf(r, mark, k))).ToList();
                tables.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            }
            return tables;
        }

        // A sample pile for the type at index k: the sample itself where the type is the sample's own, else a copy with the
        // type's mark before its pile mark, the type in Type, and the easting 10 m further east for each type before it.
        private static CellValue[] PileOf(CellValue[] sample, string mark, int k)
        {
            if (sample[1].Text == mark) return sample;
            CellValue[] copy = sample.ToArray();
            copy[0] = CellValue.FromText(mark + "-" + sample[0].Text);
            copy[1] = CellValue.FromText(mark);
            copy[2] = CellValue.FromNumber(sample[2].Number + 10.0 * k);
            return copy;
        }

        // A row typed short, blank to its table's last column, so a column appended to the table leaves the row whole (#1501).
        private static CellValue[] Full(CellValue[] row, TableSchema schema) =>
            row.Concat(Enumerable.Repeat(CellValue.Empty, schema.Columns.Count - row.Length)).ToArray();

        private static CellValue[] Row(params object[] cells) =>
            cells.Select(c => c is string text ? CellValue.FromText(text) : CellValue.FromNumber(Convert.ToDouble(c))).ToArray();

        private static Form Open(WindowTheme theme, Reader reader) => Open(theme, view => new RebarXContent(new Context(view), reader));

        // RebarX as the host makes it in Excel: reading and writing the tables in memory, and drawing what it reads.
        private static Form OpenTakingData(WindowTheme theme, bool newWorkbook, CellValue? box = null) =>
            OpenTakingData(theme, Tables(newWorkbook, box));

        // With undoNotice, the module says this workbook has had no undo notice yet in this Excel session (#1285 rule 9).
        private static Form OpenTakingData(WindowTheme theme, InMemoryTableStore tables, TableSchema refused = null, bool undoNotice = false)
        {
            ITableStore store = refused == null ? (ITableStore)tables : new Refusing(tables, refused);
            return Open(theme, view => new RebarXContent(new Context(view), store, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                         workbook: Workbook, store: new Store(store),
                                                         claimUndoNotice: undoNotice ? () => true : (Func<bool>)null));
        }

        // RebarX as the host makes it in Excel with its checks (#870): the window's dispatcher, a log and a scheduler, the
        // host's (ValidationScheduler) or one whose checks never end or fail.
        private static Form OpenChecked(WindowTheme theme, InMemoryTableStore tables, Checks checks, bool undoNotice = false) =>
            Open(theme, view => new RebarXContent(new Context(view, checks), tables, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                  workbook: Workbook, store: new Store(tables),
                                                  claimUndoNotice: undoNotice ? () => true : (Func<bool>)null));

        private static InMemoryTableStore IssueTables() => CheckedTables(issues: true);

        /// <summary>
        /// The samples with every pile long enough for its type's cage and bottom cover, so RebarX's checks find nothing
        /// (P-05 holds cage + bottom cover against cut-off − toe); with <paramref name="issues"/>, one of each kind besides:
        /// pile A-03 cut short (P-05 and, as P2's piles then differ in length, P-07: two Warnings), and a type P4 whose spiral
        /// turns run into each other (V-01, an Error), with no main bars (Z-02, a Warning) and a typed pile count of 0 (P-03, an
        /// Info).
        /// </summary>
        /// <param name="stock">A stock length in place of the samples', so long that no run laps (no K-04 to K-06).</param>
        /// <param name="runsEndInOneZone">
        /// P1's zones as #1447's test of two runs that end in one zone (IssueWordsTests), the smaller bars running up at the size
        /// change: the longest words a finding has.
        /// </param>
        private static InMemoryTableStore CheckedTables(bool issues, double? stock = null, bool runsEndInOneZone = false)
        {
            var piles = new List<CellValue[]>
            {
                PileRow("A-01", "P1", 512340.20, 2731118.45, -2.50, -20.60),
                PileRow("A-02", "P1", 512343.80, 2731118.45, -2.50, -20.60),
                PileRow("A-03", "P2", 512347.40, 2731118.45, -2.50, issues ? -14.50 : -16.60),
                PileRow("B-01", "P2", 512340.20, 2731122.05, -2.50, -16.60),
                PileRow("B-02", "P3", 512343.80, 2731122.05, -3.00, -25.00),
            };
            List<CellValue[]> types = SampleRows(RebarXTables.PileTypes).ToList();
            if (issues)
                types.Add(new[] { CellValue.FromText("P4"), CellValue.FromNumber(800), CellValue.Empty, CellValue.FromNumber(12000), CellValue.FromNumber(0), CellValue.Empty });
            IReadOnlyList<CellValue[]> zones = SampleRows(RebarXTables.LongitudinalZones);
            IReadOnlyList<CellValue[]> spirals = SampleRows(RebarXTables.SpiralZones);
            if (issues) spirals = spirals.Concat(new[] { Row("P4", 1, 12000, 10, 10) }).ToList();
            CellValue[] settings = SampleRows(RebarXTables.Settings).Single().ToArray();
            if (stock.HasValue) settings[SettingsColumn("Stock length")] = CellValue.FromNumber(stock.Value);
            if (runsEndInOneZone)
            {
                zones = new[] { Row("P1", 1, 3000, 20, 25), Row("P1", 2, 12500, 20, 20), Row("P1", 3, 2500, 10, 16) }
                    .Select(z => Full(z, RebarXTables.LongitudinalZones)).Concat(zones.Where(z => z[0].Text != "P1")).ToList();
                settings[SettingsColumn(RebarXTables.Words(PileTables.BarPastSizeChange))] = CellValue.FromText(RebarXTables.Words(nameof(BarPastSizeChange.Smaller)));
            }
            var tables = new InMemoryTableStore(TableEditorSamples.Hasher.Instance);
            foreach (TableSchema schema in RebarXTables.All.Concat(new[] { BbsTable.Schema }))
                tables.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(),
                           schema == RebarXTables.PileTypes ? types : schema == RebarXTables.Piles ? piles
                           : schema == RebarXTables.SpiralZones ? spirals : schema == RebarXTables.LongitudinalZones ? zones : schema == RebarXTables.Settings ? new[] { settings }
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

        // Each window's content (Open): for a checked state's settle (Checked), and a state's step that presses one of its
        // pages' actions.
        private static readonly ConditionalWeakTable<Form, RebarXContent> Contents = new ConditionalWeakTable<Form, RebarXContent>();

        /// <summary>How a checked state's checks run: as the host runs them, never to their end, or failing.</summary>
        private enum Checks
        {
            Run,
            Never,
            Fail,
        }

        /// <summary>
        /// The tables, with one of them refused to every read as Excel refuses it while a cell is being edited (Busy): RebarX
        /// then draws nothing, as Calculate does not run (RebarXCalculate.Usable). Writes go to the tables as they are.
        /// </summary>
        private sealed class Refusing : ITableStore
        {
            private readonly ITableStore _tables;
            private readonly TableSchema _refused;

            public Refusing(ITableStore tables, TableSchema refused)
            {
                _tables = tables;
                _refused = refused;
            }

            public ReadResult Read(TableSchema schema) =>
                schema.TableId == _refused.TableId ? ReadResult.Fail(WriteOutcome.Busy, null) : _tables.Read(schema);

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes) => _tables.Write(schema, writes);

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) =>
                _tables.InsertRows(schema, position, rows);

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _tables.DeleteRows(schema, rows);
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
                    Contents.Add(window, content);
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

        // MOCK, never merged: a window over any content, mounted as Open mounts RebarX's.
        internal static Form MockOpen(WindowTheme theme, Func<WindowView, IShellContent> make, string name, Func<string, mbi.window.core.ButtonAction> host)
        {
            var owner = new Form { ShowInTaskbar = false };
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
            {
                var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
                IntPtr unused = window.Handle;
                WindowView.MockB1a = host;
                var view = new WindowView(window, theme, NativeWindowFrameApi.Instance, NativeControlThemeApi.Instance);
                WindowView.MockB1a = null;
                IShellContent content = make(view);
                ShellViews.Mount(window, view, content.Content, content, new ShellViewInfo(name, null, name, WindowScenarios.FixtureAccount));
                window.Tag = view;
                window.Disposed += (s, e) => { view.Dispose(); content.Dispose(); owner.Dispose(); };
                return window;
            }
        }

        internal static Form MockProject(WindowTheme theme, bool newProject, bool readOnly, Func<string, mbi.window.core.ButtonAction> host, Func<RebarXContent, IShellContent> wrap, bool renamed = false)
        {
            MockRenamed = renamed;
            InMemoryTableStore tables = Tables(newProject);
            MockRenamed = false;
            return MockOpen(theme, view => wrap(new RebarXContent(new Context(view), tables, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                                  workbook: Workbook, store: readOnly ? null : new Store(tables))), "RebarX", host);
        }

        internal static void MockPick(Form form, string page) => Pick(form, page);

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
        private sealed class Context : IShellContext, IShellTabs, IShellPages, IShellFindings, IShellLinks, IShellValidation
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
            public ChoiceRow CreateChoiceRow(string label) => _view.CreateChoiceRow(label);

            public LinkLine CreateLink(string text) => _view.CreateLink(text);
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

            public void Post(Action action) => _marshal.BeginInvoke(action);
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
