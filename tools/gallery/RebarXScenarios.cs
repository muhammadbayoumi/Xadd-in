using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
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
            foreach (Scenario mock in Mock1377()) yield return mock;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // #1377's mock-up (branch mock/1377-grid-look, never merged): the grid today and as proposed, each question's other
        // options with the rest as proposed, and the states that move. Each sets GridLookMock before its window opens.

        private static readonly ScenarioSize[] BothSizes =
        {
            ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight),
        };

        // Piles with two of the read's own problems (#1377 Q3): an Easting typed as text on A-02 (a cell's error), and
        // B-01's mark typed as A-01 (the key twice: each row's own error, on no cell).
        private static bool _marks;

        private static IEnumerable<Scenario> Mock1377()
        {
            var looks = new (string Name, Action Set)[]
            {
                ("today", () => GridLookMock.Today()),
                ("rec", () => GridLookMock.Recommended()),
            };
            var options = new (string Name, Action Set, string Page)[]
            {
                ("q1b-types", () => { GridLookMock.Recommended(); GridLookMock.Values = 'B'; }, RebarXContent.PileTypesPage),
                ("q1b-cage", () => { GridLookMock.Recommended(); GridLookMock.Values = 'B'; }, RebarXContent.CagePage),
                ("q1c-types", () => { GridLookMock.Recommended(); GridLookMock.Values = 'C'; }, RebarXContent.PileTypesPage),
                ("q1c-cage", () => { GridLookMock.Recommended(); GridLookMock.Values = 'C'; }, RebarXContent.CagePage),
                ("q2b-cage", () => { GridLookMock.Recommended(); GridLookMock.Units = false; }, RebarXContent.CagePage),
                // Round 3: Q3 B and Q4 B are the recommendation, so Q4's other option is A, the row's own «*» line.
                ("q4a-cage", () => { GridLookMock.Recommended(); GridLookMock.Star = 'A'; }, RebarXContent.CagePage),
                ("lines-rows-cage", () => { GridLookMock.Recommended(); GridLookMock.RowLinesOnly = true; }, RebarXContent.CagePage),
                ("header-flat-cage", () => { GridLookMock.Recommended(); GridLookMock.FlatLightHeader = true; }, RebarXContent.CagePage),
            };
            var themes = new[]
            {
                ("clay-light", WindowTheme.From(PackRegistry.ClayLight)), ("clay-dark", WindowTheme.From(PackRegistry.ClayDark)),
            };
            foreach (var pack in themes)
            {
                WindowTheme theme = pack.Item2;
                string at = pack.Item1 + "-1377-";
                foreach (var look in looks)
                {
                    Action set = () => { look.Set(); _marks = false; };
                    yield return Make1377(at + look.Name + "-types", Then(set, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.PileTypesPage, BothSizes);
                    yield return Make1377(at + look.Name + "-cage", Then(set, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.CagePage, BothSizes);
                    yield return Make1377(at + look.Name + "-piles", Then(set, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.PilesPage, BothSizes);
                    yield return Make1377(at + look.Name + "-cage-menu", Then(set, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.CagePage, BothSizes, MenuOpen);
                    yield return Make1377(at + look.Name + "-cage-star", Then(set, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.CagePage, BothSizes, StarCurrent);
                    yield return Make1377(at + look.Name + "-new-types", Then(set, () => OpenTakingData(theme, newWorkbook: true)), RebarXContent.PileTypesPage, BothSizes);
                    yield return Make1377(at + look.Name + "-cage-loading", Then(set, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.CagePage, BothSizes, LoadingAll);
                    Action marked = () => { look.Set(); _marks = true; };
                    yield return Make1377(at + look.Name + "-piles-marks", Then(marked, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.PilesPage, BothSizes);
                    // Round 2 (#1423): Bar schedule, a table the window only shows.
                    yield return Make1377(at + look.Name + "-schedule", Then(set, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.SchedulePage, BothSizes);
                }
                // Round 2 (#1378's input): Pile types with the core's results for each type, as #1378 recommends them.
                Action results = () => { GridLookMock.Recommended(); GridLookMock.Results = true; _marks = false; };
                yield return Make1377(at + "rec-results-types", Then(results, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.PileTypesPage, BothSizes);
                foreach (var option in options)
                {
                    Action set = () => { option.Set(); _marks = false; };
                    yield return Make1377(at + option.Name, Then(set, () => OpenTakingData(theme, newWorkbook: false)), option.Page, BothSizes);
                }
                // Round 3: Q3's other option is A, no row header, with Windows' «*» kept as recommended (Q4 B).
                Action noRowHeader = () => { GridLookMock.Recommended(); GridLookMock.RowHeader = false; _marks = true; };
                yield return Make1377(at + "q3a-piles-marks", Then(noRowHeader, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.PilesPage, BothSizes);
                // Round 2: each option's own moving state, so Q3 and Q4 compare like with like.
                Action noRowHeaderClean = () => { GridLookMock.Recommended(); GridLookMock.RowHeader = false; _marks = false; };
                yield return Make1377(at + "q3a-cage-menu", Then(noRowHeaderClean, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.CagePage, BothSizes, MenuOpen);
                Action ownStar = () => { GridLookMock.Recommended(); GridLookMock.Star = 'A'; _marks = false; };
                yield return Make1377(at + "q4a-cage-star", Then(ownStar, () => OpenTakingData(theme, newWorkbook: false)), RebarXContent.CagePage, BothSizes, StarCurrent);
            }
            WindowTheme contrast = WindowTheme.Contrast();
            foreach (var look in looks)
            {
                Action set = () => { look.Set(); _marks = false; };
                yield return Make1377("contrast-1377-" + look.Name + "-types", Then(set, () => OpenTakingData(contrast, newWorkbook: false)), RebarXContent.PileTypesPage, BothSizes);
                yield return Make1377("contrast-1377-" + look.Name + "-cage", Then(set, () => OpenTakingData(contrast, newWorkbook: false)), RebarXContent.CagePage, BothSizes);
                yield return Make1377("contrast-1377-" + look.Name + "-schedule", Then(set, () => OpenTakingData(contrast, newWorkbook: false)), RebarXContent.SchedulePage, BothSizes);
            }
            Action contrastResults = () => { GridLookMock.Recommended(); GridLookMock.Results = true; _marks = false; };
            yield return Make1377("contrast-1377-rec-results-types", Then(contrastResults, () => OpenTakingData(contrast, newWorkbook: false)), RebarXContent.PileTypesPage, BothSizes);
            // Round 3: Piles with the read's own problems under Windows' colours.
            Action contrastMarks = () => { GridLookMock.Recommended(); _marks = true; };
            yield return Make1377("contrast-1377-rec-piles-marks", Then(contrastMarks, () => OpenTakingData(contrast, newWorkbook: false)), RebarXContent.PilesPage, BothSizes);

            // Round 3, the states stage 5 asked for, in Clay light. Cage with a zone's Bar a list of Settings' sizes (#1448):
            // today and as recommended, the current cell on a Bar, and another zone on a size the list does not hold.
            WindowTheme clayLight = WindowTheme.From(PackRegistry.ClayLight);
            foreach (var look in looks)
            {
                Action set = () => { look.Set(); _marks = false; };
                yield return Make1377("clay-light-1377-" + look.Name + "-cage-list", Then(set, () => OpenTakingData(clayLight, newWorkbook: false, offListBar: true)),
                                      RebarXContent.CagePage, BothSizes, BarCurrent);
            }
            // Piles as recommended and with Q3's other option: a value stage 1 refuses, a row selected whole, and a row
            // waiting for Excel to delete it.
            var stage5 = new (string Name, Action Set)[]
            {
                ("rec", () => GridLookMock.Recommended()),
                ("q3a", () => { GridLookMock.Recommended(); GridLookMock.RowHeader = false; }),
            };
            foreach (var look in stage5)
            {
                Action set = () => { look.Set(); _marks = false; };
                yield return Make1377("clay-light-1377-" + look.Name + "-refused", Then(set, () => OpenTakingData(clayLight, newWorkbook: false)), RebarXContent.PilesPage, BothSizes, EastingRefused);
                yield return Make1377("clay-light-1377-" + look.Name + "-selected", Then(set, () => OpenTakingData(clayLight, newWorkbook: false)), RebarXContent.PilesPage, BothSizes, RowSelected);
                yield return Make1377("clay-light-1377-" + look.Name + "-deleting", Then(set, () => OpenTakingData(clayLight, newWorkbook: false)), RebarXContent.PilesPage, BothSizes, RowDeleting);
            }

            // Round 2: Oxygen's other look, Mint (Supabase's colours), light and dark: today and the recommendation on the pages
            // the questions are drawn on, the results, and the two stage 3 candidates. Mint's colours are its own; the grid's
            // code is the same in every pack, so the options are compared in Clay.
            foreach (var pack in new[] { ("mint-light", PackRegistry.SupabaseLight), ("mint-dark", PackRegistry.SupabaseDark) })
            {
                WindowTheme mint = WindowTheme.From(pack.Item2);
                string at = pack.Item1 + "-1377-";
                foreach (var look in looks)
                {
                    Action set = () => { look.Set(); _marks = false; };
                    yield return Make1377(at + look.Name + "-types", Then(set, () => OpenTakingData(mint, newWorkbook: false)), RebarXContent.PileTypesPage, BothSizes);
                    yield return Make1377(at + look.Name + "-cage", Then(set, () => OpenTakingData(mint, newWorkbook: false)), RebarXContent.CagePage, BothSizes);
                    yield return Make1377(at + look.Name + "-cage-menu", Then(set, () => OpenTakingData(mint, newWorkbook: false)), RebarXContent.CagePage, BothSizes, MenuOpen);
                    yield return Make1377(at + look.Name + "-schedule", Then(set, () => OpenTakingData(mint, newWorkbook: false)), RebarXContent.SchedulePage, BothSizes);
                }
                Action mintResults = () => { GridLookMock.Recommended(); GridLookMock.Results = true; _marks = false; };
                yield return Make1377(at + "rec-results-types", Then(mintResults, () => OpenTakingData(mint, newWorkbook: false)), RebarXContent.PileTypesPage, BothSizes);
                Action rowLines = () => { GridLookMock.Recommended(); GridLookMock.RowLinesOnly = true; _marks = false; };
                yield return Make1377(at + "lines-rows-cage", Then(rowLines, () => OpenTakingData(mint, newWorkbook: false)), RebarXContent.CagePage, BothSizes);
                Action flatHeader = () => { GridLookMock.Recommended(); GridLookMock.FlatLightHeader = true; _marks = false; };
                yield return Make1377(at + "header-flat-cage", Then(flatHeader, () => OpenTakingData(mint, newWorkbook: false)), RebarXContent.CagePage, BothSizes);
            }

            // The reference sheet's pictures (round 2): the recommendation with each marker on the element its row names,
            // numbered as the sheet numbers it. The comparisons above carry no marker, so no outline covers a line they compare.
            WindowTheme light = WindowTheme.From(PackRegistry.ClayLight);
            Action rec = () => { GridLookMock.Recommended(); _marks = false; };
            Action recMarks = () => { GridLookMock.Recommended(); _marks = true; };
            yield return Make("clay-light-1377-marked-cage", Then(rec, () => OpenTakingData(light, newWorkbook: false)), RebarXContent.CagePage, BothSizes, markers: CageMarkers);
            yield return Make("clay-light-1377-marked-results-types", Then(results1377, () => OpenTakingData(light, newWorkbook: false)), RebarXContent.PileTypesPage, BothSizes, markers: TypesMarkers);
            yield return Make("clay-light-1377-marked-cage-menu", Then(rec, () => OpenTakingData(light, newWorkbook: false)), RebarXContent.CagePage, BothSizes, MenuOpen, MenuMarkers);
            yield return Make("clay-light-1377-marked-piles-marks", Then(recMarks, () => OpenTakingData(light, newWorkbook: false)), RebarXContent.PilesPage, BothSizes, markers: PilesMarkers);
            // Round 3: the list column (#1448), rows 21 and 22, with Bar current and another zone on a size the list lacks.
            yield return Make("clay-light-1377-marked-cage-list", Then(rec, () => OpenTakingData(light, newWorkbook: false, offListBar: true)), RebarXContent.CagePage, BothSizes, BarCurrent, ListMarkers);
            yield return Make("clay-light-1377-marked-schedule", Then(rec, () => OpenTakingData(light, newWorkbook: false)), RebarXContent.SchedulePage, BothSizes, markers: ScheduleMarkers);
        }

        private static readonly Action results1377 = () => { GridLookMock.Recommended(); GridLookMock.Results = true; _marks = false; };

        private static Scenario Make1377(string state, Func<Form> open, string page, ScenarioSize[] sizes, Action<Form> after = null) =>
            Make(state, open, page, sizes, after, NoMarkers);

        private static IEnumerable<Marker> NoMarkers(Form form) => Enumerable.Empty<Marker>();

        // A marker with its row's number on the reference sheet.
        private static Marker Numbered(int row, string element, Control control, Func<Rectangle> area = null)
        {
            Marker marker = area == null ? new Marker(element, control) : new Marker(element, control, area);
            marker.Number = row;
            return marker;
        }

        private static DataGridViewColumn ColumnNamed(TableEditor grid, string name) =>
            grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.Visible && (c.Name == name || c.HeaderText.StartsWith(name, StringComparison.Ordinal)));

        // A cell, or a header cell where gridRow is -1; nothing where the grid has no such column or row.
        private static void AddCell(List<Marker> marks, int row, string element, TableEditor grid, string column, int gridRow)
        {
            DataGridViewColumn col = ColumnNamed(grid, column);
            if (col == null || gridRow >= grid.Rows.Count) return;
            marks.Add(Numbered(row, element, grid, () => grid.GetCellDisplayRectangle(col.Index, gridRow, false)));
        }

        private static Control Legend(Form form) =>
            Descendants(form).OfType<FlowLayoutPanel>().FirstOrDefault(p => p.Controls.OfType<Label>().Any(l => l.Text == "Typed"));

        private static IEnumerable<Marker> CageMarkers(Form form)
        {
            TableEditor grid = Descendants(form).OfType<TableEditor>().First();
            DataGridViewColumn first = grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            DataGridViewColumn last = grid.Columns.GetLastColumn(DataGridViewElementStates.Visible, DataGridViewElementStates.None);
            var marks = new List<Marker>();
            AddCell(marks, 1, "A typed value: Length", grid, "Length", 0);
            AddCell(marks, 1, "A value the page fills: No.", grid, "No.", 1);
            AddCell(marks, 2, "A derived value: From\u2013to", grid, "From\u2013to", 0);
            Control legend = Legend(form);
            if (legend != null) marks.Add(Numbered(4, "The legend line", legend));
            AddCell(marks, 5, "From\u2013to, one derived column", grid, "From\u2013to", -1);
            AddCell(marks, 8, "A unit in the window's header: Length (mm)", grid, "Length", -1);
            AddCell(marks, 9, "A number column's header on the right: Count", grid, "Count", -1);
            marks.Add(Numbered(11, grid.RowHeadersVisible ? "The row header, where the row's mark goes" : "The row's first cell, where its mark goes with no row header", grid,
                               () => grid.GetCellDisplayRectangle(grid.RowHeadersVisible ? -1 : first.Index, 1, false)));
            marks.Add(Numbered(12, grid.RowHeadersVisible && GridLookMock.Star == 'B'
                                       ? "The \u00ab*\u00bb row: Windows' \u00ab*\u00bb in its row header, the row blank"
                                       : "The \u00ab*\u00bb row: \u00ab* New zone\u00bb", grid, () => grid.GetRowDisplayRectangle(grid.Rows.Count - 1, false)));
            AddCell(marks, 13, "The last column, the grid filled to its width", grid, last.Name, -1);
            marks.Add(Numbered(14, "The grid lines between rows and columns", grid,
                               () => Rectangle.Union(grid.GetCellDisplayRectangle(first.Index, 0, false), grid.GetCellDisplayRectangle(last.Index, 0, false))));
            marks.Add(Numbered(15, "The column header row", grid,
                               () => Rectangle.Union(grid.GetCellDisplayRectangle(first.Index, -1, false), grid.GetCellDisplayRectangle(last.Index, -1, false))));
            marks.Add(Numbered(20, "The \u00d7, after the key, frozen", grid, () => grid.GetCellDisplayRectangle(grid.DeleteColumn.Index, 0, false)));
            return marks;
        }

        private static IEnumerable<Marker> TypesMarkers(Form form)
        {
            TableEditor grid = Descendants(form).OfType<TableEditor>().First();
            var marks = new List<Marker>();
            AddCell(marks, 3, "An inherited value: P1's blank Cover", grid, "Cover", 0);
            // Round 3: a blank Pile count the page counts on Piles is derived (row 2), not inherited: the first such row.
            DataGridViewColumn count = ColumnNamed(grid, "Pile count");
            for (int r = 0; count != null && r < grid.Rows.Count; r++)
            {
                DataGridViewCell cell = grid.Rows[r].Cells[count.Index];
                if (cell.Value is CellValue held && held.IsBlank && !string.IsNullOrEmpty(cell.FormattedValue as string))
                {
                    AddCell(marks, 2, "A derived value: a blank Pile count, counted on Piles", grid, "Pile count", r);
                    break;
                }
            }
            Control legend = Legend(form);
            if (legend != null) marks.Add(Numbered(4, "The legend line", legend));
            AddCell(marks, 16, "A result column: Mass per pile (kg)", grid, "Mass per pile", -1);
            AddCell(marks, 16, "A result: P1's mass per pile", grid, "Mass per pile", 0);
            AddCell(marks, 17, "The type's checks: P2's \u00ab3 warnings\u00bb", grid, "Checks", 1);
            return marks;
        }

        private static IEnumerable<Marker> MenuMarkers(Form form)
        {
            TableEditor grid = Descendants(form).OfType<TableEditor>().First();
            var marks = new List<Marker>();
            marks.Add(Numbered(10, "The selection, drawn while the row menu is open", grid,
                               () => grid.GetCellDisplayRectangle(grid.CurrentCell.ColumnIndex, grid.CurrentCell.RowIndex, false)));
            marks.Add(Numbered(11, grid.RowHeadersVisible ? "The row menu, opened at the row header" : "The row menu, opened under the current cell", grid.RowMenu));
            return marks;
        }

        // Round 3: rows 21 and 22 on Longitudinal zones' Bar, a list of Settings' sizes (#1448): the current cell, where
        // Windows draws the drop-down arrow, and the zone after it, on 17, a size the list does not hold.
        private static IEnumerable<Marker> ListMarkers(Form form)
        {
            TableEditor grid = Descendants(form).OfType<TableEditor>().First();
            string bar = RebarXTables.HeaderOf(RebarXTables.LongitudinalZones.TableId, PileTables.Bar);
            var marks = new List<Marker>();
            AddCell(marks, 21, "A list column: Bar's current cell, with Windows' drop-down arrow", grid, bar, 0);
            AddCell(marks, 22, "A size the list does not hold: Bar 17, with the list's warning", grid, bar, 1);
            return marks;
        }

        private static IEnumerable<Marker> PilesMarkers(Form form)
        {
            TableEditor grid = Descendants(form).OfType<TableEditor>().First();
            DataGridViewColumn first = grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            var marks = new List<Marker>();
            AddCell(marks, 7, "A cell's own mark: Easting typed as text", grid, "Easting", 1);
            marks.Add(Numbered(11, grid.RowHeadersVisible ? "A row's own mark in its row header: the key typed twice" : "A row's own mark on its first cell: the key typed twice", grid,
                               () => grid.GetCellDisplayRectangle(grid.RowHeadersVisible ? -1 : first.Index, 3, false)));
            return marks;
        }

        private static IEnumerable<Marker> ScheduleMarkers(Form form)
        {
            TableEditor grid = Descendants(form).OfType<TableEditor>().First();
            var marks = new List<Marker>();
            marks.Add(Numbered(18, "A results table: no \u00d7, no \u00ab*\u00bb row, no typing", grid));
            AddCell(marks, 19, "The sheet's own unit in the header: Length (mm)", grid, "Length", -1);
            AddCell(marks, 19, "C, with no unit: turns for shape 77", grid, "C", -1);
            return marks;
        }

        private static Func<Form> Then(Action set, Func<Form> open) => () =>
        {
            set();
            return open();
        };

        // The first grid's first row, its first cell that takes input current and the focus in the grid, then its row menu open.
        private static void MenuOpen(Form form) => WhenShown(form, () =>
        {
            TableEditor editor = Descendants(form).OfType<TableEditor>().First();
            editor.Focus();
            editor.CurrentCell = editor.Rows[0].Cells[FirstInput(editor).Index];
            editor.OpenRowMenu(0);
        });

        // The first grid's «*» row, its first cell that takes input current and the focus in the grid.
        private static void StarCurrent(Form form) => WhenShown(form, () =>
        {
            TableEditor editor = Descendants(form).OfType<TableEditor>().First();
            editor.Focus();
            editor.CurrentCell = editor.Rows[editor.Rows.Count - 1].Cells[FirstInput(editor).Index];
        });

        // Round 2: a state that needs the focus is set once the window is shown and active. Set while the window is built
        // and hidden, as round 1 set it, the focus went nowhere and showing the window closed the row menu: round 1's menu
        // and «*» pictures showed neither. The scenario is settled only once the state is set (Make's check).
        private static readonly HashSet<Form> _waiting = new HashSet<Form>();

        private static void WhenShown(Form form, Action set)
        {
            _waiting.Add(form);
            EventHandler shown = null;
            shown = (s, e) =>
            {
                form.Shown -= shown;
                form.BeginInvoke((Action)(() =>
                {
                    try { set(); }
                    finally { _waiting.Remove(form); }
                }));
            };
            form.Shown += shown;
        }

        // Round 3: the first grid's first row, its Bar current and the focus in the grid. Windows draws a list cell's
        // drop-down arrow on the current cell only.
        private static void BarCurrent(Form form) => WhenShown(form, () =>
        {
            TableEditor editor = Descendants(form).OfType<TableEditor>().First();
            editor.Focus();
            editor.CurrentCell = editor.Rows[0].Cells[RebarXTables.HeaderOf(RebarXTables.LongitudinalZones.TableId, PileTables.Bar)];
        });

        // Round 3: Piles' second row, its Easting typed with a unit, as text, and left for Northing as Tab leaves it: stage 1
        // refuses the text and keeps the editor open on it.
        private static void EastingRefused(Form form) => WhenShown(form, () =>
        {
            TableEditor editor = Descendants(form).OfType<TableEditor>().First();
            editor.Focus();
            editor.CurrentCell = editor.Rows[1].Cells["Easting"];
            editor.BeginEdit(true);
            editor.EditingControl.Text = "512343.80 m";
            editor.NotifyCurrentCellDirty(true);
            try
            {
                editor.CurrentCell = editor.Rows[1].Cells["Northing"];
            }
            catch (InvalidOperationException)
            {
                // WinForms says so when a cell's validation keeps the current cell.
            }
        });

        // Round 3: Piles' second row selected whole, as Shift+Space selects it where rows are selected by their header
        // (RowHeaderSelect): the rest of the selection cleared, the current cell kept, and the focus in the grid.
        private static void RowSelected(Form form) => WhenShown(form, () =>
        {
            TableEditor editor = Descendants(form).OfType<TableEditor>().First();
            editor.Focus();
            editor.CurrentCell = editor.Rows[1].Cells[FirstInput(editor).Index];
            editor.ClearSelection();
            editor.Rows[1].Selected = true;
        });

        // Round 3: Piles' third row waiting for Excel to delete it, as the window leaves a row while Excel deletes it
        // (TableEdits). The gallery's tables in memory answer at once, so the wait is set as the editor shows it.
        private static void RowDeleting(Form form) => WhenShown(form, () =>
        {
            TableEditor editor = Descendants(form).OfType<TableEditor>().First();
            editor.SetRowPending(editor.EditorRows[2], RowPending.Deleted);
        });

        private static DataGridViewColumn FirstInput(TableEditor editor) =>
            editor.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && !c.ReadOnly).OrderBy(c => c.DisplayIndex).First();

        // Every table of the page read again, as the window reads them.
        private static void LoadingAll(Form form)
        {
            foreach (TableView view in Descendants(form).OfType<TableView>().ToList()) view.BeginLoading();
        }

        private static IReadOnlyList<CellValue[]> MarkedPiles()
        {
            List<CellValue[]> rows = TableEditorSamples.PilesRows().Select(r => r.ToArray()).ToList();
            rows[1][2] = CellValue.FromText("512343,80");
            rows[3][0] = rows[0][0];
            return rows;
        }

        private static Scenario Make(string state, Func<Form> open, string page, ScenarioSize[] sizes = null, Action<Form> after = null,
                                     Func<Form, IEnumerable<Marker>> markers = null) =>
            new Scenario(Surface, state, sizes ?? Sizes, ShowMode.Modeless, open, form => form.Visible && !_waiting.Contains(form), markers ?? Markers, page == null ? (Action<Form>)null : form =>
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
            if (schema == RebarXTables.Piles && _marks) return MarkedPiles();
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
        private static InMemoryTableStore Tables(bool newWorkbook, bool offListBar = false)
        {
            var tables = new InMemoryTableStore(TableEditorSamples.Hasher.Instance);
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            foreach (TableSchema schema in RebarXTables.All)
            {
                IReadOnlyList<CellValue[]> rows = !newWorkbook ? SampleRows(schema)
                    : schema == RebarXTables.Settings ? new[] { schema.Columns.Select(c => start[c.Header]).ToArray() }
                    : new CellValue[0][];
                if (offListBar && !newWorkbook && schema == RebarXTables.LongitudinalZones) rows = OffListBar(rows);
                tables.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            }
            if (!newWorkbook)
            {
                TableSchema bbs = BbsTable.Schema;
                tables.Add(bbs.TableId, bbs.DefaultName, TableSheetLayout.HeaderRow, bbs.Columns.Select(c => c.Header).ToArray(), SampleRows(bbs));
            }
            return tables;
        }

        // Round 3: Longitudinal's samples with P1's second zone on a 17 mm bar, a size Settings' Bar sizes do not list, so its
        // Bar carries the list's warning (#1448). The schedule stays the one Calculate wrote for the samples.
        private static IReadOnlyList<CellValue[]> OffListBar(IReadOnlyList<CellValue[]> rows)
        {
            List<CellValue[]> copy = rows.Select(r => r.ToArray()).ToList();
            string bar = RebarXTables.HeaderOf(RebarXTables.LongitudinalZones.TableId, PileTables.Bar);
            IReadOnlyList<ColumnSpec> columns = RebarXTables.LongitudinalZones.Columns;
            for (int i = 0; i < columns.Count; i++)
            {
                if (columns[i].Header == bar) copy[1][i] = CellValue.FromNumber(17);
            }
            return copy;
        }

        private static CellValue[] Row(params object[] cells) =>
            cells.Select(c => c is string text ? CellValue.FromText(text) : CellValue.FromNumber(Convert.ToDouble(c))).ToArray();

        private static Form Open(WindowTheme theme, Reader reader) => Open(theme, view => new RebarXContent(new Context(view), reader));

        // RebarX as the host makes it in Excel: reading and writing the tables in memory, and drawing what it reads.
        private static Form OpenTakingData(WindowTheme theme, bool newWorkbook, bool offListBar = false)
        {
            InMemoryTableStore tables = Tables(newWorkbook, offListBar);
            return Open(theme, view => new RebarXContent(new Context(view), tables, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                         workbook: Workbook, store: new Store(tables)));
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
                    ShellViews.Mount(window, view, content.Content, content, new ShellViewInfo("RebarX", null, "Piles.xlsx", WindowScenarios.FixtureAccount));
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
            }

            public TableView CreateTable(TableSchema schema) => _view.CreateTable(schema);

            // The canvas is the view's, as ShellContext makes it: the theme's palette and the window's DPI, kept for later
            // changes of either (#1375's gate: a bare canvas drew Clay dark on Clay light's paper, at 96 DPI). Named in
            // full: a using of mbi.platform.drawing would make the file's Label (the control's) ambiguous with the scene's.
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => _view.CreateCanvas(caption);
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
