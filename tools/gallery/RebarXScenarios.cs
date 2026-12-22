using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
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
    public static partial class RebarXScenarios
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
                // MOCK ONLY (#1379 stage 3): the spiral's density options at the pane's fit, and (c) zoomed in.
                foreach (string density in new[] { "a", "b", "c", "c-zoom", "v26" })
                    yield return Density(pack.Item1, density, theme);
                // MOCK ONLY (#1379 stage 4): O1 A's states (RebarXScenarios.Mock1379.cs).
                foreach (Scenario state in O1AStates(pack.Item1, theme, every: pack.Item1 == "clay-light")) yield return state;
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
            }
            // MOCK ONLY (#1379 stage 4): O1 A in Mint and in a contrast theme.
            foreach (Scenario state in O1AStates("mint-light", WindowTheme.From(PackRegistry.SupabaseLight), every: false)) yield return state;
            // MOCK ONLY (#1379 stage 5, C-O5): mint dark too.
            foreach (Scenario state in O1AStates("mint-dark", WindowTheme.From(PackRegistry.SupabaseDark), every: false)) yield return state;
            foreach (Scenario state in O1AStates("contrast", WindowTheme.Contrast(), every: false)) yield return state;
            foreach (Scenario scenario in TypeRowStates()) yield return scenario;
        }

        // MOCK ONLY (#1379 stage 3, never merges): the density scenarios, at the issue's size and the window's least.
        private static readonly ScenarioSize[] DensitySizes = { ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(600, 400) };

        private static Scenario Density(string pack, string density, WindowTheme theme)
        {
            string state = pack + "-density-" + density;
            bool zoomed = false;
            return new Scenario(Surface, state, DensitySizes, ShowMode.Modeless,
                () =>
                {
                    ElevationScene.MockDensity = density == "c-zoom" ? "a" : density;
                    zoomed = false;
                    return OpenTakingData(theme, newWorkbook: false);
                },
                form =>
                {
                    if (!form.Visible) return false;
                    if (density != "c-zoom" || zoomed) return true;
                    mbi.platform.drawing.DrawingCanvas canvas = Elevation(form);
                    if (canvas?.View == null) return false;
                    // Eight notches of the wheel (ZoomStep 1.2, x4.3) about the cage's 3 m level, where P1's 100 and 150 pitches meet.
                    System.Drawing.PointF at = canvas.View.ToDevice(new mbi.platform.drawing.Point2(0, -3.0));
                    canvas.PlainWheelZooms = true;
                    typeof(Control).GetMethod("OnMouseWheel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(canvas, new object[] { new MouseEventArgs(MouseButtons.None, 0, (int)at.X, (int)at.Y, 8 * SystemInformation.MouseWheelScrollDelta) });
                    zoomed = true;
                    return false;
                },
                form =>
                {
                    LogDensity(form, state);
                    return Enumerable.Empty<Marker>();      // no markers: the owner compares the spiral, and a marker's colour is near it
                },
                form =>
                {
                    Pick(form, RebarXContent.PileTypesPage);
                    OpenDrawing(form);
                });
        }

        // The elevation's canvas: the tallest drawing canvas shown.
        private static mbi.platform.drawing.DrawingCanvas Elevation(Form form) =>
            Descendants(form).OfType<mbi.platform.drawing.DrawingCanvas>().Where(c => c.Visible).OrderByDescending(c => c.Height).FirstOrDefault();

        // One JSON line a capture in %TEMP%\mbix-1379-density.jsonl: the elevation's fitted scale up, read from the canvas.
        private static void LogDensity(Form form, string state)
        {
            mbi.platform.drawing.DrawingCanvas canvas = Elevation(form);
            mbi.platform.drawing.ViewTransform view = canvas?.View;
            string line = view == null
                ? "{\"state\":\"" + state + "\",\"view\":null}"
                : string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{{\"state\":\"{0}\",\"dpi\":{1},\"scaleUpPxPerM\":{2:R},\"scalePxPerM\":{3:R},\"canvasPx\":[{4},{5}],\"formPx\":[{6},{7}]}}",
                    state, view.Dpi, view.ScaleUp, view.Scale, canvas.ClientSize.Width, canvas.ClientSize.Height, form.ClientSize.Width, form.ClientSize.Height);
            System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mbix-1379-density.jsonl"), line + "\n");
        }

        // ---- Cage's row of pile types (#1299 part c, stage 4) ----

        // The window's usual size and its smallest (WindowSizes), where the row has the least room.
        private static readonly ScenarioSize[] RowSizes =
        {
            ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight),
        };

        // Each look until the owner chooses one (stage 3, point 1).
        private static readonly ChoiceRowLook[] Looks = { ChoiceRowLook.A, ChoiceRowLook.B, ChoiceRowLook.C };

        /// <summary>A pile type's mark longer than a choice's cap, made for this state.</summary>
        private const string LongMark = "P4-NORTH-ABUTMENT-TEMPORARY";

        /// <summary>
        /// Cage's row in each state, each in looks A, B and C, in Clay light and dark: three types; twelve; forty, which pass
        /// the row's two lines and scroll, with the first chosen as the open chooses it, and with the last chosen and kept in
        /// view after Recognize again; a type the drawings leave out for an error (P3 typed twice), chosen and not chosen;
        /// nothing drawn at all, as Pile caps could not be read; the chosen choice focused, and in A and B focused with the
        /// ring alone, without the study's band (a departure the owner sees side by side); a mark cut at the cap with its
        /// tooltip open; one type; and P2 still chosen after Recognize again. In look A alone, Pile types not in the workbook,
        /// and a chosen type with no zones, whose tables name it. In A and B at the usual size, a choice under the pointer and
        /// pressed. Three types in Mint light and dark, and in a contrast theme (simulated, as TableEditorScenarios does: this
        /// machine's SystemColors), where B draws as A.
        /// </summary>
        private static IEnumerable<Scenario> TypeRowStates()
        {
            IReadOnlyList<CellValue[]> three = TableEditorSamples.PileTypesRows();
            IReadOnlyList<CellValue[]> repeated = three.Concat(new[] { three[2] }).ToList();
            foreach (var pack in new[] { ("clay-light", WindowTheme.From(PackRegistry.ClayLight)), ("clay-dark", WindowTheme.From(PackRegistry.ClayDark)) })
            {
                foreach (ChoiceRowLook look in Looks)
                {
                    string name = pack.Item1 + "-row-" + Lower(look);
                    yield return RowState(name + "-three-types", pack.Item2, look, three, null);
                    if (pack.Item1 == "clay-light")
                        yield return RowState(name + "-parts", pack.Item2, look, three, null, PartMarkers, new[] { RowSizes[0] });
                    yield return RowState(name + "-twelve-types", pack.Item2, look, ManyTypes(12), null);
                    yield return RowState(name + "-forty-types", pack.Item2, look, ManyTypes(40), null);
                    yield return RowState(name + "-forty-types-last-chosen", pack.Item2, look, ManyTypes(40), form =>
                    {
                        Choose(form, "P40");
                        RecognizeAgain(form);
                    });
                    yield return RowState(name + "-error", pack.Item2, look, repeated, form => Choose(form, "P3"));
                    yield return RowState(name + "-error-not-chosen", pack.Item2, look, repeated, null);
                    yield return RowState(name + "-nothing-drawn", pack.Item2, look, three, null, refused: RebarXTables.PileCaps);
                    yield return RowState(name + "-focused", pack.Item2, look, three, FocusChosen);
                    // The ring alone, as Supabase's focus-inset draws it, beside the band the study adds (a departure).
                    if (look != ChoiceRowLook.C)
                        yield return RowState(name + "-focused-ring-alone", pack.Item2, look, three, form =>
                        {
                            TypeRowOf(form).FocusBand = false;
                            FocusChosen(form);
                        });
                    yield return RowState(name + "-long-mark", pack.Item2, look, three.Concat(new[] { Marked(three[0], LongMark) }).ToList(), form => ShowTip(form, LongMark));
                    yield return RowState(name + "-one-type", pack.Item2, look, three.Take(1).ToList(), null);
                    yield return RowState(name + "-kept-after-recognize-again", pack.Item2, look, three, form =>
                    {
                        Choose(form, "P2");
                        RecognizeAgain(form);
                    });
                    if (look != ChoiceRowLook.C)
                    {
                        yield return RowState(name + "-hover", pack.Item2, look, three, form => ShowHot(form, "P2", false), sizes: new[] { RowSizes[0] });
                        yield return RowState(name + "-pressed", pack.Item2, look, three, form => ShowHot(form, "P2", true), sizes: new[] { RowSizes[0] });
                    }
                }
                string a = pack.Item1 + "-row-a";
                yield return RowState(a + "-types-not-read", pack.Item2, ChoiceRowLook.A, null, null);
                yield return RowState(a + "-filtered-to-nothing", pack.Item2, ChoiceRowLook.A, three.Concat(new[] { Marked(three[0], "P4") }).ToList(),
                                      form => Choose(form, "P4"), noZones: new[] { "P4" });
            }
            foreach (var pack in new[] { ("mint-light", WindowTheme.From(PackRegistry.SupabaseLight)), ("mint-dark", WindowTheme.From(PackRegistry.SupabaseDark)) })
                foreach (ChoiceRowLook look in Looks)
                    yield return RowState(pack.Item1 + "-row-" + Lower(look) + "-three-types", pack.Item2, look, three, null);
            WindowTheme contrast = WindowTheme.Contrast();
            foreach (ChoiceRowLook look in new[] { ChoiceRowLook.A, ChoiceRowLook.C })
                yield return RowState("contrast-row-" + Lower(look) + "-three-types", contrast, look, three, null);
        }

        private static string Lower(ChoiceRowLook look) => look.ToString().ToLowerInvariant();

        // A state of the row: RebarX as the host makes it, with Pile types holding typeRows (null: not in the workbook), the
        // types in noZones with no zones, and the table refused not read, on Cage, the row drawn in the look, then the step.
        // The look again after it: a step that makes Cage's body again (a Recognize) makes a new row.
        private static Scenario RowState(string state, WindowTheme theme, ChoiceRowLook look, IReadOnlyList<CellValue[]> typeRows, Action<Form> step,
                                         Func<Form, IEnumerable<Marker>> markers = null, ScenarioSize[] sizes = null,
                                         IReadOnlyCollection<string> noZones = null, TableSchema refused = null) =>
            new Scenario(Surface, state, sizes ?? RowSizes, ShowMode.Modeless, () => OpenTakingData(theme, Tables(typeRows, noZones), refused), form => form.Visible, markers ?? RowMarkers, form =>
            {
                Pick(form, RebarXContent.CagePage);
                SetLook(form, look);
                step?.Invoke(form);
                SetLook(form, look);
            });

        private static void SetLook(Form form, ChoiceRowLook look)
        {
            foreach (ChoiceRow row in Descendants(form).OfType<ChoiceRow>()) row.Look = look;
        }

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

        // The window and the row as a whole: an outline round each choice would hide the look's own edges, which the owner
        // compares (stage 6). The parts states mark each part instead (PartMarkers).
        private static IEnumerable<Marker> RowMarkers(Form form)
        {
            yield return new Marker("The window", form);
            ChoiceRow row = Descendants(form).OfType<ChoiceRow>().SingleOrDefault();
            if (row != null)
                yield return new Marker("ChoiceRow «" + row.Label + "»: " + (row.Note != null ? "its label and its note" : "its label, its choices and the chosen type's line"), row);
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
        private static InMemoryTableStore Tables(bool newWorkbook)
        {
            var tables = new InMemoryTableStore(TableEditorSamples.Hasher.Instance);
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            foreach (TableSchema schema in RebarXTables.All)
            {
                IReadOnlyList<CellValue[]> rows = !newWorkbook ? (MockRows?.Invoke(schema) ?? SampleRows(schema))
                    : schema == RebarXTables.Settings ? new[] { schema.Columns.Select(c => start[c.Header]).ToArray() }
                    : new CellValue[0][];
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
        /// third P3's, the fourth P1's again, and so on; and piles the same way, so that no type is left out of the drawings
        /// for having none (a pile count of 0 stops a type). A type the samples hold keeps their piles; any other takes copies
        /// of its sample's piles, marked with its own mark first, and set 10 m further east for each type before it, so that
        /// no two piles stand in one place. A type in <paramref name="noZones"/> has piles and no zones, as one just added.
        /// </summary>
        private static InMemoryTableStore Tables(IReadOnlyList<CellValue[]> typeRows, IReadOnlyCollection<string> noZones = null)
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
                    rows = marks.SelectMany((mark, k) => SampleRows(schema).Where(r => r[1].Text == "P" + (k % 3 + 1)).Select(r => PileOf(r, mark, k))).ToList();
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

        private static CellValue[] Row(params object[] cells) =>
            cells.Select(c => c is string text ? CellValue.FromText(text) : CellValue.FromNumber(Convert.ToDouble(c))).ToArray();

        private static Form Open(WindowTheme theme, Reader reader) => Open(theme, view => new RebarXContent(new Context(view), reader));

        // RebarX as the host makes it in Excel: reading and writing the tables in memory, and drawing what it reads.
        private static Form OpenTakingData(WindowTheme theme, bool newWorkbook) => OpenTakingData(theme, Tables(newWorkbook));

        private static Form OpenTakingData(WindowTheme theme, InMemoryTableStore tables, TableSchema refused = null)
        {
            ITableStore store = refused == null ? (ITableStore)tables : new Refusing(tables, refused);
            return Open(theme, view => new RebarXContent(new Context(view), store, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                         workbook: Workbook, store: new Store(store)));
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

        // Each window's content, for a state's step that presses one of its pages' actions.
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, RebarXContent> Contents =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Form, RebarXContent>();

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
                    ShellViews.Mount(window, view, content.Content, content, new ShellViewInfo("RebarX", null, "Piles.xlsx", WindowScenarios.FixtureAccount));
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

        /// <summary>The window's side of RebarX's content: its tables are the view's, as ShellContext makes them.</summary>
        private sealed class Context : IShellContext
        {
            private readonly WindowView _view;

            public Context(WindowView view)
            {
                _view = view;
            }

            public IWorkbookInfo Workbook => null;

            public IShellDispatcher Dispatcher => null;

            public mbi.platform.IDialogs Dialogs => null;

            public mbi.platform.modules.IModuleLog Log => null;

            public void Redraw()
            {
                // MOCK ONLY (#1379 stage 5 round 2, S1/N1; never merges): in the interim, the window is drawn again as the
                // shell draws it (ShellHost: WindowView.Redraw), so Export's split shows the state the tab asked for.
                if (RebarXDrawingTab.MockO1A && RebarXDrawingTab.MockInterim)
                    _view.Redraw(new ShellViewInfo("RebarX", null, "Piles.xlsx", WindowScenarios.FixtureAccount));
            }

            public TableView CreateTable(TableSchema schema) => _view.CreateTable(schema);

            // The canvas is the view's, as ShellContext makes it: the theme's palette and the window's DPI, kept for later
            // changes of either (#1375's gate: a bare canvas drew Clay dark on Clay light's paper, at 96 DPI). Named in
            // full: a using of mbi.platform.drawing would make the file's Label (the control's) ambiguous with the scene's.
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => _view.CreateCanvas(caption);
            public ChoiceRow CreateChoiceRow(string label) => _view.CreateChoiceRow(label);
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
