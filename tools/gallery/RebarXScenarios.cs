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
        }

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
        private static Form OpenChecked(WindowTheme theme, InMemoryTableStore tables, Checks checks)
        {
            RebarXContent made = null;
            Form form = Open(theme, view => made = new RebarXContent(new Context(view, checks), tables, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                                     workbook: Workbook, store: new Store(tables)));
            Contents.Add(form, made);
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
            CellValue[] settings = SampleRows(RebarXTables.Settings).Single().ToArray();
            if (stock.HasValue) settings[SettingsColumn("Stock length")] = CellValue.FromNumber(stock.Value);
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
