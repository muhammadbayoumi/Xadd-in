using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
                foreach (Scenario state in Mock1132(pack.Item1, theme)) yield return state;
            }
        }

        // ---- MOCK (#1132 step 3): the new columns' states; never merges ----

        private static readonly ScenarioSize[] Sizes1132 =
        {
            ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight),
        };

        private static IEnumerable<Scenario> Mock1132(string name, WindowTheme theme)
        {
            string design = RebarXTables.HeaderOf(PileTables.Settings, PileTables.ConcreteGrade);
            string detailing = RebarXTables.HeaderOf(PileTables.Settings, PileTables.SpacerFewest);
            string sheet = RebarXTables.HeaderOf(PileTables.Settings, PileTables.KeyPlanPiles);
            var rows = new (string Name, Func<IReadOnlyList<CellValue[]>> Make)[]
            {
                ("new", NewProjectRow), ("blank", () => Settings1132(blank: true)), ("problems", () => Settings1132(blank: false)),
            };
            foreach (var row in rows)
            {
                var make = row.Make;
                bool problems = row.Name == "problems";
                if (problems)
                    yield return Make1132(name + "-1132-settings-problems-top", () => Open1132(theme, settingsRows: make()), RebarXContent.SettingsPage,
                                      Sizes1132, form => CoreFindings(form, make()));
                foreach (var at in new[] { ("design", design), ("detailing", detailing), ("sheet", sheet) })
                {
                    string header = at.Item2;
                    yield return Make1132(name + "-1132-settings-" + row.Name + "-" + at.Item1, () => Open1132(theme, settingsRows: make()),
                                      RebarXContent.SettingsPage, Sizes1132, form =>
                                      {
                                          if (problems) CoreFindings(form, make());
                                          ScrollToRow(form, header);
                                      });
                }
            }
            // MOCK (#1132 step 3, round 9, R8-1): as the table opens, so one picture shows what 600 x 400 cuts once the
            // results sit before the two inputs, and v26's comparison sets both tables as they open.
            yield return Make1132(name + "-1132-pile-types", () => Open1132(theme, typesRows: Types1132()), RebarXContent.PileTypesPage,
                                  Sizes1132);
            yield return Make1132(name + "-1132-pile-types-problems", () => Open1132(theme, typesRows: TypesProblems()),
                              RebarXContent.PileTypesPage, Sizes1132, form =>
                              {
                                  CoreFindings(form, null, TypesProblems());
                                  ShowColumn(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.TestPile));
                              });
            yield return Make1132(name + "-1132-piles", () => Open1132(theme), RebarXContent.PilesPage, Sizes1132);

            // Round 2 (#1132 stage 5, S5): a workbook made before #1132, the editor open on a long text.
            yield return Make1132(name + "-1132-old-top", () => Open1132(theme, old: true), RebarXContent.SettingsPage, Sizes1132);
            yield return Make1132(name + "-1132-old-design", () => Open1132(theme, old: true), RebarXContent.SettingsPage, Sizes1132,
                                  form => ScrollToRow(form, design));
            // MOCK (#1132 step 3, round 8): scrolled to Test pile, as pile-types-problems and marked-pile-types are, so that 600 x 400
            // shows the two missing columns now that #1607's results sit before them.
            yield return Make1132(name + "-1132-old-pile-types", () => Open1132(theme, old: true), RebarXContent.PileTypesPage,
                                  Sizes1132, form => ShowColumn(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.TestPile)));
            yield return Make1132(name + "-1132-settings-editing", () => Open1132(theme, settingsRows: Settings1132(blank: false)),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, design),
                                  settled: form => form.Visible
                                                   && EditRecordValue(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.ConcreteTests)));
            // Round 2 (O6): the read in progress, the values as the skeleton, as the changed FitColumns sizes it.
            yield return Make1132(name + "-1132-settings-loading", () => Open1132(theme, settingsRows: Settings1132(blank: false)),
                                  RebarXContent.SettingsPage, Sizes1132, Loading);
            // Round 3 (#1132 stage 5 round 2, N3, N9): the Drawing sheet's own texts filled in at real lengths, the editor on its
            // notes, and a Piles table made before #1132.
            string project = RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.ProjectName);
            yield return Make1132(name + "-1132-settings-sheet-filled", () => Open1132(theme, settingsRows: SheetFilled()),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, project));
            yield return Make1132(name + "-1132-settings-notes-editing", () => Open1132(theme, settingsRows: SheetFilled()),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, project),
                                  settled: form => form.Visible
                                                   && EditRecordValue(form, RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.Notes)));
            // Round 4 (#1132 stage 5 round 3, F1, F3): a named project's Design section, from where #1534's rows end and
            // #1132's begin.
            string zone = RebarXTables.HeaderOf(PileTables.Settings, PileTables.BarsPastZoneChange);
            yield return Make1132(name + "-1132-settings-filled-design", () => Open1132(theme, settingsRows: SheetFilled()),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, zone));
            yield return Make1132(name + "-1132-old-piles", () => Open1132(theme, old: true), RebarXContent.PilesPage, Sizes1132);
            // Round 5 (#1132 stage 5 round 4, R4-1): a pick other than a list's first, and a refused title; no column moves.
            string ring = RebarXTables.HeaderOf(PileTables.Settings, PileTables.RingDistribution);
            yield return Make1132(name + "-1132-settings-picked-detailing", () => Open1132(theme, settingsRows: Picked(refused: false)),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, ring));
            yield return Make1132(name + "-1132-settings-picked-sheet", () => Open1132(theme, settingsRows: Picked(refused: false)),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, sheet));
            yield return Make1132(name + "-1132-settings-refused-sheet", () => Open1132(theme, settingsRows: Picked(refused: true)),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, sheet));
            // Round 6 (#1132 stage 5 round 5, R5-5): a new project's Design and code from its top, where Q1's options give
            // the Sources their widths: Spiral lap's and Ring lap's among them.
            yield return Make1132(name + "-1132-settings-new-top", () => Open1132(theme, settingsRows: NewProjectRow()),
                                  RebarXContent.SettingsPage, Sizes1132);

            // The marked states, Clay light only: numbered markers in the reference sheet's order.
            if (name != "clay-light") yield break;
            string platform = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Platform);
            yield return Make1132(name + "-1132-marked-settings-top", () => Open1132(theme, settingsRows: NewProjectRow()),
                                  RebarXContent.SettingsPage, Sizes1132, null, form => new[] { LineMarker(form, RebarXSettings.DesignLine, "Design and code's line (row 15)") });
            yield return Make1132(name + "-1132-marked-settings-design", () => Open1132(theme, settingsRows: NewProjectRow()),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, design), form => new[]
            {
                RecordMarker(form, design, "Column", "A new row of the record, in its section (rows 13, 14)"),
                RecordMarker(form, design, "Source", "A text value's Source: who decides (row 16)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.OverCasting), "Value", "A new project's starting value, written in (row 6)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.OverCasting), "Source", "A number's Source: who decides, and what a blank takes (row 16)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.VerticalityTolerance), "Unit", "The unit 1:N (row 4)"),
            });
            yield return Make1132(name + "-1132-marked-settings-detailing", () => Open1132(theme, settingsRows: NewProjectRow()),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, detailing), form => new[]
            {
                RecordMarker(form, detailing, "Column", "The spacers' rows, in Detailing and fabrication (row 14)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.SpacerSpacing), "Source", "The detailer's Source (row 16)"),
            });
            yield return Make1132(name + "-1132-marked-settings-sheet", () => Open1132(theme, settingsRows: Settings1132(blank: true)),
                                  RebarXContent.SettingsPage, Sizes1132, form => ScrollToRow(form, sheet), form => new[]
            {
                LineMarker(form, RebarXSettings.SheetLine, "Drawing sheet's line: today's words, kept until the sheet prints its three new rows (row 22)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.TestPileTitle), "Value", "A blank option: its first choice, in italics, with its ↓ (rows 8, 17)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.TestPileTitle), "Unit", "The option's other choice (row 8; Q1)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.SettingOutPiles), "Value", "Setting-out piles' choices (row 7)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.CoordinateGrid), "Source", "Coordinate grid's Source: none, as Key plan piles' (row 16)"),
            });
            yield return Make1132(name + "-1132-marked-settings-problems", () => Open1132(theme, settingsRows: Settings1132(blank: false)),
                                  RebarXContent.SettingsPage, Sizes1132, form =>
                                  {
                                      CoreFindings(form, Settings1132(blank: false));
                                      ScrollToRow(form, design);
                                  }, form => new[]
            {
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.VerticalityTolerance), "Value", "Text in a number cell: the platform's mark (row 21)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.ConcreteTests), "Value", "The longest text, wrapped in Value, its row grown (#1504; row 24)"),
                RecordMarker(form, RebarXTables.HeaderOf(PileTables.Settings, PileTables.CslTubeDiameter), "Column", "A value V-01 refuses: the core's mark (row 21)"),
            });
            yield return Make1132(name + "-1132-marked-pile-types", () => Open1132(theme, typesRows: Types1132()), RebarXContent.PileTypesPage,
                                  Sizes1132, form => ShowColumn(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.TestPile)), form => new[]
            {
                GridMarker(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.CslTubes), -1, "CSL tube count's header; Test pile's beside it (rows 1-3)"),
                GridMarker(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.CslTubes), 0, "A blank CSL tube count: the rule's count for Ø1200, derived (row 18)"),
                GridMarker(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.CslTubes), 3, "The rule's count for Ø1500 (row 18)"),
                GridMarker(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.CslTubes), 1, "A typed 0: none (row 10)"),
                GridMarker(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.TestPile), 2, "Test pile Yes (row 9)"),
                GridMarker(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.TestPile), 0, "A blank Test pile shows nothing (row 19)"),
            });
            yield return Make1132(name + "-1132-marked-piles", () => Open1132(theme), RebarXContent.PilesPage, Sizes1132,
                                  form => ShowColumn(form, platform), form => new[]
            {
                GridMarker(form, platform, -1, "Platform, with the levels, after Toe (rows 1, 20)"),
                GridMarker(form, platform, 0, "A level, m, to two decimals (row 11)"),
                GridMarker(form, platform, 3, "A blank Platform: none (row 11)"),
            });
        }

        // MOCK (#1132 step 3, round 2, M1): built as the host builds the content (OpenTakingData; the profile's rule for an
        // owner's page, #1375), with this study's rows. old drops #1132's 18 columns, as a workbook made before them has none.
        private static Form Open1132(WindowTheme theme, IReadOnlyList<CellValue[]> settingsRows = null,
                                     IReadOnlyList<CellValue[]> typesRows = null, bool old = false)
        {
            var news = new HashSet<string>(Inputs1132.Select(c => RebarXTables.HeaderOf(PileTables.Settings, c)), StringComparer.Ordinal)
            {
                RebarXTables.HeaderOf(PileTables.Types, PileTables.CslTubes),
                RebarXTables.HeaderOf(PileTables.Types, PileTables.TestPile),
                RebarXTables.HeaderOf(PileTables.Piles, PileTables.Platform),
            };
            var tables = new InMemoryTableStore(TableEditorSamples.Hasher.Instance);
            foreach (TableSchema schema in RebarXTables.All)
            {
                IReadOnlyList<CellValue[]> rows = schema == RebarXTables.Settings && settingsRows != null ? settingsRows
                    : schema == RebarXTables.PileTypes && typesRows != null ? typesRows : SampleRows(schema);
                string[] headers = schema.Columns.Select(c => c.Header).ToArray();
                int[] keep = Enumerable.Range(0, headers.Length).Where(i => !old || !news.Contains(headers[i])).ToArray();
                tables.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, keep.Select(i => headers[i]).ToArray(),
                           rows.Select(r => keep.Select(i => i < r.Length ? r[i] : CellValue.Empty).ToArray()).ToArray());
            }
            TableSchema bbs = BbsTable.Schema;
            tables.Add(bbs.TableId, bbs.DefaultName, TableSheetLayout.HeaderRow, bbs.Columns.Select(c => c.Header).ToArray(), SampleRows(bbs));
            return Open(theme, view => new RebarXContent(new Context(view), tables, new Sheets(), TableEditorSamples.Hasher.Instance,
                                                         workbook: Workbook, store: new Store(tables)));
        }

        // The record's value cell on the row whose Column reads so, opened for typing as a click and a key would open it.
        // The arrange step runs before the window is shown, and showing it moves the focus, which ends an edit: so the settle
        // check opens the editor once the window is up, and is settled when the editor holds.
        private static bool EditRecordValue(Form form, string header)
        {
            TableView view = Descendants(form).OfType<TableView>().Single();
            foreach (DataGridView grid in Descendants(view).OfType<DataGridView>().Where(g => !(g is TableEditor)))
                foreach (DataGridViewRow row in grid.Rows)
                    if (string.Equals(Convert.ToString(row.Cells[0].FormattedValue), header, StringComparison.Ordinal))
                    {
                        if (grid.IsCurrentCellInEditMode && grid.CurrentCell == row.Cells["Value"]) return true;
                        grid.Focus();
                        grid.CurrentCell = row.Cells["Value"];
                        if (!grid.BeginEdit(true)) throw new InvalidOperationException("The record's '" + header + "' takes no typing.");
                        // DataGridView's editor has no border and hides its selection without focus, so the picture shows
                        // its text selected: the editor's extent, in the Value cell.
                        if (grid.EditingControl is TextBox box) box.HideSelection = false;
                        return false;
                    }
            throw new InvalidOperationException("The record shows no row '" + header + "'.");
        }

        private static Scenario Make1132(string state, Func<Form> open, string page, ScenarioSize[] sizes, Action<Form> after = null,
                                         Func<Form, IEnumerable<Marker>> markers = null, Func<Form, bool> settled = null) =>
            new Scenario(Surface, state, sizes, ShowMode.Modeless, open, settled ?? (form => form.Visible), markers ?? (form => Enumerable.Empty<Marker>()), form =>
            {
                Pick(form, page);
                after?.Invoke(form);
            });

        /// <summary>The sample types and P4, Ø1500 with a blank CSL tubes, made for this state: the rule's count above its minimum.</summary>
        private static IReadOnlyList<CellValue[]> Types1132()
        {
            List<CellValue[]> rows = TableEditorSamples.PileTypesRows().Select(r => r.ToArray()).ToList();
            var p4 = new CellValue[RebarXTables.PileTypes.Columns.Count];
            p4[0] = CellValue.FromText("P4");
            p4[1] = CellValue.FromNumber(1500);
            p4[3] = CellValue.FromNumber(20000);
            rows.Add(p4);
            return rows;
        }

        // A marker on the section line that reads so.
        private static Marker LineMarker(Form form, string line, string element)
        {
            Label label = Descendants(form).OfType<Label>().First(l => l.Text == line);
            return new Marker(element, label);
        }

        // A marker on one cell of the record's row whose Column reads so: its place summed from the grid's widths and heights.
        private static Marker RecordMarker(Form form, string header, string column, string element)
        {
            TableView view = Descendants(form).OfType<TableView>().Single();
            foreach (DataGridView grid in Descendants(view).OfType<DataGridView>().Where(g => !(g is TableEditor)))
                foreach (DataGridViewRow row in grid.Rows)
                    if (string.Equals(Convert.ToString(row.Cells[0].FormattedValue), header, StringComparison.Ordinal))
                    {
                        DataGridView held = grid;
                        int index = row.Index;
                        return new Marker(element, grid, () =>
                        {
                            DataGridViewColumn col = held.Columns[column];
                            int x = held.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.DisplayIndex < col.DisplayIndex).Sum(c => c.Width);
                            int y = held.ColumnHeadersHeight + held.Rows.Cast<DataGridViewRow>().Take(index).Sum(r => r.Height);
                            return new System.Drawing.Rectangle(x, y, col.Width, held.Rows[index].Height);
                        });
                    }
            throw new InvalidOperationException("The record shows no row '" + header + "'.");
        }

        // A marker on a cell of the page's grid, or on its header where the row is -1.
        private static Marker GridMarker(Form form, string header, int row, string element)
        {
            TableEditor grid = Descendants(form).OfType<TableEditor>().First();
            DataGridViewColumn col = grid.Columns.Cast<DataGridViewColumn>().First(c => c.HeaderText == header);
            return new Marker(element, grid, () => grid.GetCellDisplayRectangle(col.Index, row, false));
        }

        // The page's grid scrolled, only where it must be, so the column is in view.
        private static void ShowColumn(Form form, string header)
        {
            DataGridView grid = Descendants(form).OfType<TableEditor>().First();
            DataGridViewColumn col = grid.Columns.Cast<DataGridViewColumn>().First(c => c.HeaderText == header);
            if (grid.GetColumnDisplayRectangle(col.Index, false).Width < col.Width) grid.FirstDisplayedScrollingColumnIndex = col.Index;
        }

        /// <summary>
        /// The words and values the owner's page shows, from the code: the three tables' columns and description lines, the
        /// Settings page's sections, and the italic CSL count for each sample Diameter. Written by --capture under MBIX_DUMP.
        /// </summary>
        public static void Dump1132(string path)
        {
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            Func<TableSchema, object> table = schema => new
            {
                id = schema.TableId,
                description = schema.Layout.Description,
                columns = schema.Columns.Select(c => new
                {
                    header = c.Header, type = c.Type.ToString(), unit = c.Unit, required = c.Required, choices = c.Choices, format = c.NumberFormat,
                    start = schema == RebarXTables.Settings && !start[c.Header].IsBlank ? start[c.Header].ToString() : null,
                }).ToArray(),
            };
            var dump = new
            {
                q1 = Environment.GetEnvironmentVariable("MBIX_Q1") ?? "A",
                tables = new[] { table(RebarXTables.Settings), table(RebarXTables.PileTypes), table(RebarXTables.Piles) },
                newColumns = new
                {
                    Settings = Inputs1132.Select(c => RebarXTables.HeaderOf(PileTables.Settings, c)).ToArray(),
                    PileTypes = new[] { RebarXTables.HeaderOf(PileTables.Types, PileTables.CslTubes), RebarXTables.HeaderOf(PileTables.Types, PileTables.TestPile) },
                    Piles = new[] { RebarXTables.HeaderOf(PileTables.Piles, PileTables.Platform) },
                },
                settingsPage = RebarXSettings.Sections.Select(section => new
                {
                    title = section.Title, line = section.Description,
                    rows = section.Rows.Select(r => new { label = r.Label, header = r.Header, value = r.FixedValue, unit = r.FixedUnit, source = r.Source }).ToArray(),
                }).ToArray(),
                csl = new[] { 600.0, 900.0, 1200.0 }.Select(d => new { diameter = d, count = CslTubes.Count(d, null) }).ToArray(),
                cslRule = new { perTube = CslTubes.MillimetresPerTube, fewest = CslTubes.Fewest, most = CslTubes.Most, maxDiameter = PileTables.MaxDiameter },
                longTests = LongTests,
            };
            System.IO.File.WriteAllText(path, Newtonsoft.Json.JsonConvert.SerializeObject(dump, Newtonsoft.Json.Formatting.Indented),
                                        new System.Text.UTF8Encoding(false));
        }

        // A new project's Settings row, as creation writes it.
        private static IReadOnlyList<CellValue[]> NewProjectRow()
        {
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            return new[] { RebarXTables.Settings.Columns.Select(c => start[c.Header]).ToArray() };
        }

        private static readonly string[] Inputs1132 =
        {
            PileTables.CslTubeDiameter, PileTables.CslAboveCutOff, PileTables.SpacerFewest, PileTables.SpacerSpacing, PileTables.OverCasting,
            PileTables.PositionTolerance, PileTables.VerticalityTolerance, PileTables.ConcreteGrade, PileTables.Slump, PileTables.ConcreteMethod,
            PileTables.ConcreteTests, PileTables.SteelGrade, PileTables.TestPileTitle, PileTables.SettingOutPiles, PileTables.CoordinateGrid,
        };

        /// <summary>
        /// The sample Settings row with every one of #1132's values blank; or with a CSL tube diameter V-01 refuses (5, typed in
        /// cm), a verticality typed as text ("1:75"), a setting-out choice no list holds ("All piles"), and the text values filled:
        /// the core's vectors' C40, 180 +/- 20, Tremie and B500B, and a long Pile tests text made for this state.
        /// </summary>
        private static IReadOnlyList<CellValue[]> Settings1132(bool blank)
        {
            CellValue[] row = TableEditorSamples.SettingsRows()[0].ToArray();
            IReadOnlyList<ColumnSpec> columns = RebarXTables.Settings.Columns;
            var values = new Dictionary<string, CellValue>(StringComparer.Ordinal);
            if (blank)
                foreach (string core in Inputs1132) values[core] = CellValue.Empty;
            else
            {
                values[PileTables.CslTubeDiameter] = CellValue.FromNumber(5);
                values[PileTables.VerticalityTolerance] = CellValue.FromText("1:75");
                values[PileTables.SettingOutPiles] = CellValue.FromText("All piles");
                values[PileTables.ConcreteGrade] = CellValue.FromText("C40");
                values[PileTables.Slump] = CellValue.FromText("180 +/- 20");
                values[PileTables.ConcreteMethod] = CellValue.FromText("Tremie");
                values[PileTables.ConcreteTests] = CellValue.FromText(LongTests);
                values[PileTables.SteelGrade] = CellValue.FromText("B500B");
            }
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                string header = RebarXTables.HeaderOf(PileTables.Settings, value.Key);
                for (int i = 0; i < columns.Count; i++)
                    if (columns[i].Header == header) row[i] = value.Value;
            }
            return new[] { row };
        }

        /// <summary>
        /// MOCK (#1132 stage 5 round 2, N3): the row with the Drawing sheet's own texts filled in at real lengths, a long project
        /// name, three names and six notes, one per line as Excel keeps them: samples made for this state.
        /// </summary>
        private static IReadOnlyList<CellValue[]> SheetFilled()
        {
            // A new project's row, so the state shows no problem of its own.
            CellValue[] row = NewProjectRow()[0].ToArray();
            IReadOnlyList<ColumnSpec> columns = RebarXTables.Settings.Columns;
            var values = new Dictionary<string, CellValue>(StringComparer.Ordinal)
            {
                [RebarXTables.ProjectName] = CellValue.FromText("Riverside Towers, plot 14: bored piles for tower B and its podium"),
                [RebarXTables.DrawnBy] = CellValue.FromText("Rami Mansour"),
                [RebarXTables.CheckedBy] = CellValue.FromText("Karim Adel"),
                [RebarXTables.ApprovedBy] = CellValue.FromText("Hany Saleh"),
                [RebarXTables.Notes] = CellValue.FromText(string.Join("\n", new[]
                {
                    "All dimensions are in millimetres and all levels in metres, unless noted otherwise.",
                    "Read this drawing with the structural drawings and the specification.",
                    "Concrete cover to the main bars is 75 mm.",
                    "No more than half the main bars are lapped at any one section.",
                    "Spacers are fixed at the levels shown, four to a level.",
                    "Report any discrepancy to the engineer before cutting or bending.",
                })),
            };
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                string header = RebarXTables.HeaderOf(PileTables.Settings, value.Key);
                for (int i = 0; i < columns.Count; i++)
                    if (columns[i].Header == header) row[i] = value.Value;
            }
            return new[] { row };
        }

        /// <summary>
        /// MOCK (#1132 stage 5 round 4, R4-1): a new project's row with Ring distribution on its second choice and the Test pile
        /// title on its other; or, <paramref name="refused"/>, the title typed as Q1's option says a user may type it, which
        /// the list refuses: the first title with the type's own name under A, with straight quotes under B, and its first two
        /// words under C. Values made for these states.
        /// </summary>
        private static IReadOnlyList<CellValue[]> Picked(bool refused)
        {
            CellValue[] row = NewProjectRow()[0].ToArray();
            IReadOnlyList<ColumnSpec> columns = RebarXTables.Settings.Columns;
            string title = RebarXTables.HeaderOf(PileTables.Settings, PileTables.TestPileTitle);
            IReadOnlyList<string> titles = columns.Single(c => c.Header == title).Choices;
            string q1 = Environment.GetEnvironmentVariable("MBIX_Q1") ?? "A";
            string typed = q1 == "B" ? titles[0].Replace((char)0x201C, '"').Replace((char)0x201D, '"')
                         : q1 == "C" ? "Test pile"
                         : titles[0].Replace("<type>", "P3");
            var values = new Dictionary<string, CellValue>(StringComparer.Ordinal)
            {
                [PileTables.RingDistribution] = CellValue.FromText("Even with both ends"),
                [PileTables.TestPileTitle] = CellValue.FromText(refused ? typed : titles[1]),
            };
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                string header = RebarXTables.HeaderOf(PileTables.Settings, value.Key);
                for (int i = 0; i < columns.Count; i++)
                    if (columns[i].Header == header) row[i] = value.Value;
            }
            return new[] { row };
        }

        /// <summary>The longest Pile tests text the states draw: made for this state, as no project's is on record.</summary>
        private const string LongTests = "Cross-hole sonic logging on every pile; low-strain integrity test on 10 % of the piles; static load test on each test pile";

        /// <summary>
        /// Pile types with P1's Diameter typed as text ("1200 mm"), so no count shows; P2's CSL tubes 20, past V-01's 16; and P3's
        /// Test pile mistyped "Yse".
        /// </summary>
        private static IReadOnlyList<CellValue[]> TypesProblems()
        {
            List<CellValue[]> rows = TableEditorSamples.PileTypesRows().Select(r => r.ToArray()).ToList();
            rows[0][1] = CellValue.FromText("1200 mm");
            rows[1][6] = CellValue.FromNumber(20);
            rows[2][7] = CellValue.FromText("Yse");
            // Round 2 (S5 c): a blank Diameter and one above V-01's 10000 mm; each blank CSL tube count shows nothing.
            foreach (CellValue diameter in new[] { CellValue.Empty, CellValue.FromNumber(12000) })
            {
                var row = new CellValue[RebarXTables.PileTypes.Columns.Count];
                row[0] = CellValue.FromText(diameter.IsBlank ? "P4" : "P5");
                row[1] = diameter;
                row[3] = CellValue.FromNumber(18000);
                rows.Add(row);
            }
            return rows;
        }

        // The core's findings on the tables the state reads, shown as the validator would show them: the gallery's context
        // has no scheduler, so nothing runs the validator (RebarXContent).
        private static void CoreFindings(Form form, IReadOnlyList<CellValue[]> settingsRows, IReadOnlyList<CellValue[]> typesRows = null)
        {
            IEnumerable<TableSnapshot> tables = RebarXTables.BbsTables.Select(t => TableEditorSamples.Read(t,
                t == RebarXTables.Settings && settingsRows != null ? settingsRows : t == RebarXTables.PileTypes && typesRows != null ? typesRows : SampleRows(t)));
            FindingSet set = RebarXFindings.Of(new WorkbookSnapshot(tables, 1, TableEditorSamples.Hasher.Instance), System.Threading.CancellationToken.None);
            var shown = new FixedFindings(set);
            foreach (TableView view in Descendants(form).OfType<TableView>()) view.Follow(shown);
        }

        private sealed class FixedFindings : IFindingsView
        {
            public FixedFindings(FindingSet current)
            {
                Current = current;
            }

            public FindingSet Current { get; }

            public event EventHandler<FindingsChanged> Changed
            {
                add { }
                remove { }
            }
        }

        // The record scrolled so the row whose Column is the header is near its top.
        private static void ScrollToRow(Form form, string header)
        {
            TableView view = Descendants(form).OfType<TableView>().Single();
            ScrollableControl record = Descendants(view).OfType<ScrollableControl>().Single(c => c.AutoScroll);
            foreach (DataGridView grid in Descendants(record).OfType<DataGridView>())
                foreach (DataGridViewRow row in grid.Rows)
                    if (string.Equals(Convert.ToString(row.Cells[0].FormattedValue), header, StringComparison.Ordinal))
                    {
                        int top = grid.Top - record.AutoScrollPosition.Y + grid.ColumnHeadersHeight
                                  + grid.Rows.Cast<DataGridViewRow>().Take(row.Index).Sum(r => r.Height);
                        record.AutoScrollPosition = new System.Drawing.Point(0, Math.Max(0, top - 12));
                        return;
                    }
            throw new InvalidOperationException("Settings shows no row '" + header + "'.");
        }

        // The page's grid scrolled so its column is the first shown.
        private static void ScrollToColumn(Form form, string header)
        {
            DataGridView grid = Descendants(form).OfType<DataGridView>().First(g => g.Columns.Cast<DataGridViewColumn>().Any(c => c.HeaderText == header));
            grid.FirstDisplayedScrollingColumnIndex = grid.Columns.Cast<DataGridViewColumn>().First(c => c.HeaderText == header).Index;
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
                                      bool bbs = true, IReadOnlyList<CellValue[]> typesRows = null)
        {
            var reader = new Reader();
            if (none) return reader;
            if (settings) reader.Add(RebarXTables.Settings, settingsRows ?? SampleRows(RebarXTables.Settings));
            foreach (TableSchema schema in new[] { RebarXTables.PileTypes, RebarXTables.LongitudinalZones, RebarXTables.SpiralZones, RebarXTables.RingZones, RebarXTables.Piles })
                reader.Add(schema, schema == RebarXTables.PileTypes && typesRows != null ? typesRows : SampleRows(schema));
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
